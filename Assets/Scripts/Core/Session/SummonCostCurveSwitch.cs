namespace Emberfall.Core.Session
{
    /// <summary>
    /// SUMMON COST BY CHAPTER (DESIGN-PROGRESSION 2.12): a summon costs balance "summonCostByChapter" at the
    /// chapter of the furthest cleared stage, the stage that also sets the idle rate. Off, it costs the flat
    /// balance "summonCost".
    ///
    /// ON by default; define EMBERFALL_SUMMON_COST_CURVE_OFF to roll it back. The field is writable so the
    /// harness can force it; whatever sets it puts it back.
    /// </summary>
    public static class SummonCostCurveSwitch
    {
#if EMBERFALL_SUMMON_COST_CURVE_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif
        public static bool Enabled = ShippedDefault;
    }
}
