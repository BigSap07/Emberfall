namespace Emberfall.Core.Session
{
    /// <summary>
    /// RECOLLECTION (DESIGN-PROGRESSION 2.3, PG3): once a hero stands at its Tier's Level cap, the Level button buys
    /// Recollection tiers, each a flat stat bundle added after StatMath.Build (StatMath.ApplyRecollection). Tiers 1 to
    /// 3 cost Gold, from tier 4 Gold plus Recollection Stones (GameSession.RecollectionGoldCost,
    /// GameSession.RecollectionStoneCost).
    ///
    /// Off, no tier is bought and every tier a save holds reads as 0 (StatMath.RecollectionTierOf), so the build is
    /// the one before PG3 exactly. The tiers stay in the save either way.
    ///
    /// OFF in the shipped build until PG3's acceptance numbers pass. Define EMBERFALL_RECOLLECTION to build it on;
    /// EMBERFALL_RECOLLECTION_OFF rolls it back whatever else is defined. The field is writable so the harness can
    /// force it; whatever sets it puts it back.
    /// </summary>
    public static class RecollectionSwitch
    {
#if EMBERFALL_RECOLLECTION && !EMBERFALL_RECOLLECTION_OFF
        public static readonly bool ShippedDefault = true;
#else
        public static readonly bool ShippedDefault = false;
#endif
        public static bool Enabled = ShippedDefault;
    }
}
