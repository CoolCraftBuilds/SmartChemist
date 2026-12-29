using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.Persistence.Datas;

namespace SmartChemist
{
    /// <summary>
    /// One RouteListField per chemist, the same kind of field a handler has. The game's own
    /// class does the work -- source, destination and item filter behave exactly as they do
    /// on a handler -- and only remembering it between sessions is ours, because
    /// ChemistConfiguration has no room for it.
    /// </summary>
    internal static class RouteField
    {
        /// <summary>
        /// Four, not a handler's five. The chemist's clipboard also has a Supplies row, and
        /// a fifth route would run off the bottom of the page.
        /// </summary>
        public const int MaxRoutes = 3;

        private sealed class Entry
        {
            public RouteListField Field = null!;
            public ChemistConfiguration Config = null!;
            public string Guid = "";

            /// <summary>
            /// False until every saved route has found both of its ends. Until then nothing
            /// may be written: an end that is not loaded yet looks exactly like an end the
            /// player cleared, and saving it would erase the setup.
            /// </summary>
            public bool Restored;
            public int Attempts;
            public float NextAttempt;
        }

        private static readonly Dictionary<IntPtr, Entry> _entries = new();

        public static RouteListField? For(ChemistConfiguration config)
        {
            if (config == null) return null;

            if (_entries.TryGetValue(config.Pointer, out var known))
            {
                if (!known.Restored) Restore(known);
                return known.Field;
            }

            try
            {
                var chemist = config.chemist;
                if (chemist == null) return null;

                var guid = chemist.GUID.ToString();
                if (string.IsNullOrEmpty(guid)) return null;

                // Both fields register themselves with the configuration, and the game
                // addresses them by position. Always supplies first, then routes, so the
                // order never depends on what the player opened first.
                SupplyField.For(config);

                var field = new RouteListField(config) { MaxRoutes = MaxRoutes };
                if (field.Routes == null)
                    field.Routes = new Il2CppSystem.Collections.Generic.List<AdvancedTransitRoute>();

                var entry = new Entry { Field = field, Config = config, Guid = guid };
                _entries[config.Pointer] = entry;
                Restore(entry);
                return field;
            }
            catch (Exception e)
            {
                Mod.Log.Error($"[routes] could not create a route list: {e.Message}");
                return null;
            }
        }

        /// <summary>The routes of this chemist, or null when there are none to walk.</summary>
        public static Il2CppSystem.Collections.Generic.List<AdvancedTransitRoute>? RoutesOf(Chemist chemist)
        {
            var config = chemist.configuration;
            if (config == null) return null;

            var field = For(config);
            return field == null ? null : field.Routes;
        }

        // ---- persistence --------------------------------------------------------

        private static void Restore(Entry entry)
        {
            var now = UnityEngine.Time.realtimeSinceStartup;
            if (now < entry.NextAttempt) return;
            entry.NextAttempt = now + 2f;
            entry.Attempts++;

            var saved = Store.RoutesFor(entry.Guid);
            if (saved == null || saved.Count == 0) { entry.Restored = true; return; }

            try
            {
                var routes = new Il2CppSystem.Collections.Generic.List<AdvancedTransitRoute>();
                var missing = 0;

                for (var i = 0; i < saved.Count && i < MaxRoutes; i++)
                {
                    var s = saved[i];
                    var ids = new Il2CppSystem.Collections.Generic.List<string>();
                    foreach (var id in s.Items ?? new List<string>()) ids.Add(id);

                    var half = string.IsNullOrEmpty(s.From) || string.IsNullOrEmpty(s.To);
                    try
                    {
                        var route = new AdvancedTransitRoute(new AdvancedTransitRouteData(
                            s.From ?? "", s.To ?? "", (ManagementItemFilter.EMode)s.Mode, ids));
                        routes.Add(route);

                        if (!string.IsNullOrEmpty(s.From) && route.Source == null) missing++;
                        if (!string.IsNullOrEmpty(s.To) && route.Destination == null) missing++;
                    }
                    catch (Exception e)
                    {
                        // One bad row must not cost the others. A row that never had both
                        // ends does nothing anyway, so that one is simply dropped.
                        if (!half) missing++;
                        if (Settings.Debug) Mod.Log.Warning($"[routes] saved route {i + 1}: {e.Message}");
                    }
                }

                if (missing > 0 && entry.Attempts < 10)
                {
                    // Not loaded yet, most likely. Throw this attempt away and try again.
                    for (var i = 0; i < routes.Count; i++) { try { routes[i].Destroy(); } catch { } }
                    return;
                }

                // network: false -- this restores a choice, it does not make a new one.
                entry.Field.SetList(routes, false, true);
                entry.Restored = true;

                Mod.Log.Msg($"[routes] {World.Name(entry.Config.chemist)}: restored {routes.Count} "
                          + $"route(s) on attempt {entry.Attempts}.");
                if (missing > 0)
                    Mod.Log.Warning($"[routes] {World.Name(entry.Config.chemist)}: {missing} saved "
                                  + "end(s) no longer exist. Pick new ones on the clipboard.");
            }
            catch (Exception e)
            {
                if (entry.Attempts >= 10) entry.Restored = true;
                Mod.Log.Warning($"[routes] restore failed: {e.Message}");
            }
        }

        /// <summary>
        /// Writes down what the clipboard shows. Only called while the routes list is on
        /// screen (see ConfigUI): that is the only place routes can be edited, and reading
        /// them at any other moment risks recording a world that is being torn down.
        /// Changing an end or a filter does not reliably raise the list's change event, so
        /// this compares instead of listening.
        /// </summary>
        public static void Capture()
        {
            foreach (var entry in _entries.Values)
            {
                if (!entry.Restored) continue;

                try
                {
                    var routes = entry.Field.Routes;
                    if (routes == null) continue;

                    var list = new List<Store.SavedRoute>();
                    for (var i = 0; i < routes.Count; i++)
                    {
                        var r = routes[i];
                        if (r == null) continue;

                        var data = r.GetData();
                        var saved = new Store.SavedRoute
                        {
                            From = data.SourceGUID ?? "",
                            To = data.DestinationGUID ?? "",
                            Mode = (int)data.FilterMode,
                        };
                        var ids = data.FilterItemIDs;
                        for (var n = 0; ids != null && n < ids.Count; n++) saved.Items.Add(ids[n]);
                        list.Add(saved);
                    }

                    if (Store.SetRoutes(entry.Guid, list) && Settings.Debug)
                        Mod.Log.Msg($"[routes] {World.Name(entry.Config.chemist)}: "
                                  + $"{list.Count} route(s) noted.");
                }
                catch (Exception e)
                {
                    if (Settings.Debug) Mod.Log.Warning($"[routes] could not read a list: {e.Message}");
                }
            }
        }

        public static void Reset() => _entries.Clear();
    }
}
