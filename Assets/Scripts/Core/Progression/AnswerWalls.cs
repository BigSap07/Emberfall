using System;
using System.Collections.Generic;
using Emberfall.Core.Data;
using Emberfall.Core.Model;

namespace Emberfall.Core.Progression
{
    /// <summary>
    /// ANSWER WALLS THAT WEAR DOWN (R81, the ship-first pick E0 of Docs/FEEL-STUDY-R80.md), behind AnswerWallSwitch.
    ///
    /// Each wall stage in campaign.json names one answer (`answer`: "front" or "counter") and a ward factor (`ward`).
    /// Before its first clear, a line that does not carry the answer meets the wall's enemies raised to `ward` times
    /// their PowerScore; a line that carries it keeps only AnsweredShare of the extra. Every walled sitting at the stage
    /// wears the extra down, and after WearSittings it is today's stage again, so waiting always gets through and
    /// choosing gets through faster. A cleared wall, a sweep and every non-wall stage fight exactly as before.
    ///
    /// The rule is the study's model carried into Core unchanged: the answer checks are FeelAnswered, the ward is
    /// FeelWardNow and FeelApplyWard (Tools/DevHarness/FeelStudy.cs), and a walled sitting is the study's: a run of
    /// LossesPerSitting losses in a row at the wall. Because a real player has no sittings, two clock rules stand in
    /// for the study's day: a loss more than SittingGapSeconds after the last one starts a new run, and two walled
    /// sittings at one wall count at least SittingGapSeconds apart, so a run of losses in one go is one sitting.
    ///
    /// No purchase, no reward and no random draw is touched: the ward only raises enemy levels, and the wear-down is
    /// free time. The Belgian rule is not reached.
    /// </summary>
    public static class AnswerWalls
    {
        /// <summary>Walled sittings until the ward is gone (the study's FeelSiege: three days at two sittings).</summary>
        public const int WearSittings = 6;

        /// <summary>The answered wall keeps this share of the unanswered wall's extra power (the study's FeelAnswerShare).</summary>
        public const float AnsweredShare = 0.6f;

        /// <summary>Losses in a row that make a walled sitting: the economy walk's sitting stops at this many.</summary>
        public const int LossesPerSitting = 8;

        /// <summary>Two hours. A loss this long after the last one starts a new run of losses, and two walled sittings
        /// at one wall count at least this far apart. Under the shortest gap between two sittings of the study's
        /// archetypes (four hours, SPAMMER) less the longest sitting, so the study's walks count exactly as it did.</summary>
        public const long SittingGapSeconds = 7200;

        /// <summary>Heroes the answer needs: two counters to the wall's aspect, or two front heroes in the front slots.</summary>
        public const int AnswerHeroes = 2;

        /// <summary>True for a stage authored as an answer wall: it names an answer and a ward above 1.</summary>
        public static bool IsWall(StageDef stage)
        {
            return stage != null && stage.Answer != WallAnswer.None && stage.WardFactor > 1f;
        }

        /// <summary>The aspect most of a stage's enemies carry, the first in enum order on a tie (FeelDominantAspect).</summary>
        public static Aspect DominantAspect(ContentDatabase db, StageDef stage)
        {
            int[] n = new int[6];
            if (db != null && stage != null)
                for (int i = 0; i < stage.Enemies.Count; i++)
                {
                    EnemyDef e = db.GetEnemy(stage.Enemies[i].EnemyId);
                    if (e != null) n[(int)e.Aspect]++;
                }
            int best = 0;
            for (int i = 1; i < n.Length; i++) if (n[i] > n[best]) best = i;
            return (Aspect)best;
        }

        /// <summary>A front hero: Bulwark or Vanguard.</summary>
        public static bool IsFrontHero(HeroInstance h)
        {
            return h != null && h.Def != null && (h.Def.Role == HeroRole.Bulwark || h.Def.Role == HeroRole.Vanguard);
        }

