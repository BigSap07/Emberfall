namespace Emberfall.Core.Session
{
    /// <summary>
    /// R83 (FirstRunPolishSwitch): the words of the Playtest page reached from Settings, kept apart from the screen so the
    /// harness can hold them to Docs/PLAYTEST-FEEDBACK.md: every question there is a question here, word for word. The
    /// page shows them; it sends nothing anywhere, and a tester answers wherever the playtest asked them to.
    /// </summary>
    public static class PlaytestPageText
    {
        public const string Title = "PLAYTEST";
        public const string OpenButton = "OPEN PLAYTEST PAGE";
        public const string CardNote = "The build line, the device log and the questions we would like you to answer.";

        public const string BuildHeading = "THIS BUILD";
        public const string BuildNote = "Put this line at the top of every report.";

        public const string LogHeading = "DEVICE LOG";
        public const string LogNote = "If something breaks, send the build line and this file. It holds the game's last lines and any crash, and it stays on this device until you send it.";
        public const string CopyLogButton = "COPY LOG PATH";
        public const string LogCopied = "The device log path is copied.";

        public const string Intro = "Short answers are fine. \"I do not know\" and \"nothing\" are real answers. Be blunt: a bored or confused tester tells us more than a polite one.";

        public const string FirstSessionHeading = "AFTER YOUR FIRST SESSION";
        public static readonly string[] FirstSession =
        {
            "How long did you play, roughly, and did you stop because you wanted to or because you had to?",
            "In your own words, what is the game about? What were you trying to do?",
            "Did the first ten minutes make sense? Was there a moment you did not know what to press?",
            "Where did you get stuck, and what did you do to get unstuck?",
            "Where were you bored? Name the moment, even if it was short.",
            "Could you tell what was happening in a battle? Who was hitting whom, who was winning, who was about to act?",
            "Did the numbers and bars on screen (health, the turn order, the status icons) help, or get in the way?",
            "Did the STATS screen after a wave tell you anything useful?",
            "Did you see a locked button with an UNLOCKS AT tag? Did you understand what it meant?",
            "Did you want to keep going when you stopped? What would make you open it again tomorrow?"
        };

        public const string DayTwoHeading = "AFTER DAY TWO";
        public const string DayTwoNote = "Play again a day later, then answer:";
        public static readonly string[] DayTwo =
        {
            "Did you come back by choice? What brought you back, or what nearly did not?",
            "What did you do first, and was it clear what to do with your time?",
            "What is the one thing you would change before showing this to a friend?"
        };

        public const string BreaksHeading = "IF SOMETHING BREAKS";
        public const string Breaks = "Send us the build line and the device log above. Then tell us what you did, what you expected, and what happened instead.";

        /// <summary>A numbered list as the page sets it: one question to a paragraph.</summary>
        public static string Numbered(string[] questions)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            for (int i = 0; i < questions.Length; i++)
            {
                if (i > 0) b.Append("\n\n");
                b.Append(i + 1).Append(". ").Append(questions[i]);
            }
            return b.ToString();
        }
    }
}
