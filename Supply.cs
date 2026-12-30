using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.ObjectScripts;

namespace SmartChemist
{
    /// <summary>
    /// The whole feature: when a chemist has nothing to do and one of its mixing stations
    /// is short of an ingredient, send it to fetch some.
    ///
    /// Three rules came out of the probe build and none of them are optional:
    ///
    ///  - Validate the route before assigning. If an NPC cannot reach the source, the
    ///    behaviour ends the job by itself within about 20 ms and retrying achieves
    ///    nothing but log noise.
    ///  - One Initialize + Enable is enough. Nothing needs forcing, and the chemist's own
    ///    UpdateBehaviour can keep running alongside it.
    ///  - Never take a chemist off work in progress.
    /// </summary>
    internal static class Supply
    {
        private sealed class Job
        {
            public ITransitEntity From = null!;
            public ITransitEntity To = null!;

            /// <summary>What to call this in the log: a supply run or a route.</summary>
            public string Kind = "fetch";
            public ItemInstance Item = null!;
            public int Capacity;
            public bool SlotEmpty;

            /// <summary>Filled in by the reachability check, which is the only place that
            /// builds a route -- so a job that passed already carries the one to use.</summary>
            public TransitRoute? Route;
        }

        private static readonly Dictionary<IntPtr, float> _nextCheck = new();
        private static readonly Dictionary<IntPtr, float> _handedOver = new();
        private static readonly Dictionary<IntPtr, TransitRoute> _assigned = new();
        private static readonly Dictionary<string, Reach> _reachable = new();

        private struct Reach { public bool Ok; public float Until; }

        /// <summary>Called from a postfix on Chemist.UpdateBehaviour, once per frame per chemist.</summary>
        public static void Consider(Chemist chemist)
        {
            if (!Settings.Enabled || chemist == null) return;

            var now = UnityEngine.Time.realtimeSinceStartup;
            var key = chemist.Pointer;

            if (_nextCheck.TryGetValue(key, out var next) && now < next) return;
            _nextCheck[key] = now + Settings.Interval;

            if (!CanWorkNow(chemist)) return;

            MoveItemBehaviour behaviour;
            try
            {
                behaviour = chemist.MoveItemBehaviour;
                if (behaviour == null) return;

                // Only Active means a delivery is actually running. Enabled is not the
                // same thing: an aborted job leaves the behaviour on enabled=True with
                // active=False and state=Idle, and treating that as "busy" makes the mod
                // skip that chemist for the rest of the session.
                if (behaviour.Active)
                {
                    Why(chemist, $"carrying ({behaviour.grabbedAmount}/{behaviour.maxMoveAmount})");
                    return;
                }

                // A job assigned a moment ago has not become active yet, so a short hold
                // takes the place of the Enabled check. This covers the game's own jobs too:
                // it can hand one out in the very call this runs behind, and without the hold
                // a supply run would replace it.
                if (_handedOver.TryGetValue(behaviour.Pointer, out var when) && now - when < 5f)
                {
                    Why(chemist, "just got a job");
                    return;
                }

                if (chemist.IsAnyWorkInProgress()) { Why(chemist, "working"); return; }
            }
            catch { return; }

            // Stations first, always. A chemist whose own station is short of something has no
            // business carrying boxes for somebody else.
            var job = FindJob(chemist, behaviour);
            if (job == null && Settings.Routes) job = FindRoute(chemist, behaviour);
            if (job == null) return;

            Assign(chemist, behaviour, job);
        }

        /// <summary>
        /// The same gate the game puts in front of every other kind of employee work:
        /// wages paid, shift not over, still employed, on the property at all.
        ///
        /// Leaving this out was a real bug -- chemists kept fetching after 4 AM and while
        /// unpaid, which no vanilla employee does. A mod that hands out work has to ask
        /// the same question the game asks before it hands out its own.
        /// </summary>
        private static bool CanWorkNow(Chemist chemist)
        {
            try
            {
                if (chemist.Fired) { Why(chemist, "fired"); return false; }

                // IsWaitingOutside is deliberately not a blocker. It reads as "has no
                // work right now", not "may not work" -- the same chemist flips between
                // waiting and working within seconds. Since standing idle outside is
                // exactly the moment this mod exists for, treating it as a blocker
                // stopped the feature dead for every chemist but the busiest one.
                if (!chemist.CanWork())
                {
                    Why(chemist, $"may not work right now (paid today: {chemist.PaidForToday})");
                    return false;
                }

                return true;
            }
            catch { return false; }
        }

