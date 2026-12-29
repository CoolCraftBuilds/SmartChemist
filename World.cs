using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.ObjectScripts;

namespace SmartChemist
{
    /// <summary>Finding and naming things, the same way every time.</summary>
    internal static class World
    {
        /// <summary>
        /// Storage racks on one property. PlaceableStorageEntity is the type that carries
        /// InputSlots / OutputSlots / AccessPoints directly, which is what a route needs.
        /// Scoped to the chemist's own property: a rack on another property fails the
        /// game's reachability check anyway, and asking costs more than not asking.
        /// </summary>
        public static List<PlaceableStorageEntity> RacksOn(Il2CppScheduleOne.Property.Property property)
        {
            var found = new List<PlaceableStorageEntity>();
            // Not "?.": Unity overloads == so a destroyed object compares equal to null,
            // while a plain reference check calls into it and crashes natively.
            if (property == null) return found;

            var items = property.BuildableItems;
            if (items == null) return found;

            var filter = Settings.RackFilter;

            for (var i = 0; i < items.Count; i++)
            {
                var b = items[i];
                if (b == null) continue;

                var rack = b.TryCast<PlaceableStorageEntity>();
                if (rack == null) continue;

                if (filter.Length > 0)
                {
                    var name = Safe(() => rack.Name);
                    if (name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                }

                found.Add(rack);
            }

            return found;
        }

        public static string ItemId(ItemInstance? item)
        {
            try { return item == null ? "<none>" : (item.Cast<BaseItemInstance>().ID ?? "<null-id>"); }
            catch (Exception e) { return $"<err:{e.GetType().Name}>"; }
        }

        public static string Describe(ItemInstance? item)
        {
            if (item == null) return "<none>";
            try { return $"{ItemId(item)}x{item.Cast<BaseItemInstance>().Quantity}"; }
            catch { return ItemId(item); }
        }

        /// <summary>Names are not unique -- four racks all say "Storage Rack" until someone
        /// renames them -- so the GUID tail goes on every label.</summary>
        public static string Tag(Il2CppSystem.Guid guid)
        {
            var s = guid.ToString();
            return s.Length >= 8 ? s.Substring(0, 8) : s;
        }

        public static string Describe(ITransitEntity? e)
        {
            if (e == null) return "<null>";
            try { return $"{e.Name}#{Tag(e.GUID)}"; }
            catch (Exception ex) { return $"<err:{ex.GetType().Name}>"; }
        }

        public static string Key(ITransitEntity? e)
        {
            try { return e == null ? "?" : e.GUID.ToString(); }
            catch { return "?"; }
        }

        public static string Name(Chemist chemist) => Safe(() => $"{chemist.FirstName} {chemist.LastName}".Trim());

        public static string Safe(Func<string> f)
        {
            try { return f() ?? ""; }
            catch { return ""; }
        }
    }
}
