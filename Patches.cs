using System;
using System.Reflection;
using HarmonyLib;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.NPCs.Behaviour;

namespace SmartChemist
{
    /// <summary>
    /// The main hook: a postfix on Chemist.UpdateBehaviour is the moment the game has just
    /// decided what this chemist should be doing -- if the answer was "nothing", that is
    /// exactly when a delivery may be handed over.
    /// </summary>
    internal static class Patches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            // Notes every delivery the moment it is handed out, so ours never replaces one the
            // game gave this chemist in the same call.
            Patch(harmony, typeof(MoveItemBehaviour), "Initialize", nameof(InitializePostfix));

            Patch(harmony, typeof(Chemist), "UpdateBehaviour", nameof(UpdateBehaviourPostfix));

            // Registered separately so that losing the UI does not cost the feature: a
            // chemist whose rack was already chosen keeps working even if this fails.
            Patch(harmony, typeof(Il2CppScheduleOne.UI.Management.ChemistConfigPanel),
                  "BindInternal", nameof(BindInternalPostfix));
        }

        /// <summary>
        /// One method at a time, in its own try/catch, logged by name. Patching by
        /// attribute takes the whole class down when a single method is renamed by a game
        /// update -- that is a black screen for the player instead of one line in the log
        /// and a mod that quietly does nothing.
        /// </summary>
        private static void Patch(HarmonyLib.Harmony harmony, Type type, string name, string postfix)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic
                      | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            var found = false;
            foreach (var m in type.GetMethods(flags))
            {
                if (m.Name != name) continue;
                found = true;
                try
                {
                    harmony.Patch(m, postfix: new HarmonyMethod(typeof(Patches), postfix));
                    Mod.Log.Msg($"patched {type.Name}.{name}");
                }
                catch (Exception e)
                {
                    Mod.Log.Error($"failed to patch {type.Name}.{name}: {e.Message} "
                                + "-- chemists will not fetch ingredients this session.");
                }
            }

            if (!found)
                Mod.Log.Error($"{type.Name}.{name} does not exist on this build of the game. "
                            + "Smart Chemist needs an update; nothing else is affected.");
        }

        private static void BindInternalPostfix(
            Il2CppScheduleOne.UI.Management.ChemistConfigPanel __instance,
            Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Management.EntityConfiguration> configs)
        {
            try { ConfigUI.Build(__instance, configs); }
            catch (Exception e) { Mod.Log.Error($"[ui] supplies row failed: {e.Message}"); }

            // Apart from the row above, so that losing one does not cost the other.
            try { ConfigUI.BuildRoutes(__instance, configs); }
            catch (Exception e) { Mod.Log.Error($"[ui] route list failed: {e.Message}"); }
        }

        private static void InitializePostfix(MoveItemBehaviour __instance)
        {
            try { Supply.NoteJob(__instance); }
            catch (Exception e)
            {
                if (Settings.Debug) Mod.Log.Warning($"job note failed: {e.Message}");
            }
        }

        private static void UpdateBehaviourPostfix(Chemist __instance)
        {
            try { Supply.Consider(__instance); }
            catch (Exception e)
            {
                // Never let this throw into the game's own update loop.
                if (Settings.Debug) Mod.Log.Warning($"supply check failed: {e.Message}");
            }
        }
    }
}
