using System;
using MelonLoader;

// The fifth argument is the download link, which is where MelonLoader points a player
// asking where an installed mod came from.
[assembly: MelonInfo(typeof(SmartChemist.Mod), "Smart Chemists", "1.1.0", "CoolCraftBuilds",
    "https://www.nexusmods.com/schedule1/mods/2504")]
// A separate declaration, because the UpdatesChecker mod reads neither the link above nor
// MelonInfo -- it looks for exactly this metadata key. Without it every install is logged as
// incompatible and no player is ever told an update exists.
//
// The version string must match the Nexus page character for character: the check is a text
// comparison, so "1" against "1.0.1" tells every player to update to the build they already
// have.
[assembly: System.Reflection.AssemblyMetadata("NexusModID", "2504")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace SmartChemist
{
    /// <summary>
    /// Chemists fetch their own ingredients. A mixing station that is short of a mixer is
    /// filled by the chemist assigned to it, from a storage rack on the same property,
    /// instead of costing you a handler and one of their routes.
    ///
    /// Employee slots are the real limit on a property, so work moved off the handlers is
    /// automation capacity you cannot buy any other way.
    /// </summary>
    public class Mod : MelonMod
    {
        private static MelonLogger.Instance? _log;
        public static MelonLogger.Instance Log => _log!;

        public override void OnInitializeMelon()
        {
            _log = LoggerInstance;

            Settings.Init();
            Patches.Apply(HarmonyInstance);

            Log.Msg("Smart Chemist ready. Press F9 in-game to re-read settings from disk.");
        }

        private bool _sawGameLoaded;

        public override void OnUpdate()
        {
            TrackSaveLifecycle();

            if (!UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.F9)) return;

            try
            {
                Settings.Reload();
                Settings.LogCurrent("reloaded via F9");
            }
            catch (Exception e)
            {
                Log.Error($"settings reload failed: {e.Message}");
            }
        }

        /// <summary>
        /// Drops every cached route and reachability answer when a save is left. They
        /// point at objects that no longer exist, and a stale "unreachable" would follow
        /// the player into a save where the rack is perfectly fine.
        /// </summary>
        private void TrackSaveLifecycle()
        {
            bool loaded;
            try
            {
                // Not "Instance?.IsGameLoaded": Unity overloads == so a destroyed or
                // not-yet-assigned object compares equal to null, but ?. does a plain
                // reference check and skips that overload entirely. In the first frames
                // after startup that calls into an object that is not there -- a native
                // crash no catch block can see.
                var loadManager = Il2CppScheduleOne.Persistence.LoadManager.Instance;
                if (loadManager == null) return;

                loaded = loadManager.IsGameLoaded;
            }
            catch { return; }

            if (loaded != _sawGameLoaded)
            {
                _sawGameLoaded = loaded;
                if (!loaded)
                {
                    Supply.Reset();
                    SupplyField.Reset();
                    RouteField.Reset();
                    ConfigUI.Reset();
                    Store.Unload();
                }
            }

            // Not gated on IsGameLoaded: employees are already moving items about ten
            // seconds before that turns true, and a supply rack read after the first
            // deliveries is a setting that arrived too late. The store decides for itself
            // whether anything needs reading.
            Store.SyncToCurrentSave();

            if (loaded) ConfigUI.Tick();
        }
    }
}
