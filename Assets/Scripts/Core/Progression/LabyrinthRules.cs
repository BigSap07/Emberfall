using System;
using System.Collections.Generic;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;

namespace Emberfall.Core.Progression
{
    /// <summary>
    /// PG4 (DESIGN-PROGRESSION 2.9). The Labyrinth's two depth rules, pure functions of content, band and roster:
    /// from depth 11 each band of ten floors (ending at its Guardian) is fought under one floor condition, and from
    /// depth 31 the heroes who fought a band's ordinary floors may not fight its Guardian. The thresholds are code,
    /// not balance.json, so ContentVersion does not move. GameSession asks these behind LabyrinthSwitch.
    /// </summary>
    public static class LabyrinthRules
    {
        public const int ConditionFromFloor = 11;
        public const int SecondLineFromFloor = 31;

        /// <summary>0 for floors 1 to 10, 1 for 11 to 20, and so on: a band ends at its Guardian.</summary>
        public static int BandOf(BalanceConfig cfg, int floor)
        {
            return (Math.Max(1, floor) - 1) / Interval(cfg);
        }

        public static int BandFirstFloor(BalanceConfig cfg, int band)
        {
            return band * Interval(cfg) + 1;
        }

        public static bool HasSecondLine(BalanceConfig cfg, int band)
        {
            return BandFirstFloor(cfg, band) >= SecondLineFromFloor;
        }

        /// <summary>The band's condition: one of floor-conditions.json, the same for the same band and personal best.
        /// Null for the first band, which has none.</summary>
        public static FloorConditionDef ConditionFor(ContentDatabase content, int band, int personalBest)
        {
            if (content == null || band < 1 || content.FloorConditions.Count == 0) return null;
            DeterministicRng rng = new DeterministicRng(GuildDungeonGenerator.Mix(band, personalBest));
            return content.FloorConditions[rng.Range(0, content.FloorConditions.Count)];
        }

        /// <summary>The largest line these heroes can field under the condition's line rules.</summary>
        public static int Fieldable(ContentDatabase content, FloorConditionDef condition, IList<HeroInstance> heroes)
        {
            LineRules line = condition != null ? condition.Line : new LineRules();
            int most = content.Balance.MaxTeamSize;
            if (line.MaxHeroes > 0) most = Math.Min(most, line.MaxHeroes);

            Dictionary<HeroRole, int> perRole = new Dictionary<HeroRole, int>();
            int count = 0;
            for (int i = 0; heroes != null && i < heroes.Count; i++)
            {
                HeroDef def = heroes[i] != null ? content.GetHero(heroes[i].DefId) : null;
                if (def == null) continue;
                if (line.MaxStars > 0 && def.Stars > line.MaxStars) continue;
                if (line.BannedRoles.Contains(def.Role)) continue;
                int already;
                perRole.TryGetValue(def.Role, out already);
                if (line.MaxPerRole > 0 && already >= line.MaxPerRole) continue;
                perRole[def.Role] = already + 1;
                count++;
            }
            return Math.Min(count, most);
        }

        /// <summary>
        /// Which of the heroes who fought the band may not fight its Guardian, taken in the order they first fought.
        /// A hero is barred only while the heroes still free can field as large a line as the whole roster could, so
        /// the bar can never lock a player out of a Guardian, and fighting the band with everyone does not lift it.
        /// </summary>
        public static List<string> Barred(ContentDatabase content, FloorConditionDef condition,
                                          IList<HeroInstance> owned, IList<string> fought)
        {
            List<string> barred = new List<string>();
            if (content == null || owned == null || fought == null) return barred;
            int line = Fieldable(content, condition, owned);
            if (line <= 0) return barred;

            List<HeroInstance> free = new List<HeroInstance>(owned);
            for (int i = 0; i < fought.Count; i++)
            {
                int at = -1;
                for (int j = 0; j < free.Count && at < 0; j++)
                    if (free[j] != null && free[j].DefId == fought[i]) at = j;
                if (at < 0) continue;
                HeroInstance hero = free[at];
                free.RemoveAt(at);
                if (Fieldable(content, condition, free) >= line) barred.Add(hero.DefId);
                else free.Insert(at, hero);
            }
            return barred;
        }

        private static int Interval(BalanceConfig cfg)
        {
            return cfg != null && cfg.RecitalGuardianInterval > 0 ? cfg.RecitalGuardianInterval : 10;
        }
    }
}
