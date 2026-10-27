namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE MEMORY TRIM SWITCH (R84): a mid range Android phone (4 to 6 GB) must not run out of memory. The battle's unit sheets
    /// are 1.70 MB each at ASTC 6x6 in the capped APK (4.06 MB uncapped), and the clip cache in BattleAssets kept every sheet a
    /// session ever touched, so a long session crept toward all 338 (566 MB capped). With it on: the cache is capped
    /// (SheetCachePolicy, least recently used first), the sheets are let go when a battle ends and when the hero views close
    /// (BattleAssets.TrimUnitSheets, then Resources.UnloadUnusedAssets a frame later), a battle loads the clips of its own ten
    /// fighters up front (BattleAssets.PrewarmUnits), and the Playtest page can show the texture memory overlay.
    /// ON by default; define EMBERFALL_MEMORY_TRIM_OFF to build every one of those places as it was (the R83 switch shape). The
    /// field is writable so the harness and the capture twin (+memoff) can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD BEHAVIOUR, EXACTLY: no cap, no trim, no prewarm, no memory card. A memory preference only: it never reaches
    /// a fight, a price, a reward, the save or the content. Dropping a cache entry only drops a reference; a sheet still on
    /// screen is still referenced by its material or image, and UnloadUnusedAssets never unloads a referenced asset.
    /// </summary>
    public static class MemoryTrimSwitch
    {
#if EMBERFALL_MEMORY_TRIM_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }
}
