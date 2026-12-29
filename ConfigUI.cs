using System;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.UI.Management;
using UnityEngine;

namespace SmartChemist
{
    /// <summary>
    /// Puts a "Supplies" row on the chemist's clipboard, cloned from the bed row that is
    /// already there. The botanist has exactly this field; on the chemist it was never
    /// wired up, so a player who knows one knows the other.
    /// </summary>
    internal static class ConfigUI
    {
        private const string RowName = "SmartChemist_Supplies";

        /// <summary>
        /// The panel is one object reused for every chemist, so this runs again on every
        /// open with a different set of configurations -- the row is created once and
        /// rebound each time.
        /// </summary>
        public static void Build(ChemistConfigPanel panel,
            Il2CppSystem.Collections.Generic.List<EntityConfiguration> configs)
        {
            if (!Settings.Enabled || panel == null || configs == null) return;

            try
            {
                var bed = panel.BedUI;
                if (bed == null) { Warn("the clipboard has no bed row to copy."); return; }

                var bedRect = bed.GetComponent<RectTransform>();
                var parent = bedRect == null ? null : bedRect.parent;
                if (parent == null) { Warn("the bed row has no parent."); return; }

                var row = FindOrClone(parent, bedRect!);
                if (row == null) return;

                var ui = row.GetComponent<ObjectFieldUI>();
                if (ui == null) { Warn("the cloned row lost its ObjectFieldUI."); return; }

                Label(row, "Supplies");
                ui.InstructionText = "Select a storage rack to take ingredients from";
                ui.ExtendedInstructionText = "Select a storage rack to take ingredients from";

                var fields = new Il2CppSystem.Collections.Generic.List<ObjectField>();
                for (var i = 0; i < configs.Count; i++)
                {
                    var chemistConfig = configs[i] == null ? null : configs[i].TryCast<ChemistConfiguration>();
                    if (chemistConfig == null) continue;

                    var field = SupplyField.For(chemistConfig);
                    if (field != null) fields.Add(field);
                }

                if (fields.Count == 0) { Warn("no chemist configuration to bind to."); return; }

                // Find finds inactive children, so the row can exist and still be
                // invisible -- set it active on every pass, not just on creation.
                row.gameObject.SetActive(true);
                ui.Bind(fields);

                if (Settings.Debug)
                    Mod.Log.Msg($"[ui] supplies row bound to {fields.Count} chemist(s).");
            }
            catch (Exception e)
            {
                Mod.Log.Error($"[ui] could not build the supplies row: {e.Message}");
            }
        }

        // ---- routes ---------------------------------------------------------------

        private const string RoutesName = "SmartChemist_Routes";

        // Measured from the 0.4.9 prefabs: the station list (header plus four rows) ends 279
        // below the top once the Supplies row has pushed it down 46.
        // The list needs 62.5 for its headings plus 30 per route, so three routes on a page of
        // 475 leave room to keep it clear of the stations.
        private const float RoutesTop = 321f;

        private static GameObject? _routesRow;
        private static float _lastSeen = -100f;
        private static float _nextCapture;

        /// <summary>
        /// Puts the handler's own route list on the chemist's clipboard, copied from the
        /// handler panel prefab. It is the game's control, so picking ends and setting an
        /// item filter work the way a player already knows.
        /// </summary>
        public static void BuildRoutes(ChemistConfigPanel panel,
            Il2CppSystem.Collections.Generic.List<EntityConfiguration> configs)
        {
            if (!Settings.Enabled || !Settings.Routes || panel == null || configs == null) return;

            var parent = panel.transform;
            var row = parent.Find(RoutesName);

            if (row == null)
            {
                var manager = ManagementInterface.Instance;
                if (manager == null) { Warn("no management interface."); return; }

                var prefab = manager.GetConfigPanelPrefab(EConfigurableType.Packager);
                var handler = prefab == null ? null : prefab.TryCast<PackagerConfigPanel>();
                var template = handler == null ? null : handler.RoutesUI;
                if (template == null) { Warn("the handler panel has no route list to copy."); return; }

                var go = UnityEngine.Object.Instantiate(template.gameObject, parent);
                go.name = RoutesName;
                go.SetActive(true);
                row = go.transform;

                var rect = go.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x,
                                                    -(RoutesTop + rect.sizeDelta.y * 0.5f));
                if (Settings.Debug)
                    Mod.Log.Msg($"[ui] copied the handler route list: pos={rect.anchoredPosition} "
                              + $"size={rect.sizeDelta} panel={panel.GetComponent<RectTransform>().rect.size}");
            }

