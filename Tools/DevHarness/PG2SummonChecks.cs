using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// PG2 (DESIGN-PROGRESSION 2.12): repeat clears and sweeps pay Recollection Stones instead of Wishing Lilies
    /// (SweepStonesSwitch), and the summon cost rises by chapter (SummonCostCurveSwitch). One named check per rule:
    /// the content, both switches off being today's game, what each switch changes on its own, and the screens
    /// reading the session's price rather than the balance field.
    /// </summary>
    internal static partial class Program
    {
        private const long PG2Base = 1760000000L;
        private static readonly int[] PG2Costs = new int[] { 120, 120, 200, 300, 410, 530 };

        private static void CheckPG2Summons(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("PG2 SUMMONS (DESIGN-PROGRESSION 2.12: sweeps pay Stones, summon cost by chapter)");

            bool stonesWas = SweepStonesSwitch.Enabled;
            bool curveWas = SummonCostCurveSwitch.Enabled;
            try
            {
                Check(SweepStonesSwitch.ShippedDefault && SummonCostCurveSwitch.ShippedDefault,
                      "both PG2 switches ship ON; the _OFF defines roll them back");
                CheckPG2Content(db);
                CheckPG2Off(db);
                CheckPG2Stones(db);
                CheckPG2Cost(db);
                CheckPG2Screens(contentDir);
            }
            finally
            {
                SweepStonesSwitch.Enabled = stonesWas;
                SummonCostCurveSwitch.Enabled = curveWas;
            }
        }

        /// <summary>A session that has cleared every stage up to and including the given chapter (0 = none).</summary>
        private static GameSession PG2Session(ContentDatabase db, int clearedChapters)
        {
            PlayerProfile p = GameSession.CreateNewProfile(db, PG2Base);
            for (int i = 0; i < db.AllStages.Count; i++)
                if (db.AllStages[i].ChapterNumber <= clearedChapters) p.ClearedStageIds.Add(db.AllStages[i].Id);
            return new GameSession(db, p);
        }

        private static void CheckPG2Content(ContentDatabase db)
        {
            // Chapter 1 pays 1 because the Labyrinth is shallow there (30 to 45 Stones a day): a committed
            // player's sweeps must stay within 1.5 times what it pays at the same frontier. From chapter 2 it
            // pays 80 a day or more, so 6 a clear stays inside that. LabyrinthStonesStudy measures it.
            int withStones = 0, chapterOne = 0;
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef stage = db.AllStages[i];
                if (stage.ChapterNumber == 1) chapterOne++;
                if (stage.RewardStones == (stage.ChapterNumber == 1 ? 1 : 6)) withStones++;
            }
            Check(withStones == db.AllStages.Count && db.AllStages.Count == 72 && chapterOne == 12,
                  "a repeat clear pays 1 Stone on the 12 stages of chapter 1 and 6 from chapter 2 (" + withStones + " of " + db.AllStages.Count + ")");
            long sweeps = 12L * db.Balance.RepeatFullClearsPerDay;
            long labyrinth = SinkPricing.CodaDay(db.Balance, 0);
            Check(sweeps <= labyrinth * 3 / 2,
                  "12 chapter 1 stages swept every day (" + sweeps + " Stones) stay within 1.5 times a depth 0 Labyrinth day (" + labyrinth + ")");

            List<int> table = db.Balance.SummonCostByChapter;
            bool same = table != null && table.Count == PG2Costs.Length;
            for (int i = 0; same && i < PG2Costs.Length; i++) same = table[i] == PG2Costs[i];
            Check(same, "balance.summonCostByChapter is 120, 120, 200, 300, 410, 530");
            Check(db.Balance.SummonCost == 120, "balance.summonCost stays 120 for the switch-off price (" + db.Balance.SummonCost + ")");
        }

        private static void CheckPG2Off(ContentDatabase db)
        {
            SweepStonesSwitch.Enabled = false;
            SummonCostCurveSwitch.Enabled = false;

            StageDef stage = db.AllStages[0];
            GameSession s = PG2Session(db, 0);
            s.GrantBattleResult(stage, true, PG2Base);
            long lilies = s.Profile.Shards, stones = s.Profile.Coda;
            BattleRewards r = s.GrantBattleResult(stage, true, PG2Base + 1);
            Check(r.Shards == stage.RewardShards && r.Stones == 0 && s.Profile.Shards == lilies + stage.RewardShards
                  && s.Profile.Coda == stones,
                  "off: a repeat clear pays its " + stage.RewardShards + " Lilies and no Stones, as today");

            bool flat = true;
            for (int c = 0; c <= 6; c++) flat &= PG2Session(db, c).SummonCost == 120;
            Check(flat, "off: a summon costs 120 at every chapter, as today");
        }

        private static void CheckPG2Stones(ContentDatabase db)
        {
            SweepStonesSwitch.Enabled = true;
            SummonCostCurveSwitch.Enabled = false;

            StageDef stage = db.AllStages[0];
            GameSession s = PG2Session(db, 0);
            long lilies = s.Profile.Shards, stones = s.Profile.Coda;
            BattleRewards first = s.GrantBattleResult(stage, true, PG2Base);
            Check(first.Shards == stage.RewardShards + stage.FirstClearShards && first.Stones == 0
                  && s.Profile.Coda == stones && s.Profile.Shards >= lilies + first.Shards,
                  "on: a first clear still pays Lilies (" + first.Shards + ") and no Stones");

            lilies = s.Profile.Shards;
            long gold = s.Profile.Gold;
            BattleRewards repeat = s.GrantBattleResult(stage, true, PG2Base + 1);
            Check(repeat.Shards == 0 && s.Profile.Shards == lilies, "on: a repeat clear pays no Lilies");
            Check(repeat.Stones == stage.RewardStones && repeat.Stones > 0 && s.Profile.Coda == stones + repeat.Stones,
                  "on: a repeat clear pays " + stage.RewardStones + " Stones into the Recollection Stone purse");
            Check(repeat.Gold == stage.RewardGold && s.Profile.Gold == gold + stage.RewardGold,
                  "on: a repeat clear's gold is untouched");

            for (int i = 2; i <= s.RepeatFullClearsPerDay; i++) s.GrantBattleResult(stage, true, PG2Base + i);
            lilies = s.Profile.Shards;
            stones = s.Profile.Coda;
            BattleRewards capped = s.GrantBattleResult(stage, true, PG2Base + 100);
            Check(capped.RepeatCapped && capped.Stones == 0 && capped.Shards == 0
                  && s.Profile.Coda == stones && s.Profile.Shards == lilies,
                  "on: a clear past the daily repeat cap pays neither Stones nor Lilies");

            BattleRewards lost = s.GrantBattleResult(stage, false, PG2Base + 101);
            Check(lost.Stones == 0 && s.Profile.Coda == stones, "on: a loss pays no Stones");

            // A sweep goes through the same grant. The team is levelled so the sweep wins.
            GameSession sweeper = PG2Session(db, 1);
            for (int i = 0; i < sweeper.Profile.Heroes.Count; i++) sweeper.Profile.Heroes[i].Level = 60;
            lilies = sweeper.Profile.Shards;
            stones = sweeper.Profile.Coda;
            BattleRewards swept = sweeper.SweepClearedStage(stage, 7, PG2Base);
            Check(swept.Victory && swept.Shards == 0 && swept.Stones == stage.RewardStones
                  && sweeper.Profile.Shards == lilies && sweeper.Profile.Coda == stones + stage.RewardStones,
                  "on: a sweep pays Stones and no Lilies");

            StageDef battle = CampaignWaveGenerator.BuildBattle(stage, 1, 1);
            Check(battle != null && battle.RewardStones == stage.RewardStones,
                  "a wave-expanded battle keeps the stage's Stones");
        }

        private static void CheckPG2Cost(ContentDatabase db)
        {
            SweepStonesSwitch.Enabled = false;
            SummonCostCurveSwitch.Enabled = true;

            Check(PG2Session(db, 0).SummonCost == 120, "on: with nothing cleared a summon costs the chapter 1 price");
            bool priced = true;
            string seen = "";
            for (int c = 1; c <= 6; c++)
            {
                int cost = PG2Session(db, c).SummonCost;
                seen += (c > 1 ? ", " : "") + cost;
                priced &= cost == PG2Costs[c - 1];
            }
            Check(priced, "on: the price follows the chapter of the furthest cleared stage (" + seen + ")");
            Check(db.Balance.SummonCostForChapter(9) == 530, "on: a chapter past the table pays its last price");

            GameSession s = PG2Session(db, 6);
            s.Profile.Shards = 529;
            s.Profile.Sealed.Shards = 0;
            Check(!s.CanSummon && !s.Summon(11, PG2Base).Success && s.Profile.Shards == 529,
                  "on: 529 Lilies do not buy a chapter 6 summon");

            s.Profile.Shards = 530;
            s.Profile.Sealed.Shards = 1;
            SummonOutcome refused = s.Summon(11, PG2Base);
            Check(!refused.Success && refused.Message == "Sealed Lilies never enter a summon." && s.Profile.Shards == 530,
                  "on: Sealed Lilies still never enter a summon at the new price");

            s.Profile.Sealed.Shards = 0;
            SummonOutcome paid = s.Summon(11, PG2Base);
            Check(paid.Success && paid.CostPaid == 530, "on: a chapter 6 summon charges 530 (" + paid.CostPaid + ")");

            GameSession late = PG2Session(db, 6);
            double curve = StoreOffers.DaysPerFiveStarPull(late);
            SummonCostCurveSwitch.Enabled = false;
            double flat = StoreOffers.DaysPerFiveStarPull(late);
            Check(flat > 0.0 && Math.Abs(curve / flat - 530.0 / 120.0) < 0.001,
                  "the Store's days per 5-star follows the price (" + Fmt((float)flat) + " off, " + Fmt((float)curve) + " on)");

            SummonCostCurveSwitch.Enabled = true;
            StageDef stage = db.AllStages[0];
            GameSession r = PG2Session(db, 0);
            r.GrantBattleResult(stage, true, PG2Base);
            BattleRewards repeat = r.GrantBattleResult(stage, true, PG2Base + 1);
            Check(repeat.Shards == stage.RewardShards && repeat.Stones == 0,
                  "the cost switch alone changes no reward");
        }

        private static void CheckPG2Screens(string contentDir)
        {
            string scripts = Path.GetFullPath(Path.Combine(contentDir, Path.Combine("..", Path.Combine("..", "Scripts"))));
            string summon = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", Path.Combine("Screens", "SummonScreen.cs"))));
            Check(summon.IndexOf("Balance.SummonCost", StringComparison.Ordinal) < 0 && summon.IndexOf("Session.SummonCost", StringComparison.Ordinal) >= 0,
                  "the Wishing Well shows the session's price, not the flat balance field");

            string[] files = new string[] { "BattleScreen.cs", "WaveResultScreen.cs" };
            for (int i = 0; i < files.Length; i++)
            {
                string text = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", Path.Combine("Screens", files[i]))));
                Check(text.IndexOf("rewards.Stones", StringComparison.Ordinal) >= 0, files[i] + " shows the Stones a clear paid");
            }
            string flow = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", "CampaignFlow.cs")));
            Check(flow.IndexOf("rewards.Stones", StringComparison.Ordinal) >= 0, "the sweep toast names the Stones it paid");
        }
    }
}
