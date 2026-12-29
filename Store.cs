using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SmartChemist
{
    /// <summary>
    /// Which rack each chemist draws from, per save.
    ///
    /// The game has nowhere to put this: ChemistConfigurationData has no supply field,
    /// unlike the botanist's. So it lives in UserData, keyed by GUID -- names are not
    /// unique and change, GUIDs do not. The known cost of GUID keys: replacing a chemist
    /// gives it a new one, so the replacement looks identical and starts blank.
    /// </summary>
    internal static class Store
    {
        private sealed class SaveData
        {
            public int Version { get; set; } = 1;

            /// <summary>chemist GUID -> rack GUID.</summary>
            public Dictionary<string, string> Supplies { get; set; } = new();

            /// <summary>chemist GUID -> routes. Absent in files written before 1.1.0.</summary>
            public Dictionary<string, List<SavedRoute>> Routes { get; set; } = new();
        }

        internal sealed class SavedRoute
        {
            public string From { get; set; } = "";
            public string To { get; set; } = "";
            public int Mode { get; set; }
            public List<string> Items { get; set; } = new();
        }

        private static SaveData _data = new();
        private static string? _loadedFolder;
        private static bool _dirty;
        private static float _saveDue;

        /// <summary>
        /// Watches the loaded save folder rather than IsGameLoaded: employees start
        /// working about ten seconds before that flag turns true, and settings read after
        /// the first deliveries are settings that arrived too late.
        /// </summary>
        public static void SyncToCurrentSave()
        {
            string? folder;
            try
            {
                // Not "Instance?.X": Unity's == overload makes a destroyed object equal to
                // null while ?. skips that overload and calls into nothing.
                var manager = Il2CppScheduleOne.Persistence.LoadManager.Instance;
                if (manager == null) return;

                folder = manager.LoadedGameFolderPath;
            }
            catch { return; }

            if (string.IsNullOrWhiteSpace(folder)) return;
            if (folder == _loadedFolder) { FlushIfDue(); return; }

            _loadedFolder = folder;
            Load();
        }

        public static string? RackFor(string chemistGuid)
            => _data.Supplies.TryGetValue(chemistGuid, out var rack) ? rack : null;

        public static void SetRack(string chemistGuid, string? rackGuid)
        {
            if (string.IsNullOrEmpty(chemistGuid)) return;

            if (string.IsNullOrEmpty(rackGuid)) _data.Supplies.Remove(chemistGuid);
            else _data.Supplies[chemistGuid] = rackGuid!;

            // Written a second later rather than on the keystroke: picking a rack fires
            // the change event more than once, and the disk does not need to hear it.
            _dirty = true;
            _saveDue = UnityEngine.Time.realtimeSinceStartup + 1f;
        }

        public static List<SavedRoute>? RoutesFor(string chemistGuid)
            => _data.Routes.TryGetValue(chemistGuid, out var routes) ? routes : null;

        /// <summary>Returns true when this differs from what was stored.</summary>
        public static bool SetRoutes(string chemistGuid, List<SavedRoute> routes)
        {
            if (string.IsNullOrEmpty(chemistGuid)) return false;

            var before = JsonSerializer.Serialize(RoutesFor(chemistGuid) ?? new List<SavedRoute>());
            if (before == JsonSerializer.Serialize(routes)) return false;

            if (routes.Count == 0) _data.Routes.Remove(chemistGuid);
            else _data.Routes[chemistGuid] = routes;

            _dirty = true;
            _saveDue = UnityEngine.Time.realtimeSinceStartup + 1f;
            return true;
        }

        public static void Unload()
        {
            Flush();
            _data = new SaveData();
            _loadedFolder = null;
        }

        // ---- disk ---------------------------------------------------------------

        private static string? Path()
        {
            if (_loadedFolder == null) return null;
            try
            {
                var name = new DirectoryInfo(_loadedFolder).Name;
                var dir = System.IO.Path.Combine(
                    MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "SmartChemist");
                Directory.CreateDirectory(dir);
                return System.IO.Path.Combine(dir, $"{name}.json");
            }
            catch { return null; }
        }

        private static void Load()
        {
            _data = new SaveData();
            _dirty = false;

            var path = Path();
            if (path == null) return;

            try
            {
                if (!File.Exists(path))
                {
                    if (Settings.Debug) Mod.Log.Msg($"[store] no supply racks saved yet for this save.");
                    return;
                }

                var read = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path));
                if (read != null) _data = read;
                _data.Supplies ??= new();
                _data.Routes ??= new();

                Mod.Log.Msg($"[store] loaded {_data.Supplies.Count} supply rack(s) and "
                          + $"routes for {_data.Routes.Count} chemist(s) "
                          + $"from {System.IO.Path.GetFileName(path)}.");
            }
            catch (Exception e)
            {
                // A broken file is kept, not overwritten -- it is the player's setup and
                // it may be recoverable by hand.
                Mod.Log.Error($"[store] could not read {System.IO.Path.GetFileName(path)}: {e.Message}. "
                            + "Starting empty; the file is left alone.");
            }
        }

        private static void FlushIfDue()
        {
            if (!_dirty) return;
            if (UnityEngine.Time.realtimeSinceStartup < _saveDue) return;
            Flush();
        }

        public static void Flush()
        {
            if (!_dirty) return;
            _dirty = false;

            var path = Path();
            if (path == null) return;

            try
            {
                File.WriteAllText(path,
                    JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true }));

                if (Settings.Debug) Mod.Log.Msg($"[store] wrote {_data.Supplies.Count} supply rack(s), routes for {_data.Routes.Count} chemist(s).");
            }
            catch (Exception e)
            {
                Mod.Log.Error($"[store] could not save: {e.Message}");
            }
        }
    }
}
