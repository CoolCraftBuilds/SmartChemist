using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.ObjectScripts;

namespace SmartChemist
{
    /// <summary>
    /// One ObjectField per chemist, the same kind of field the botanist has for Supplies.
    /// The game creates its own in the configuration's constructor; ours is made on demand
    /// and remembered here, because ChemistConfiguration has no room for it.
    /// </summary>
    internal static class SupplyField
    {
        private static readonly Dictionary<IntPtr, ObjectField> _fields = new();

        /// <summary>
        /// The field for this chemist, created and restored from disk the first time it is
        /// asked for.
        /// </summary>
        public static ObjectField? For(ChemistConfiguration config)
        {
            if (config == null) return null;

            if (_fields.TryGetValue(config.Pointer, out var existing) && existing != null)
                return existing;

            try
            {
                var field = new ObjectField(config)
                {
                    // What the picker will offer. Storage racks are the only thing worth
                    // drawing from; a locker would pass this test and then fail the
                    // game's own reachability check, which is why Supply still validates.
                    TypeRequirements = new Il2CppSystem.Collections.Generic.List<Il2CppSystem.Type>(),
                    DrawTransitLine = true,
                };

                field.TypeRequirements.Add(Il2CppType.Of<PlaceableStorageEntity>());

                field.onObjectChanged = new UnityEngine.Events.UnityEvent<BuildableItem>();
                field.onObjectChanged.AddListener(
                    new Action<BuildableItem>(item => Remember(config, item)));

                _fields[config.Pointer] = field;
                Restore(config, field);
                return field;
            }
            catch (Exception e)
            {
                Mod.Log.Error($"could not create a supply field: {e.Message}");
                return null;
            }
        }

        /// <summary>The rack a chemist should draw from, or null when none is set.</summary>
        public static PlaceableStorageEntity? RackFor(Chemist chemist)
        {
            try
            {
                var config = chemist.configuration;
                if (config == null) return null;

                if (!_fields.TryGetValue(config.Pointer, out var field) || field == null)
                {
                    // Not created yet because the player never opened the clipboard for
                    // this chemist. The saved choice still applies.
                    field = For(config);
                    if (field == null) return null;
                }

                var selected = field.SelectedObject;
                if (selected == null) return null;

                return selected.TryCast<PlaceableStorageEntity>();
            }
            catch { return null; }
        }

        // ---- persistence --------------------------------------------------------

        private static void Remember(ChemistConfiguration config, BuildableItem? item)
        {
            var chemistGuid = GuidOf(config);
            if (chemistGuid == null) return;

            string? rackGuid = null;
            if (item != null)
            {
                try { rackGuid = item.GUID.ToString(); } catch { }
            }

            Store.SetRack(chemistGuid, rackGuid);

            if (Settings.Debug)
                Mod.Log.Msg($"[supplies] {World.Safe(() => config.chemist.FullName)} -> "
                          + (item == null ? "<none>" : World.Safe(() => item.GetManagementName())));
        }

        private static void Restore(ChemistConfiguration config, ObjectField field)
        {
            var chemistGuid = GuidOf(config);
            if (chemistGuid == null) return;

            var rackGuid = Store.RackFor(chemistGuid);
            if (string.IsNullOrEmpty(rackGuid)) return;

            var rack = FindBuildable(config, rackGuid!);
            if (rack == null)
            {
                // The rack was sold or destroyed. Say so once rather than silently
                // leaving the chemist idle and unexplained.
                Mod.Log.Warning($"[supplies] {World.Safe(() => config.chemist.FullName)}: the saved "
                              + "supply rack no longer exists. Pick a new one on the clipboard.");
                return;
            }

            // network: false -- this is restoring what was already chosen, not a new
            // choice to broadcast.
            field.SetObject(rack, false);
        }

        private static BuildableItem? FindBuildable(ChemistConfiguration config, string guid)
        {
            try
            {
                var chemist = config.chemist;
                if (chemist == null) return null;

                var property = chemist.AssignedProperty;
                if (property == null) return null;

                var items = property.BuildableItems;
                if (items == null) return null;

                for (var i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item == null) continue;
                    if (World.Safe(() => item.GUID.ToString()) == guid) return item;
                }
            }
            catch { }

            return null;
        }

        private static string? GuidOf(ChemistConfiguration config)
        {
            try
            {
                var chemist = config.chemist;
                if (chemist == null) return null;

                var guid = chemist.GUID.ToString();
                return string.IsNullOrEmpty(guid) ? null : guid;
            }
            catch { return null; }
        }

        public static void Reset() => _fields.Clear();
    }
}
