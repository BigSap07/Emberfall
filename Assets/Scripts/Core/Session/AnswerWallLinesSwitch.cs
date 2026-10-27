namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE ANSWER WALL LINES SWITCH (R86, owner decision: the game does not tell the player what a wall needs). With it
    /// off, AnswerWalls.StatusLine returns "" for every wall in every state, so neither the campaign stage card nor the
    /// loss screen names or hints at a wall's answer (no aspect, no role, no hero count). Players find the answer by
    /// testing lines, talking to other players and reading community guides. OFF by default. Define
    /// EMBERFALL_ANSWER_WALL_LINES to build it on.
    ///
    /// On gives R81's lines exactly, for testers and the capture twins. The wall rule itself (the ward, the answer, the
    /// wear-down, the save) is AnswerWallSwitch and does not read this switch.
    /// The field is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    /// </summary>
    public static class AnswerWallLinesSwitch
    {
#if EMBERFALL_ANSWER_WALL_LINES
        public static readonly bool ShippedDefault = true;
#else
        public static readonly bool ShippedDefault = false;
#endif

        public static bool Enabled = ShippedDefault;
    }
}
