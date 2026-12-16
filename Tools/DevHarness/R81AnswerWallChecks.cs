using System;
using System.Collections.Generic;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Json;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Save;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R81 ANSWER WALLS THAT WEAR DOWN (AnswerWalls, AnswerWallSwitch, Docs/FEEL-STUDY-R80.md's pick E0). The switch is on
    /// as shipped since PG6; off is the build before R81 exactly (ROLLBACK). On, each of the twelve walls asks one answer, an
    /// unanswered line meets the ward, and walled sittings wear it down to today's stage. The study's re-run on the built
    /// path is `--feel-study N --feel-only A,E0,G`.
    /// </summary>
    internal static partial class Program
    {
        /// <summary>The ward factors campaign.json carries, calibrated by R80 on today's curve (FeelCalibrate).</summary>
        private static readonly Dictionary<string, float> R81Factors = new Dictionary<string, float>
        {
            { "ch1_6", 1.25f }, { "ch1_12", 1.14f }, { "ch2_6", 2.25f }, { "ch2_12", 3.39f }, { "ch3_6", 5.08f }, { "ch3_12", 7.07f },
            { "ch4_6", 7.24f }, { "ch4_12", 7.11f }, { "ch5_6", 7.18f }, { "ch5_12", 7.25f }, { "ch6_6", 7.46f }, { "ch6_12", 7.01f },
        };

        private static void CheckR81AnswerWalls(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("R81 ANSWER WALLS - each wall asks one answer, an unanswered line meets a harder wall, walled sittings wear it down; "
                 + "behind AnswerWallSwitch, on as shipped");
            Check(AnswerWallSwitch.ShippedDefault && AnswerWallSwitch.Enabled,
                  "SWITCH: AnswerWallSwitch is on as shipped (PG6; EMBERFALL_ANSWER_WALLS_OFF builds it off)");

            bool was = AnswerWallSwitch.Enabled, linesWas = AnswerWallLinesSwitch.Enabled;
            try
            {
                // R86: the lines are off by default now; R81's checks of the line text run with them on, as R81 shipped.
                AnswerWallLinesSwitch.Enabled = true;
                R81Content(db);
                R81Rollback(db);
                R81Math(db);
                R81Losses(db);
                R81Save(db);
                R81Answer(db);
                R81Replay(db);
                R81Guard(db);
            }
            finally
            {
                AnswerWallSwitch.Enabled = was;
                AnswerWallLinesSwitch.Enabled = linesWas;
            }
        }

        private static void R81Content(ContentDatabase db)
        {
            int walls = 0, wrong = 0;
            string bad = "";
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef s = db.AllStages[i];
                if (!AnswerWalls.IsWall(s)) continue;
                walls++;
                float f;
                bool front = s.Id.EndsWith("_6", StringComparison.Ordinal);
                bool ok = R81Factors.TryGetValue(s.Id, out f) && Math.Abs(s.WardFactor - f) < 0.0001f
                          && s.Answer == (front ? WallAnswer.Front : WallAnswer.Counter)
                          && (front ? s.IsMiniboss : s.IsBoss);
                if (!ok) { wrong++; bad += s.Id + " "; }
            }
            Check(walls == 12 && wrong == 0, "CONTENT: campaign.json names 12 answer walls, front at every stage 6 (miniboss) and counter at every "
                  + "stage 12 (boss), with R80's calibrated ward factors; found " + walls + (bad.Length > 0 ? " (wrong: " + bad.Trim() + ")" : ""));
            int others = 0;
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef s = db.AllStages[i];
                if (!R81Factors.ContainsKey(s.Id) && (s.Answer != WallAnswer.None || s.WardFactor != 1f)) others++;
            }
            Check(others == 0, "CONTENT: no other stage carries an answer or a ward (" + others + ")");
        }

        /// <summary>A profile standing at the stage: every stage before it cleared, the starter line fielded.</summary>
        private static GameSession R81SessionAt(ContentDatabase db, StageDef stage)
        {
            PlayerProfile p = GameSession.CreateNewProfile(db, 0);
            for (int i = 0; i < db.AllStages.Count && db.AllStages[i] != stage; i++) p.ClearedStageIds.Add(db.AllStages[i].Id);
            p.NormaliseTeam();
            return new GameSession(db, p);
        }

        private static StageDef R81Legacy(ContentDatabase db, StageDef stage, int wave, int battle)
        {
            return CampaignWaveGenerator.BuildBattle(stage, wave, battle);
        }

        private static void R81Rollback(ContentDatabase db)
        {
            StageDef wall = db.GetStage("ch2_6");
            GameSession s = R81SessionAt(db, wall);
            int seed = 8101;

            AnswerWallSwitch.Enabled = false;
            string legacy = FingerprintOf(CombatSimulation.Run(s.BuildBattleRequest(R81Legacy(db, wall, 1, 1), seed)));
            string off = FingerprintOf(s.ResolveLadderBattle(wall, 1, 1, seed));
            Check(legacy == off, "ROLLBACK: with the switch off a wall fights exactly as BuildBattle made it (the fight fingerprint is the legacy one)");

            string before = SaveSerializer.Serialize(s.Profile);
            bool counted = false;
            for (int i = 0; i < 20; i++) counted |= s.RecordBattleLost(wall, 1, 1, 1000000L + i * 30);
            string after = SaveSerializer.Serialize(s.Profile);
            Check(!counted && s.Profile.AnswerWall.IsEmpty && before == after && after.IndexOf("answerWall", StringComparison.Ordinal) < 0,
                  "ROLLBACK: with the switch off twenty losses at a wall write nothing: the save is byte-identical and carries no answerWall key");
            Check(SaveSerializer.VersionOf(s.Profile) <= SaveSerializer.AdsVersion,
                  "ROLLBACK: with the switch off the save still stamps " + SaveSerializer.VersionOf(s.Profile) + ", not 28");
            Check(AnswerWalls.StatusLine(db, s.Profile, wall) == "" && AnswerWalls.WardFor(db, s.Profile, wall) == 1f,
                  "ROLLBACK: with the switch off the stage card and the loss screen draw no wall line, and the ward is 1");

            AnswerWallSwitch.Enabled = true;
            string on = FingerprintOf(s.ResolveLadderBattle(wall, 1, 1, seed));
            float ward = AnswerWalls.WardFor(db, s.Profile, wall);
            Check(ward > 1f && on != legacy, "ON: the starter line does not answer 2-6, meets a ward of x" + Fmt(ward) + ", and the fight changes");
            StageDef plain = db.GetStage("ch2_5");
            string plainOff = FingerprintOf(CombatSimulation.Run(s.BuildBattleRequest(R81Legacy(db, plain, 1, 1), seed)));
            Check(FingerprintOf(s.ResolveLadderBattle(plain, 1, 1, seed)) == plainOff && AnswerWalls.WardFor(db, s.Profile, plain) == 1f,
                  "ON: a stage that is no wall fights exactly as before");
            s.Profile.ClearedStageIds.Add(wall.Id);
            Check(FingerprintOf(s.ResolveLadderBattle(wall, 1, 1, seed)) == legacy && AnswerWalls.StatusLine(db, s.Profile, wall) == "",
                  "ON: a cleared wall (replay, sweep) fights exactly as before and draws no line");
            // PG6: the rollback holds at all twelve walls, not only the one above.
            int unlike = 0, moved = 0;
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef w = db.AllStages[i];
                if (!AnswerWalls.IsWall(w)) continue;
                GameSession at = R81SessionAt(db, w);
                string before81 = FingerprintOf(CombatSimulation.Run(at.BuildBattleRequest(R81Legacy(db, w, 1, 1), seed)));
                AnswerWallSwitch.Enabled = false;
                if (FingerprintOf(at.ResolveLadderBattle(w, 1, 1, seed)) != before81) unlike++;
                AnswerWallSwitch.Enabled = true;
                if (FingerprintOf(at.ResolveLadderBattle(w, 1, 1, seed)) != before81) moved++;
            }
            Check(unlike == 0 && moved == 12,
                  "ROLLBACK: off, all twelve walls fight as before R81 (" + unlike + " differ); on, the starter line meets a different fight at "
                  + moved + " of 12");
            AnswerWallSwitch.Enabled = false;
        }

        private static void R81Math(ContentDatabase db)
        {
            bool wear = R81Near(AnswerWalls.WardNow(2f, 0, false), 2f) && R81Near(AnswerWalls.WardNow(2f, 3, false), 1.5f)
                        && R81Near(AnswerWalls.WardNow(2f, 6, false), 1f) && R81Near(AnswerWalls.WardNow(2f, 60, false), 1f)
                        && R81Near(AnswerWalls.WardNow(2f, -3, false), 2f);
            Check(wear, "WEAR: the ward wears linearly to 1 over " + AnswerWalls.WearSittings + " walled sittings and never below");
            bool answered = R81Near(AnswerWalls.WardNow(2f, 0, true), 1.6f) && R81Near(AnswerWalls.WardNow(2f, 4, true), 1f + 1f / 3f)
                            && R81Near(AnswerWalls.WardNow(1f, 0, true), 1f);
            Check(answered, "ANSWERED: an answered line keeps " + Fmt(AnswerWalls.AnsweredShare) + " of the extra, or the worn ward when that is lower");

            StageDef wall = db.GetStage("ch3_6");
            StageDef raised = CampaignWaveGenerator.BuildBattle(wall, 1, 1);
            StageDef plain = CampaignWaveGenerator.BuildBattle(wall, 1, 1);
            AnswerWalls.ApplyWard(db, raised, 1.5f);
            bool levels = raised.Enemies.Count == plain.Enemies.Count && raised.Enemies.Count > 0;
            for (int i = 0; levels && i < raised.Enemies.Count; i++)
            {
                EnemyDef def = db.GetEnemy(plain.Enemies[i].EnemyId);
                int want = (int)Math.Ceiling(StatMath.PowerScore(StatMath.ForEnemy(def, plain.Enemies[i].Level)) * 1.5f);
                int at = raised.Enemies[i].Level;
                levels &= StatMath.PowerScore(StatMath.ForEnemy(def, at)) >= want
                          && (at == plain.Enemies[i].Level || StatMath.PowerScore(StatMath.ForEnemy(def, at - 1)) < want);
            }
            StageDef untouched = CampaignWaveGenerator.BuildBattle(wall, 1, 1);
            AnswerWalls.ApplyWard(db, untouched, 1f);
            bool same = true;
            for (int i = 0; i < untouched.Enemies.Count; i++) same &= untouched.Enemies[i].Level == plain.Enemies[i].Level;
            Check(levels && same, "WARD: each enemy is raised to the lowest level at x1.5 its PowerScore, and a ward of 1 changes no level");
            StageDef authored = db.GetStage("ch3_6");
            StageDef again = CampaignWaveGenerator.BuildBattle(authored, 1, 1);
            bool copy = true;
            for (int i = 0; i < again.Enemies.Count; i++) copy &= again.Enemies[i].Level == plain.Enemies[i].Level;
            Check(copy, "WARD: the ward raises the resolved copy only; the authored stage is untouched");
        }

        private static bool R81Near(float a, float b) { return Math.Abs(a - b) < 0.001f; }

        private static void R81Losses(ContentDatabase db)
        {
            StageDef wall = db.GetStage("ch1_6");
            StageDef other = db.GetStage("ch1_12");
            StageDef plain = db.GetStage("ch1_5");
            GameSession s = R81SessionAt(db, wall);
            PlayerProfile p = s.Profile;
            AnswerWallSwitch.Enabled = true;
            long t = 2000000L;

            for (int i = 0; i < AnswerWalls.LossesPerSitting - 1; i++) s.RecordBattleLost(wall, 1, 1, t + i * 40);
            bool sevenNone = p.AnswerWall.Walled == 0 && p.AnswerWall.Streak == AnswerWalls.LossesPerSitting - 1;
            bool eighth = s.RecordBattleLost(wall, 1, 1, t + 400);
            Check(sevenNone && eighth && p.AnswerWall.Walled == 1 && p.AnswerWall.Streak == 0 && p.AnswerWall.StageId == wall.Id,
                  "LOSSES: " + AnswerWalls.LossesPerSitting + " losses in a row at a wall count one walled sitting; seven do not");

            bool any = false;
            for (int i = 0; i < AnswerWalls.LossesPerSitting; i++) any |= s.RecordBattleLost(wall, 1, 1, t + 500 + i * 40);
            Check(!any && p.AnswerWall.Walled == 1, "LOSSES: a second run of losses inside " + AnswerWalls.SittingGapSeconds / 3600 + " h of the last count is the same sitting");

            long later = t + 500 + 8 * 40 + AnswerWalls.SittingGapSeconds + 1;
            s.RecordBattleLost(wall, 1, 1, later);
            bool reset = p.AnswerWall.Streak == 1;
            for (int i = 1; i < AnswerWalls.LossesPerSitting; i++) s.RecordBattleLost(wall, 1, 1, later + i * 40);
            Check(reset && p.AnswerWall.Walled == 2, "LOSSES: a loss after a pause of more than " + AnswerWalls.SittingGapSeconds / 3600
                  + " h starts a new run, and its eighth loss counts the next sitting");

            for (int i = 0; i < 3; i++) s.RecordBattleLost(wall, 1, 1, later + 1000 + i * 40);
            AnswerWalls.RecordWin(p, wall, false);
            Check(p.AnswerWall.Streak == 0 && p.AnswerWall.Walled == 2, "LOSSES: a win ends the run of losses and keeps the walled sittings");

            s.RecordBattleLost(plain, 1, 1, later + 2000);
            Check(p.AnswerWall.StageId == wall.Id && p.AnswerWall.Walled == 2, "LOSSES: a loss at a stage that is no wall counts nothing");

            s.RecordBattleLost(other, 1, 1, later + 3000);
            Check(p.AnswerWall.StageId == other.Id && p.AnswerWall.Walled == 0 && p.AnswerWall.Streak == 1,
                  "LOSSES: a loss at another wall starts the record over for that wall");

            AnswerWalls.RecordWin(p, other, true);
            Check(p.AnswerWall.IsEmpty, "LOSSES: the clear of the wall empties the record");

            p.ClearedStageIds.Add(wall.Id);
            for (int i = 0; i < 10; i++) s.RecordBattleLost(wall, 1, 1, later + 4000 + i * 40);
            Check(p.AnswerWall.IsEmpty, "LOSSES: losses at a wall already cleared count nothing");
            AnswerWallSwitch.Enabled = false;
        }

        private static void R81Save(ContentDatabase db)
        {
            StageDef wall = db.GetStage("ch4_12");
            GameSession s = R81SessionAt(db, wall);
            PlayerProfile p = s.Profile;
            int emptyVersion = SaveSerializer.VersionOf(p);
            p.AnswerWall.StageId = wall.Id;
            p.AnswerWall.Walled = 3;
            p.AnswerWall.Streak = 5;
            p.AnswerWall.LastLossAt = 1700000123L;
            p.AnswerWall.LastCountedAt = 1700000001L;
            string json = SaveSerializer.Serialize(p);
            string error;
            PlayerProfile back = SaveSerializer.Deserialize(json, db, out error);
            bool round = back != null && back.AnswerWall.StageId == wall.Id && back.AnswerWall.Walled == 3 && back.AnswerWall.Streak == 5
                         && back.AnswerWall.LastLossAt == 1700000123L && back.AnswerWall.LastCountedAt == 1700000001L;
            Check(round, "SAVE: the answerWall block round-trips every field" + (error != null && error.Length > 0 ? " (" + error + ")" : ""));
            Check(SaveSerializer.AnswerWallVersion == 28 && SaveSerializer.VersionOfJson(json) == 28 && emptyVersion <= SaveSerializer.AdsVersion,
                  "SAVE: a walled save stamps 28; the same profile never walled stamps " + emptyVersion);

            JsonValue root = JsonValue.Parse(json);
            root.Set("answerWall", 5);
            PlayerProfile damaged = SaveSerializer.Deserialize(root.ToString(), db, out error);
            JsonValue huge = JsonValue.NewObject();
            huge.Set("stage", wall.Id);
            huge.Set("walled", 123456789);
            huge.Set("streak", -4);
            AnswerWallState clamped = AnswerWallState.Read(huge);
            JsonValue noStage = JsonValue.NewObject();
            noStage.Set("walled", 4);
            Check(damaged != null && damaged.AnswerWall.IsEmpty && clamped.Walled == AnswerWallLimits.MaxCount && clamped.Streak == 0
                  && AnswerWallState.Read(noStage).IsEmpty && AnswerWallState.Read(null).IsEmpty,
                  "SAVE: a damaged block reads as never walled, counts are clamped, and a record with no stage is empty");
        }

        private static HeroInstance R81Hero(PlayerProfile p, HeroDef def)
        {
            HeroInstance h = new HeroInstance();
            h.Uid = p.AllocateUid();
            h.DefId = def.Id;
            h.Def = def;
            h.Level = 1;
            h.Copies = 1;
            p.Heroes.Add(h);
            return h;
        }

        private static HeroDef R81FirstHero(ContentDatabase db, Predicate<HeroDef> match, HeroDef not)
        {
            for (int i = 0; i < db.Heroes.Count; i++) if (match(db.Heroes[i]) && db.Heroes[i] != not) return db.Heroes[i];
            return null;
        }

        private static void R81Answer(ContentDatabase db)
        {
            AnswerWallSwitch.Enabled = true;
            StageDef front = db.GetStage("ch2_6");
            GameSession s = R81SessionAt(db, front);
            PlayerProfile p = s.Profile;
            HeroDef f1 = R81FirstHero(db, d => d.Role == HeroRole.Bulwark || d.Role == HeroRole.Vanguard, null);
            HeroDef f2 = R81FirstHero(db, d => d.Role == HeroRole.Bulwark || d.Role == HeroRole.Vanguard, f1);
            HeroInstance a = R81Hero(p, f1), b = R81Hero(p, f2);
            string[] keep = (string[])p.Team.Clone();
            p.Team[0] = a.Uid; p.Team[1] = b.Uid;
            for (int i = 2; i < p.Team.Length; i++) if (p.Team[i] == a.Uid || p.Team[i] == b.Uid) p.Team[i] = null;
            bool frontYes = AnswerWalls.IsAnswered(db, p, front);
            float wardAnswered = AnswerWalls.WardFor(db, p, front);
            p.Team[0] = keep[0]; p.Team[1] = a.Uid; p.Team[2] = b.Uid;
            bool frontNo = !AnswerWalls.IsAnswered(db, p, front) || AnswerWalls.IsFrontHero(p.FindHeroByUid(p.Team[0]));
            Check(frontYes && frontNo && R81Near(wardAnswered, 1f + (front.WardFactor - 1f) * AnswerWalls.AnsweredShare),
                  "ANSWER: a stage 6 wall is answered by two BULWARK or VANGUARD heroes in slots 1 and 2, not elsewhere; answered it meets x"
                  + Fmt(wardAnswered) + " of x" + Fmt(front.WardFactor));
            Check(AnswerWalls.StatusLine(db, p, front).StartsWith("WALL", StringComparison.Ordinal)
                  && AnswerWalls.StatusLine(db, p, front).IndexOf("BULWARK or VANGUARD", StringComparison.Ordinal) >= 0,
                  "ANSWER: the wall line names the answer: \"" + AnswerWalls.StatusLine(db, p, front) + "\"");

            StageDef counter = db.GetStage("ch2_12");
            Aspect dom = AnswerWalls.DominantAspect(db, counter);
            GameSession c = R81SessionAt(db, counter);
            PlayerProfile q = c.Profile;
            HeroDef k1 = R81FirstHero(db, d => AspectChart.Beats(d.Aspect, dom), null);
            HeroDef k2 = R81FirstHero(db, d => AspectChart.Beats(d.Aspect, dom), k1);
            for (int i = 0; i < q.Team.Length; i++) q.Team[i] = null;
            List<HeroInstance> others = new List<HeroInstance>();
            for (int i = 0; i < q.Heroes.Count; i++) if (q.Heroes[i].Def != null && !AspectChart.Beats(q.Heroes[i].Def.Aspect, dom)) others.Add(q.Heroes[i]);
            for (int i = 0; i < others.Count && i < q.Team.Length; i++) q.Team[i] = others[i].Uid;
            bool counterNo = !AnswerWalls.IsAnswered(db, q, counter);
            HeroInstance x = R81Hero(q, k1), y = R81Hero(q, k2);
            q.Team[q.Team.Length - 1] = x.Uid; q.Team[q.Team.Length - 2] = y.Uid;
            bool counterYes = AnswerWalls.IsAnswered(db, q, counter);
            Check(k1 != null && k2 != null && counterNo && counterYes,
                  "ANSWER: a stage 12 wall is answered by two heroes strong against its " + AspectChart.DisplayName(dom) + " enemies, in any slots");
            AnswerWallSwitch.Enabled = false;
        }

        private static void R81Replay(ContentDatabase db)
        {
            AnswerWallSwitch.Enabled = true;
            StageDef wall = db.GetStage("ch3_12");
            GameSession s = R81SessionAt(db, wall);
            WaveResolution r = s.ResolveWave(wall, 8111, 3000000L);
            bool lost = r.Refused == WaveRefusal.None && r.LostBattle > 0 && r.Replay != null && r.Replay.Lost;
            bool same = lost && FingerprintOf(s.ReplayBattle(r.Replay)) == FingerprintOf(r.LostResult);
            Check(lost && r.Replay.Ward > 1f && same, "REPLAY: a wave lost at a wall keeps the ward it was fought at (x"
                  + Fmt(lost ? r.Replay.Ward : 0f) + ") and WATCH replays the very battle that was lost"
                  + (r.Refused != WaveRefusal.None ? " (refused: " + r.Refused + ")" : ""));
            AnswerWallSwitch.Enabled = false;
        }

        /// <summary>The never-stuck guard, without a walk: every wall wears to today's stage, so with the switch on no
        /// player is held longer than today plus WearSittings walled sittings; and every answer can be owned.</summary>
        private static void R81Guard(ContentDatabase db)
        {
            int worn = 0, reachable = 0, walls = 0;
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef s = db.AllStages[i];
                if (!AnswerWalls.IsWall(s)) continue;
                walls++;
                if (R81Near(AnswerWalls.WardNow(s.WardFactor, AnswerWalls.WearSittings, false), 1f)) worn++;
                Aspect dom = AnswerWalls.DominantAspect(db, s);
                int n = 0;
                for (int h = 0; h < db.Heroes.Count; h++)
                {
                    HeroDef d = db.Heroes[h];
                    if (s.Answer == WallAnswer.Counter ? AspectChart.Beats(d.Aspect, dom) : d.Role == HeroRole.Bulwark || d.Role == HeroRole.Vanguard) n++;
                }
                if (n >= AnswerWalls.AnswerHeroes) reachable++;
            }
            Check(walls == 12 && worn == walls, "GUARD: every wall is worn to today's stage after " + AnswerWalls.WearSittings
                  + " walled sittings, so waiting always gets through");
            Check(reachable == walls, "GUARD: every wall's answer is at least " + AnswerWalls.AnswerHeroes + " heroes the game has (" + reachable + " of " + walls + ")");
        }
    }
}
