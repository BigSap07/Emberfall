namespace Emberfall.Core.Session
{
    /// <summary>
    /// SWEEP STONES (DESIGN-PROGRESSION 2.12): a repeat clear or a sweep pays the stage's Recollection Stones
    /// (campaign.json "stones") instead of its Wishing Lilies. First clears, idle Lilies, duplicates and
    /// Labyrinth depths keep paying Lilies.
    ///
    /// OFF in the shipped build: PG2's acceptance numbers did not all pass (Reports: handoff PG2-SUMMONS).
    /// Define EMBERFALL_SWEEP_STONES to build it on; EMBERFALL_SWEEP_STONES_OFF rolls it back whatever else
    /// is defined. The field is writable so the harness can force it; whatever sets it puts it back.
    /// </summary>
    public static class SweepStonesSwitch
    {
#if EMBERFALL_SWEEP_STONES && !EMBERFALL_SWEEP_STONES_OFF
        public static readonly bool ShippedDefault = true;
#else
        public static readonly bool ShippedDefault = false;
#endif
        public static bool Enabled = ShippedDefault;
    }
}
