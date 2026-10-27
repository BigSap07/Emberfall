namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE ANSWER WALLS SWITCH (R81, the ship-first pick E0 of Docs/FEEL-STUDY-R80.md): each of the campaign's twelve
    /// walls names one answer on its stage card and its loss screen, a line without the answer meets a harder wall,
    /// and every walled sitting at the stage wears the extra down until it is today's stage again (AnswerWalls in
    /// Core/Progression). OFF by default: R80 measured it headless only, with no playtest, and the ward factors are one
    /// calibration pass. Define EMBERFALL_ANSWER_WALLS to build it on.
    ///
    /// Off is the build before R81 exactly: GameSession.ResolveLadderBattle fights the stage as BuildBattle made it, a
    /// lost battle writes nothing, the save carries no answerWall key, and the stage card and loss screen draw no
    /// answer line. The `answer` and `ward` keys in campaign.json are read either way and change no fight while off.
    /// The field is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    /// </summary>
    public static class AnswerWallSwitch
    {
#if EMBERFALL_ANSWER_WALLS
        public static readonly bool ShippedDefault = true;
#else
        public static readonly bool ShippedDefault = false;
#endif

        public static bool Enabled = ShippedDefault;
    }
}
