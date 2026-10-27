using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R83 FIRST RUN: the first fifteen minutes of a stranger, walked headless. A new Keeper profile goes through the wake,
    /// the recall, the prologue and the six guided steps with the game's own calls, then plays on the way a player with no
    /// guide would: CONTINUE on the next stage, every level they can afford on the line, a summon whenever the shards allow,
    /// the idle chest on every return to the Hub, and a retry after a loss. The walk prints what such a player meets, minute
    /// by minute (stages, gold, shards, the line, features that open, the first loss and the first wall), so the
    /// FIRST-15-MINUTES report can read the numbers instead of guessing them. It asserts only what the session must hold.
    ///
    /// The clock is a model, not a measurement: WaveSeconds per wave resolved, plus the fixed seconds of the wake, the recall
    /// and the prologue. It changes nothing in any save but its own in-memory profile.
    /// </summary>
    internal static partial class Program
    {
        private const long FirstRunNow = 1760000000L;
        private const int FirstRunWaveSeconds = 45;
        private const int FirstRunOpeningSeconds = 120;   // wake, recall card, prologue battle, team step
        private const int FirstRunMinutes = 15;
        private const int FirstRunHorizonMinutes = 60;   // walked on past the first session, to find where Fusion opens and the first wall stands

        private static void CheckR83FirstRunWalk(ContentDatabase db)
        {
            Line("");
            Line("R83 FIRST RUN - a new player's first " + FirstRunMinutes + " minutes walked headless (guided flow, then CONTINUE, levels, summons, idle, retries)");

            HeroDef kael = Onboarding.RecallHero(db);
            PlayerProfile p = Onboarding.CreateKeeperProfile(db, FirstRunNow);
            GameSession s = new GameSession(db, p);
            long clock = FirstRunNow;
            Line("  start: gold " + p.Gold + ", shards " + p.Shards + ", heroes " + p.Heroes.Count + ", line " + p.TeamHeroes().Count + " of 5, summon cost " + db.Balance.SummonCost);

            Onboarding.CompleteStep(p, Onboarding.StepWake);
            Onboarding.Recall(s, clock);
            Onboarding.CompleteStep(p, Onboarding.StepPrologue);
            Onboarding.EnsureRecallHeroDeployed(s);
            Onboarding.CompleteStep(p, Onboarding.StepTeam);
            clock += FirstRunOpeningSeconds;
            Line("  after the recall: heroes " + p.Heroes.Count + ", line " + p.TeamHeroes().Count + " of 5 (" + LineNames(p) + ")");

            int seed = 8300;
            StageDef first = Onboarding.StageFor(db, Onboarding.StepWaveResult);
            StageDef second = Onboarding.StageFor(db, Onboarding.StepSecondStage);
            int guidedLosses = 0;
            guidedLosses += FirstRunClear(s, first, ref clock, ref seed);
            Onboarding.CompleteStep(p, Onboarding.StepCampaign);
            Onboarding.CompleteStep(p, Onboarding.StepWaveResult);
            guidedLosses += FirstRunClear(s, second, ref clock, ref seed);
            Onboarding.CompleteStep(p, Onboarding.StepSecondStage);
            long goldAtLevel = p.Gold;
            HeroInstance kh = p.FindHeroByDefId(kael.Id);
            LevelUpResult lv = s.LevelUpHero(kh, 1, clock);
            Onboarding.CompleteStep(p, Onboarding.StepLevelUp);
            clock += 20;
            IdleReport idle = s.ClaimIdle(clock);
            Onboarding.CompleteStep(p, Onboarding.StepIdle);
            int guidedMin = (int)((clock - FirstRunNow) / 60);
            Line("  guided flow done at about minute " + guidedMin + ": " + guidedLosses + " lost battles on the way, level up with " + goldAtLevel
                 + " gold (Kael to " + kh.Level + "), first idle claim paid " + idle.Gold + " gold and " + idle.Shards + " shards after " + idle.Seconds + " s");
            Check(Onboarding.IsComplete(p) && lv.LevelsGained == 1, "FIRST RUN: the guided flow ends complete with one level bought");

            // ---- free play, no guide
            string firstLoss = null, wall = null;
            int wallMinute = -1, summons = 0, levelsBought = 0, consecutive = 0;
            List<string> opened = new List<string>();
            List<string> summoned = new List<string>();
            bool summonJoinedLine = true;
            int capHits = 0;
            long end = FirstRunNow + FirstRunHorizonMinutes * 60;
            string lastStage = null;
            string at15 = null;
            while (clock < end)
            {
                if (at15 == null && clock >= FirstRunNow + FirstRunMinutes * 60)
                    at15 = p.ClearedStageIds.Count + " stages cleared, next " + (s.FirstUnclearedStage != null ? s.FirstUnclearedStage.DisplayCode : "none")
                           + ", " + summons + " summons, line " + p.TeamHeroes().Count + " of 5, levels " + LineLevels(p);
                StageDef stage = s.FirstUnclearedStage;
                if (stage == null) break;
                if (stage.Id != lastStage) { consecutive = 0; lastStage = stage.Id; }
                List<Feature> before = FirstRunOpen(db, p);
                WaveResolution r = s.ResolveWave(stage, seed++ * 7, clock);
                clock += FirstRunWaveSeconds;
                if (r.Refused != WaveRefusal.None) { Line("  refused at " + stage.DisplayCode + ": " + r.Refused); break; }
                if (r.LostBattle > 0)
                {
                    consecutive++;
                    if (firstLoss == null) firstLoss = stage.DisplayCode + " at minute " + (clock - FirstRunNow) / 60;
                    int spent = FirstRunSpend(s, clock, ref summons, summoned, ref summonJoinedLine, ref capHits);
                    levelsBought += spent;
                    if (consecutive >= 3 && spent == 0 && !s.CanSummon)
                    {
                        wall = stage.DisplayCode;
                        wallMinute = (int)((clock - FirstRunNow) / 60);
                        break;
                    }
                    continue;
                }
                if (!r.StageCleared) continue;
                consecutive = 0;
                List<Feature> after = FirstRunOpen(db, p);
                for (int i = 0; i < after.Count; i++)
                    if (!before.Contains(after[i])) opened.Add(after[i] + " at " + stage.DisplayCode + " (minute " + (clock - FirstRunNow) / 60 + ")");
                clock += 15;   // back to the Hub, the chest
                s.ClaimIdle(clock);
                levelsBought += FirstRunSpend(s, clock, ref summons, summoned, ref summonJoinedLine, ref capHits);
                Line("  minute " + (clock - FirstRunNow) / 60 + ": cleared " + stage.DisplayCode + ", gold " + p.Gold + ", shards " + p.Shards
                     + ", line " + p.TeamHeroes().Count + " of 5, levels " + LineLevels(p));
            }
            StageDef next = s.FirstUnclearedStage;
            Line("  at minute " + FirstRunMinutes + ": " + (at15 ?? "the walk ended before it"));
            Line("  after " + (clock - FirstRunNow) / 60 + " minutes: " + p.ClearedStageIds.Count + " stages cleared, next " + (next != null ? next.DisplayCode : "none")
                 + ", " + levelsBought + " levels bought in free play, " + summons + " summons (" + (summoned.Count > 0 ? string.Join(", ", summoned.ToArray()) : "none") + ")");
            Line("  features opened in the walk: " + (opened.Count > 0 ? string.Join("; ", opened.ToArray()) : "none"));
            Line("  first lost battle: " + (firstLoss ?? "none") + "; first wall (three losses in a row with nothing left to buy): "
                 + (wall != null ? wall + " at minute " + wallMinute : "none within " + FirstRunHorizonMinutes + " minutes"));
            Line("  a summoned hero joins the line by itself while it has an empty slot: " + summonJoinedLine + "; level cap met " + capHits + " times");
            Check(p.ClearedStageIds.Count >= 2, "FIRST RUN: the walk clears at least the two guided stages (" + p.ClearedStageIds.Count + ")");
        }

        /// <summary>Resolves waves until the stage is cleared (or twelve tries), returning the lost battles.</summary>
        private static int FirstRunClear(GameSession s, StageDef stage, ref long clock, ref int seed)
        {
            int losses = 0, n = 0;
            while (stage != null && !s.Profile.HasClearedStage(stage.Id) && n++ < 12)
            {
                WaveResolution r = s.ResolveWave(stage, seed++ * 7, clock);
                clock += FirstRunWaveSeconds;
                if (r.LostBattle > 0) losses++;
            }
            return losses;
        }

        /// <summary>What a player with no guide buys on a visit: summons while the shards allow (a new hero put in an empty
        /// slot of the line if the summon did not), then the cheapest affordable level in the line, again and again.</summary>
        private static int FirstRunSpend(GameSession s, long clock, ref int summons, List<string> summoned, ref bool joined, ref int capHits)
        {
            PlayerProfile p = s.Profile;
            int guard = 0;
            while (s.CanSummon && guard++ < 10)
            {
                int lineBefore = p.TeamHeroes().Count;
                SummonOutcome o = s.Summon(9300 + summons, clock);
                if (!o.Success) break;
                summons++;
                summoned.Add((o.Hero != null ? o.Hero.Name + " " + o.Hero.Stars + "*" : "?") + (o.IsNew ? "" : " (copy)"));
                if (o.IsNew && lineBefore < 5 && p.TeamHeroes().Count == lineBefore)
                {
                    joined = false;
                    if (o.Instance != null)
                        for (int slot = 0; slot < p.Team.Length; slot++)
                            if (p.FindHeroByUid(p.Team[slot]) == null) { p.Team[slot] = o.Instance.Uid; break; }
                }
            }
            int bought = 0;
            guard = 0;
            while (guard++ < 200)
            {
                HeroInstance best = null;
                int bestCost = int.MaxValue;
                List<HeroInstance> line = p.TeamHeroes();
                for (int i = 0; i < line.Count; i++)
                {
                    if (line[i].Level >= s.HeroLevelCapOf(line[i])) { capHits++; continue; }
                    int c = s.LevelUpCost(line[i]);
                    if (c < bestCost) { bestCost = c; best = line[i]; }
                }
                if (best == null || p.Gold < bestCost) break;
                if (s.LevelUpHero(best, 1, clock).LevelsGained == 0) break;
                bought++;
            }
            return bought;
        }

        private static List<Feature> FirstRunOpen(ContentDatabase db, PlayerProfile p)
        {
            List<Feature> open = new List<Feature>();
            foreach (Feature f in Enum.GetValues(typeof(Feature)))
                if (FeatureGate.IsUnlocked(db, p, f)) open.Add(f);
            return open;
        }

        private static string LineNames(PlayerProfile p)
        {
            List<string> names = new List<string>();
            foreach (HeroInstance h in p.TeamHeroes()) names.Add(h.Def != null ? h.Def.Name : h.DefId);
            return string.Join(", ", names.ToArray());
        }

        private static string LineLevels(PlayerProfile p)
        {
            List<string> lv = new List<string>();
            foreach (HeroInstance h in p.TeamHeroes()) lv.Add(h.Level.ToString());
            return string.Join("/", lv.ToArray());
        }
    }
}
