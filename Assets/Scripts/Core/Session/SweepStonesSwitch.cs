namespace Emberfall.Core.Session
{
    /// <summary>
    /// SWEEP STONES (DESIGN-PROGRESSION 2.12): a repeat clear or a sweep pays the stage's Recollection Stones
    /// (campaign.json "stones") instead of its Wishing Lilies. First clears, idle Lilies, duplicates and
    /// Labyrinth depths keep paying Lilies.
    ///
    /// ON by default; define EMBERFALL_SWEEP_STONES_OFF to roll it back. The field is writable so the
    /// harness can force it; whatever sets it puts it back.
    /// </summary>
    public static class SweepStonesSwitch
    {
#if EMBERFALL_SWEEP_STONES_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif
        public static bool Enabled = ShippedDefault;
    }
}
