namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE R82 TEXT SWITCH: the text left under the A2 floor of 22 and the clips P1 and the ceremonies left open. The Fusion
    /// footer hint moves clear of CLEAR and reads at 22, the Store SKINS owned chip becomes one light YOURS line over one short
    /// hint line instead of a two line dark chip, the Events quest line may take two lines instead of clipping, a long Store pack
    /// name wraps instead of losing its last word, and the Hub's other small text (the Continue card's lines, the rail badge
    /// count, the idle chest bubble, the build stamp) and the top bar (the player card's name, XP and rank, the currency
    /// pills' captions and figures, in a slightly wider plate and pills) read at 22. ON by
    /// default; define EMBERFALL_R82_TEXT_OFF to build every one of those places as it was (the P1PolishSwitch shape). The
    /// field is writable so the harness and the capture twin (+r82off) can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD LAYOUT, EXACTLY. Each call site asks this switch and falls back to the old size, rect or text. A
    /// presentation preference only: it reads nothing from a save, writes nothing to one, and never reaches a fight, a price
    /// or a reward.
    /// </summary>
    public static class R82TextSwitch
    {
#if EMBERFALL_R82_TEXT_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }
}
