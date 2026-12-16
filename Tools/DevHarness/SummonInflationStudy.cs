using System;
using System.Collections.Generic;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// SUMMON INFLATION, a report and nothing else (R17 task 7). A summon costs balance.json's
    /// summonCost (120) at every stage while the Shards a day grow with the frontier, so a summon gets
    /// cheaper in hours of play and a 5-star gets more common. This prints the Shards a day at each
    /// chapter's last stage, the summons and days per random 5-star that buys, and the two options the
    /// report proposes: a summon cost that scales by chapter, or shard income that flattens.
    ///
    /// It changes nothing and asserts nothing; run it with --check SummonInflationStudy. The income is
    /// the one IDEAS-ECONOMY-PACKS section 1 uses (idle collected twice a day, so 20 of the 10 hour
    /// cap's hours), with a second column that adds a committed player's repeat clears (the 12
    /// highest stages, 3 sweeps each, at each stage's own RewardShards).
    /// </summary>
    internal static partial class Program
    {
        private static void SummonInflationStudy(ContentDatabase db)
        {
            Line("SUMMON INFLATION (report only: Shards a day against a summon that costs " + db.Balance.SummonCost + " at every stage)");
            float w5 = db.Balance.SummonWeight5;
            float total = db.Balance.SummonWeight1 + db.Balance.SummonWeight2 + db.Balance.SummonWeight3 + db.Balance.SummonWeight4 + db.Balance.SummonWeight5;
            double p5 = total > 0f ? w5 / total : 0.0;
            Line("  A pull is a 5-star with probability " + Fmt((float)(p5 * 100.0)) + "% (summonWeight5 over the weights), the first "
                 + GameSession.PityGuaranteedSummons + " pulls of an account aside. Idle is collected twice a day (20 hours).");
            string[] frontiers = { "1-12", "2-12", "3-12", "4-12", "5-12", "6-12" };
            int cost = db.Balance.SummonCost;

            double anchorIdle = 0.0, anchorWithSweeps = 0.0;
            StageDef anchor = RelicStageByCode(db, "2-12");
            if (anchor != null)
            {
                anchorIdle = anchor.IdleShardsPerHour * 20.0;
                anchorWithSweeps = anchorIdle + SweepShards(db, anchor.GlobalIndex);
            }

            Line("");
            Line("  SWITCHES OFF (before PG2: cost " + cost + " everywhere, a sweep pays Lilies)");
            Line("  frontier  idleSh/h  idleSh/day  +sweeps/day  summons/day  daysPer5star  (with sweeps: summons/day  daysPer5star)");
            for (int f = 0; f < frontiers.Length; f++)
            {
                StageDef s = RelicStageByCode(db, frontiers[f]);
                if (s == null) continue;
                double idle = s.IdleShardsPerHour * 20.0;
                double sweeps = SweepShards(db, s.GlobalIndex);
                double summons = idle / cost, summonsAll = (idle + sweeps) / cost;
                Line("  " + frontiers[f].PadRight(8) + s.IdleShardsPerHour.ToString().PadLeft(8) + Fmt((float)idle).PadLeft(12) + Fmt((float)sweeps).PadLeft(13)
                     + Fmt((float)summons).PadLeft(13) + Fmt((float)(1.0 / (summons * p5))).PadLeft(14)
                     + Fmt((float)summonsAll).PadLeft(22) + Fmt((float)(1.0 / (summonsAll * p5))).PadLeft(15));
            }
            StageDef first = RelicStageByCode(db, "1-12"), last = RelicStageByCode(db, "6-12");
            if (first != null && last != null)
                Line("  Idle Shards a day grow x" + Fmt((float)(last.IdleShardsPerHour / (double)first.IdleShardsPerHour)) + " from 1-12 to 6-12 and a summon stays " + cost + ".");

            if (anchor == null || anchorIdle <= 0.0) return;
            double anchorSummons = anchorIdle / cost;
            Line("");
            Line("  OPTION A: the summon cost scales by chapter, holding the 2-12 pace (" + Fmt((float)anchorSummons) + " summons a day, "
                 + Fmt((float)(1.0 / (anchorSummons * p5))) + " days per 5-star)");
            Line("  frontier  cost  summons/day  daysPer5star  cost vs 2-12   (committed basis, same pace: cost  xToday)");
            for (int f = 0; f < frontiers.Length; f++)
            {
                StageDef s = RelicStageByCode(db, frontiers[f]);
                if (s == null) continue;
                double idle = s.IdleShardsPerHour * 20.0;
                int scaled = (int)(Math.Round(idle / anchorSummons / 10.0) * 10.0);
                if (f <= 1) scaled = cost;
                double summons = idle / scaled;
                double committedCost = f <= 0 ? cost : Math.Round((idle + SweepShards(db, s.GlobalIndex)) / anchorSummons / 10.0) * 10.0;
                Line("  " + frontiers[f].PadRight(8) + scaled.ToString().PadLeft(5) + Fmt((float)summons).PadLeft(13)
                     + Fmt((float)(1.0 / (summons * p5))).PadLeft(14) + ("x" + Fmt((float)(scaled / (double)cost))).PadLeft(14)
                     + Fmt((float)committedCost).PadLeft(30) + ("x" + Fmt((float)(committedCost / cost))).PadLeft(9));
            }

            Line("");
            Line("  OPTION B: shard income flattens, the cost stays " + cost + " (idleShardsPerHour in campaign.json, a hashed file)");
            Line("  frontier  idleSh/h now  idleSh/h needed  summons/day  daysPer5star  share of today   (committed basis: share of idle+sweep Shards that may stay)");
            for (int f = 0; f < frontiers.Length; f++)
            {
                StageDef s = RelicStageByCode(db, frontiers[f]);
                if (s == null) continue;
                double needed = f <= 1 ? s.IdleShardsPerHour : anchorIdle / 20.0;
                double summons = needed * 20.0 / cost;
                Line("  " + frontiers[f].PadRight(8) + s.IdleShardsPerHour.ToString().PadLeft(12) + Fmt((float)needed).PadLeft(17)
                     + Fmt((float)summons).PadLeft(13) + Fmt((float)(1.0 / (summons * p5))).PadLeft(14)
                     + (Fmt((float)(100.0 * needed / s.IdleShardsPerHour)) + "%").PadLeft(16)
                     + (Fmt((float)(100.0 * (anchorSummons * cost) / (s.IdleShardsPerHour * 20.0 + SweepShards(db, s.GlobalIndex)))) + "%").PadLeft(40));
            }
            Line("");
            SummonInflationPg2(db, p5, frontiers);
        }

        /// <summary>PG2's two switches forced on (the shipped state): the price is the game's own (GameSession.SummonCost with the
        /// chapter cleared) and a sweep pays Stones, so repeat clears add no Lilies.</summary>
        private static void SummonInflationPg2(ContentDatabase db, double p5, string[] frontiers)
        {
            bool stonesWas = SweepStonesSwitch.Enabled, curveWas = SummonCostCurveSwitch.Enabled;
            SweepStonesSwitch.Enabled = true;
            SummonCostCurveSwitch.Enabled = true;
            Line("  WITH PG2's SWITCHES ON (price by chapter; repeat clears pay Stones, so a sweeper's Lilies are the idle player's)");
            Line("  frontier  cost  idleSh/day  daysPer5star  sweeper's Stones/day");
            double worst = 0.0;
            for (int f = 0; f < frontiers.Length; f++)
            {
                StageDef s = RelicStageByCode(db, frontiers[f]);
                if (s == null) continue;
                int cost = PG2Session(db, s.ChapterNumber).SummonCost;
                double idle = s.IdleShardsPerHour * 20.0;
                double days = 1.0 / (idle / cost * p5);
                worst = Math.Max(worst, days);
                double stones = 0.0;
                for (int i = s.GlobalIndex, taken = 0; i >= 0 && taken < CommittedSweeps; i--, taken++)
                    stones += db.AllStages[i].RewardStones * (double)db.Balance.RepeatFullClearsPerDay;
                Line("  " + frontiers[f].PadRight(8) + cost.ToString().PadLeft(6) + Fmt((float)idle).PadLeft(12)
                     + days.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).PadLeft(14) + Fmt((float)stones).PadLeft(22));
            }
            Line("  Slowest chapter end: " + worst.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                 + " days per random 5-star (PG2 asks for 2.56 to 2.84 from 2-12 on; 1-12 is unchanged by design).");
            Line("");
            SweepStonesSwitch.Enabled = stonesWas;
            SummonCostCurveSwitch.Enabled = curveWas;
        }

        /// <summary>LABYRINTH DEPTH BY CAMPAIGN FRONTIER, a report: at every stage a committed player reaches, what the
        /// Labyrinth pays them a day against what their sweeps pay. The player is the feel study's ENGAGED one under today's
        /// rules (variant A). After each cleared stage the team is read, never changed: floor after floor is fought, from
        /// the last one won, until one is lost as many times as a full bank has attempts. A day of Labyrinth Stones is the
        /// game's own SinkPricing.CodaDay at that depth. Run it with --check LabyrinthStonesStudy.</summary>
        private static void LabyrinthStonesStudy(ContentDatabase db)
        {
            const int Seeds = 3, FloorCap = 300;
            _walkStoreDb = db;
            int modeWas = _walkLoopMode;
            _walkLoopMode = 2;
            FeelArch engaged = Array.Find(FeelArchetypes(), a => a.Name == "ENGAGED");
            FeelVariant today = Array.Find(FeelVariants(), v => v.Key == "A");
            int tries = SinkPricing.AttemptsPerDay(db.Balance.RecitalEchoesMax, db.Balance.RecitalEchoesRechargeHours);
            Line("LABYRINTH DEPTH BY FRONTIER (ENGAGED, variant A, " + Seeds + " seeds, " + tries + " tries a floor)");
            Line("  seed  frontier  depth  labyrinth/day  sweeps/day   ratio");
            double worst = 0.0;
            string worstAt = "";
            int over = 0;
            try
            {
                for (int k = 0; k < Seeds; k++)
                {
                    int seed = k, depth = 0;
                    _feelStageCleared = delegate(GameSession s, int cleared)
                    {
                        for (int floor = depth + 1; floor <= FloorCap; floor++)
                        {
                            bool won = false;
                            for (int t = 0; t < tries && !won; t++)
                                won = CombatSimulation.Run(s.BuildBattleRequest(s.BuildRecitalStage(floor), floor * 31 + t + seed * 1009)).Victory;
                            if (!won) break;
                            depth = floor;
                        }
                        long day = SinkPricing.CodaDay(db.Balance, depth);
                        // The sweeper takes the 12 best-paying stages they have cleared.
                        List<int> paid = new List<int>();
                        for (int i = 0; i < cleared; i++) paid.Add(db.AllStages[i].RewardStones);
                        paid.Sort();
                        paid.Reverse();
                        long sweeps = 0;
                        for (int i = 0; i < paid.Count && i < CommittedSweeps; i++)
                            sweeps += paid[i] * (long)db.Balance.RepeatFullClearsPerDay;
                        double ratio = sweeps / (double)day;
                        if (ratio > 1.5) over++;
                        if (ratio > worst) { worst = ratio; worstAt = db.AllStages[cleared - 1].DisplayCode + " seed " + seed; }
                        if (cleared <= 24 || cleared % 6 == 0)
                            Line("  " + seed.ToString().PadLeft(4) + db.AllStages[cleared - 1].DisplayCode.PadLeft(10) + depth.ToString().PadLeft(7)
                                 + day.ToString().PadLeft(15) + sweeps.ToString().PadLeft(12) + ratio.ToString("0.00").PadLeft(8));
                    };
                    FeelWalk(db, engaged, today, WalkSeed(k));
                }
            }
            finally
            {
                _feelStageCleared = null;
                _walkLoopMode = modeWas;
            }
            Line("  worst sweeps over Labyrinth " + worst.ToString("0.00") + " at " + worstAt + "; frontiers over 1.5: " + over);
        }

        /// <summary>Shards a day from a committed player's repeat clears: the 12 highest stages up to the
        /// frontier, as many sweeps as the repeat cap pays, at each stage's own RewardShards.</summary>
        private static double SweepShards(ContentDatabase db, int frontierIndex)
        {
            double total = 0.0;
            int taken = 0;
            for (int i = frontierIndex; i >= 0 && taken < CommittedSweeps; i--, taken++)
                total += db.AllStages[i].RewardShards * (double)db.Balance.RepeatFullClearsPerDay;
            return total;
        }
    }
}