        /// <summary>Whether the line as it stands carries the wall's answer (FeelAnswered). A stage that is no wall is
        /// always answered.</summary>
        public static bool IsAnswered(ContentDatabase db, PlayerProfile p, StageDef stage)
        {
            if (!IsWall(stage) || p == null) return true;
            if (stage.Answer == WallAnswer.Counter)
            {
                Aspect dominant = DominantAspect(db, stage);
                int n = 0;
                List<HeroInstance> team = p.TeamHeroes();
                for (int i = 0; i < team.Count; i++)
                    if (team[i].Def != null && AspectChart.Beats(team[i].Def.Aspect, dominant)) n++;
                return n >= AnswerHeroes;
            }
            HeroInstance s0 = p.Team.Length > 0 ? p.FindHeroByUid(p.Team[0]) : null;
            HeroInstance s1 = p.Team.Length > 1 ? p.FindHeroByUid(p.Team[1]) : null;
            return IsFrontHero(s0) && IsFrontHero(s1);
        }

        /// <summary>Whether the roster owns what the answer needs, whatever the line (FeelAnswerReachable).</summary>
        public static bool RosterCanAnswer(ContentDatabase db, PlayerProfile p, StageDef stage)
        {
            if (!IsWall(stage) || p == null) return true;
            Aspect dominant = DominantAspect(db, stage);
            int n = 0;
            for (int i = 0; i < p.Heroes.Count; i++)
            {
                HeroInstance h = p.Heroes[i];
                if (h.Def == null) continue;
                if (stage.Answer == WallAnswer.Counter ? AspectChart.Beats(h.Def.Aspect, dominant) : IsFrontHero(h)) n++;
            }
            return n >= AnswerHeroes;
        }

        /// <summary>Walled sittings counted at this stage; zero for any other.</summary>
        public static int WalledSittings(PlayerProfile p, StageDef stage)
        {
            if (p == null || stage == null || p.AnswerWall == null || p.AnswerWall.StageId != stage.Id) return 0;
            return p.AnswerWall.Walled;
        }

        /// <summary>The ward now (FeelWardNow): the factor worn toward 1 by walled sittings, the answered share of it
        /// when the line answers, never below 1.</summary>
        public static float WardNow(float factor, int walledSittings, bool answered)
        {
            float now = factor - (factor - 1f) * Math.Min(1f, Math.Max(0, walledSittings) / (float)WearSittings);
            if (answered) now = Math.Min(now, 1f + (factor - 1f) * AnsweredShare);
            return Math.Max(1f, now);
        }

        /// <summary>The ward this profile meets at this stage now: 1 with the switch off, for a stage that is no wall,
        /// and for a wall already cleared.</summary>
        public static float WardFor(ContentDatabase db, PlayerProfile p, StageDef stage)
        {
            if (!Emberfall.Core.Session.AnswerWallSwitch.Enabled || !IsWall(stage) || p == null) return 1f;
            if (p.HasClearedStage(stage.Id)) return 1f;
            return WardNow(stage.WardFactor, WalledSittings(p, stage), IsAnswered(db, p, stage));
        }

        /// <summary>Raises each enemy of a resolved battle to the lowest level whose PowerScore is at least m times what it
        /// was (FeelApplyWard). The game builds enemies from a level alone (StatMath.ForEnemy), so the ward is levels.
        /// Does nothing at m of 1 or less, so an unwarded battle is untouched.</summary>
        public static void ApplyWard(ContentDatabase db, StageDef encounter, float m)
        {
            if (db == null || encounter == null || m <= 1.001f) return;
            for (int i = 0; i < encounter.Enemies.Count; i++)
            {
                EnemySpawn e = encounter.Enemies[i];
                EnemyDef def = db.GetEnemy(e.EnemyId);
                if (def == null) continue;
                int want = (int)Math.Ceiling(StatMath.PowerScore(StatMath.ForEnemy(def, e.Level)) * m);
                int lo = e.Level, hi = Math.Max(e.Level + 1, e.Level * 2);
                while (StatMath.PowerScore(StatMath.ForEnemy(def, hi)) < want && hi < 100000) hi *= 2;
                while (lo < hi)
                {
                    int mid = lo + (hi - lo) / 2;
                    if (StatMath.PowerScore(StatMath.ForEnemy(def, mid)) >= want) hi = mid; else lo = mid + 1;
                }
                e.Level = lo;
            }
        }

