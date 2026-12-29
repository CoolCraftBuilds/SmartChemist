using MelonLoader;

namespace SmartChemist
{
    /// <summary>
    /// A handful of global options. Anything that belongs to one station is already
    /// expressed in the game's own UI -- the slot filters on the station decide what may
    /// be delivered into it -- so there is deliberately no per-station setting here.
    /// </summary>
    internal static class Settings
    {
        private static MelonPreferences_Category _cat = null!;

        private static MelonPreferences_Entry<bool> _enabled = null!;
        private static MelonPreferences_Entry<string> _rackFilter = null!;
        private static MelonPreferences_Entry<int> _maxPerTrip = null!;
        private static MelonPreferences_Entry<float> _interval = null!;
        private static MelonPreferences_Entry<bool> _fillProduct = null!;
        private static MelonPreferences_Entry<bool> _debug = null!;

        public static bool Enabled => _enabled.Value;

        /// <summary>
        /// Only draw from racks whose name contains this text. Empty means any rack on the
        /// property. This is the cheap stand-in for a supply field in the station's UI:
        /// players who care already rename their racks, and renaming beats a settings
        /// screen that has to be found.
        /// </summary>
        public static string RackFilter => _rackFilter.Value ?? "";

        public static int MaxPerTrip => _maxPerTrip.Value < 1 ? 1 : _maxPerTrip.Value;

        /// <summary>
        /// Seconds between checks per chemist. UpdateBehaviour runs every frame, and the
        /// route validity calls are not free, so the work is spread out. Deliveries take
        /// tens of seconds anyway -- checking more often would buy nothing.
        /// </summary>
        public static float Interval => _interval.Value < 0.5f ? 0.5f : _interval.Value;

        /// <summary>
        /// Whether to also top up the ProductSlot. Off by default: it only accepts
        /// unpackaged product, which almost nobody keeps in racks, so leaving it on would
        /// mostly mean fruitless checks. See README.
        /// </summary>
        public static bool FillProduct => _fillProduct.Value;

        public static bool Debug => _debug.Value;

        private static MelonPreferences_Entry<bool> _requireRack = null!;
        private static MelonPreferences_Entry<int> _minPerTrip = null!;
        private static MelonPreferences_Entry<bool> _fillMixing = null!;
        private static MelonPreferences_Entry<bool> _fillChemistry = null!;
        private static MelonPreferences_Entry<bool> _fillCauldrons = null!;
        private static MelonPreferences_Entry<bool> _fillOvens = null!;
        private static MelonPreferences_Entry<bool> _routes = null!;

        /// <summary>Whether chemists also walk routes, once their stations need nothing.</summary>
        public static bool Routes => _routes.Value;

        /// <summary>
        /// Do not walk for fewer than this many items unless the slot is empty. Without it
        /// a chemist spends a whole trip delivering the single item that still fits, which
        /// is time it should have spent cooking.
        /// </summary>
        public static int MinPerTrip => _minPerTrip.Value < 1 ? 1 : _minPerTrip.Value;

        public static bool FillMixing => _fillMixing.Value;
        public static bool FillChemistry => _fillChemistry.Value;
        public static bool FillCauldrons => _fillCauldrons.Value;

        /// <summary>
        /// Lab ovens are off by default. Their input slot accepts almost anything, and in
        /// a normal setup it is fed by a cauldron -- so an unattended chemist will happily
        /// fill it with gasoline and block the oven. Turn this on once the oven's slot
        /// filter says what belongs in it.
        /// </summary>
        public static bool FillOvens => _fillOvens.Value;

        /// <summary>
        /// Only fetch from the rack chosen on the clipboard. On by default, matching the
        /// botanist: no supplies selected means no fetching. Off falls back to any rack on
        /// the property, which works out of the box but lets a chemist walk off with
        /// storage the player was keeping for something else.
        /// </summary>
        public static bool RequireSupplyRack => _requireRack.Value;

        public static void Init()
        {
            _cat = MelonPreferences.CreateCategory("SmartChemist", "Smart Chemist");

            // One short line each: the mod manager's settings screen truncates anything
            // longer, so a second sentence is a sentence nobody reads.
            _enabled = _cat.CreateEntry("Enabled", true,
                description: "Master switch. Off means fully vanilla behaviour.");
            _rackFilter = _cat.CreateEntry("SupplyRackNameContains", "",
                description: "Only take from racks whose name contains this. Empty = any rack.");
            _maxPerTrip = _cat.CreateEntry("MaxPerTrip", 20,
                description: "Most items a chemist carries in one trip.");
            _interval = _cat.CreateEntry("CheckIntervalSeconds", 2f,
                description: "Seconds between supply checks per chemist.");
            _fillProduct = _cat.CreateEntry("FillProductSlot", false,
                description: "Also deliver product. Only unpackaged product is ever accepted.");
            _requireRack = _cat.CreateEntry("RequireSupplyRack", true,
                description: "Only use the rack picked on the clipboard. Off = any rack on the property.");
            _minPerTrip = _cat.CreateEntry("MinPerTrip", 5,
                description: "Do not make a trip for fewer than this, unless the slot is empty.");
            _fillMixing = _cat.CreateEntry("FillMixingStations", true,
                description: "Keep mixing stations supplied with mixers.");
            _fillChemistry = _cat.CreateEntry("FillChemistryStations", true,
                description: "Keep chemistry stations supplied.");
            _fillCauldrons = _cat.CreateEntry("FillCauldrons", true,
                description: "Keep cauldrons supplied.");
            _fillOvens = _cat.CreateEntry("FillLabOvens", false,
                description: "Fill lab ovens too. Set a slot filter first -- they accept almost anything.");
            _routes = _cat.CreateEntry("ChemistRoutes", true,
                description: "Give chemists a route list, walked when their stations need nothing.");
            _debug = _cat.CreateEntry("Debug", false,
                description: "Write every decision to the log.");

            LogCurrent("loaded");
        }

        /// <summary>
        /// Re-reads only our own category. MelonPreferences.Load() would pull every other
        /// mod's settings back off disk and undo their in-memory state.
        /// </summary>
        public static void Reload() => _cat.LoadFromFile(false);

        public static void LogCurrent(string reason)
            => Mod.Log.Msg($"settings ({reason}): enabled={Enabled} rackFilter=\"{RackFilter}\" "
                         + $"maxPerTrip={MaxPerTrip} interval={Interval}s fillProduct={FillProduct} "
                         + $"requireSupplyRack={RequireSupplyRack} minPerTrip={MinPerTrip} "
                         + $"mixing={FillMixing} chemistry={FillChemistry} cauldrons={FillCauldrons} "
                         + $"ovens={FillOvens} routes={Routes} debug={Debug}");
    }
}
