using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R65 TALENTS AUDIT: a READING SCRIPT, not a check. Run with --talents-audit [outdir]. It asserts
    /// nothing, changes no content, no engine behaviour and no fingerprint, and the gate never runs it.
    ///
    /// It classifies nothing itself. It measures every authored talent (30 five-star heroes, three
    /// each) against the same hero with nothing picked, PAIRED seed for seed, in three places, and
    /// writes the sums a classifier needs as CSV so the thresholds can move without a re-run:
    ///
    ///   sweep   the hero-sweep arena TALENTS WORTH PICKING reads (one squad, 190,000 HP enemies),
    ///   dark    the talent's own room from DarkTalentRooms where it has one,
    ///   normal  the NORMAL-PLAY reading of the arena matrix (EMBERFALL_MATRIX_NORMAL=both): the
    ///           pinned line and the balance line with the hero in the place of the body that shares
    ///           its role, geared to each stage's recommendedPower, fighting wave n battle n for
    ///           n = 1..12 of every shipped stage with more than one battle. Every other hero fights
    ///           with no talent picked, as a fresh profile does.
    ///
    /// Per arena and talent: the subject's own output (damage, healing, shielding, credited by
    /// source) with and without, the whole player side's output, how often the talent fired, how
    /// many fights it changed, and for every event tally the matrix reads (statuses applied and
    /// gained, shields, heals, turn shifts, deaths, rounds ...) the paired mean change and its
    /// spread. Where a fight is shared across the three talents of one hero the control arm is
    /// fought once, which is the same seed and the same line in every arm.
    ///
    /// Fights run in parallel and the work items are laid out so that no two threads ever share a
    /// GameSession. --talents-audit serial reads the same fights on one thread, and the run says
    /// whether the two agree, for the cases it was asked to read.
    /// </summary>
    internal static partial class Program
    {
        private sealed class AuditObs
        {
            public long Output, TeamOutput;
            public string Hash = "";
            public readonly Dictionary<string, long> Tally = new Dictionary<string, long>();
        }

        private sealed class AuditAcc
        {
            public int N;
            public double SumWithout, SumWith, SumD, SumD2;
            public double SumTeamWithout, SumTeamD, SumTeamD2;
            public long Firings;
            public int Changed;
            public readonly Dictionary<string, double[]> Keys = new Dictionary<string, double[]>();
            public readonly Dictionary<string, double[]> ByStage = new Dictionary<string, double[]>();

            public void Merge(AuditAcc o)
            {
                N += o.N; SumWithout += o.SumWithout; SumWith += o.SumWith; SumD += o.SumD; SumD2 += o.SumD2;
                SumTeamWithout += o.SumTeamWithout; SumTeamD += o.SumTeamD; SumTeamD2 += o.SumTeamD2;
                Firings += o.Firings; Changed += o.Changed;
                foreach (KeyValuePair<string, double[]> kv in o.Keys)
                {
                    double[] mine;
                    if (!Keys.TryGetValue(kv.Key, out mine)) { mine = new double[4]; Keys[kv.Key] = mine; }
                    for (int i = 0; i < 4; i++) mine[i] += kv.Value[i];
                }
                foreach (KeyValuePair<string, double[]> kv in o.ByStage)
                {
                    double[] mine;
                    if (!ByStage.TryGetValue(kv.Key, out mine)) { mine = new double[5]; ByStage[kv.Key] = mine; }
                    for (int i = 0; i < 5; i++) mine[i] += kv.Value[i];
                }
            }
        }

        private static AuditObs AuditRead(BattleResult r, MatrixRule rule, string heroId)
        {
            AuditObs o = new AuditObs();
            if (r == null) { o.Hash = "NULL"; return o; }
            MatrixReading m = MatrixRead(r, rule, MatrixSubjectId(r, heroId));
            o.Hash = m.Hash;
            foreach (KeyValuePair<string, long> kv in m.Tally) o.Tally[kv.Key] = kv.Value;
            o.Output = OutputOf(r, heroId);

            long team = 0, teamDamage = 0, teamHeal = 0, teamShield = 0;
            long statusEnemy = 0, statusAlly = 0, resist = 0, removed = 0, shields = 0, heals = 0;
            long hitsAlly = 0, hitsEnemy = 0, shifts = 0, spreads = 0, swaps = 0, cancels = 0, extra = 0;
            for (int i = 0; i < r.Events.Count; i++)
            {
                BattleEvent e = r.Events[i];
                UnitSnapshot src = e.SourceId >= 0 ? r.FindUnit(e.SourceId) : null;
                UnitSnapshot tgt = e.TargetId >= 0 ? r.FindUnit(e.TargetId) : null;
                bool srcPlayer = src != null && src.IsPlayer;
                switch (e.Type)
                {
                    case BattleEventType.Damage:
                        if (srcPlayer) { team += e.Value; teamDamage += e.Value; hitsAlly++; }
                        else if (src != null) hitsEnemy++;
                        break;
                    case BattleEventType.Heal:
                        if (srcPlayer) { team += e.Value; teamHeal += e.Value; }
                        if (tgt != null && tgt.IsPlayer) heals++;
                        break;
                    case BattleEventType.ShieldGain:
                        if (srcPlayer) { team += e.Value; teamShield += e.Value; }
                        shields++;
                        break;
                    case BattleEventType.StatusApplied:
                        if (tgt != null && tgt.IsPlayer) statusAlly++; else statusEnemy++;
                        break;
                    case BattleEventType.StatusResisted: resist++; break;
                    case BattleEventType.StatusExpired:
                        if (e.SourceId >= 0 && e.SourceId != e.TargetId) removed++;
                        break;
                    case BattleEventType.TurnOrderShift: shifts++; break;
                    case BattleEventType.StatusSpread: spreads++; break;
                    case BattleEventType.PositionSwapped: swaps++; break;
                    case BattleEventType.CastCancelled: cancels++; break;
                    case BattleEventType.ExtraTurn: extra++; break;
                }
            }
            o.TeamOutput = team;
            o.Tally["team.damage"] = teamDamage;
            o.Tally["team.heal"] = teamHeal;
            o.Tally["team.shield"] = teamShield;
            o.Tally["vis.status.enemy"] = statusEnemy;
            o.Tally["vis.status.ally"] = statusAlly;
            o.Tally["vis.resist"] = resist;
            o.Tally["vis.removed"] = removed;
            o.Tally["vis.shield"] = shields;
            o.Tally["vis.heal"] = heals;
            o.Tally["vis.hits.ally"] = hitsAlly;
            o.Tally["vis.hits.enemy"] = hitsEnemy;
            o.Tally["vis.shift"] = shifts;
            o.Tally["vis.spread"] = spreads;
            o.Tally["vis.swap"] = swaps;
            o.Tally["vis.cancel"] = cancels;
            o.Tally["vis.extra"] = extra;
            o.Tally["margin.milli"] = (long)Math.Round((r.PlayerHpRatio - r.EnemyHpRatio) * 1000.0);
            return o;
        }

        private static void AuditAdd(AuditAcc acc, AuditObs without, AuditObs with, string stageKey)
        {
            acc.N++;
            acc.SumWithout += without.Output; acc.SumWith += with.Output;
            double d = with.Output - without.Output;
            acc.SumD += d; acc.SumD2 += d * d;
            acc.SumTeamWithout += without.TeamOutput;
            double td = with.TeamOutput - without.TeamOutput;
            acc.SumTeamD += td; acc.SumTeamD2 += td * td;
            long f;
            with.Tally.TryGetValue("firings", out f);
            acc.Firings += f;
            bool changed = with.Hash != without.Hash;
            if (changed) acc.Changed++;
            if (stageKey != null)
            {
                double[] s;
                if (!acc.ByStage.TryGetValue(stageKey, out s)) { s = new double[5]; acc.ByStage[stageKey] = s; }
                s[1]++;
                if (changed) s[0]++;
                s[2] += d; s[3] += d * d; s[4] += without.Output;
            }

            HashSet<string> seen = new HashSet<string>();
            foreach (string k in with.Tally.Keys) seen.Add(k);
            foreach (string k in without.Tally.Keys) seen.Add(k);
            foreach (string k in seen)
            {
                if (k == "firings" || k == "casts" || k.StartsWith("payments.")) continue;
                long a, b;
                with.Tally.TryGetValue(k, out a);
                without.Tally.TryGetValue(k, out b);
                double[] cell;
                if (!acc.Keys.TryGetValue(k, out cell)) { cell = new double[4]; acc.Keys[k] = cell; }
                cell[0] += a - b;
                cell[1] += (double)(a - b) * (a - b);
                cell[2] += a;
                cell[3] += b;
            }
        }

        private static BattleResult AuditNpFight(GameSession session, StageDef fought, string heroId, int talent, int seed)
        {
            BattleRequest request = session.BuildBattleRequest(fought, seed);
            List<HeroInstance> team = new List<HeroInstance>();
            for (int i = 0; i < request.Team.Count; i++)
            {
                HeroInstance h = request.Team[i];
                if (h == null) { team.Add(null); continue; }
                HeroInstance c = (HeroInstance)_memberwiseClone.Invoke(h, null);
                c.SelectedTalent = 0;
                if (h.Def != null && h.Def.Id == heroId && talent > 0)
                {
                    c.SelectedTalent = talent;
                    c.Ascension = Math.Max(c.Ascension, HeroInstance.TierUnlockingTalent(talent));
                }
                team.Add(c);
            }
            request.Team = team;
            return CombatSimulation.Run(request);
        }

        private static string AuditEnv(string name, string fallback)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        private static string AuditNum(double v)
        {
            return v.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static string AuditCsv(string s)
        {
            if (s == null) return "";
            if (s.IndexOfAny(new char[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private static int RunTalentsAudit(string contentDir, string outDir, string mode)
        {
            Console.OutputEncoding = Encoding.UTF8;
            ContentDatabase live = LoadContent(contentDir);
            if (live == null) return 1;
            Stopwatch clock = Stopwatch.StartNew();

            int sweepSeeds = int.Parse(AuditEnv("EMBERFALL_AUDIT_SWEEP_SEEDS", "200"), CultureInfo.InvariantCulture);
            int darkSeeds = int.Parse(AuditEnv("EMBERFALL_AUDIT_DARK_SEEDS", "40"), CultureInfo.InvariantCulture);
            int npSeeds = int.Parse(AuditEnv("EMBERFALL_AUDIT_NP_SEEDS", "3"), CultureInfo.InvariantCulture);
            string heroFilter = AuditEnv("EMBERFALL_AUDIT_HEROES", "");
            bool serial = mode == "serial";
            if (!serial) serial = AuditEnv("EMBERFALL_AUDIT_SERIAL", "") == "1";
            string only = AuditEnv("EMBERFALL_AUDIT_ARENAS", "sweep,dark,normal");
            if (string.IsNullOrEmpty(outDir)) outDir = Directory.GetCurrentDirectory();
            Directory.CreateDirectory(outDir);

            Line("R65 TALENTS AUDIT (--talents-audit): a reading, not a check");
            Line("sweep seeds " + sweepSeeds + ", dark seeds " + darkSeeds + ", normal-play seeds " + npSeeds
                 + " per (line, stage, wave battle), arenas " + only + ", serial " + serial
                 + ", hero filter '" + heroFilter + "', workers " + Environment.ProcessorCount);

            ContentDatabase arena = BuildHeroSweepArena(live);
            List<HeroDef> fillers = BuildHeroSweepFillers();
            StageDef sweepStage = arena == null ? null : arena.GetStage("sweep_arena");
            if (arena == null || fillers == null || sweepStage == null) { Line("sweep arena not built"); return 1; }

            List<HeroDef> authored = new List<HeroDef>();
            for (int i = 0; i < live.Heroes.Count; i++)
            {
                HeroDef h = live.Heroes[i];
                if (h.Talents.Count == 0) continue;
                if (heroFilter.Length > 0 && ("," + heroFilter + ",").IndexOf("," + h.Id + ",", StringComparison.Ordinal) < 0) continue;
                authored.Add(h);
            }
            authored.Sort(delegate (HeroDef a, HeroDef b) { return string.CompareOrdinal(a.Id, b.Id); });

            List<StageDef> stages = new List<StageDef>();
            for (int i = 0; i < live.AllStages.Count; i++)
                if (live.AllStages[i].TotalBattles > 1) stages.Add(live.AllStages[i]);
            string[][] bases = { PinnedLine, NormalPlayBalanceLine };
            string[] baseNames = { "pinned", "balance" };

            // key: hero|talent|arena  ->  accumulator ; arena for normal play is normal:pinned and normal:balance
            Dictionary<string, AuditAcc> accs = new Dictionary<string, AuditAcc>();
            object gate = new object();
            Func<string, int, string, AuditAcc> accOf = delegate (string hero, int t, string arenaName)
            {
                string key = hero + "|" + t + "|" + arenaName;
                AuditAcc a;
                lock (gate)
                {
                    if (!accs.TryGetValue(key, out a)) { a = new AuditAcc(); accs[key] = a; }
                }
                return a;
            };
            ParallelOptions po = new ParallelOptions();
            po.MaxDegreeOfParallelism = serial ? 1 : Math.Max(1, Environment.ProcessorCount - 2);

            for (int h = 0; h < authored.Count; h++)
            {
                HeroDef hero = authored[h];
                int talents = hero.Talents.Count;
                MatrixRule[] rules = new MatrixRule[talents + 1];
                for (int t = 1; t <= talents; t++)
                {
                    PassiveDef td = hero.TalentAt(t);
                    rules[t] = new MatrixRule { Hero = hero, Kind = MatrixRuleKind.Talent, Index = t,
                                                Id = td == null ? "" : td.Id, Name = hero.Id + " " + RomanOf(t),
                                                Passive = td, Triggered = td != null && td.Trigger != PassiveTrigger.None && td.Effects.Count > 0 };
                }
                Stopwatch hc = Stopwatch.StartNew();

                // ---- sweep arena
                if (only.Contains("sweep"))
                {
                    HeroDef adef = arena.GetHero(hero.Id);
                    if (adef != null)
                    {
                        AuditAcc[] local = new AuditAcc[talents + 1];
                        for (int t = 1; t <= talents; t++) local[t] = new AuditAcc();
                        Parallel.For(1, sweepSeeds + 1, po, delegate (int s)
                        {
                            AuditObs bare = AuditRead(RunSweepBattle(arena, sweepStage, fillers, adef, 0, s), rules[1], hero.Id);
                            for (int t = 1; t <= talents; t++)
                            {
                                AuditObs with = AuditRead(RunSweepBattle(arena, sweepStage, fillers, adef, t, s), rules[t], hero.Id);
                                lock (local[t]) AuditAdd(local[t], bare, with, null);
                            }
                        });
                        for (int t = 1; t <= talents; t++) accOf(hero.Id, t, "sweep").Merge(local[t]);
                    }
                }

                // ---- dark rooms
                if (only.Contains("dark"))
                {
                    for (int t = 1; t <= talents; t++)
                    {
                        TalentRoom room = DarkRoomFor(hero.Id + " " + RomanOf(t));
                        if (room == null) continue;
                        AuditAcc local = new AuditAcc();
                        int tt = t;
                        Parallel.For(0, darkSeeds, po, delegate (int s)
                        {
                            AuditObs a = AuditRead(RunDarkBattle(hero.Id, 0, room, room.Seed + s), rules[tt], hero.Id);
                            AuditObs b = AuditRead(RunDarkBattle(hero.Id, tt, room, room.Seed + s), rules[tt], hero.Id);
                            lock (local) AuditAdd(local, a, b, null);
                        });
                        accOf(hero.Id, t, "dark").Merge(local);
                    }
                }

                // ---- normal play
                if (only.Contains("normal"))
                {
                    for (int l = 0; l < bases.Length; l++)
                    {
                        string how;
                        string[] line = NormalPlayLineFor(live, bases[l], hero, out how);
                        AuditAcc[] local = new AuditAcc[talents + 1];
                        for (int t = 1; t <= talents; t++) local[t] = new AuditAcc();
                        int lineIndex = l;
                        Parallel.For(0, stages.Count, po, delegate (int s)
                        {
                            StageDef st = stages[s];
                            GameSession session = NormalPlaySession(live, st, line);
                            AuditAcc[] item = new AuditAcc[talents + 1];
                            for (int t = 1; t <= talents; t++) item[t] = new AuditAcc();
                            for (int n = 1; n <= 12; n++)
                            {
                                StageDef fought = CampaignWaveGenerator.BuildBattle(st, n, n);
                                for (int seed = 1; seed <= npSeeds; seed++)
                                {
                                    int sd = 9100000 + st.Index * 1000 + n * 53 + seed;
                                    AuditObs bare = AuditRead(AuditNpFight(session, fought, hero.Id, 0, sd), rules[1], hero.Id);
                                    for (int t = 1; t <= talents; t++)
                                    {
                                        AuditObs with = AuditRead(AuditNpFight(session, fought, hero.Id, t, sd), rules[t], hero.Id);
                                        AuditAdd(item[t], bare, with, st.Id);
                                    }
                                }
                            }
                            for (int t = 1; t <= talents; t++) lock (local[t]) local[t].Merge(item[t]);
                        });
                        for (int t = 1; t <= talents; t++) accOf(hero.Id, t, "normal:" + baseNames[lineIndex]).Merge(local[t]);
                        Line("   " + hero.Id + " line " + baseNames[l] + " (" + how + ") done");
                    }
                }
                Line("hero " + (h + 1) + "/" + authored.Count + " " + hero.Id + " " + F(hc.ElapsedMilliseconds / 1000.0, "0.0")
                     + "s (elapsed " + F(clock.ElapsedMilliseconds / 60000.0, "0.0") + " min)");
            }

            WriteAuditFiles(live, authored, accs, outDir, sweepSeeds, darkSeeds, npSeeds, stages.Count);
            Line("talents audit done in " + F(clock.ElapsedMilliseconds / 1000.0, "0.0") + "s");
            return 0;
        }

        private static void WriteAuditFiles(ContentDatabase live, List<HeroDef> authored, Dictionary<string, AuditAcc> accs,
                                            string outDir, int sweepSeeds, int darkSeeds, int npSeeds, int stageCount)
        {
            StringBuilder sum = new StringBuilder();
            sum.AppendLine("hero,slot,arena,n,base_out,with_out,d_out,se_out,base_team,d_team,se_team,firings,changed");
            StringBuilder keys = new StringBuilder();
            keys.AppendLine("hero,slot,arena,key,n,mean_with,mean_without,d,se");
            StringBuilder stagesCsv = new StringBuilder();
            stagesCsv.AppendLine("hero,slot,arena,stage,changed,total,sum_d,sum_d2,sum_base");
            StringBuilder meta = new StringBuilder();
            meta.AppendLine("hero,slot,talent_id,name,trigger,gate,limit,description,changes,room_stage,room_allies");

            for (int h = 0; h < authored.Count; h++)
            {
                HeroDef hero = authored[h];
                for (int t = 1; t <= hero.Talents.Count; t++)
                {
                    PassiveDef td = hero.TalentAt(t);
                    string changes = "";
                    int dropped;
                    try
                    {
                        List<TalentChange> list = TalentMath.Changes(hero, td, out dropped);
                        List<string> parts = new List<string>();
                        for (int c = 0; list != null && c < list.Count; c++)
                        {
                            TalentChange ch = list[c];
                            if (ch.Kind == TalentChangeKind.EffectField || ch.Kind == TalentChangeKind.OwnerField)
                                parts.Add(ch.Kind + " " + ch.AbilityName + "." + ch.Field + " " + AuditNum(ch.From) + "->" + AuditNum(ch.To));
                            else if (ch.Kind == TalentChangeKind.Append)
                                parts.Add("Append to " + ch.AbilityName + ": " + (ch.Appended == null ? "?" : ch.Appended.Kind + (ch.Appended.Status != StatusKind.None ? " " + ch.Appended.Status : "")));
                            else parts.Add("OwnRule " + ch.AbilityName);
                        }
                        changes = string.Join("; ", parts.ToArray());
                    }
                    catch (Exception) { changes = "(unreadable)"; }
                    meta.AppendLine(string.Join(",", new string[] {
                        hero.Id, RomanOf(t), AuditCsv(td == null ? "" : td.Id), AuditCsv(td == null ? "" : td.Name),
                        td == null ? "" : td.Trigger.ToString(), AuditCsv(TalentGate(td)),
                        td == null ? "" : td.Limit.ToString() + (td.OncePerBattle ? "/once-per-battle" : ""),
                        AuditCsv(td == null ? "" : td.Description), AuditCsv(changes),
                        AuditCsv(DarkRoomFor(hero.Id + " " + RomanOf(t)) == null ? "" : DarkRoomFor(hero.Id + " " + RomanOf(t)).Stage),
                        AuditCsv(DarkRoomFor(hero.Id + " " + RomanOf(t)) == null ? "" : DarkRoomFor(hero.Id + " " + RomanOf(t)).Allies) }));

                    string[] arenas = { "sweep", "dark", "normal:pinned", "normal:balance" };
                    for (int a = 0; a < arenas.Length; a++)
                    {
                        AuditAcc acc;
                        if (!accs.TryGetValue(hero.Id + "|" + t + "|" + arenas[a], out acc) || acc.N == 0) continue;
                        double n = acc.N;
                        double mean = acc.SumD / n;
                        double se = n > 1 ? Math.Sqrt(Math.Max(0, acc.SumD2 - n * mean * mean) / (n - 1) / n) : 0;
                        double tmean = acc.SumTeamD / n;
                        double tse = n > 1 ? Math.Sqrt(Math.Max(0, acc.SumTeamD2 - n * tmean * tmean) / (n - 1) / n) : 0;
                        sum.AppendLine(string.Join(",", new string[] { hero.Id, RomanOf(t), arenas[a], acc.N.ToString(CultureInfo.InvariantCulture),
                            AuditNum(acc.SumWithout / n), AuditNum(acc.SumWith / n), AuditNum(mean), AuditNum(se),
                            AuditNum(acc.SumTeamWithout / n), AuditNum(tmean), AuditNum(tse),
                            acc.Firings.ToString(CultureInfo.InvariantCulture), acc.Changed.ToString(CultureInfo.InvariantCulture) }));
                        List<string> names = new List<string>(acc.Keys.Keys);
                        names.Sort(StringComparer.Ordinal);
                        for (int k = 0; k < names.Count; k++)
                        {
                            double[] cell = acc.Keys[names[k]];
                            double km = cell[0] / n;
                            double kse = n > 1 ? Math.Sqrt(Math.Max(0, cell[1] - n * km * km) / (n - 1) / n) : 0;
                            if (cell[0] == 0 && cell[1] == 0) continue;
                            keys.AppendLine(string.Join(",", new string[] { hero.Id, RomanOf(t), arenas[a], AuditCsv(names[k]),
                                acc.N.ToString(CultureInfo.InvariantCulture), AuditNum(cell[2] / n), AuditNum(cell[3] / n), AuditNum(km), AuditNum(kse) }));
                        }
                        foreach (KeyValuePair<string, double[]> kv in acc.ByStage)
                            stagesCsv.AppendLine(string.Join(",", new string[] { hero.Id, RomanOf(t), arenas[a], kv.Key,
                                AuditNum(kv.Value[0]), AuditNum(kv.Value[1]), AuditNum(kv.Value[2]), AuditNum(kv.Value[3]), AuditNum(kv.Value[4]) }));
                    }
                }
            }
            UTF8Encoding utf8 = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(outDir, "raw-summary.csv"), sum.ToString(), utf8);
            File.WriteAllText(Path.Combine(outDir, "raw-keys.csv"), keys.ToString(), utf8);
            File.WriteAllText(Path.Combine(outDir, "raw-stages.csv"), stagesCsv.ToString(), utf8);
            File.WriteAllText(Path.Combine(outDir, "raw-meta.csv"), meta.ToString(), utf8);
            File.WriteAllText(Path.Combine(outDir, "raw-config.txt"),
                "sweep_seeds=" + sweepSeeds + "\ndark_seeds=" + darkSeeds + "\nnp_seeds=" + npSeeds
                + "\nnp_stages=" + stageCount + "\nnp_waves=12\n", utf8);
            Line("wrote raw-summary.csv, raw-keys.csv, raw-stages.csv, raw-meta.csv, raw-config.txt to " + outDir);
        }
    }
}
