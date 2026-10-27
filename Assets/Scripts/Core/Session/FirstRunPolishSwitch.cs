namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE FIRST RUN POLISH SWITCH (R83): the places a stranger's first session went dark or dead, fixed without teaching
    /// anyone how to win. The Hub says where the road goes next in one line, the free-play tips do not stack on top of a
    /// screen the player has not seen yet, and the coach's lines keep the A2 floor. Every fix is about where to tap, never
    /// about how to beat content: nothing here names an ascension, a level cap, a wall, copies or an aspect.
    /// ON by default; define EMBERFALL_FIRSTRUN_POLISH_OFF to build every one of those places as it was (the R82TextSwitch
    /// shape). The field is writable so the harness and the capture twin (+froff) can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD BEHAVIOUR, EXACTLY. Each call site asks this switch and falls back to the old layout or text. A
    /// presentation preference only: it reads the save to say what is next but writes nothing to it, and it never reaches a
    /// fight, a price, a reward or the unlock table.
    /// </summary>
    public static class FirstRunPolishSwitch
    {
#if EMBERFALL_FIRSTRUN_POLISH_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }
}