            var ui = row.GetComponent<RouteListFieldUI>();
            if (ui == null) { Warn("the copied route list lost its component."); return; }

            var fields = new Il2CppSystem.Collections.Generic.List<RouteListField>();
            for (var i = 0; i < configs.Count; i++)
            {
                var config = configs[i] == null ? null : configs[i].TryCast<ChemistConfiguration>();
                if (config == null) continue;

                var field = RouteField.For(config);
                if (field != null) fields.Add(field);
            }

            row.gameObject.SetActive(fields.Count > 0);
            if (fields.Count == 0) return;

            ui.Bind(fields);
            _routesRow = row.gameObject;

            if (Settings.Debug) Mod.Log.Msg($"[ui] route list bound to {fields.Count} chemist(s).");
        }

        /// <summary>
        /// Notes route edits while the list is on screen and for a moment after, so the last
        /// change before the clipboard is put away is not missed.
        /// </summary>
        public static void Tick()
        {
            var now = Time.realtimeSinceStartup;
            if (_routesRow != null && _routesRow.activeInHierarchy) _lastSeen = now;
            if (now - _lastSeen > 2f || now < _nextCapture) return;

            _nextCapture = now + 0.25f;
            RouteField.Capture();
        }

        public static void Reset()
        {
            _routesRow = null;
            _lastSeen = -100f;
        }

        private static RectTransform? FindOrClone(Transform parent, RectTransform template)
        {
            var existing = parent.Find(RowName);
            if (existing != null) return existing.GetComponent<RectTransform>();

            var go = UnityEngine.Object.Instantiate(template.gameObject, parent);
            go.name = RowName;
            // A clone inherits the original's active state, and rows that are hidden when
            // unused produce hidden clones.
            go.SetActive(true);

            var rect = go.GetComponent<RectTransform>();
            if (rect == null) return null;

            // With a layout group the parent decides placement and anything set here is
            // overwritten; without one the clone lands exactly on its original and hides
            // it. Which of the two applies is worth knowing, so it is logged.
            var layout = parent.GetComponent<UnityEngine.UI.LayoutGroup>();
            if (layout == null)
            {
                var height = template.sizeDelta.y;
                if (height <= 0f) height = 40f;

                var shift = height + 6f;
                rect.anchoredPosition = new Vector2(
                    template.anchoredPosition.x,
                    template.anchoredPosition.y - shift);

                // Nothing lays these rows out, so inserting one means moving everything
                // below it by hand -- otherwise the new row lands on top of the assigned
                // stations. Only done at creation: the panel is reused for every chemist,
                // and shifting again on each open would walk the whole list off the page.
                MakeRoomBelow(parent, template, rect, shift);
            }

            rect.SetSiblingIndex(template.GetSiblingIndex() + 1);

            if (Settings.Debug)
                Mod.Log.Msg($"[ui] cloned the bed row: layoutGroup={(layout != null)} "
                          + $"template pos={template.anchoredPosition} size={template.sizeDelta} "
                          + $"clone pos={rect.anchoredPosition}");

            return rect;
        }

        /// <summary>
        /// Moves every sibling that sat below the template down by one row. In this UI y
        /// runs negative downwards, so "below" means a smaller y than the row we cloned.
        /// </summary>
        private static void MakeRoomBelow(Transform parent, RectTransform template,
                                          RectTransform clone, float shift)
        {
            var moved = 0;

            for (var i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child == null) continue;

                var rect = child.GetComponent<RectTransform>();
                if (rect == null) continue;
                if (rect.Pointer == template.Pointer || rect.Pointer == clone.Pointer) continue;

                if (rect.anchoredPosition.y >= template.anchoredPosition.y) continue;

                rect.anchoredPosition = new Vector2(
                    rect.anchoredPosition.x, rect.anchoredPosition.y - shift);
                moved++;
            }

            if (Settings.Debug)
                Mod.Log.Msg($"[ui] moved {moved} row(s) down by {shift} to make room.");
        }

        private static void Label(Transform row, string text)
        {
            try
            {
                var ui = row.GetComponent<ObjectFieldUI>();
                var label = ui == null ? null : ui.FieldLabel;
                if (label != null) { label.text = text; return; }

                var fallback = row.Find("Title") ?? row.Find("Label");
                if (fallback == null) return;

                var tmp = fallback.GetComponent<Il2CppTMPro.TextMeshProUGUI>();
                if (tmp != null) tmp.text = text;
            }
            catch { }
        }

        private static void Warn(string what)
        {
            if (Settings.Debug) Mod.Log.Warning($"[ui] {what}");
        }
    }
}
