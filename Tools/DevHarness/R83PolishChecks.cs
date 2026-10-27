using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R83 FIRST RUN POLISH: the fixes to a stranger's first session, and their rollback, proved without Unity. The Core
    /// pieces (the coach's first run words in OnboardingConfig, the Hub's goal line, the Playtest page's words) run here;
    /// the screens are not compiled into the harness, so their wiring and their old values are read out of the source, the
    /// way R82TextChecks does it. The look is proved by the BEFORE and AFTER captures and the A2AuditCheck table.
    /// </summary>
    internal static partial class Program
    {
        private static readonly string[] R83CoachingWords = { "ascen", "level cap", "wall", "copies", "copy of", "aspect", "stronger", "toughest" };

        private static void CheckR83Polish(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("R83 FIRST RUN POLISH - coach SKIP word and sizes, a clearer team step line, the Hub's goal line, the Playtest page (presentation only, one switch, rollback is the old behaviour)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            bool was = FirstRunPolishSwitch.Enabled;
            try
            {
                // The switch.
                string sw = Read(root, "Assets/Scripts/Core/Session/FirstRunPolishSwitch.cs");
                Check(FirstRunPolishSwitch.ShippedDefault && FirstRunPolishSwitch.Enabled, "SWITCH: FirstRunPolishSwitch is on by default");
                Check(sw.Contains("#if EMBERFALL_FIRSTRUN_POLISH_OFF") && sw.Contains("public static bool Enabled = ShippedDefault;"), "SWITCH: EMBERFALL_FIRSTRUN_POLISH_OFF builds it off, and Enabled is the one writable field");

                // The coach's words: the first run block is read, and with the switch off every step line is the old one.
                OnboardingConfig cfg = OnboardingConfig.FromJson(File.ReadAllText(Path.Combine(contentDir, "onboarding.json")));
                Check(cfg.Skip == "SKIP" && cfg.FirstRunSkip == "SKIP TUTORIAL", "COACH: the old SKIP word is kept, the first run word is SKIP TUTORIAL (" + cfg.FirstRunSkip + ")");
                int team = cfg.Steps.FindIndex(delegate (OnboardingStepDef s) { return s.Id == "team"; });
                Check(team >= 0 && cfg.FirstRunStepLines.ContainsKey("team") && cfg.StepLineFor(team, true) == cfg.FirstRunStepLines["team"]
                      && cfg.StepLineFor(team, true) != cfg.StepLine(team), "COACH: with the switch on the team step says its first run line");
                bool offSame = true, onOthersSame = true;
                for (int i = -1; i <= cfg.Steps.Count; i++)
                {
                    if (cfg.StepLineFor(i, false) != cfg.StepLine(i)) offSame = false;
                    bool hasOwn = i >= 0 && i < cfg.Steps.Count && cfg.FirstRunStepLines.ContainsKey(cfg.Steps[i].Id);
                    if (!hasOwn && cfg.StepLineFor(i, true) != cfg.StepLine(i)) onOthersSame = false;
                }
                Check(offSame, "ROLLBACK: with the switch off every step line is exactly the old StepLine");
                Check(onOthersSame, "COACH: a step with no first run line keeps its old line with the switch on");
                OnboardingConfig bare = OnboardingConfig.FromJson("{\"steps\":[{\"id\":\"team\",\"line\":\"x\"}]}");
                Check(bare.FirstRunSkip == "" && bare.FirstRunStepLines.Count == 0 && bare.StepLineFor(0, true) == "x", "COACH: a file with no firstRun block reads as before");
                List<string> firstRunWords = new List<string>(cfg.FirstRunStepLines.Values);
                firstRunWords.Add(cfg.FirstRunSkip);
                Check(R83NoCoaching(firstRunWords), "OWNER RULE: the first run lines name no ascension, cap, wall, copies or aspect");

                string coach = Read(root, "Assets/Scripts/UI/OnboardingCoach.cs");
                Check(coach.Contains("FirstRunPolishSwitch.Enabled ? SkipWidthFirstRun : SkipWidth") && coach.Contains("private const float SkipWidth = 150f;"), "ROLLBACK: the SKIP button is the old 150 wide with the switch off");
                Check(coach.Contains("if (!FirstRunPolishSwitch.Enabled || label == null) return;"), "ROLLBACK: PinFirstRun does nothing with the switch off (the SKIP word and the wake hint keep the old size)");
                Check(coach.Contains("UIBuilder.BestFit(_caption, FirstRunPolishSwitch.Enabled ? FirstRunFloor : UITheme.FontTiny, UITheme.FontBody);")
                      && coach.Contains("UIBuilder.BestFit(_tipText, FirstRunPolishSwitch.Enabled ? FirstRunFloor : UITheme.FontTiny, UITheme.FontBody);"),
                      "COACH: the caption and the tip fit no smaller than 22 with the switch on, the old FontTiny floor with it off");
                Check(coach.Contains("FirstRunPolishSwitch.Enabled ? TipHeightFirstRun : 96f"), "ROLLBACK: the tip plate is the old 96 high with the switch off");
                Check(coach.Contains("FirstRunPolishSwitch.Enabled ? _root.rect.height - UITheme.TopBarHeight - 90f : _root.rect.height * 0.5f"), "ROLLBACK: a line with nothing to point at sits mid screen with the switch off, high (off the fighters) with it on");
                int tipHintAt = coach.IndexOf("Text tipHint = ");
                Check(tipHintAt > 0 && coach.LastIndexOf("if (FirstRunPolishSwitch.Enabled)", tipHintAt) > coach.LastIndexOf("private void BuildTip()", tipHintAt),
                      "ROLLBACK: the tip's TAP TO CONTINUE line is built only with the switch on");
                Check(coach.Contains("Config.StepLineFor(index, FirstRunPolishSwitch.Enabled)") && !coach.Contains("Config.StepLine(index)"), "COACH: the guided line is read through StepLineFor and the switch");

                // The Hub's goal line.
                long now = 1760000000L;
                PlayerProfile fresh = Onboarding.CreateKeeperProfile(db, now);
                Check(FirstRunGoal.Line(db, fresh) == "", "GOAL: no goal line while the guided flow runs");
                GameSession gs = new GameSession(db, fresh);
                Onboarding.Skip(gs, now);
                string goal = FirstRunGoal.Line(db, fresh);
                StageDef friends = FeatureGate.UnlockStage(db, Feature.Friends);
                Check(friends != null && goal == "Goal: clear " + friends.DisplayCode + " to open Friends.", "GOAL: a new player let go reads the nearest unlock (" + goal + ")");
                StageDef fusion = FeatureGate.UnlockStage(db, Feature.Fusion);
                if (friends != null) fresh.ClearedStageIds.Add(friends.Id);
                string goal2 = FirstRunGoal.Line(db, fresh);
                Check(fusion != null && goal2 == "Goal: clear " + fusion.DisplayCode + " to open Fusion.", "GOAL: once it is open the line moves on (" + goal2 + ")");
                if (fusion != null) fresh.ClearedStageIds.Add(fusion.Id);
                string goal3 = FirstRunGoal.Line(db, fresh);
                Line("  goal lines met on the road: " + goal + " | " + goal2 + " | " + goal3);
                foreach (Feature f in Enum.GetValues(typeof(Feature)))
                {
                    StageDef st = FeatureGate.UnlockStage(db, f);
                    if (st != null && !fresh.HasClearedStage(st.Id)) fresh.ClearedStageIds.Add(st.Id);
                }
                Check(FirstRunGoal.Line(db, fresh) == "", "GOAL: once every feature is open the line is empty (the card's Next line is the goal)");
                Check(R83NoCoaching(new List<string> { goal, goal2, goal3 }), "OWNER RULE: the goal line names only the stage and the feature, never how to win");
                FirstRunPolishSwitch.Enabled = false;
                fresh.ClearedStageIds.Clear();
                Check(FirstRunGoal.Line(db, fresh) == "", "ROLLBACK: no goal line with the switch off");
                FirstRunPolishSwitch.Enabled = was;

                string main = Read(root, "Assets/Scripts/UI/Screens/MainMenuScreen.cs");
                Check(main.Contains("if (FirstRunPolishSwitch.Enabled) BuildGoalLine();") && main.Contains("FirstRunGoal.Line(App.Session.Content, App.Session.Profile)"),
                      "ROLLBACK: the Hub builds its goal line only with the switch on, and reads it from FirstRunGoal");

                // The Playtest page: its words are the feedback doc's, and the screen builds it only with the switch on.
                string rawDoc = Read(root, "Docs/PLAYTEST-FEEDBACK.md");
                string doc = R83Flat(rawDoc);
                bool allIn = doc.Length > 0;
                foreach (string q in PlaytestPageText.FirstSession) if (!doc.Contains(R83Flat(q))) { allIn = false; Line("  not in the doc: " + q); }
                foreach (string q in PlaytestPageText.DayTwo) if (!doc.Contains(R83Flat(q))) { allIn = false; Line("  not in the doc: " + q); }
                Check(allIn && doc.Contains(R83Flat(PlaytestPageText.Intro)), "PLAYTEST: the intro and every question on the page are word for word in Docs/PLAYTEST-FEEDBACK.md");
                int firstCount = R83CountNumbered(rawDoc, "## After your first session");
                int dayTwoCount = R83CountNumbered(rawDoc, "## After day two");
                Check(PlaytestPageText.FirstSession.Length == firstCount && PlaytestPageText.DayTwo.Length == dayTwoCount,
                      "PLAYTEST: the page has as many questions as each part of the doc (" + firstCount + " and " + dayTwoCount + ")");
                string settings = Read(root, "Assets/Scripts/UI/Screens/SettingsScreen.cs");
                Check(settings.Contains("if (Core.Session.FirstRunPolishSwitch.Enabled) BuildPlaytestCard(content);") && settings.Contains("BuildPlaytestPage();"),
                      "ROLLBACK: Settings builds the Playtest card and page only with the switch on");
                string page = R83Between(settings, "R83 playtest page", "------------------------------------------------------------------ shared");
                Check(page.Contains("GUIUtility.systemCopyBuffer = Game.DeviceLogService.FilePath;") && !Regex.IsMatch(page, "UnityWebRequest|OpenURL|WWW|HttpClient|Supabase"),
                      "PLAYTEST: the page copies the device log path and makes no network call");

                // No dashes in what this run wrote.
                string[] files = { "Assets/Scripts/Core/Session/FirstRunPolishSwitch.cs", "Assets/Scripts/Core/Session/FirstRunGoal.cs", "Assets/Scripts/Core/Session/PlaytestPageText.cs", "Assets/Resources/Content/onboarding.json" };
                bool clean = true;
                foreach (string f in files)
                {
                    string t = Read(root, f);
                    if (t.Length == 0 || t.IndexOf('\u2013') >= 0 || t.IndexOf('\u2014') >= 0) { clean = false; Line("  dash or missing: " + f); }
                }
                Check(clean, "TEXT: no em or en dash in the new files or onboarding.json");
            }
            finally
            {
                FirstRunPolishSwitch.Enabled = was;
            }
        }

        private static bool R83NoCoaching(List<string> lines)
        {
            foreach (string l in lines)
                foreach (string w in R83CoachingWords)
                    if (l.ToLowerInvariant().Contains(w)) { Line("  coaching word '" + w + "' in: " + l); return false; }
            return true;
        }

        private static string R83Flat(string text)
        {
            return Regex.Replace(text ?? "", @"\s+", " ").Replace("**", "").Trim();
        }

        private static int R83CountNumbered(string doc, string heading)
        {
            int at = doc.IndexOf(heading, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return -1;
            int end = doc.IndexOf("\n## ", at + heading.Length);
            string part = end < 0 ? doc.Substring(at) : doc.Substring(at, end - at);
            return Regex.Matches(part, @"(?m)^\d+\.\s").Count;
        }

        private static string R83Between(string text, string from, string to)
        {
            int a = text.IndexOf(from);
            if (a < 0) return "";
            int b = text.IndexOf(to, a);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }
    }
}