        private static readonly Dictionary<string, float> _throttled = new();

        private static bool Throttle(string key, float seconds)
        {
            var now = UnityEngine.Time.realtimeSinceStartup;
            if (_throttled.TryGetValue(key, out var last) && now - last < seconds) return false;
            _throttled[key] = now;
            return true;
        }

        // ---- deciding what to fetch --------------------------------------------

        private static Job? FindJob(Chemist chemist, MoveItemBehaviour behaviour)
        {
            var config = chemist.configuration;
            if (config == null) return null;
            if (config.TotalStations == 0) return null;

            // The rack chosen on the clipboard wins over everything. This is the botanist's
            // arrangement: no supplies selected means no fetching, which is predictable and
            // keeps a chemist out of storage the player did not offer it.
            var racks = new List<PlaceableStorageEntity>();
            var chosen = SupplyField.RackFor(chemist);

            if (chosen != null) racks.Add(chosen);
            else if (Settings.RequireSupplyRack) { Why(chemist, "no supply rack picked on the clipboard"); return null; }
            else racks = World.RacksOn(chemist.AssignedProperty);

            if (racks.Count == 0) { Why(chemist, "no usable rack"); return null; }

            var topUps = new List<Job>();
            var slotsSeen = 0;

            foreach (var (station, slot) in Targets(config))
            {
                slotsSeen++;

                foreach (var rack in racks)
                {
                    foreach (var job in MatchIn(rack, station, slot))
                    {
                        // An empty slot is a station that cannot work at all; a partly filled
                        // one is only a smaller batch later. Nothing else about the ordering
                        // matters enough to sort on.
                        if (!job.SlotEmpty) { topUps.Add(job); continue; }
                        if (Reachable(behaviour, job)) return job;
                    }
                }
            }

            if (topUps.Count == 0)
            {
                Why(chemist, $"nothing needed: {slotsSeen} input slot(s) checked against "
                           + $"{World.Describe(new ITransitEntity(racks[0].Pointer))}, none with room "
                           + $"for {Settings.MinPerTrip}+ of anything in it");
                return null;
            }

            // One refused delivery must not hold up the rest. Trying only the first one left a
            // chemist asking for the same impossible trip every two seconds.
            foreach (var job in topUps)
                if (Reachable(behaviour, job)) return job;

            Why(chemist, $"all {topUps.Count} possible top-up(s) refused");
            return null;
        }

        /// <summary>
        /// The first route on the list with something to move, the same order a handler uses.
        /// The game's own readiness check answers filter, stock and room in one go.
        /// </summary>
        private static Job? FindRoute(Chemist chemist, MoveItemBehaviour behaviour)
        {
            var routes = RouteField.RoutesOf(chemist);
            if (routes == null || routes.Count == 0) return null;

            for (var i = 0; i < routes.Count; i++)
            {
                var route = routes[i];
                if (route == null) continue;

                try
                {
                    if (!route.AreEntitiesNonNull()) continue;

                    var item = route.GetItemReadyToMove();
                    if (item == null) continue;

                    var room = route.Destination.GetInputCapacityForItem(item, chemist, true);
                    var amount = Math.Min(room, item.Cast<BaseItemInstance>().Quantity);
                    if (amount < 1) continue;

                    var job = new Job
                    {
                        From = route.Source,
                        To = route.Destination,
                        Item = item,
                        Capacity = amount,
                        Kind = "route",
                    };

                    if (Reachable(behaviour, job)) return job;
                }
                catch (Exception e)
                {
                    if (Settings.Debug && Throttle($"route|{chemist.Pointer}|{i}", 30f))
                        Mod.Log.Warning($"[route] {World.Name(chemist)}, route {i + 1}: {e.Message}");
                }
            }

            Why(chemist, $"none of {routes.Count} route(s) has anything to move");
            return null;
        }

