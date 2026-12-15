namespace Emberfall.Core.Session
{
    /// <summary>
    /// SUMMON COST BY CHAPTER (DESIGN-PROGRESSION 2.12): a summon costs balance "summonCostByChapter" at the
    /// chapter of the furthest cleared stage, the stage that also sets the idle rate. Off, it costs the flat
    /// balance "summonCost".
    ///
    /// OFF in the shipped build: PG2's acceptance numbers did not all pass (Reports: handoff PG2-SUMMONS).
    /// Define EMBERFALL_SUMMON_COST_CURVE to build it on; EMBERFALL_SUMMON_COST_CURVE_OFF rolls it back whatever else
    /// is defined. The field is writable so the harness can force it; whatever sets it puts it back.
    /// </summary>
    public static class SummonCostCurveSwitch
    {
#if EMBERFALL_SUMMON_COST_CURVE && !EMBERFALL_SUMMON_COST_CURVE_OFF
        public static readonly bool ShippedDefault = true;
#else
        public static readonly bool ShippedDefault = false;
#endif
        public static bool Enabled = ShippedDefault;
    }
}
