namespace Emberfall.Core.Session
{
    /// <summary>
    /// PG4 (DESIGN-PROGRESSION 2.9): Labyrinth depth conditions from depth 11 and the second line at the Guardians from
    /// depth 31. Off is the Labyrinth as it was before. EMBERFALL_LABYRINTH_OFF rolls it back whatever the default says.
    /// </summary>
    public static class LabyrinthSwitch
    {
#if EMBERFALL_LABYRINTH && !EMBERFALL_LABYRINTH_OFF
        public static readonly bool ShippedDefault = true;
#else
        public static readonly bool ShippedDefault = false;
#endif
        public static bool Enabled = ShippedDefault;
    }
}