        /// <summary>
        /// Says why a chemist is not fetching. Every path out of Consider used to be
        /// silent, so "it stopped working" and "there is nothing to do" looked identical
        /// in the log -- which is the difference between a bug and correct behaviour.
        /// </summary>
        private static void Why(Chemist chemist, string reason)
        {
            if (!Settings.Debug) return;
            if (!Throttle($"why|{chemist.Pointer}|{reason}", 30f)) return;

            Mod.Log.Msg($"[idle] {World.Name(chemist)}: {reason}.");
        }

        /// <summary>
        /// Every input slot on every station this chemist is responsible for.
        ///
        /// Mixing stations are the one special case: their two inputs mean different
        /// things, and the product slot only ever accepts unpackaged product, so it is
        /// left alone unless asked for. Chemistry stations, cauldrons and lab ovens are
        /// all ingredients -- phosphorus and acid, leaves and gasoline -- and the slot
        /// itself knows which, so there is nothing to special-case.
        /// </summary>
        private static IEnumerable<(Il2CppScheduleOne.EntityFramework.BuildableItem, ItemSlot)> Targets(
            ChemistConfiguration config)
        {
            var mix = Settings.FillMixing ? config.MixStations : null;
            if (mix != null)
                for (var i = 0; i < mix.Count; i++)
                {
                    var station = mix[i];
                    if (station == null) continue;

                    ItemSlot? mixer = null, product = null;
                    try
                    {
                        mixer = station.MixerSlot;
                        if (Settings.FillProduct) product = station.ProductSlot;
                    }
                    catch { continue; }

                    if (Usable(mixer)) yield return (station, mixer!);
                    if (Usable(product)) yield return (station, product!);
                }

            var chem = Settings.FillChemistry ? config.ChemStations : null;
            if (chem != null)
                for (var i = 0; i < chem.Count; i++)
                    foreach (var pair in Inputs(chem[i], chem[i] == null ? null : chem[i].InputSlots))
                        yield return pair;

            var cauldrons = Settings.FillCauldrons ? config.Cauldrons : null;
            if (cauldrons != null)
                for (var i = 0; i < cauldrons.Count; i++)
                    foreach (var pair in Inputs(cauldrons[i], cauldrons[i] == null ? null : cauldrons[i].InputSlots))
                        yield return pair;

            var ovens = Settings.FillOvens ? config.LabOvens : null;
            if (ovens != null)
                for (var i = 0; i < ovens.Count; i++)
                    foreach (var pair in Inputs(ovens[i], ovens[i] == null ? null : ovens[i].InputSlots))
                        yield return pair;
        }

        private static IEnumerable<(Il2CppScheduleOne.EntityFramework.BuildableItem, ItemSlot)> Inputs(
            Il2CppScheduleOne.EntityFramework.BuildableItem? station,
            Il2CppSystem.Collections.Generic.List<ItemSlot>? slots)
        {
            if (station == null || slots == null) yield break;

            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (Usable(slot)) yield return (station, slot);
            }
        }

        private static bool Usable(ItemSlot? slot)
        {
            if (slot == null) return false;
            try { return !slot.IsAddLocked && !slot.IsLocked; }
            catch { return false; }
        }

        /// <summary>
        /// GetCapacityForItem answers hard filters, the player's own slot filter and the
        /// free space in one number. Asking it beats reasoning about what counts as a
        /// mixer: the station already knows, and its answer is the one that decides.
        /// </summary>
        private static List<Job> MatchIn(PlaceableStorageEntity rack,
            Il2CppScheduleOne.EntityFramework.BuildableItem station, ItemSlot slot)
        {
            var jobs = new List<Job>();
            var stock = rack.OutputSlots;
            if (stock == null) return jobs;

            for (var i = 0; i < stock.Count; i++)
            {
                var item = stock[i] == null ? null : stock[i].ItemInstance;
                if (item == null) continue;

                int capacity;
                bool empty;
                try
                {
                    capacity = slot.GetCapacityForItem(item, true);
                    empty = slot.ItemInstance == null;
                }
                catch { continue; }

                if (capacity <= 0) continue;

                // A slot with one space left is not worth the walk. An empty one always is:
                // that station is doing nothing at all until something arrives.
                if (!empty && capacity < Settings.MinPerTrip) continue;

                jobs.Add(new Job
                {
                    From = new ITransitEntity(rack.Pointer),
                    To = new ITransitEntity(station.Pointer),
                    Item = item,
                    Capacity = capacity,
                    SlotEmpty = empty,
                });
            }

            return jobs;
        }

