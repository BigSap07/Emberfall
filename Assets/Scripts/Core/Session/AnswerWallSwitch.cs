namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE ANSWER WALLS SWITCH (R81, the ship-first pick E0 of Docs/FEEL-STUDY-R80.md): each of the campaign's twelve
    /// walls asks one answer, a line without the answer meets a harder wall,
    /// and every walled sitting at the stage wears the extra down until it is today's stage again (AnswerWalls in
    /// Core/Progression). ON by default since PG6 (owner approved, after Recollection shipped and was measured). Still
    /// headless only, with no playtest, and the ward factors are one calibration pass. Define
    /// EMBERFALL_ANSWER_WALLS_OFF to roll it back.
    ///
    /// Off is the build before R81 exactly: GameSession.ResolveLadderBattle fights the stage as BuildBattle made it, a
    /// lost battle writes nothing, the save carries no answerWall key, and the stage card and loss screen draw no
    /// answer line. On, the screens still name nothing unless AnswerWallLinesSwitch is on too (R86, off by default:
    /// the game does not tell the player what a wall needs). The `answer` and `ward` keys in campaign.json are read either way and change no fight while off.
    /// The field is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    /// </summary>
    public static class AnswerWallSwitch
    {
#if EMBERFALL_ANSWER_WALLS_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }
}
