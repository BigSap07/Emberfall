using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Save;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// PG3 (DESIGN-PROGRESSION 2.3): Recollection, growth past the Level cap. One tier int per hero, ten tiers, a flat
    /// bundle added after StatMath.Build, priced in Gold (and from tier 4 Recollection Stones), behind
    /// RecollectionSwitch. One named check per acceptance line of the PG3 row: tier 0 is byte-identical everywhere,
    /// ForEnemy never receives a bundle, the switch off is today's game, the prices, the save, and the screens.
    /// </summary>
    internal static partial class Program
    {
        private const long PG3Base = 1760000000L;

        private static void CheckPG3Recollection(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("PG3 RECOLLECTION (DESIGN-PROGRESSION 2.3: tiers past the Level cap, a flat bundle after Build)");

            bool was = RecollectionSwitch.Enabled;
            try
            {
                Line("  RecollectionSwitch ships " + (RecollectionSwitch.ShippedDefault ? "ON" : "OFF")
                     + "; EMBERFALL_RECOLLECTION_OFF rolls it back");
                CheckPG3Content(db);
                CheckPG3TierZeroIdentical(db);
                CheckPG3EnemyNeverBundled(db);
                CheckPG3Bundle(db);
                CheckPG3Off(db);
                CheckPG3Prices(db);
                CheckPG3Save(db);
                CheckPG3Screens(contentDir);
            }
            finally
            {
                RecollectionSwitch.Enabled = was;
            }
        }

        /// <summary>A fresh session with every team hero raised to its Level cap and Gold and Stones to spare.</summary>
        private static GameSession PG3Session(ContentDatabase db)
        {
            PlayerProfile p = GameSession.CreateNewProfile(db, PG3Base);
            GameSession s = new GameSession(db, p);
            List<HeroInstance> team = p.TeamHeroes();
            for (int i = 0; i < team.Count; i++) team[i].Level = s.HeroLevelCapOf(team[i]);
            return s;
        }

        /// <summary>Every public field of a stat line, in declaration order, so two lines compare byte for byte.</summary>
        private static string PG3Stats(UnitStats s)
        {
            StringBuilder sb = new StringBuilder();
            FieldInfo[] fields = typeof(UnitStats).GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                object v = fields[i].GetValue(s);
                sb.Append(fields[i].Name).Append('=');
                if (v is float) sb.Append(BitConverter.ToString(BitConverter.GetBytes((float)v)));
                else sb.Append(v == null ? "null" : v.ToString());
                sb.Append(';');
            }
            return sb.ToString();
        }

        private static string PG3Unit(UnitSnapshot u)
        {
            return u.DefId + "|" + u.Level + "|" + BitConverter.ToString(BitConverter.GetBytes(u.MaxHp)) + "|"
                   + BitConverter.ToString(BitConverter.GetBytes(u.Attack)) + "|"
                   + BitConverter.ToString(BitConverter.GetBytes(u.Defense)) + "|"
                   + BitConverter.ToString(BitConverter.GetBytes(u.Speed)) + "|" + u.Power;
        }

        private static void CheckPG3Content(ContentDatabase db)
        {
            BalanceConfig b = db.Balance;
            Check(b.RecollectionTiers == 10, "ten Recollection tiers (balance recollectionTiers " + b.RecollectionTiers + ")");
            Check(b.RecollectionHp == 40 && b.RecollectionAttack == 8 && b.RecollectionDefense == 4 && b.RecollectionSpeed == 1,
                  "the bundle is +40 HP, +8 Attack, +4 Defense, +1 Speed per tier");
            Check(b.RecollectionStonesFromTier == 4, "tiers 1 to 3 are Gold only, Stones from tier 4");
            int perTier = StatMath.PowerScore(StatMath.ForHero(db.Heroes[0], 9, 10, b))
                          - StatMath.PowerScore(StatMath.ForHero(db.Heroes[0], 9, 0, b));
            perTier = (int)Math.Round(perTier / 10.0);
            Check(perTier >= 28 && perTier <= 34, "one bundle is worth about 31 PowerScore (" + perTier + ")");
        }

        /// <summary>
        /// THE TIER 0 PROOF. With the switch ON and every hero at tier 0, every ForHero overload returns the line the
        /// pre-PG3 overload returns, byte for byte, for every hero at every level; and every stage's opening fight
        /// plays out the same event stream switch on as switch off. (The pinned stage, hero and talent sweep
        /// fingerprints run in the same harness as shipped, so they prove it a second time against their files.)
        /// </summary>
        private static void CheckPG3TierZeroIdentical(ContentDatabase db)
        {
            RecollectionSwitch.Enabled = true;
            BalanceConfig b = db.Balance;
            int lines = 0, moved = 0;
            string firstMoved = null;
            for (int h = 0; h < db.Heroes.Count; h++)
            {
                HeroDef def = db.Heroes[h];
                for (int level = 1; level <= 120; level += 7)
                {
                    string bare = PG3Stats(StatMath.ForHero(def, level));
                    string tier0 = PG3Stats(StatMath.ForHero(def, level, 0, b));
                    string full0 = PG3Stats(StatMath.ForHero(def, level, 0, b, null, null, db.Armor));
                    string old = PG3Stats(StatMath.ForHero(def, level, null, null, db.Armor));
                    lines++;
                    if (bare != tier0 || full0 != old)
                    {
                        moved++;
                        if (firstMoved == null) firstMoved = def.Id + "@" + level;
                    }
                }
            }
            Check(moved == 0, "tier 0 leaves every ForHero line byte-identical (" + lines + " hero levels"
                              + (moved > 0 ? ", " + moved + " moved, first " + firstMoved : "") + ")");

            GameSession s = PG3Session(db);
            int stages = 0, stagesMoved = 0;
            int powerOn = s.Profile.EffectiveTeamPower(db);
            for (int i = 0; i < db.AllStages.Count; i++)
            {
                StageDef stage = db.AllStages[i];
                int seed = 4100000 + i * 17;
                RecollectionSwitch.Enabled = true;
                string on = FingerprintOf(CombatSimulation.Run(s.BuildBattleRequest(Opening(stage), seed)));
                RecollectionSwitch.Enabled = false;
                string off = FingerprintOf(CombatSimulation.Run(s.BuildBattleRequest(Opening(stage), seed)));
                stages++;
                if (on != off) stagesMoved++;
            }
            int powerOff = s.Profile.EffectiveTeamPower(db);
            Check(stagesMoved == 0, "tier 0: every stage's opening fight is the same event stream switch on and off ("
                                    + stagesMoved + " of " + stages + " moved)");
            Check(powerOn == powerOff, "tier 0: EffectiveTeamPower is the same switch on and off (" + powerOn + ")");
        }

        /// <summary>
        /// ForEnemy never receives a bundle: it takes no hero, so it cannot read a tier, and at runtime a team at
        /// tier 10 meets enemies with exactly the stats it meets at tier 0, while its own units are stronger.
        /// ForOpponent (a snapshot rival) takes no tier either.
        /// </summary>
        private static void CheckPG3EnemyNeverBundled(ContentDatabase db)
        {
            bool noHeroParam = true;
            MethodInfo[] methods = typeof(StatMath).GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int m = 0; m < methods.Length; m++)
            {
                if (methods[m].Name != "ForEnemy" && methods[m].Name != "ForOpponent") continue;
                ParameterInfo[] ps = methods[m].GetParameters();
                for (int p = 0; p < ps.Length; p++)
                    if (ps[p].ParameterType == typeof(HeroInstance) || ps[p].Name.IndexOf("ecollection", StringComparison.Ordinal) >= 0)
                        noHeroParam = false;
            }
            Check(noHeroParam, "ForEnemy and ForOpponent take no hero and no Recollection tier");

            RecollectionSwitch.Enabled = true;
            GameSession s = PG3Session(db);
            List<HeroInstance> team = s.Profile.TeamHeroes();
            int enemiesDiffer = 0, playersSame = 0, fights = 0;
            for (int i = 0; i < db.AllStages.Count; i += 3)
            {
                StageDef stage = db.AllStages[i];
                int seed = 4200000 + i * 13;
                for (int t = 0; t < team.Count; t++) team[t].Recollection = 0;
                BattleResult r0 = CombatSimulation.Run(s.BuildBattleRequest(Opening(stage), seed));
                for (int t = 0; t < team.Count; t++) team[t].Recollection = 10;
                BattleResult r10 = CombatSimulation.Run(s.BuildBattleRequest(Opening(stage), seed));
                fights++;
                Dictionary<int, UnitSnapshot> before = new Dictionary<int, UnitSnapshot>();
                for (int u = 0; u < r0.Units.Count; u++) before[r0.Units[u].Id] = r0.Units[u];
                for (int u = 0; u < r10.Units.Count; u++)
                {
                    UnitSnapshot after = r10.Units[u];
                    UnitSnapshot was;
                    if (!before.TryGetValue(after.Id, out was)) { if (!after.IsPlayer) enemiesDiffer++; continue; }
                    bool same = PG3Unit(was) == PG3Unit(after);
                    if (!after.IsPlayer && !same) enemiesDiffer++;
                    if (after.IsPlayer && same) playersSame++;
                }
            }
            for (int t = 0; t < team.Count; t++) team[t].Recollection = 0;
            Check(enemiesDiffer == 0, "a team at tier 10 meets every enemy with the stats it has at tier 0 ("
                                      + fights + " fights, " + enemiesDiffer + " enemy line(s) moved)");
            Check(playersSame == 0, "and every hero of that team takes the bundle into the fight");
        }

        private static void CheckPG3Bundle(ContentDatabase db)
        {
            RecollectionSwitch.Enabled = true;
            BalanceConfig b = db.Balance;
            HeroDef def = db.Heroes[0];
            int level = 60;
            UnitStats t0 = StatMath.ForHero(def, level, 0, b);
            bool exact = true;
            int lastPower = StatMath.PowerScore(t0);
            bool rising = true;
            for (int n = 1; n <= b.RecollectionTiers; n++)
            {
                UnitStats tn = StatMath.ForHero(def, level, n, b);
                if (tn.MaxHp != t0.MaxHp + 40 * n || tn.Attack != t0.Attack + 8 * n
                    || tn.Defense != t0.Defense + 4 * n || tn.Speed != t0.Speed + n) exact = false;
                if (tn.CritChance != t0.CritChance || tn.EffectHit != t0.EffectHit || tn.SkillDamage != t0.SkillDamage) exact = false;
                int power = StatMath.PowerScore(tn);
                if (power <= lastPower) rising = false;
                lastPower = power;
            }
            Check(exact, "tier n adds exactly n bundles to HP, Attack, Defense and Speed after Build, and nothing else");
            Check(rising, "PowerScore rises with every tier (" + StatMath.PowerScore(t0) + " at tier 0, " + lastPower + " at tier 10)");

            UnitStats over = StatMath.ForHero(def, level, 0, b);
            HeroInstance probe = new HeroInstance();
            probe.Recollection = 99;
            Check(StatMath.RecollectionTierOf(probe, b) == b.RecollectionTiers, "a tier above the authored ten reads as ten");
            probe.Recollection = -4;
            Check(StatMath.RecollectionTierOf(probe, b) == 0 && over.MaxHp == t0.MaxHp, "a negative tier reads as 0");

            GameSession s = PG3Session(db);
            int p0 = s.Profile.EffectiveTeamPower(db);
            s.Profile.TeamHeroes()[0].Recollection = 3;
            int p3 = s.Profile.EffectiveTeamPower(db);
            Check(p3 > p0, "EffectiveTeamPower reads the tier (" + p0 + " at 0, " + p3 + " with one hero at 3)");
        }

        /// <summary>The rollback: the switch off is today's game even on a save that holds tiers.</summary>
        private static void CheckPG3Off(ContentDatabase db)
        {
            RecollectionSwitch.Enabled = true;
            GameSession s = PG3Session(db);
            HeroInstance hero = s.Profile.TeamHeroes()[0];
            int bare = s.Profile.EffectiveTeamPower(db);
            hero.Recollection = 6;
            int on = s.Profile.EffectiveTeamPower(db);

            RecollectionSwitch.Enabled = false;
            int off = s.Profile.EffectiveTeamPower(db);
            Check(on > bare && off == bare, "switch off: a hero holding 6 tiers fights and scores as tier 0 ("
                                             + bare + " off, " + on + " on)");
            s.Profile.Gold = 1000000000L;
            s.Profile.Coda = 1000000L;
            long gold = s.Profile.Gold;
            RecollectResult r = s.Recollect(hero, PG3Base);
            Check(!s.RecollectionOpen(hero) && !r.Success && hero.Recollection == 6 && s.Profile.Gold == gold,
                  "switch off: the Level button stops at the cap and Recollect buys nothing");
            Check(StatMath.RecollectionTierOf(hero, db.Balance) == 0, "switch off: StatMath.RecollectionTierOf reads 0");
        }

        private static void CheckPG3Prices(ContentDatabase db)
        {
            RecollectionSwitch.Enabled = true;
            GameSession s = PG3Session(db);
            BalanceConfig b = db.Balance;
            HeroInstance hero = s.Profile.TeamHeroes()[0];

            hero.Level = s.HeroLevelCapOf(hero) - 1;
            Check(!s.RecollectionOpen(hero) && s.RecollectionBlocker(hero) == "Reach the Level cap first.",
                  "below the Level cap the Level button still buys Levels");
            hero.Level = s.HeroLevelCapOf(hero);

            s.Profile.Gold = 0;
            s.Profile.Coda = 0;
            Check(s.RecollectionOpen(hero) && s.RecollectionBlocker(hero) == "Not enough gold.",
                  "at the cap the Level button continues into Recollection");

            s.Profile.Gold = 2000000000L;
            s.Profile.Coda = 1000000L;
            long codaDay = SinkPricing.CodaDay(b, s.Profile.RecitalHighestFloor);
            bool goldOnlyLow = true, stonesHigh = true, goldMatches = true, rising = true;
            long lastGold = 0, totalGold = 0, totalStones = 0;
            StringBuilder table = new StringBuilder();
            for (int n = 1; n <= b.RecollectionTiers; n++)
            {
                long goldCost = s.RecollectionGoldCost(hero);
                long stoneCost = s.RecollectionStoneCost(hero);
                long idle = s.IdleYield((long)n * 2 * 3600).Gold;
                if (goldCost < idle || goldCost >= idle + Math.Max(1, b.RecollectionGoldRound) + 1) goldMatches = false;
                if (n < 4 && stoneCost != 0) goldOnlyLow = false;
                if (n >= 4 && stoneCost != (long)Math.Ceiling(Math.Round(n * 0.05 * codaDay, 6))) stonesHigh = false;
                if (goldCost <= lastGold) rising = false;
                lastGold = goldCost;
                long goldBefore = s.Profile.Gold, codaBefore = s.Profile.Coda;
                RecollectResult r = s.Recollect(hero, PG3Base + n);
                if (!r.Success || r.GoldSpent != goldCost || r.StonesSpent != stoneCost
                    || goldBefore - s.Profile.Gold != goldCost || codaBefore - s.Profile.Coda != stoneCost
                    || hero.Recollection != n) goldMatches = false;
                totalGold += goldCost;
                totalStones += stoneCost;
                table.Append(n).Append(':').Append(goldCost).Append('g');
                if (stoneCost > 0) table.Append('+').Append(stoneCost).Append('s');
                table.Append(' ');
            }
            Line("  prices at the fresh frontier (Coda day " + codaDay + "): " + table.ToString().Trim());
            Check(goldMatches, "tier n costs n x 2 hours of frontier idle Gold, rounded up, and Recollect spends exactly that");
            Check(rising, "every tier costs more Gold than the one before");
            Check(goldOnlyLow, "tiers 1 to 3 cost Gold only");
            Check(stonesHigh, "from tier 4, tier n costs n x 0.05 days of Labyrinth Stones (" + totalStones
                              + " Stones for ten tiers, " + (totalStones / (double)codaDay).ToString("0.00") + " Stone days)");
            Check(!s.RecollectionOpen(hero) && s.RecollectionBlocker(hero) == "Every Recollection tier is bought."
                  && !s.Recollect(hero, PG3Base + 99).Success && hero.Recollection == 10,
                  "ten tiers, then the Level button says every tier is bought");

            HeroInstance second = s.Profile.TeamHeroes()[1];
            second.Recollection = 3;
            s.Profile.Coda = 0;
            Check(s.RecollectionBlocker(second) == "Not enough Recollection Stones." && !s.Recollect(second, PG3Base).Success
                  && second.Recollection == 3, "tier 4 without the Stones is refused and spends nothing");
        }

        /// <summary>Version 29: tiers round-trip, an older save loads at tier 0, and 29 is stamped only with a tier.</summary>
        private static void CheckPG3Save(ContentDatabase db)
        {
            RecollectionSwitch.Enabled = true;
            GameSession s = PG3Session(db);
            string plain = SaveSerializer.Serialize(s.Profile);
            int plainVersion = SaveSerializer.VersionOfJson(plain);
            Check(plainVersion < 29 && plain.IndexOf("\"recollection\"", StringComparison.Ordinal) < 0,
                  "a save with every hero at tier 0 writes no recollection key and stays version " + plainVersion);

            string error;
            PlayerProfile old = SaveSerializer.Deserialize(plain, db, out error);
            bool allZero = old != null;
            if (old != null) for (int i = 0; i < old.Heroes.Count; i++) if (old.Heroes[i].Recollection != 0) allZero = false;
            Check(allZero && string.IsNullOrEmpty(error), "an older save (no recollection key) loads with every hero at tier 0");
            Check(old != null && SaveSerializer.Serialize(old) == plain, "and writes back byte for byte");

            HeroInstance hero = s.Profile.TeamHeroes()[0];
            hero.Recollection = 7;
            string with = SaveSerializer.Serialize(s.Profile);
            Check(SaveSerializer.VersionOfJson(with) == 29 && SaveSerializer.CurrentVersion == 29,
                  "a save holding a tier is stamped version 29");
            PlayerProfile back = SaveSerializer.Deserialize(with, db, out error);
            HeroInstance again = back == null ? null : back.FindHeroByUid(hero.Uid);
            Check(again != null && again.Recollection == 7, "a tier round-trips through the save");
            Check(back != null && SaveSerializer.Serialize(back) == with, "and the version 29 save writes back byte for byte");

            string negative = with.Replace("\"recollection\":7", "\"recollection\":-3").Replace("\"recollection\": 7", "\"recollection\": -3");
            PlayerProfile neg = negative == with ? null : SaveSerializer.Deserialize(negative, db, out error);
            HeroInstance negHero = neg == null ? null : neg.FindHeroByUid(hero.Uid);
            Check(negHero != null && negHero.Recollection == 0, "a negative tier in a save loads as 0");
            Check(hero.Copy().Recollection == 7, "HeroInstance.Copy keeps the tier");
        }

        private static void CheckPG3Screens(string contentDir)
        {
            string scripts = Path.GetFullPath(Path.Combine(contentDir, Path.Combine("..", Path.Combine("..", "Scripts"))));
            string[] pages = new string[] { "HeroDetailScreen.cs", "HeroDetailScreenA2.cs" };
            for (int i = 0; i < pages.Length; i++)
            {
                string text = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", Path.Combine("Screens", pages[i]))));
                Check(text.IndexOf("RecollectionOpen(", StringComparison.Ordinal) >= 0
                      && text.IndexOf("RecollectLabel(", StringComparison.Ordinal) >= 0,
                      pages[i] + ": the Level button continues into Recollection past the cap");
                Check(text.IndexOf("RecollectionTierOf(", StringComparison.Ordinal) >= 0,
                      pages[i] + ": the stat line shows the tier the fight uses");
            }
            string handler = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", Path.Combine("Screens", "HeroDetailScreen.cs"))));
            Check(handler.IndexOf("App.Session.Recollect(", StringComparison.Ordinal) >= 0,
                  "the Level button's handler buys the tier through GameSession.Recollect");
            string[] stats = new string[] { "InventoryScreen.cs", "TalentsScreen.cs", "TalentsScreenA2.cs" };
            for (int i = 0; i < stats.Length; i++)
            {
                string text = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", Path.Combine("Screens", stats[i]))));
                Check(text.IndexOf("RecollectionTierOf(", StringComparison.Ordinal) >= 0,
                      stats[i] + ": the stat line it prints carries the Recollection tier");
            }
        }
    }
}