        // ---- can it actually be walked ------------------------------------------

        /// <summary>
        /// Whether an NPC can get to both ends. Cached per rack-and-station pair: it is
        /// a property of the building, not of today's stock, and a locker that cannot be
        /// reached will still be unreachable in a minute. Without the cache every
        /// unreachable pair would be re-tested for every chemist, forever.
        /// </summary>
        private static bool Reachable(MoveItemBehaviour behaviour, Job job)
        {
            var source = job.From;
            var destination = job.To;
            var key = World.Key(source) + "|" + World.Key(destination);
            var now = UnityEngine.Time.realtimeSinceStartup;

            if (_reachable.TryGetValue(key, out var cached) && now < cached.Until)
            {
                if (!cached.Ok) return false;
            }

            TransitRoute? route = null;
            try
            {
                route = new TransitRoute(source, destination);

                var ok = behaviour.CanGetToSource(route) && behaviour.CanGetToDestination(route);
                _reachable[key] = new Reach { Ok = ok, Until = now + 60f };

                if (!ok)
                {
                    if (Settings.Debug)
                        Mod.Log.Msg($"[skip] {World.Describe(source)} -> {World.Describe(destination)}: "
                                  + "an employee cannot reach one end.");
                    return false;
                }

                // Item-specific, so not cached: the same route is fine for one item and
                // refused for another. Ask with the item itself, never with its ID: by ID the
                // game judges the first stack of that name, so a rack holding two qualities
                // had the right one refused because of the wrong one in front of it.
                if (!behaviour.IsTransitRouteValid(route, job.Item, out var reason))
                {
                    if (Settings.Debug && Throttle($"refused|{key}|{World.ItemId(job.Item)}|{reason}", 30f))
                        Mod.Log.Msg($"[skip] {World.Describe(source)} -> {World.Describe(destination)} "
                                  + $"for {World.ItemId(job.Item)}: the game rejects the route ({reason}).");
                    return false;
                }

                job.Route = route;
                route = null; // handed over; do not destroy it below
                return true;
            }
            catch (Exception e)
            {
                if (Settings.Debug) Mod.Log.Warning($"[skip] route check failed: {e.Message}");
                return false;
            }
            finally
            {
                if (route != null) { try { route.Destroy(); } catch { } }
            }
        }

        // ---- handing it over -----------------------------------------------------

        private static void Assign(Chemist chemist, MoveItemBehaviour behaviour, Job job)
        {
            var amount = Math.Min(job.Capacity, Settings.MaxPerTrip);
            if (amount < 1) amount = 1;

            try
            {
                // Whatever route this chemist was given last time is finished with, and
                // nothing else refers to it.
                if (_assigned.TryGetValue(chemist.Pointer, out var old) && old != null)
                {
                    try { old.Destroy(); } catch { }
                }
                _assigned[chemist.Pointer] = job.Route!;

                behaviour.Initialize(job.Route, job.Item.GetCopy(1), amount, false);
                behaviour.Enable();
                NoteJob(behaviour);

                if (Settings.Debug)
                    Mod.Log.Msg($"[{job.Kind}] {World.Name(chemist)}: {amount}x {World.ItemId(job.Item)} "
                              + $"from {World.Describe(job.From)} "
                              + $"to {World.Describe(job.To)}"
                              + $"{(job.SlotEmpty ? " (slot was empty)" : "")}");
            }
            catch (Exception e)
            {
                Mod.Log.Warning($"could not hand {World.Name(chemist)} a delivery: {e.Message}");
            }
        }

        /// <summary>Called for every delivery any employee is given, by the game or by a mod.</summary>
        public static void NoteJob(MoveItemBehaviour behaviour)
        {
            if (behaviour == null) return;
            _handedOver[behaviour.Pointer] = UnityEngine.Time.realtimeSinceStartup;
        }

        /// <summary>Called when a save is left, so nothing points at a destroyed world.</summary>
        public static void Reset()
        {
            foreach (var route in _assigned.Values)
            {
                if (route == null) continue;
                try { route.Destroy(); } catch { }
            }

            _assigned.Clear();
            _nextCheck.Clear();
            _handedOver.Clear();
            _reachable.Clear();
        }
    }
}
