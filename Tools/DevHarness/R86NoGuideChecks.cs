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
    /// R86 NO GUIDE (owner decision: the game does not tell the player what a wall needs). AnswerWallLinesSwitch is off as
    /// shipped, and with it off no screen text builder names or hints at a wall's answer, whether the wall rule
    /// (AnswerWallSwitch) is off or on. ROLLBACK: lines on gives R81's line exactly. The wall rule itself (the ward, the
    /// fight, the wear-down) does not read the lines switch.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR86NoGuide(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("R86 NO GUIDE - no screen names a wall's answer; R81's lines only behind AnswerWallLinesSwitch, off as shipped");
            Check(!AnswerWallLinesSwitch.ShippedDefault && !AnswerWallLinesSwitch.Enabled,
                  "SWITCH: AnswerWallLinesSwitch is off as shipped (the game does not tell the player what a wall needs)");

            bool wallsWas = AnswerWallSwitch.Enabled, linesWas = AnswerWallLinesSwitch.Enabled;
            try
            {
                R86NoLines(db);
                R86Rollback(db);
                R86RuleUnchanged(db);
                R86Source(contentDir);
            }
            finally
            {
                AnswerWallSwitch.Enabled = wallsWas;
                AnswerWallLinesSwitch.Enabled = linesWas;
            }
        }

        /// <summary>One state of a player at a wall: the profile and what it is, for the check messages.</summary>
        private sealed class R86State
        {
            public GameSession Session;
            public StageDef Stage;
            public string Name;
        }

        /// <summary>Every state a player can meet a wall in, for all twelve walls: the starter line walled 0 to 7 sittings,
        /// a line that answers it (walled 0 and 3), and the wall cleared.</summary>
        private static List<R86State> R86States(ContentDatabase db)
        {
            List<R86State> all = new List<R86State>();
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef wall = db.AllStages[i];
                if (!AnswerWalls.IsWall(wall)) continue;
                for (int walled = 0; walled <= AnswerWalls.WearSittings + 1; walled++)
                {
                    GameSession s = R81SessionAt(db, wall);
                    R86Walled(s.Profile, wall, walled);
                    all.Add(new R86State { Session = s, Stage = wall, Name = wall.Id + " unanswered walled " + walled });
                }
                for (int walled = 0; walled <= 3; walled += 3)
                {
                    GameSession a = R81SessionAt(db, wall);
                    R86Answer(db, a.Profile, wall);
                    R86Walled(a.Profile, wall, walled);
                    all.Add(new R86State { Session = a, Stage = wall, Name = wall.Id + " answered walled " + walled });
                }
                GameSession c = R81SessionAt(db, wall);
                c.Profile.ClearedStageIds.Add(wall.Id);
                all.Add(new R86State { Session = c, Stage = wall, Name = wall.Id + " cleared" });
            }
            return all;
        }

        private static void R86Walled(PlayerProfile p, StageDef wall, int walled)
        {
            if (walled <= 0) return;
            p.AnswerWall.StageId = wall.Id;
            p.AnswerWall.Walled = walled;
        }

        /// <summary>Fields a line that answers the wall: two front heroes in slots 1 and 2, or two counter heroes.</summary>
        private static void R86Answer(ContentDatabase db, PlayerProfile p, StageDef wall)
        {
            Predicate<HeroDef> fits;
            if (wall.Answer == WallAnswer.Front) fits = d => d.Role == HeroRole.Bulwark || d.Role == HeroRole.Vanguard;
            else
            {
                Aspect dom = AnswerWalls.DominantAspect(db, wall);
                fits = d => AspectChart.Beats(d.Aspect, dom);
            }
            HeroDef d1 = R81FirstHero(db, fits, null);
            HeroDef d2 = R81FirstHero(db, fits, d1);
            if (d1 == null || d2 == null) return;
            HeroInstance a = R81Hero(p, d1), b = R81Hero(p, d2);
            for (int i = 0; i < p.Team.Length; i++) if (p.Team[i] == a.Uid || p.Team[i] == b.Uid) p.Team[i] = null;
            p.Team[0] = a.Uid;
            p.Team[1] = b.Uid;
        }

        /// <summary>Whether a screen string names or hints at an answer: a role, an aspect, a hero count, or the words the
        /// R81 line uses.</summary>
        private static string R86AnswerWord(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            List<string> words = new List<string> { "bulwark", "vanguard", "front", "first two", "slot", "two heroes",
                                                    "strong against", "bring", "answer", "your line" };
            foreach (Aspect a in Enum.GetValues(typeof(Aspect))) words.Add(AspectChart.DisplayName(a).ToLowerInvariant());
            string low = text.ToLowerInvariant();
            for (int i = 0; i < words.Count; i++) if (low.IndexOf(words[i], StringComparison.Ordinal) >= 0) return words[i];
            return "";
        }

        /// <summary>The screen text builders the stage card and the loss screen call at a wall (AnswerWalls.StatusLine and
        /// WallChests.Preview), checked on every state; returns the first that names an answer.</summary>
        private static string R86FirstNaming(ContentDatabase db, List<R86State> states, out int strings)
        {
            strings = 0;
            for (int i = 0; i < states.Count; i++)
            {
                R86State st = states[i];
                string line = AnswerWalls.StatusLine(db, st.Session.Profile, st.Stage);
                string chest = WallChests.Preview(st.Session, st.Stage).Line ?? "";
                strings += 2;
                if (line.Length > 0) return st.Name + ": the wall line is drawn (\"" + line + "\")";
                string w = R86AnswerWord(chest);
                if (w.Length > 0) return st.Name + ": the chest line says \"" + w + "\" (\"" + chest + "\")";
            }
            return "";
        }

        private static void R86NoLines(ContentDatabase db)
        {
            List<R86State> states = R86States(db);
            int strings;

            AnswerWallSwitch.Enabled = AnswerWallSwitch.ShippedDefault;
            AnswerWallLinesSwitch.Enabled = AnswerWallLinesSwitch.ShippedDefault;
            string bad = R86FirstNaming(db, states, out strings);
            Check(bad.Length == 0, "NO GUIDE: with the default switches no screen text builder names a wall's answer ("
                  + strings + " strings over " + states.Count + " states of the 12 walls)" + (bad.Length > 0 ? " - " + bad : ""));

            AnswerWallSwitch.Enabled = true;
            AnswerWallLinesSwitch.Enabled = AnswerWallLinesSwitch.ShippedDefault;
            bad = R86FirstNaming(db, states, out strings);
            Check(bad.Length == 0, "NO GUIDE: with the wall rule on and the lines at their default no screen text builder names a wall's "
                  + "answer, unanswered, answered, worn or cleared (" + strings + " strings)" + (bad.Length > 0 ? " - " + bad : ""));
        }

        /// <summary>R81's AnswerWalls.StatusLine, frozen as R81 shipped it, so the rollback compares against the old text and not
        /// against itself.</summary>
        private static string R86R81Line(ContentDatabase db, PlayerProfile p, StageDef stage)
        {
            if (!AnswerWallSwitch.Enabled || !AnswerWalls.IsWall(stage) || p == null || p.HasClearedStage(stage.Id)) return "";
            int walled = Math.Min(AnswerWalls.WearSittings, AnswerWalls.WalledSittings(p, stage));
            string worn = walled >= AnswerWalls.WearSittings ? "worn down to the plain stage"
                                                             : "eases with each walled sitting, " + walled + " of " + AnswerWalls.WearSittings;
            if (AnswerWalls.IsAnswered(db, p, stage)) return "WALL ANSWERED: your line has " + AnswerWalls.AnswerText(db, stage) + ".";
            return "WALL: bring " + AnswerWalls.AnswerText(db, stage) + ". Without it the wall is harder; it " + worn + ".";
        }

        private static void R86Rollback(ContentDatabase db)
        {
            List<R86State> states = R86States(db);
            AnswerWallSwitch.Enabled = true;
            AnswerWallLinesSwitch.Enabled = true;
            int same = 0, drawn = 0, answered = 0;
            string diff = "";
            for (int i = 0; i < states.Count; i++)
            {
                R86State st = states[i];
                string now = AnswerWalls.StatusLine(db, st.Session.Profile, st.Stage);
                string r81 = R86R81Line(db, st.Session.Profile, st.Stage);
                if (now == r81) same++;
                else if (diff.Length == 0) diff = st.Name + ": \"" + now + "\" against R81's \"" + r81 + "\"";
                if (now.Length > 0) drawn++;
                // The starter line already answers a few walls, so only the states that field the answer are counted.
                if (st.Name.IndexOf(" answered ", StringComparison.Ordinal) >= 0 && now.StartsWith("WALL ANSWERED", StringComparison.Ordinal)) answered++;
            }
            Check(same == states.Count && drawn == states.Count - 12 && answered == 24,
                  "ROLLBACK: with the lines on every wall in every state draws R81's line exactly (" + same + " of " + states.Count
                  + " match, " + drawn + " drawn, " + answered + " of 24 fielded answers read as answered, none on a cleared wall)" + (diff.Length > 0 ? " - " + diff : ""));

            GameSession s = R81SessionAt(db, db.GetStage("ch2_6"));
            string pinned = AnswerWalls.StatusLine(db, s.Profile, db.GetStage("ch2_6"));
            Check(pinned == "WALL: bring two BULWARK or VANGUARD heroes in the first two slots. Without it the wall is harder; it eases "
                            + "with each walled sitting, 0 of 6.",
                  "ROLLBACK: the 2-6 line for the starter line is R81's text word for word: \"" + pinned + "\"");

            AnswerWallSwitch.Enabled = false;
            int empty = 0;
            for (int i = 0; i < states.Count; i++)
                if (AnswerWalls.StatusLine(db, states[i].Session.Profile, states[i].Stage).Length == 0) empty++;
            Check(empty == states.Count, "ROLLBACK: with the lines on and the wall rule off no line is drawn, as R81 (" + empty + " of " + states.Count + ")");
        }

        /// <summary>The lines switch is presentation only: the ward, the fight and the loss count are the same either way.</summary>
        private static void R86RuleUnchanged(ContentDatabase db)
        {
            AnswerWallSwitch.Enabled = true;
            int walls = 0, same = 0;
            string diff = "";
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef wall = db.AllStages[i];
                if (!AnswerWalls.IsWall(wall)) continue;
                walls++;
                int seed = 8600 + i;
                AnswerWallLinesSwitch.Enabled = false;
                GameSession off = R81SessionAt(db, wall);
                float wardOff = AnswerWalls.WardFor(db, off.Profile, wall);
                string fightOff = FingerprintOf(off.ResolveLadderBattle(wall, 1, 1, seed));
                for (int k = 0; k < 8; k++) off.RecordBattleLost(wall, 1, 1, 5000000L + k * 30);
                string saveOff = Emberfall.Core.Save.SaveSerializer.Serialize(off.Profile);

                AnswerWallLinesSwitch.Enabled = true;
                GameSession on = R81SessionAt(db, wall);
                float wardOn = AnswerWalls.WardFor(db, on.Profile, wall);
                string fightOn = FingerprintOf(on.ResolveLadderBattle(wall, 1, 1, seed));
                for (int k = 0; k < 8; k++) on.RecordBattleLost(wall, 1, 1, 5000000L + k * 30);
                string saveOn = Emberfall.Core.Save.SaveSerializer.Serialize(on.Profile);

                if (wardOff == wardOn && wardOff > 1f && fightOff == fightOn && saveOff == saveOn && off.Profile.AnswerWall.Walled == 1) same++;
                else if (diff.Length == 0) diff = wall.Id + " ward x" + Fmt(wardOff) + "/x" + Fmt(wardOn) + ", fight " + (fightOff == fightOn ? "same" : "differs")
                                                  + ", save " + (saveOff == saveOn ? "same" : "differs") + ", walled " + off.Profile.AnswerWall.Walled;
            }
            Check(walls == 12 && same == walls, "RULE: the ward, the fight and the wear-down are the same with the lines off and on, on all 12 walls ("
                  + same + " of " + walls + ")" + (diff.Length > 0 ? " - " + diff : ""));
            AnswerWallLinesSwitch.Enabled = false;
            AnswerWallSwitch.Enabled = false;
        }

        /// <summary>The screens reach the answer only through StatusLine: no runtime file outside AnswerWalls.cs calls the
        /// answer text builders (AnswerText, CounterNames), and nothing outside Core reads AnswerWalls but StatusLine and
        /// IsAnswered (the line's colour).</summary>
        private static void R86Source(string contentDir)
        {
            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            string scripts = Path.Combine(root, Path.Combine("Assets", "Scripts"));
            if (!Directory.Exists(scripts)) { Check(false, "SOURCE: Assets/Scripts is where the harness expects it (" + scripts + ")"); return; }
            List<string> leaks = new List<string>();
            List<string> uiUses = new List<string>();
            foreach (string file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (name == "AnswerWalls.cs") continue;
                string text = File.ReadAllText(file);
                if (Regex.IsMatch(text, @"\b(AnswerText|CounterNames)\s*\(")) leaks.Add(name);
                string rel = file.Substring(scripts.Length).Replace('\\', '/');
                if (!rel.StartsWith("/Core/", StringComparison.Ordinal))
                    foreach (Match m in Regex.Matches(text, @"AnswerWalls\.(\w+)"))
                        if (m.Groups[1].Value != "StatusLine" && m.Groups[1].Value != "IsAnswered") uiUses.Add(name + " " + m.Groups[1].Value);
            }
            Check(leaks.Count == 0, "SOURCE: no runtime file outside AnswerWalls.cs builds answer text (AnswerText, CounterNames)"
                  + (leaks.Count > 0 ? " - " + string.Join(", ", leaks.ToArray()) : ""));
            Check(uiUses.Count == 0, "SOURCE: the screens read AnswerWalls only through StatusLine and IsAnswered, so the lines switch covers every screen"
                  + (uiUses.Count > 0 ? " - " + string.Join(", ", uiUses.ToArray()) : ""));
        }
    }
}