        /// <summary>
        /// A lost battle at an uncleared wall. The caller checks the switch. A loss at another wall starts the record over
        /// for this one; a loss more than SittingGapSeconds after the last starts a new run; the run's LossesPerSitting-th
        /// loss counts one walled sitting when the last one counted is at least SittingGapSeconds old, and starts the run
        /// over. Returns true when a walled sitting was counted.
        /// </summary>
        public static bool RecordLoss(PlayerProfile p, StageDef stage, long nowUnix)
        {
            if (p == null || !IsWall(stage) || p.HasClearedStage(stage.Id)) return false;
            AnswerWallState w = p.AnswerWall;
            if (w.StageId != stage.Id) { w.Clear(); w.StageId = stage.Id; }
            if (w.LastLossAt > 0 && nowUnix - w.LastLossAt > SittingGapSeconds) w.Streak = 0;
            w.LastLossAt = Math.Max(w.LastLossAt, nowUnix);
            w.Streak = Math.Min(AnswerWallLimits.MaxCount, w.Streak + 1);
            if (w.Streak < LossesPerSitting) return false;
            if (w.LastCountedAt > 0 && nowUnix - w.LastCountedAt < SittingGapSeconds) return false;
            w.Walled = Math.Min(AnswerWallLimits.MaxCount, w.Walled + 1);
            w.LastCountedAt = nowUnix;
            w.Streak = 0;
            return true;
        }

        /// <summary>A won battle at a wall: the run of losses ends. The clear of the wall empties the record. The caller
        /// checks the switch.</summary>
        public static void RecordWin(PlayerProfile p, StageDef stage, bool stageCleared)
        {
            if (p == null || stage == null || p.AnswerWall == null || p.AnswerWall.StageId != stage.Id) return;
            if (stageCleared) { p.AnswerWall.Clear(); return; }
            p.AnswerWall.Streak = 0;
        }

        /// <summary>What the wall asks for, in the words the stage card and the loss screen show.</summary>
        public static string AnswerText(ContentDatabase db, StageDef stage)
        {
            if (!IsWall(stage)) return "";
            if (stage.Answer == WallAnswer.Front) return "two BULWARK or VANGUARD heroes in the first two slots";
            Aspect dominant = DominantAspect(db, stage);
            return "two heroes strong against " + AspectChart.DisplayName(dominant) + " (" + CounterNames(dominant) + ")";
        }

        /// <summary>The aspects that beat this one, by display name.</summary>
        public static string CounterNames(Aspect against)
        {
            List<string> names = new List<string>();
            foreach (Aspect a in Enum.GetValues(typeof(Aspect)))
                if (AspectChart.Beats(a, against)) names.Add(AspectChart.DisplayName(a));
            return string.Join(" or ", names.ToArray());
        }

        /// <summary>
        /// The one line the stage card and the loss screen draw for an uncleared wall, empty otherwise: what the wall
        /// asks for, whether the line carries it, and how far waiting has worn it. It needs both switches: the wall
        /// rule (AnswerWallSwitch) and the lines (AnswerWallLinesSwitch, R86, off by default, because the game does not
        /// tell the player what a wall needs). With the lines off it is "" for every wall in every state.
        /// </summary>
        public static string StatusLine(ContentDatabase db, PlayerProfile p, StageDef stage)
        {
            if (!Emberfall.Core.Session.AnswerWallLinesSwitch.Enabled) return "";
            if (!Emberfall.Core.Session.AnswerWallSwitch.Enabled || !IsWall(stage) || p == null || p.HasClearedStage(stage.Id)) return "";
            int walled = Math.Min(WearSittings, WalledSittings(p, stage));
            string worn = walled >= WearSittings ? "worn down to the plain stage"
                                                 : "eases with each walled sitting, " + walled + " of " + WearSittings;
            if (IsAnswered(db, p, stage)) return "WALL ANSWERED: your line has " + AnswerText(db, stage) + ".";
            return "WALL: bring " + AnswerText(db, stage) + ". Without it the wall is harder; it " + worn + ".";
        }
    }
}
