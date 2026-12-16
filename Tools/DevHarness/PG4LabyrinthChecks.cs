using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Save;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// PG4 (DESIGN-PROGRESSION 2.9): from depth 11 each band of 10 draws one floor condition seeded by band and
    /// personal best; from depth 31 the band's Guardian is fought by heroes who did not fight the band's ordinary
    /// depths; behind LabyrinthSwitch. One named check per acceptance line of the PG4 row.
    /// </summary>
    internal static partial class Program
    {
        private const long PG4Base = 1760000000L;

        // Ten heroes of four stars or fewer, no Mender, every role once per line: legal under every condition.
        private static readonly string[] PG4LineA =
        {
            "branik_the_siege_mason", "demos_the_debt_collector", "kest_the_bridgebreaker",
            "tavia_the_signal_huntress", "aster_the_glassblower"
        };

        private static readonly string[] PG4LineB =
        {
            "celen_the_open_hand", "vanno_the_detour_king", "rhys_the_fence_walker",
            "mika_the_salvage_pilot", "halwen_the_reserve_keeper"
        };

        private static void CheckPG4Labyrinth(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("PG4 LABYRINTH (DESIGN-PROGRESSION 2.9: depth conditions from 11, the second line from 31)");

            bool was = LabyrinthSwitch.Enabled;
            try
            {
                Line("  LabyrinthSwitch ships " + (LabyrinthSwitch.ShippedDefault ? "ON" : "OFF")
                     + "; EMBERFALL_LABYRINTH_OFF rolls it back");
                CheckPG4Bands(db);
                CheckPG4Rules(db);
                CheckPG4LineRules(db);
                CheckPG4SecondLine(db);
                CheckPG4NeverLocked(db);
                CheckPG4Save(db);
                CheckPG4Off(db);
                CheckPG4Winnable(db);
                CheckPG4NoWall(db);
                CheckPG4Screens(contentDir);
            }
            finally
            {
                LabyrinthSwitch.Enabled = was;
            }
        }

        /// <summary>A session owning exactly these heroes, at this level, the first five fielded.</summary>
        private static GameSession PG4Session(ContentDatabase db, int level, params string[] ids)
        {
            PlayerProfile p = GameSession.CreateNewProfile(db, PG4Base);
            p.Heroes.Clear();
            for (int i = 0; i < p.Team.Length; i++) p.Team[i] = null;
            for (int i = 0; i < ids.Length; i++)
            {
                HeroInstance h = new HeroInstance();
                h.Uid = p.AllocateUid();
                h.DefId = ids[i];
                h.Def = db.GetHero(ids[i]);
                h.Level = level;
                h.Copies = 1;
                h.AcquiredUnix = PG4Base;
                p.Heroes.Add(h);
            }
            GameSession s = new GameSession(db, p);
            PG4Field(s, ids);
            return s;
        }

        private static string[] PG4Ten()
        {
            List<string> all = new List<string>(PG4LineA);
            all.AddRange(PG4LineB);
            return all.ToArray();
        }

        /// <summary>Fields the first five of these ids and nothing else.</summary>
        private static void PG4Field(GameSession s, params string[] ids)
        {
            PlayerProfile p = s.Profile;
            for (int i = 0; i < p.Team.Length; i++)
            {
                HeroInstance h = i < ids.Length ? p.FindHeroByDefId(ids[i]) : null;
                p.Team[i] = h == null ? null : h.Uid;
            }
        }

        private static void PG4Stand(GameSession s, int floor)
        {
            s.Profile.RecitalHighestFloor = floor - 1;
            s.Profile.RecitalCurrentFloor = floor;
        }

        private static bool PG4Attempt(GameSession s, int floor)
        {
            s.Profile.RecitalEchoesBanked = s.Content.Balance.RecitalEchoesMax;
            return s.TryStartRecitalAttempt(PG4Base, floor);
        }

        /// <summary>Climbs to this floor, fights it and wins it.</summary>
        private static bool PG4Clear(GameSession s, int floor)
        {
            PG4Stand(s, floor);
            if (!PG4Attempt(s, floor)) return false;
            s.GrantRecitalResult(floor, true, PG4Base);
            return true;
        }

        /// <summary>Puts the profile into band 3 (floors 31 to 40) with a named condition and an empty record.</summary>
        private static void PG4Band(GameSession s, int band, string conditionId)
        {
            s.Profile.LabyrinthBand = band;
            s.Profile.LabyrinthConditionId = conditionId;
            s.Profile.LabyrinthFought.Clear();
        }

        private static void CheckPG4Bands(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = true;
            BalanceConfig b = db.Balance;
            Check(LabyrinthRules.BandOf(b, 1) == 0 && LabyrinthRules.BandOf(b, 10) == 0 && LabyrinthRules.BandOf(b, 11) == 1
                  && LabyrinthRules.BandOf(b, 20) == 1 && LabyrinthRules.BandOf(b, 31) == 3
                  && LabyrinthRules.BandFirstFloor(b, 3) == 31,
                  "a band is ten floors ending at its Guardian (11 to 20 is band 1)");
            Check(!LabyrinthRules.HasSecondLine(b, 2) && LabyrinthRules.HasSecondLine(b, 3),
                  "the second line starts with the band from depth 31");

            GameSession s = PG4Session(db, 60, PG4Ten());
            bool noneBelow = true, someAbove = true, steady = true;
            for (int floor = 1; floor <= 10; floor++) if (s.LabyrinthConditionFor(floor) != null) noneBelow = false;
            for (int floor = 11; floor <= 60; floor++)
            {
                PG4Stand(s, floor);
                FloorConditionDef c = s.LabyrinthConditionFor(floor);
                if (c == null) { someAbove = false; continue; }
                if (c != s.LabyrinthConditionFor(LabyrinthRules.BandFirstFloor(b, LabyrinthRules.BandOf(b, floor)))) steady = false;
            }
            Check(noneBelow, "floors 1 to 10 have no condition");
            Check(someAbove, "every floor from 11 to 60 has a condition");
            Check(steady, "one condition for the whole band");

            HashSet<string> seen = new HashSet<string>();
            bool deterministic = true, byBest = false;
            for (int band = 1; band <= 60; band++)
            {
                FloorConditionDef c = LabyrinthRules.ConditionFor(db, band, band * 10);
                if (c == null) continue;
                seen.Add(c.Id);
                if (c != LabyrinthRules.ConditionFor(db, band, band * 10)) deterministic = false;
                if (c != LabyrinthRules.ConditionFor(db, band, band * 10 + 1)) byBest = true;
            }
            Check(seen.Count == 5 && db.FloorConditions.Count == 6 && !seen.Contains("no_legends"),
                  "every condition of floor-conditions.json but No Legends is drawn (" + seen.Count + " of " + db.FloorConditions.Count + ")");
            Check(deterministic, "the draw is the same every time for the same band and personal best");
            Check(byBest, "the draw is seeded by personal best as well as the band");

            PG4DrawTable(db);

            PG4Stand(s, 11);
            FloorConditionDef drawn = s.LabyrinthConditionFor(11);
            bool went = PG4Attempt(s, 11);
            Check(went && drawn != null && s.Profile.LabyrinthBand == 1 && s.Profile.LabyrinthConditionId == drawn.Id,
                  "the first attempt in a band stores its condition id in the run state");
            s.Profile.LabyrinthConditionId = drawn != null && drawn.Id == "dead_air" ? "primed_full" : "dead_air";
            FloorConditionDef stored = s.LabyrinthConditionFor(15);
            Check(stored != null && stored.Id == s.Profile.LabyrinthConditionId, "the stored condition holds for the band");

            // A rematch of an old floor after climbing further reads the same condition it had on the way up.
            PG4Stand(s, 55);
            FloorConditionDef old = s.LabyrinthConditionFor(25);
            Check(old != null && old == LabyrinthRules.ConditionFor(db, 2, 20),
                  "a rematch of a passed band cannot reroll its condition by climbing");
        }

        private static void PG4DrawTable(ContentDatabase db)
        {
            string table = "";
            for (int band = 1; band <= 8; band++)
            {
                FloorConditionDef c = LabyrinthRules.ConditionFor(db, band, band * 10);
                table += " " + (band * 10 + 1) + "-" + (band * 10 + 10) + ":" + (c == null ? "none" : c.Id);
            }
            Line("  conditions drawn:" + table);
        }

        private static void CheckPG4Rules(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = true;
            GameSession s = PG4Session(db, 60, PG4Ten());
            bool carried = true;
            for (int i = 0; i < db.FloorConditions.Count; i++)
            {
                PG4Band(s, 1, db.FloorConditions[i].Id);
                BattleRequest r = s.BuildBattleRequest(s.BuildRecitalStage(14), 1);
                if (r.Rules != db.FloorConditions[i].Fight) carried = false;
            }
            Check(carried, "a Labyrinth fight from 11 carries its band's condition rules");
            Check(s.BuildBattleRequest(s.BuildRecitalStage(9), 1).Rules == null, "a fight below 11 carries none");
            Check(s.BuildBattleRequest(Opening(db.AllStages[0]), 1).Rules == null, "a campaign fight carries none");
        }

        private static void CheckPG4LineRules(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = true;
            List<string> roster = new List<string>(PG4Ten());
            roster.Add("isara_the_second_chance");   // a 5-star Mender
            roster.Add("marn_the_holding_wall");     // a second Bulwark
            GameSession s = PG4Session(db, 60, roster.ToArray());
            PG4Stand(s, 14);

            string[][] bad =
            {
                new[] { "no_menders", "isara_the_second_chance" },
                new[] { "no_legends", "isara_the_second_chance" },
                new[] { "one_of_each", "marn_the_holding_wall" }
            };
            for (int i = 0; i < bad.Length; i++)
            {
                PG4Band(s, 1, bad[i][0]);
                PG4Field(s, PG4LineA[0], PG4LineA[1], PG4LineA[2], PG4LineA[3], bad[i][1]);
                string why = s.LabyrinthBlocker(14);
                int echoes = s.Content.Balance.RecitalEchoesMax;
                bool went = PG4Attempt(s, 14);
                Check(why.Length > 0 && !went && s.Profile.RecitalEchoesBanked == echoes,
                      bad[i][0] + " refuses a line that breaks it and spends no attempt (" + why + ")");
            }
            PG4Band(s, 1, "no_menders");
            PG4Field(s, PG4LineA);
            Check(s.LabyrinthBlocker(14) == "" && PG4Attempt(s, 14), "a line that keeps the condition is accepted");
        }

        private static void CheckPG4SecondLine(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = true;
            GameSession s = PG4Session(db, 60, PG4Ten());
            PG4Stand(s, 39);
            PG4Band(s, 3, "dead_air");
            bool went = PG4Attempt(s, 39);
            s.GrantRecitalResult(39, false, PG4Base);
            Check(went && s.Profile.LabyrinthFought.Count == 0, "a lost fight on an ordinary floor bars nobody");
            Check(PG4Clear(s, 39) && s.Profile.LabyrinthFought.Count == 5 && s.Profile.LabyrinthFought[0] == PG4LineA[0],
                  "clearing an ordinary floor records the line's heroes as having fought the band");

            PG4Stand(s, 40);
            string why = s.LabyrinthBlocker(40);
            int echoes = s.Content.Balance.RecitalEchoesMax;
            Check(why.Length > 0 && !PG4Attempt(s, 40) && s.Profile.RecitalEchoesBanked == echoes,
                  "the Guardian refuses the line that fought the band, and spends no attempt (" + why + ")");
            PG4Field(s, PG4LineB[0], PG4LineB[1], PG4LineB[2], PG4LineB[3], PG4LineA[4]);
            Check(s.LabyrinthBlocker(40).Length > 0 && !PG4Attempt(s, 40),
                  "the Guardian refuses a line that shares one hero with the band");
            PG4Field(s, PG4LineB);
            Check(s.LabyrinthBlocker(40) == "" && PG4Attempt(s, 40) && s.Profile.LabyrinthFought.Count == 5,
                  "five heroes who did not fight the band are accepted, and a Guardian attempt records nobody");
            Check(PG4Set(s.LabyrinthBarred(40)) == PG4Set(PG4LineA), "the barred list names exactly the heroes who fought");
            PG4Field(s, PG4LineA);
            Check(s.LabyrinthBlocker(39) == "" && s.LabyrinthBarred(39).Count == 0, "ordinary floors bar nobody");

            PG4Field(s, PG4LineB);
            Check(PG4Clear(s, 39), "a second five may fight an ordinary floor too");
            Check(PG4Set(s.LabyrinthBarred(40)) == PG4Set(PG4LineA) && s.LabyrinthBlocker(40) == "",
                  "rotating every hero through the band does not lift the bar on the first five, and locks nobody");

            // One throwaway loss with a bench line must not use up the bar and leave the best five free.
            GameSession bench = PG4Session(db, 60, PG4Ten());
            PG4Stand(bench, 31);
            PG4Band(bench, 3, "dead_air");
            PG4Field(bench, PG4LineB);
            PG4Attempt(bench, 31);
            bench.GrantRecitalResult(31, false, PG4Base);
            PG4Field(bench, PG4LineA);
            for (int floor = 31; floor <= 39; floor++) PG4Clear(bench, floor);
            Check(PG4Set(bench.LabyrinthBarred(40)) == PG4Set(PG4LineA),
                  "a deliberate loss with a bench line does not shield the five who clear the band");

            // Nor does one cleared floor: the five who cleared the most are barred first.
            GameSession once = PG4Session(db, 60, PG4Ten());
            PG4Stand(once, 31);
            PG4Band(once, 3, "dead_air");
            PG4Field(once, PG4LineB);
            PG4Clear(once, 31);
            PG4Field(once, PG4LineA);
            for (int floor = 32; floor <= 39; floor++) PG4Clear(once, floor);
            Check(PG4Set(once.LabyrinthBarred(40)) == PG4Set(PG4LineA),
                  "the five who cleared the most depths are barred, not whoever cleared first");
            PG4Stand(once, 40);
            PG4Field(once, PG4LineA);
            PG4Clear(once, 33);
            Check(PG4Set(once.LabyrinthBarred(40)) == PG4Set(PG4LineA), "a rematch of a cleared depth adds nothing to the record");

            // The record resets with the band; a rematch of an older band leaves it alone.
            PG4Field(s, PG4LineB);
            PG4Clear(s, 41);
            Check(s.Profile.LabyrinthBand == 4 && PG4Set(s.Profile.LabyrinthFought) == PG4Set(PG4LineB),
                  "a new band starts a new record");
            PG4Field(s, PG4LineA);
            PG4Attempt(s, 33);
            s.GrantRecitalResult(33, true, PG4Base);
            Check(s.Profile.LabyrinthBand == 4 && PG4Set(s.Profile.LabyrinthFought) == PG4Set(PG4LineB),
                  "a rematch in a passed band does not touch the record");

            GameSession early = PG4Session(db, 60, PG4Ten());
            PG4Stand(early, 29);
            PG4Attempt(early, 29);
            PG4Stand(early, 30);
            Check(early.LabyrinthBlocker(30) == "" && early.LabyrinthBarred(30).Count == 0,
                  "the Guardian at depth 30 bars nobody");

            // Fewer than five owned who did not fight: only the places that cannot be filled open up.
            List<string> seven = new List<string>(PG4LineA);
            seven.Add(PG4LineB[0]);
            seven.Add(PG4LineB[1]);
            GameSession few = PG4Session(db, 60, seven.ToArray());
            PG4Stand(few, 39);
            PG4Band(few, 3, "dead_air");
            PG4Clear(few, 39);
            PG4Stand(few, 40);
            Check(PG4Set(few.LabyrinthBarred(40)) == PG4Set(PG4LineA[0], PG4LineA[1]),
                  "owning seven, the first two who fought stay barred");
            PG4Field(few, PG4LineB[0], PG4LineB[1], PG4LineA[2], PG4LineA[3], PG4LineA[4]);
            Check(few.LabyrinthBlocker(40) == "", "and the other five may fight the Guardian");
            PG4Field(few, PG4LineB[0], PG4LineB[1], PG4LineA[2], PG4LineA[3], PG4LineA[0]);
            Check(few.LabyrinthBlocker(40).Length > 0, "but not a line holding one of the two");

            GameSession five = PG4Session(db, 60, PG4LineA);
            PG4Stand(five, 39);
            PG4Band(five, 3, "dead_air");
            PG4Clear(five, 39);
            PG4Stand(five, 40);
            Check(five.LabyrinthBlocker(40) == "" && five.LabyrinthBarred(40).Count == 0,
                  "a player who owns five heroes is never locked out of a Guardian");
        }

        private static string PG4Set(IList<string> ids)
        {
            List<string> sorted = new List<string>(ids);
            sorted.Sort(StringComparer.Ordinal);
            return string.Join(",", sorted.ToArray());
        }

        private static string PG4Set(params string[] ids) { return PG4Set((IList<string>)ids); }

        /// <summary>Whatever fought and whatever the condition, a player who can field five legally still can.</summary>
        private static void CheckPG4NeverLocked(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = true;
            List<string> everyone = new List<string>();
            for (int i = 0; i < db.Heroes.Count; i++) everyone.Add(db.Heroes[i].Id);
            GameSession s = PG4Session(db, 60, everyone.ToArray());
            GameSession small = PG4Session(db, 1, PG4LineB[0]);
            bool five = true, one = true;
            for (int c = 0; c < db.FloorConditions.Count; c++)
            {
                FloorConditionDef condition = db.FloorConditions[c];
                List<string> barred = LabyrinthRules.Barred(db, condition, s.Profile.Heroes, everyone);
                List<HeroInstance> free = new List<HeroInstance>();
                for (int i = 0; i < s.Profile.Heroes.Count; i++)
                    if (!barred.Contains(s.Profile.Heroes[i].DefId)) free.Add(s.Profile.Heroes[i]);
                if (barred.Count == 0 || LabyrinthRules.Fieldable(db, condition, free) != 5) five = false;
                if (LabyrinthRules.Fieldable(db, condition, small.Profile.Heroes) != 1) one = false;
            }
            Check(five, "with every hero owned and recorded, the bar still leaves five who may be fielded, under all six");
            Check(one, "one hero of four stars or fewer who is not a Mender answers all six conditions");
        }

        private static void CheckPG4Save(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = true;
            // Level 5: loading clamps a hero below five stars to its star cap, so a save test needs a legal level.
            GameSession s = PG4Session(db, 5, PG4Ten());
            string plain = SaveSerializer.Serialize(s.Profile);
            int plainVersion = SaveSerializer.VersionOfJson(plain);
            Check(plainVersion < 30 && plain.IndexOf("\"labyrinth", StringComparison.Ordinal) < 0,
                  "a save with no band record writes no labyrinth key and stays version " + plainVersion);

            string error;
            PlayerProfile old = SaveSerializer.Deserialize(plain, db, out error);
            Check(old != null && old.LabyrinthBand == 0 && old.LabyrinthConditionId == "" && old.LabyrinthFought.Count == 0
                  && SaveSerializer.Serialize(old) == plain, "an older save loads with no record and writes back byte for byte");

            PG4Clear(s, 38);
            PG4Clear(s, 39);
            string with = SaveSerializer.Serialize(s.Profile);
            Check(SaveSerializer.VersionOfJson(with) == 30 && SaveSerializer.CurrentVersion == 30,
                  "a save holding a band record is stamped version 30");
            PlayerProfile back = SaveSerializer.Deserialize(with, db, out error);
            Check(back != null && back.LabyrinthBand == 3 && back.LabyrinthConditionId == s.Profile.LabyrinthConditionId
                  && PG4Set(back.LabyrinthFought) == PG4Set(s.Profile.LabyrinthFought)
                  && back.LabyrinthFought.Count == 10 && SaveSerializer.Serialize(back) == with,
                  "the record round-trips byte for byte, one entry per hero per cleared depth");
        }

        /// <summary>The rollback: the switch off is the Labyrinth as it was, even on a save that holds a record.</summary>
        private static void CheckPG4Off(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = false;
            GameSession s = PG4Session(db, 60, PG4Ten());
            PG4Stand(s, 39);
            PG4Field(s, PG4LineA);
            Check(PG4Attempt(s, 39) && s.Profile.LabyrinthBand == 0 && s.Profile.LabyrinthConditionId == ""
                  && s.Profile.LabyrinthFought.Count == 0, "switch off: an attempt writes no band record");

            PG4Band(s, 3, "no_menders");
            for (int i = 0; i < 5; i++) s.Profile.LabyrinthFought.Add(PG4LineA[i]);
            PG4Stand(s, 40);
            bool none = true;
            for (int floor = 1; floor <= 60; floor++)
                if (s.LabyrinthConditionFor(floor) != null || s.LabyrinthBlocker(floor) != ""
                    || s.LabyrinthBarred(floor).Count != 0
                    || s.BuildBattleRequest(s.BuildRecitalStage(floor), 1).Rules != null) none = false;
            Check(none && PG4Attempt(s, 40), "switch off: no condition, no rules, nobody barred on any floor");
        }

        /// <summary>
        /// No condition makes the first second-line Guardian unwinnable for a second line: at some power it falls. The
        /// level is raw and far above what a save keeps for these heroes, so this is a mechanical check, not balance.
        /// </summary>
        private static readonly string[][] PG4MaxedLines =
        {
            new[] { "kael_the_unyielding", "aeron_the_unbroken_stride", "kiva_the_forsaken_oath",
                    "isara_the_second_chance", "hale_the_relentless_hunter" },
            new[] { "kael_the_unyielding", "aeron_the_unbroken_stride", "kiva_the_forsaken_oath",
                    "merek_the_sequence_thief", "hale_the_relentless_hunter" },
            PG4LineA,
            PG4LineB
        };

        /// <summary>The first line of five 5 star heroes, none of them in <paramref name="without"/>, that clears the
        /// depth maxed, or null when no such line does. A wall is a depth where this is null.</summary>
        private static string[] PG4AnyFiveStarLine(ContentDatabase db, int floor, string[] without)
        {
            List<string> pool = new List<string>();
            List<HeroDef> five = db.HeroesOfStars(5);
            for (int i = 0; i < five.Count; i++)
                if (without == null || System.Array.IndexOf(without, five[i].Id) < 0) pool.Add(five[i].Id);
            int n = pool.Count;
            for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
            for (int c = b + 1; c < n; c++)
            for (int d = c + 1; d < n; d++)
            for (int e = d + 1; e < n; e++)
            {
                string[] line = { pool[a], pool[b], pool[c], pool[d], pool[e] };
                if (PG4MaxedClears(db, floor, new[] { line })) return line;
            }
            return null;
        }

        /// <summary>True when one of the lines, every hero at the highest Level and tier a save can hold, is legal
        /// at this depth and wins it on one of three seeds. No gear or relics, the same in both arms.</summary>
        private static bool PG4MaxedClears(ContentDatabase db, int floor)
        {
            return PG4MaxedClears(db, floor, PG4MaxedLines);
        }

        private static bool PG4MaxedClears(ContentDatabase db, int floor, string[][] lines)
        {
            for (int l = 0; l < lines.Length; l++)
            {
                GameSession s = PG4Session(db, 1, lines[l]);
                for (int i = 0; i < s.Profile.Heroes.Count; i++)
                {
                    HeroInstance h = s.Profile.Heroes[i];
                    h.Ascension = h.Def.Stars >= 5 ? 2 : 0;
                    h.Level = StatMath.HeroLevelCap(db.Balance, h.Def.Stars, h.Ascension);
                }
                PG4Stand(s, floor);
                if (s.LabyrinthBlocker(floor) != "") continue;
                for (int seed = 0; seed < 3; seed++)
                    if (CombatSimulation.Run(s.BuildBattleRequest(s.BuildRecitalStage(floor), 7000 + seed)).Victory) return true;
            }
            return false;
        }

        /// <summary>A condition may make a depth ask for other heroes; it may never make it unbeatable. A save at
        /// personal best floor - 1 draws what a player climbing forward draws.</summary>
        private static void CheckPG4NoWall(ContentDatabase db)
        {
            List<string> walls = new List<string>();
            for (int floor = 11; floor <= 71; floor += 10)
            {
                LabyrinthSwitch.Enabled = false;
                bool plain = PG4MaxedClears(db, floor);
                LabyrinthSwitch.Enabled = true;
                GameSession probe = PG4Session(db, 1, PG4Ten());
                PG4Stand(probe, floor);
                FloorConditionDef drawn = probe.LabyrinthConditionFor(floor);
                bool under = PG4MaxedClears(db, floor);
                Line("  depth " + floor + " maxed roster: no condition " + (plain ? "clears" : "loses") + ", under "
                     + drawn.Id + " " + (under ? "clears" : "loses"));
                if (plain && !under) walls.Add(floor + ":" + drawn.Id);
            }
            // Every depth up to the first second-line Guardian, Guardians included.
            for (int floor = 12; floor <= 40; floor++)
            {
                if (floor % 10 == 1) continue;
                LabyrinthSwitch.Enabled = false;
                if (!PG4MaxedClears(db, floor)) continue;
                LabyrinthSwitch.Enabled = true;
                if (PG4MaxedClears(db, floor)) continue;
                string[] other = PG4AnyFiveStarLine(db, floor, null);
                Line("  depth " + floor + ": the fixed lines lose under the drawn condition; "
                     + (other == null ? "no line of five 5 star heroes clears it" : "cleared by " + string.Join(", ", other)));
                if (other == null) walls.Add(floor.ToString());
            }
            LabyrinthSwitch.Enabled = true;
            Check(walls.Count == 0, "no drawn condition walls a depth a maxed roster clears without it ("
                  + (walls.Count == 0 ? "none" : string.Join(" ", walls.ToArray())) + ")");
        }

        private static void CheckPG4Winnable(ContentDatabase db)
        {
            LabyrinthSwitch.Enabled = true;
            for (int c = 0; c < db.FloorConditions.Count; c++)
            {
                string id = db.FloorConditions[c].Id;
                int need = -1;
                for (int level = 10; level <= 120 && need < 0; level += 5)
                {
                    GameSession s = PG4Session(db, level, PG4Ten());
                    PG4Band(s, 3, id);
                    PG4Field(s, PG4LineB);
                    if (CombatSimulation.Run(s.BuildBattleRequest(s.BuildRecitalStage(40), 7000)).Victory) need = level;
                }
                Check(need > 0, "a second line can beat the depth 40 Guardian under " + id + " (at raw level " + need + ")");
            }
        }

        /// <summary>
        /// Conditions and the second line never read Aspect: the same Labyrinth fight, every unit on both sides at one
        /// Aspect, six times, under every condition, is one event stream; and the line check says the same sentence.
        /// </summary>
        private static void CheckPG4AspectGuard(ContentDatabase db)
        {
            bool was = LabyrinthSwitch.Enabled;
            List<Aspect> heroAspects = new List<Aspect>();
            List<Aspect> enemyAspects = new List<Aspect>();
            for (int i = 0; i < db.Heroes.Count; i++) heroAspects.Add(db.Heroes[i].Aspect);
            for (int i = 0; i < db.Enemies.Count; i++) enemyAspects.Add(db.Enemies[i].Aspect);
            try
            {
                LabyrinthSwitch.Enabled = true;
                Aspect[] all = { Aspect.Ember, Aspect.Tide, Aspect.Verdant, Aspect.Gale, Aspect.Umbra, Aspect.Lumen };
                List<string> diverged = new List<string>();
                int applied = 0, fights = 0;
                for (int c = 0; c < db.FloorConditions.Count; c++)
                {
                    GameSession s = PG4Session(db, 60, PG4Ten());
                    PG4Band(s, 3, db.FloorConditions[c].Id);
                    for (int i = 0; i < PG4LineA.Length; i++) s.Profile.LabyrinthFought.Add(PG4LineA[i]);
                    PG4Field(s, PG4LineB);
                    // Built before the swap: BuildFloor picks its enemies BY Aspect, which is authoring, not a rule.
                    StageDef stage = s.BuildRecitalStage(40);
                    string first = null, firstWhy = null;
                    for (int a = 0; a < all.Length; a++)
                    {
                        for (int i = 0; i < db.Heroes.Count; i++) db.Heroes[i].Aspect = all[a];
                        for (int i = 0; i < db.Enemies.Count; i++) db.Enemies[i].Aspect = all[a];
                        BattleRequest request = s.BuildBattleRequest(stage, 8100 + c);
                        if (request.Rules != null) applied++;
                        string print = AspectDetailFingerprint(CombatSimulation.Run(request));
                        PG4Field(s, PG4LineA);
                        string why = s.LabyrinthBlocker(40);
                        PG4Field(s, PG4LineB);
                        fights++;
                        if (a == 0) { first = print; firstWhy = why; }
                        else if (print != first || why != firstWhy) diverged.Add(db.FloorConditions[c].Id + "/" + all[a]);
                    }
                }
                Check(applied == fights && fights == 36, "the Labyrinth guard fought under every condition ("
                                                         + applied + " of " + fights + " runs carried rules)");
                Check(diverged.Count == 0, "six single-aspect Labyrinth runs are identical under every condition"
                                           + (diverged.Count == 0 ? "" : " - " + string.Join(", ", diverged.ToArray())));
            }
            finally
            {
                for (int i = 0; i < db.Heroes.Count; i++) db.Heroes[i].Aspect = heroAspects[i];
                for (int i = 0; i < db.Enemies.Count; i++) db.Enemies[i].Aspect = enemyAspects[i];
                LabyrinthSwitch.Enabled = was;
            }

            string path = FindEngineSource("Progression", "LabyrinthRules.cs");
            bool inBlock = false, mentions = false;
            if (path != null)
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                    if (MentionsAspectType(StripComments(lines[i], ref inBlock).Trim())) mentions = true;
            }
            Check(path != null && !mentions, "LabyrinthRules.cs never mentions the Aspect type");
        }

        private static void CheckPG4Screens(string contentDir)
        {
            string scripts = Path.GetFullPath(Path.Combine(contentDir, Path.Combine("..", Path.Combine("..", "Scripts"))));
            string screen = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", Path.Combine("Screens", "RecitalScreen.cs"))));
            Check(screen.IndexOf("LabyrinthConditionFor(", StringComparison.Ordinal) >= 0,
                  "RecitalScreen.cs shows the band's condition");
            Check(screen.IndexOf("LabyrinthBarred(", StringComparison.Ordinal) >= 0,
                  "RecitalScreen.cs shows which heroes are barred at a second-line Guardian");
            Check(screen.IndexOf("LabyrinthBlocker(", StringComparison.Ordinal) >= 0,
                  "RecitalScreen.cs says why the current line is refused");
            Check(screen.IndexOf("LINE NOT ALLOWED", StringComparison.Ordinal) >= 0,
                  "RecitalScreen.cs does not offer Fight while the line is refused");
            string battle = File.ReadAllText(Path.Combine(scripts, Path.Combine("UI", Path.Combine("Screens", "BattleScreen.cs"))));
            Check(battle.IndexOf("TryStartRecitalAttempt(TimeUtil.NowUnix(), _recitalFloor)", StringComparison.Ordinal) >= 0
                  && battle.IndexOf("LabyrinthBlocker(", StringComparison.Ordinal) >= 0,
                  "BattleScreen.cs gates the floor it is about to fight and says why it refused");
        }
    }
}
