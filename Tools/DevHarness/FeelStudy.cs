using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// THE FEEL STUDY (Docs/FEEL-STUDY-R80.md): four kinds of player walked over the real rules, headless, and the
    /// same four under five sim-only rule variants, to ask by numbers whether the campaign is a string of choices or
    /// a tap loop. A measurement, never part of the gate, and inert in every other run: nothing here is reached
    /// unless --feel-study is passed, and no game code, content or save shape changes. Every variant is a switch
    /// inside this file (FeelVariant), never a switch of the game.
    ///
    ///   DevHarness.exe --feel-study [seeds]            every archetype under every variant, seeds WalkSeed(0) up
    ///   add --feel-days N                              the day cap of one walk (default 200)
    ///   add --feel-only A,B                            only the named variants
    ///
    /// THE WALK is the economy walk's sitting (SimulateEconomy in Program.cs) taken apart so each archetype can do
    /// only what it does: the same ladder (ResumePointFor, CampaignWaveGenerator.BuildBattle, RecordLadderWin,
    /// RecordBattleLost), the same idle claim, the same pulls, the same sweep of the previous stage, the same daily
    /// loop claims (DailyLoopWalkStep) and the same conversion plan (PlanConversion). What differs is the cadence,
    /// the battle budget of a sitting and which systems the archetype ever touches.
    ///
    /// A DECISION is a change the archetype made to what the next fight is built from (the line, a slot, a talent,
    /// worn armor, a conversion, an ascension) that no auto button would have made. Pulls, level-ups, claims,
    /// sweeps and the game's own gap fill (PlayerProfile.NormaliseTeam) are taps. Whether a decision changed a win
    /// is not proved per decision; see the doc for what that leaves out.
    /// </summary>
    internal static partial class Program
    {
        private static int _feelDays = 200;
        private static string _feelOnly = null;

        // ------------------------------------------------------------------ who plays

        private sealed class FeelArch
        {
            public string Name;
            public int SittingsPerDay, Battles;
            public bool Loop, Sweep, Fusion, Line, Formation, Talents, Armor, Probe;
            /// <summary>A sensitivity row, not one of the four: left out of the variant means.</summary>
            public bool Sensitivity;
            /// <summary>Presses a hypothetical AUTO BEST each sitting: the five highest-Power heroes, role-blind.</summary>
            public bool AutoBest;
            /// <summary>Taps ASCEND on every hero whose button allows it (copies from pulls only, no conversion).
            /// Counted as taps, like a level-up: the hero is not chosen, the button is.</summary>
            public bool AutoAscend;
        }

        private static FeelArch[] FeelArchetypes()
        {
            return new[]
            {
                // Taps the next fight the moment it may: six sittings of 60 battles, pulls and levels because the
                // buttons glow, the game's own gap fill for the line, and nothing else, not even a sweep.
                new FeelArch { Name = "SPAMMER", SittingsPerDay = 6, Battles = 60 },
                // Three short sittings: pulls, levels, the idle chest, the daily board's claims and the one-tap
                // sweep when walled. Never opens a hero.
                new FeelArch { Name = "CASUAL", SittingsPerDay = 3, Battles = 15, Loop = true, Sweep = true },
                // The reference cadence (two sittings of 40) making real choices by rule of thumb.
                new FeelArch { Name = "ENGAGED", SittingsPerDay = 2, Battles = 40, Loop = true, Sweep = true,
                               Fusion = true, Line = true, Formation = true, Talents = true, Armor = true },
                // Four sittings of 40, every choice the engaged player makes, and at a wall every candidate line
                // and talent tried on the battle that stopped it (FeelProbe).
                new FeelArch { Name = "OPTIMIZER", SittingsPerDay = 4, Battles = 40, Loop = true, Sweep = true,
                               Fusion = true, Line = true, Formation = true, Talents = true, Armor = true, Probe = true },
                // The casual player if the game had an AUTO BEST button (it has AUTO FILL, which only fills empty
                // slots: OnAutoFillA2 calls PlayerProfile.NormaliseTeam) and who taps ASCEND whenever it lights.
                // Says how much of the casual stall is those two buttons. Both are taps, not decisions.
                new FeelArch { Name = "CASUAL+", SittingsPerDay = 3, Battles = 15, Loop = true, Sweep = true,
                               AutoBest = true, AutoAscend = true, Sensitivity = true },
            };
        }

        // ------------------------------------------------------------------ what rules they play

        private sealed class FeelVariant
        {
            public string Key, Name;
            /// <summary>B: answer walls. An unanswered wall's enemy power is multiplied by the wall's curve factor
            /// (FeelCurve: where the engaged player actually stands at that wall, over FeelCurveTarget); the
            /// answered wall by FeelAnswerShare of it, never below today's content.</summary>
            public bool Ward;
            /// <summary>Which variant's engaged walk the curve is read from: "A" (today's pacing) or "C" (capped).</summary>
            public string CurveFrom = "A";
            /// <summary>E: each walled sitting wears the unanswered ward toward today's content, gone after SiegeSittings.</summary>
            public int SiegeSittings;
            /// <summary>E: while walled, the sweep pays this many times its Gold and the idle claim this many times its Shards.</summary>
            public float WalledSweepGold = 1f, WalledIdleShards = 1f;
            /// <summary>C: at most one conversion per this many days, and an ascension tier no higher than the chapter allows.</summary>
            public int ConvertEveryDays;
            public bool TierByChapter;
            /// <summary>D: three optional objectives per stage, each paying ObjectiveShare of the stage's first-clear purse.</summary>
            public bool Objectives;
            public float ObjectiveShare = 0.34f;
            /// <summary>G: E0 as built in R81. The walk fights through GameSession.ResolveLadderBattle and counts losses through
            /// RecordBattleLost with the clock, with AnswerWallSwitch on, so the ward, the answer and the wear are Core's
            /// (AnswerWalls) and the factors are campaign.json's, not this study's model of them.</summary>
            public bool Built;
            /// <summary>G2 (R86, owner decision: the game does not tell the player what a wall needs): no archetype reads the
            /// answer before a fight. ENGAGED picks its line with its own aspect and role rule only; OPTIMIZER still probes
            /// every candidate line, the counter and the two front lines included, after a loss stops it.</summary>
            public bool NoPreview;
        }

        private static FeelVariant[] FeelVariants()
        {
            return new[]
            {
                new FeelVariant { Key = "A", Name = "current rules" },
                new FeelVariant { Key = "B", Name = "walls want an answer", Ward = true },
                new FeelVariant { Key = "C", Name = "fusion pacing capped", ConvertEveryDays = 4, TierByChapter = true },
                new FeelVariant { Key = "D", Name = "stage objectives", Objectives = true },
                new FeelVariant { Key = "E", Name = "answer walls that wear down, waiting pays", Ward = true, SiegeSittings = FeelSiege,
                                  WalledSweepGold = 1.5f, WalledIdleShards = 1.5f },
                new FeelVariant { Key = "F", Name = "E on the capped curve, plus objectives", Ward = true, CurveFrom = "C",
                                  SiegeSittings = FeelSiege, WalledSweepGold = 1.5f, WalledIdleShards = 1.5f,
                                  ConvertEveryDays = 4, TierByChapter = true, Objectives = true },
                // Ablations: what E's waiting bonus and F's objectives each add.
                new FeelVariant { Key = "E0", Name = "E without the walled sweep and idle bonus", Ward = true, SiegeSittings = FeelSiege },
                new FeelVariant { Key = "F0", Name = "F without objectives", Ward = true, CurveFrom = "C",
                                  SiegeSittings = FeelSiege, WalledSweepGold = 1.5f, WalledIdleShards = 1.5f,
                                  ConvertEveryDays = 4, TierByChapter = true },
                // R81: E0 as built, through the real Core path with the switch on.
                new FeelVariant { Key = "G", Name = "E0 as built (AnswerWalls in Core, switch on)", Ward = true, SiegeSittings = FeelSiege, Built = true },
                // R86: G with no answer preview, the build as shipped once the wall rule is on and the lines are off.
                new FeelVariant { Key = "G2", Name = "G with no answer preview (no archetype reads the answer before a fight)", Ward = true,
                                  SiegeSittings = FeelSiege, Built = true, NoPreview = true },
            };
        }

        /// <summary>The unanswered wall stands at this ratio of the engaged player's power to its own. Read off --feel-ward.</summary>
        private static float FeelCurveTarget = 0.85f;
        /// <summary>The answered wall keeps this share of the unanswered wall's extra power.</summary>
        private const float FeelAnswerShare = 0.6f;
        /// <summary>E and F: walled sittings until the ward is gone (three days at two sittings).</summary>
        private const int FeelSiege = 6;
        /// <summary>The curve factor of every wall, by variant key of the curve and display code: the engaged
        /// player's median entry power over the wall's RecommendedPower, over FeelCurveTarget, at least 1.</summary>
        private static Dictionary<string, Dictionary<string, float>> FeelCurve = new Dictionary<string, Dictionary<string, float>>();
        /// <summary>The turn limit objective: the stage's last battle won in at most this many rounds.</summary>
        private const int FeelRoundLimit = 8;

        // ------------------------------------------------------------------ what is counted

        private const int SysCampaign = 0, SysIdle = 1, SysSummon = 2, SysLevels = 3, SysLine = 4, SysArmor = 5,
                          SysTalent = 6, SysFusion = 7, SysAscend = 8, SysSweep = 9, SysLoop = 10, SysObjective = 11, SysCount = 12;
        private static readonly string[] SysNames = { "campaign", "idle", "summon", "levels", "line", "armor", "talent",
                                                      "fusion", "ascension", "sweep", "daily loop", "objectives" };

        private sealed class FeelDay
        {
            public int Sittings, Taps, Decisions, FightDecisions, WalledSittings, Clears, ChoiceClears, Conversions, Ascensions;
            public int Systems;
            public long IdleGold, ActiveGold, IdleShards, ActiveShards;
            public int StageAtEnd;
            public float Ratio;
            public bool Played;
        }

        /// <summary>One wall: how it fell. Kind 0 never stopped the player, 1 fell in a sitting a decision was made
        /// after the last stop, 2 fell to waiting (no decision since the last stop), 3 never fell (STUCK there),
        /// 4 never stopped the player because the line was changed to its answer before the first loss (an answer
        /// wall whose answer the line did not carry when the stage opened).</summary>
        private sealed class FeelWall
        {
            public string Code;
            public int Kind, WalledSittings, Day;
            public bool Answered;
        }

        private sealed class FeelRun
        {
            public string Arch, Variant;
            public FeelDay[] Days;
            public List<FeelWall> Walls = new List<FeelWall>();
            public int StuckAt = -1, DoneDay = -1, FirstFusionDay = -1, FirstAscendDay = -1, LastDay;
            public int ObjectivesMet, ObjectivesOffered, Probes, AnswerableWalls, AnsweredWalls;
            /// <summary>Entry power over recommendedPower at every wall, by display code.</summary>
            public Dictionary<string, float> EntryRatio = new Dictionary<string, float>();
        }

        // ------------------------------------------------------------------ the walk

        /// <summary>Set by a study that wants to read the player as each stage falls (LabyrinthStonesStudy). It may only read.
        /// Null in every other run, and only set around a serial walk.</summary>
        private static Action<GameSession, int> _feelStageCleared;

        private static FeelRun FeelWalk(ContentDatabase db, FeelArch a, FeelVariant v, int firstSeed)
        {
            FeelRun fr = new FeelRun();
            fr.Arch = a.Name;
            fr.Variant = v.Key;
            fr.Days = new FeelDay[_feelDays + 1];
            for (int i = 0; i < fr.Days.Length; i++) fr.Days[i] = new FeelDay();

            EconomyRun run = new EconomyRun();
            run.SetFirstSeed(firstSeed);
            run.Now = StoreWalkClockStart(db);
            long start = run.Now;
            PlayerProfile profile = GameSession.CreateNewProfile(db, 0);
            GameSession session = new GameSession(db, profile);
            run.Profile = profile;
            run.Session = session;
            long gap = 86400L / a.SittingsPerDay;
            long nextSitting = start;
            long lastConvertDay = -1000;

            for (int stageIdx = 0; stageIdx < db.AllStages.Count; stageIdx++)
            {
                StageDef stage = db.AllStages[stageIdx];
                EconomyStageOutcome outcome = new EconomyStageOutcome();
                outcome.Stage = stage;
                bool isWall = stageIdx >= EconomyTutorialStages && (stage.IsBoss || stage.IsMiniboss);
                int answerKind = isWall ? FeelAnswerKind(stage) : 0;
                Aspect dominant = FeelDominantAspect(db, stage);
                bool warded = isWall && v.Ward;
                float curve = warded ? (v.Built ? stage.WardFactor : FeelCurveOf(v.CurveFrom, stage.DisplayCode)) : 1f;
                if (isWall)
                {
                    float ratio = stage.RecommendedPower > 0 ? profile.EffectiveTeamPower(db) / (float)stage.RecommendedPower : 0f;
                    fr.EntryRatio[stage.DisplayCode] = ratio;
                }
                if (warded) { fr.AnswerableWalls += FeelAnswerReachable(session, answerKind, dominant) ? 1 : 0; }

                bool cleared = false, everWalled = false, decisionSinceWall = false, answeredAtClear = false;
                bool answeredAtEntry = warded && FeelAnswered(profile, answerKind, dominant);
                int walledSittings = 0, stalledDays = 0, bestPower = profile.EffectiveTeamPower(db), lastStallDay = -1;
                int clearRounds = 0;
                bool wallStoppedLast = false;

                while (!cleared)
                {
                    // ---- the next sitting, on the archetype's own clock
                    nextSitting += gap;
                    if (run.Now < nextSitting) run.Now = nextSitting;
                    int day = (int)((run.Now - start) / 86400L);
                    if (day >= _feelDays) { fr.LastDay = _feelDays; FeelCloseDays(db, fr, session, stageIdx, _feelDays); return fr; }
                    FeelDay d = fr.Days[day];
                    d.Played = true;
                    d.Sittings++;
                    d.Systems |= 1 << SysCampaign;
                    bool walledNow = everWalled && !cleared;

                    if (a.Loop) FeelLoopStep(db, session, run.Now, false, d);
                    IdleReport idle = session.ClaimIdle(run.Now);
                    d.IdleGold += idle.Gold;
                    d.IdleShards += idle.Shards;
                    if (walledNow && v.WalledIdleShards > 1f && idle.Shards > 0)
                    {
                        int extra = (int)(idle.Shards * (v.WalledIdleShards - 1f));
                        profile.Shards += extra;
                        d.IdleShards += extra;
                    }
                    if (idle.HasAnything) { d.Taps++; d.Systems |= 1 << SysIdle; }
                    while (session.CanSummon)
                    {
                        SummonOutcome so = session.Summon(run.NextSeed(), run.Now);
                        if (!so.Success) break;
                        d.Taps++;
                        d.Systems |= 1 << SysSummon;
                    }
                    profile.NormaliseTeam();
                    if (a.AutoAscend)
                    {
                        int n = FeelAscendAll(session, run, 99);
                        if (n > 0) { d.Taps += n; d.Systems |= 1 << SysAscend; if (fr.FirstAscendDay < 0) fr.FirstAscendDay = day; }
                    }
                    if (a.AutoBest) FeelAutoBest(profile);

                    // ---- the choices, against what the auto buttons left
                    string[] sigBefore = FeelSignature(profile);
                    int conv = 0, asc = 0;
                    if (a.Fusion && FeatureGate.IsUnlocked(db, profile, Feature.Fusion))
                    {
                        bool mayConvert = v.ConvertEveryDays <= 0 || day - lastConvertDay >= v.ConvertEveryDays;
                        int tierCap = v.TierByChapter ? Math.Min(2, stage.ChapterNumber / 2) : 99;
                        FeelFusionStep(session, run, mayConvert, v.ConvertEveryDays > 0 ? 1 : 500, tierCap, out conv, out asc);
                        if (conv > 0) { lastConvertDay = day; d.Systems |= 1 << SysFusion; if (fr.FirstFusionDay < 0) fr.FirstFusionDay = day; }
                        if (asc > 0) { d.Systems |= 1 << SysAscend; if (fr.FirstAscendDay < 0) fr.FirstAscendDay = day; }
                        d.Conversions += conv;
                        d.Ascensions += asc;
                    }
                    // What the player knows of the answer before a fight: all of it with the preview, nothing in G2.
                    int readKind = warded && !v.NoPreview ? answerKind : 0;
                    if (a.Line) FeelChooseLine(session, run, dominant, readKind, stage);
                    if (a.Formation) FeelOrderFormation(profile, readKind == 2);
                    if (a.Talents && FeatureGate.IsUnlocked(db, profile, Feature.Talents)) FeelPickTalents(session);
                    if (a.Armor) EquipBestOwnedArmor(db, session);
                    if (a.Probe && wallStoppedLast)
                    {
                        int w0, b0;
                        session.ResumePointFor(stage, out w0, out b0);
                        // The probe's engaged candidate read the answer in every variant before R86 (A included), so only G2
                        // takes it away; A, E0 and G stay the walks R81 measured.
                        fr.Probes += FeelProbe(db, session, run, stage, w0, b0, v, warded ? curve : 1f, answerKind,
                                               v.NoPreview ? 0 : answerKind, dominant, walledSittings);
                    }
                    int levels, tiers;
                    SpendGold(session, out levels, out tiers, run.Now);
                    levels += tiers;   // a Recollection tier is a tap on the same Level button (PG3)
                    if (levels > 0) { d.Taps += levels; d.Systems |= 1 << SysLevels; }

                    int[] changed = FeelDiff(sigBefore, FeelSignature(profile));
                    if (changed[0] > 0) d.Systems |= 1 << SysLine;
                    if (changed[1] > 0) d.Systems |= 1 << SysTalent;
                    if (changed[2] > 0) d.Systems |= 1 << SysArmor;
                    int fight = changed[0] + changed[1] + changed[2];
                    int decisions = fight + conv + asc;
                    d.Decisions += decisions;
                    d.FightDecisions += fight;
                    d.Taps += decisions;
                    if (decisions > 0 && everWalled) decisionSinceWall = true;

                    // ---- the ladder
                    int budget = a.Battles, consecutiveLosses = 0, lostThisSitting = 0;
                    bool stopped = false;
                    while (budget > 0 && !cleared)
                    {
                        int wave, battle;
                        session.ResumePointFor(stage, out wave, out battle);
                        bool answered = warded && FeelAnswered(profile, answerKind, dominant);
                        BattleResult r;
                        if (v.Built) r = session.ResolveLadderBattle(stage, wave, battle, run.NextSeed());
                        else
                        {
                            StageDef encounter = CampaignWaveGenerator.BuildBattle(stage, wave, battle);
                            if (warded) FeelApplyWard(db, encounter, FeelWardNow(v, curve, walledSittings, answered));
                            r = CombatSimulation.Run(session.BuildBattleRequest(encounter, run.NextSeed()));
                        }
                        budget--;
                        d.Taps++;
                        run.Now += (long)(EconomyBattleOverheadSeconds + r.Rounds * EconomySecondsPerRound);
                        if (r.Victory)
                        {
                            consecutiveLosses = 0;
                            LadderWin win = session.RecordLadderWin(stage, wave, battle, run.Now);
                            d.ActiveGold += win.Gold;
                            if (win.StageCleared)
                            {
                                d.ActiveGold += win.Rewards.Gold;
                                d.ActiveShards += win.Rewards.Shards;
                                cleared = true;
                                clearRounds = r.Rounds;
                                answeredAtClear = answered;
                            }
                        }
                        else
                        {
                            outcome.Losses++;
                            lostThisSitting++;
                            if (v.Built) session.RecordBattleLost(stage, wave, battle, run.Now);
                            else session.RecordBattleLost(stage, wave, battle);
                            if (++consecutiveLosses >= EconomyMaxConsecutiveLossesPerSession) { stopped = true; break; }
                        }
                    }
                    wallStoppedLast = stopped;
                    if (stopped)
                    {
                        decisionSinceWall = false;
                        everWalled = true;
                        walledSittings++;
                        d.WalledSittings++;
                    }

                    // ---- walled: the one-tap sweep of the stage before
                    if (stopped && a.Sweep && stageIdx > 0)
                    {
                        StageDef farm = db.AllStages[stageIdx - 1];
                        int allowed = session.RepeatClearsRemaining(farm, run.Now);
                        for (int i = 0; i < allowed; i++)
                        {
                            BattleRewards sw = session.SweepClearedStage(farm, run.NextSeed(), run.Now);
                            long g = sw.Gold;
                            if (v.WalledSweepGold > 1f && g > 0)
                            {
                                long extra = (long)(g * (v.WalledSweepGold - 1f));
                                profile.Gold += extra;
                                g += extra;
                            }
                            d.ActiveGold += g;
                            d.ActiveShards += sw.Shards;
                            d.Taps++;
                            d.Systems |= 1 << SysSweep;
                            run.Now += (long)(EconomyBattleOverheadSeconds + 8f * EconomySecondsPerRound);
                            if (!sw.Victory) break;
                        }
                    }
                    if (a.Loop) FeelLoopStep(db, session, run.Now, true, d);

                    if (cleared)
                    {
                        d.Clears++;
                        bool ahead = warded && !everWalled && answeredAtClear && !answeredAtEntry;
                        if ((everWalled && decisionSinceWall) || ahead) d.ChoiceClears++;
                        if (v.Objectives) FeelObjectives(db, session, fr, stage, outcome.Losses, clearRounds, dominant, d);
                        if (isWall)
                        {
                            FeelWall w = new FeelWall();
                            w.Code = stage.DisplayCode;
                            w.WalledSittings = walledSittings;
                            w.Day = day;
                            w.Answered = answeredAtClear;
                            w.Kind = ahead ? 4 : !everWalled ? 0 : (decisionSinceWall ? 1 : 2);
                            fr.Walls.Add(w);
                            if (warded && answeredAtClear) fr.AnsweredWalls++;
                        }
                        break;
                    }

                    // STUCK: ten days on one stage with power flat and nothing moved.
                    int power = profile.EffectiveTeamPower(db);
                    if (power > bestPower || decisions > 0) { bestPower = Math.Max(bestPower, power); stalledDays = 0; lastStallDay = day; }
                    else if (day != lastStallDay) { stalledDays++; lastStallDay = day; }
                    if (stalledDays >= 10)
                    {
                        fr.StuckAt = stageIdx;
                        if (isWall)
                        {
                            FeelWall w = new FeelWall();
                            w.Code = stage.DisplayCode; w.Kind = 3; w.WalledSittings = walledSittings; w.Day = day;
                            fr.Walls.Add(w);
                        }
                        fr.LastDay = day;
                        FeelCloseDays(db, fr, session, stageIdx, day);
                        return fr;
                    }
                }
                int dayNow = (int)((run.Now - start) / 86400L);
                FeelStamp(db, fr, session, stageIdx + 1, Math.Min(dayNow, _feelDays));
                if (_feelStageCleared != null) _feelStageCleared(session, stageIdx + 1);
            }
            fr.DoneDay = (int)((run.Now - start) / 86400L);
            fr.LastDay = fr.DoneDay;
            FeelCloseDays(db, fr, session, db.AllStages.Count, fr.DoneDay);
            return fr;
        }

        /// <summary>Stamps the stage reached and the power ratio on a day, and carries them forward to later days.</summary>
        private static void FeelStamp(ContentDatabase db, FeelRun fr, GameSession s, int stagesCleared, int day)
        {
            if (day < 0 || day >= fr.Days.Length) return;
            fr.Days[day].StageAtEnd = stagesCleared;
            StageDef next = stagesCleared < db.AllStages.Count ? db.AllStages[stagesCleared] : db.AllStages[db.AllStages.Count - 1];
            fr.Days[day].Ratio = next.RecommendedPower > 0 ? s.Profile.EffectiveTeamPower(db) / (float)next.RecommendedPower : 0f;
        }

        /// <summary>Fills the stage and ratio of every day the walk did not stamp, from the day before.</summary>
        private static void FeelCloseDays(ContentDatabase db, FeelRun fr, GameSession s, int stagesCleared, int lastDay)
        {
            FeelStamp(db, fr, s, stagesCleared, Math.Min(lastDay, fr.Days.Length - 1));
            int stage = 0; float ratio = 0f;
            for (int i = 0; i < fr.Days.Length; i++)
            {
                if (fr.Days[i].StageAtEnd > 0 || fr.Days[i].Ratio > 0f) { stage = Math.Max(stage, fr.Days[i].StageAtEnd); ratio = fr.Days[i].Ratio; }
                fr.Days[i].StageAtEnd = Math.Max(fr.Days[i].StageAtEnd, stage);
                if (fr.Days[i].Ratio <= 0f) fr.Days[i].Ratio = ratio;
                stage = fr.Days[i].StageAtEnd;
            }
        }

        // ------------------------------------------------------------------ the systems, as each archetype uses them

        private static void FeelLoopStep(ContentDatabase db, GameSession s, long now, bool end, FeelDay d)
        {
            long g = s.Profile.Gold, sh = s.Profile.Shards;
            DailyLoopWalkStep(db, s, now, end);
            long dg = s.Profile.Gold - g, ds = s.Profile.Shards - sh;
            if (dg > 0) d.ActiveGold += dg;
            if (ds > 0) d.ActiveShards += ds;
            if (dg > 0 || ds > 0) { d.Taps++; d.Systems |= 1 << SysLoop; }
        }

        /// <summary>The walk's conversion plan and every affordable ascension, under C's caps when they are set.</summary>
        private static void FeelFusionStep(GameSession session, EconomyRun run, bool mayConvert, int maxConvert, int tierCap,
                                           out int conversions, out int ascensions)
        {
            conversions = 0; ascensions = 0;
            PlayerProfile p = session.Profile;
            for (int guard = 0; guard < 500 && mayConvert && conversions < maxConvert; guard++)
            {
                Aspect target;
                List<HeroInstance> bodies = PlanConversion(session, out target);
                if (bodies == null) break;
                ConversionResult r = session.Convert(target, bodies, run.NextSeed(), run.Now);
                if (!r.Success) break;
                conversions++;
            }
            p.NormaliseTeam();
            ascensions = FeelAscendAll(session, run, tierCap);
        }

        private static int FeelAscendAll(GameSession session, EconomyRun run, int tierCap)
        {
            int n = 0;
            PlayerProfile p = session.Profile;
            for (int i = 0; i < p.Heroes.Count; i++)
            {
                HeroInstance h = p.Heroes[i];
                while (h.Ascension < tierCap && session.AscensionBlocker(h) == null)
                {
                    if (!session.Ascend(h, run.Now).Success) break;
                    n++;
                }
            }
            return n;
        }

        /// <summary>The aspect most of a stage's enemies carry, the first in enum order on a tie.</summary>
        private static Aspect FeelDominantAspect(ContentDatabase db, StageDef stage)
        {
            int[] n = new int[6];
            for (int i = 0; i < stage.Enemies.Count; i++)
            {
                EnemyDef e = db.GetEnemy(stage.Enemies[i].EnemyId);
                if (e != null) n[(int)e.Aspect]++;
            }
            int best = 0;
            for (int i = 1; i < n.Length; i++) if (n[i] > n[best]) best = i;
            return (Aspect)best;
        }

        /// <summary>B's answer: 1 = two heroes whose aspect beats the wall's (1-12 and every stage 12), 2 = two front
        /// heroes in the two front slots (every stage 6). Alternating, so neither answer is the only skill.</summary>
        private static int FeelAnswerKind(StageDef stage) { return stage.Index == 6 ? 2 : 1; }

        private static bool FeelAnswered(PlayerProfile p, int kind, Aspect dominant)
        {
            if (kind == 1)
            {
                int n = 0;
                List<HeroInstance> team = p.TeamHeroes();
                for (int i = 0; i < team.Count; i++) if (team[i].Def != null && AspectChart.Beats(team[i].Def.Aspect, dominant)) n++;
                return n >= 2;
            }
            if (kind == 2)
            {
                HeroInstance s0 = p.FindHeroByUid(p.Team[0]), s1 = p.Team.Length > 1 ? p.FindHeroByUid(p.Team[1]) : null;
                return IsFrontRole(s0) && IsFrontRole(s1);
            }
            return true;
        }

        /// <summary>Whether the roster owns what the answer needs at all, whatever the line.</summary>
        private static bool FeelAnswerReachable(GameSession s, int kind, Aspect dominant)
        {
            int n = 0;
            for (int i = 0; i < s.Profile.Heroes.Count; i++)
            {
                HeroInstance h = s.Profile.Heroes[i];
                if (h.Def == null) continue;
                if (kind == 1 ? AspectChart.Beats(h.Def.Aspect, dominant) : IsFrontRole(h)) n++;
            }
            return n >= 2;
        }

        private static float FeelCurveOf(string from, string code)
        {
            Dictionary<string, float> c;
            float m;
            if (FeelCurve.TryGetValue(from, out c) && c.TryGetValue(code, out m)) return m;
            return 1f;
        }

        /// <summary>The wall's enemy power multiplier now: the curve factor, worn toward 1 by walled sittings when
        /// the variant wears walls down, and the answered share of it when the line answers. Never below 1, so no
        /// variant makes a wall harder than today's content for a player who answers it or waits it out.</summary>
        private static float FeelWardNow(FeelVariant v, float curve, int walledSittings, bool answered)
        {
            float now = curve;
            if (v.SiegeSittings > 0) now = curve - (curve - 1f) * Math.Min(1f, walledSittings / (float)v.SiegeSittings);
            if (answered) now = Math.Min(now, 1f + (curve - 1f) * FeelAnswerShare);
            return Math.Max(1f, now);
        }

        /// <summary>Raises each enemy to the lowest level whose PowerScore is at least m times what it was. The
        /// game builds enemies from a level alone (StatMath.ForEnemy), so a sim ward can only be levels.</summary>
        private static void FeelApplyWard(ContentDatabase db, StageDef encounter, float m)
        {
            if (m <= 1.001f) return;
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

        /// <summary>The hypothetical AUTO BEST: the five highest-Power heroes in the line, in the slots they land in.</summary>
        private static void FeelAutoBest(PlayerProfile p)
        {
            List<HeroInstance> ranked = new List<HeroInstance>(p.Heroes);
            ranked.Sort(delegate(HeroInstance x, HeroInstance y)
            {
                int c = y.Power.CompareTo(x.Power);
                return c != 0 ? c : string.CompareOrdinal(x.Uid, y.Uid);
            });
            if (ranked.Count > p.Team.Length) ranked.RemoveRange(p.Team.Length, ranked.Count - p.Team.Length);
            FeelSetLine(p, ranked);
        }

        /// <summary>
        /// The engaged player's line: role-sane (a front hero and a Mender first, as WantedLine), ranked by a hero's
        /// worth today and at its cap together, times the aspect wheel against the stage's main aspect. At an answer
        /// wall it brings the answer when the roster has it: the two best counters, or two front heroes.
        /// </summary>
        private static void FeelChooseLine(GameSession session, EconomyRun run, Aspect dominant, int answerKind, StageDef stage)
        {
            PlayerProfile p = session.Profile;
            List<HeroInstance> ranked = new List<HeroInstance>(p.Heroes);
            ranked.RemoveAll(h => h.Def == null);
            Dictionary<string, float> worth = new Dictionary<string, float>();
            for (int i = 0; i < ranked.Count; i++)
            {
                HeroInstance h = ranked[i];
                worth[h.Uid] = 0.5f * (h.Power + CeilingPower(session, h)) * AspectChart.Multiplier(h.Def.Aspect, dominant);
            }
            ranked.Sort(delegate(HeroInstance x, HeroInstance y)
            {
                int c = worth[y.Uid].CompareTo(worth[x.Uid]);
                return c != 0 ? c : string.CompareOrdinal(x.Uid, y.Uid);
            });
            int size = Math.Min(p.Team.Length, ranked.Count);
            List<HeroInstance> want = new List<HeroInstance>();
            if (answerKind == 1)
            {
                for (int i = 0; i < ranked.Count && want.Count < 2; i++)
                    if (AspectChart.Beats(ranked[i].Def.Aspect, dominant)) want.Add(ranked[i]);
                if (want.Count < 2) want.Clear();
            }
            else if (answerKind == 2)
            {
                for (int i = 0; i < ranked.Count && want.Count < 2; i++) if (IsFrontRole(ranked[i])) want.Add(ranked[i]);
                if (want.Count < 2) want.Clear();
            }
            bool front = false, healer = false;
            for (int i = 0; i < want.Count; i++) { front |= IsFrontRole(want[i]); healer |= IsHealerRole(want[i]); }
            if (!front) for (int i = 0; i < ranked.Count; i++) if (IsFrontRole(ranked[i]) && !want.Contains(ranked[i])) { want.Add(ranked[i]); break; }
            if (!healer) for (int i = 0; i < ranked.Count && want.Count < size; i++) if (IsHealerRole(ranked[i]) && !want.Contains(ranked[i])) { want.Add(ranked[i]); break; }
            for (int i = 0; i < ranked.Count && want.Count < size; i++) if (!want.Contains(ranked[i])) want.Add(ranked[i]);
            FeelSetLine(p, want);
        }

        /// <summary>Puts a line in, keeping a hero that stays in the slot it already holds.</summary>
        private static void FeelSetLine(PlayerProfile p, List<HeroInstance> want)
        {
            HashSet<string> wanted = new HashSet<string>();
            for (int i = 0; i < want.Count; i++) wanted.Add(want[i].Uid);
            for (int s = 0; s < p.Team.Length; s++) if (!string.IsNullOrEmpty(p.Team[s]) && !wanted.Contains(p.Team[s])) p.ClearTeamSlot(s);
            for (int i = 0; i < want.Count; i++)
            {
                if (p.IsDeployed(want[i].Uid)) continue;
                for (int s = 0; s < p.Team.Length; s++) if (string.IsNullOrEmpty(p.Team[s])) { p.AssignToTeam(s, want[i].Uid); break; }
            }
        }

        /// <summary>Front heroes to the front slots (0 and 1, which FrontEnemy and RulePick.Front read), Menders to
        /// the back, the rest between. A stable order, so an unchanged line keeps its slots.</summary>
        private static void FeelOrderFormation(PlayerProfile p, bool twoFront)
        {
            List<HeroInstance> team = p.TeamHeroes();
            List<HeroInstance> order = new List<HeroInstance>();
            for (int i = 0; i < team.Count; i++) if (IsFrontRole(team[i])) order.Add(team[i]);
            for (int i = 0; i < team.Count; i++) if (!IsFrontRole(team[i]) && !IsHealerRole(team[i])) order.Add(team[i]);
            for (int i = 0; i < team.Count; i++) if (IsHealerRole(team[i]) && !IsFrontRole(team[i])) order.Add(team[i]);
            for (int s = 0; s < order.Count && s < p.Team.Length; s++)
                if (p.Team[s] != order[s].Uid) p.AssignToTeam(s, order[s].Uid);
        }

        /// <summary>The engaged player's talent: the newest unlocked slot on every deployed 5-star.</summary>
        private static void FeelPickTalents(GameSession s)
        {
            List<HeroInstance> team = s.Profile.TeamHeroes();
            for (int i = 0; i < team.Count; i++)
            {
                HeroInstance h = team[i];
                if (h.Def == null || h.Def.Talents.Count == 0) continue;
                int best = Math.Min(h.TalentSlotsUnlocked, h.Def.Talents.Count);
                if (best > 0 && h.SelectedTalent != best) s.SelectTalent(h, best);
            }
        }

        /// <summary>
        /// The optimizer at a wall: every candidate line (the current one, the engaged line, the aspect counter, two
        /// front heroes) and then every talent of every deployed 5-star, one at a time, tried on the battle that
        /// stopped it with four fixed seeds; the best line stays. Probe fights are free and grant nothing, which no
        /// player gets, so this is a ceiling on what choice can do, not a player. Returns the fights it ran.
        /// </summary>
        private static int FeelProbe(ContentDatabase db, GameSession s, EconomyRun run, StageDef stage, int wave, int battle,
                                     FeelVariant v, float curve, int answerKind, int readKind, Aspect dominant, int walledSittings)
        {
            PlayerProfile p = s.Profile;
            int fights = 0;
            List<string[]> lines = new List<string[]>();
            lines.Add((string[])p.Team.Clone());
            // The engaged line as the player would pick it (readKind: the answer read from the preview, 0 in G2);
            // answerKind is the wall's rule, which the scored fights meet either way.
            FeelChooseLine(s, run, dominant, readKind, stage); FeelOrderFormation(p, readKind == 2); lines.Add((string[])p.Team.Clone());
            FeelChooseLine(s, run, dominant, 1, stage); FeelOrderFormation(p, false); lines.Add((string[])p.Team.Clone());
            FeelChooseLine(s, run, dominant, 2, stage); FeelOrderFormation(p, true); lines.Add((string[])p.Team.Clone());
            int bestScore = -1; string[] bestLine = lines[0];
            for (int l = 0; l < lines.Count; l++)
            {
                FeelRestoreTeam(p, lines[l]);
                int score = FeelScoreBattle(db, s, stage, wave, battle, v, curve, answerKind, dominant, walledSittings, ref fights);
                if (score > bestScore) { bestScore = score; bestLine = lines[l]; }
            }
            FeelRestoreTeam(p, bestLine);
            if (FeatureGate.IsUnlocked(db, p, Feature.Talents))
            {
                List<HeroInstance> team = p.TeamHeroes();
                for (int i = 0; i < team.Count; i++)
                {
                    HeroInstance h = team[i];
                    if (h.Def == null || h.Def.Talents.Count == 0) continue;
                    int keep = h.SelectedTalent;
                    for (int t = 1; t <= Math.Min(h.TalentSlotsUnlocked, h.Def.Talents.Count); t++)
                    {
                        if (t == keep || !s.SelectTalent(h, t)) continue;
                        int score = FeelScoreBattle(db, s, stage, wave, battle, v, curve, answerKind, dominant, walledSittings, ref fights);
                        if (score > bestScore) { bestScore = score; keep = t; }
                    }
                    s.SelectTalent(h, keep);
                }
            }
            return fights;
        }

        private static void FeelRestoreTeam(PlayerProfile p, string[] team)
        {
            for (int s = 0; s < p.Team.Length; s++) p.ClearTeamSlot(s);
            for (int s = 0; s < team.Length && s < p.Team.Length; s++)
                if (!string.IsNullOrEmpty(team[s]) && p.FindHeroByUid(team[s]) != null) p.AssignToTeam(s, team[s]);
            p.NormaliseTeam();
        }

        /// <summary>Wins out of four, times 1000, less the rounds the wins took: more wins first, then faster ones.</summary>
        private static int FeelScoreBattle(ContentDatabase db, GameSession s, StageDef stage, int wave, int battle, FeelVariant v,
                                           float curve, int answerKind, Aspect dominant, int walledSittings, ref int fights)
        {
            int score = 0;
            for (int k = 0; k < 4; k++)
            {
                StageDef enc = CampaignWaveGenerator.BuildBattle(stage, wave, battle);
                if (curve > 1f) FeelApplyWard(db, enc, FeelWardNow(v, curve, walledSittings, FeelAnswered(s.Profile, answerKind, dominant)));
                BattleResult r = CombatSimulation.Run(s.BuildBattleRequest(enc, 7919 * (k + 1) + stage.GlobalIndex * 104729 + wave * 131 + battle));
                fights++;
                if (r.Victory) score += 1000 - Math.Min(999, r.Rounds);
            }
            return score;
        }

        /// <summary>D's three objectives, paid once at the first clear: no lost battle on the stage, two counters
        /// to its main aspect in the line, and the last battle won within FeelRoundLimit rounds.</summary>
        private static void FeelObjectives(ContentDatabase db, GameSession s, FeelRun fr, StageDef stage, int losses, int rounds,
                                           Aspect dominant, FeelDay d)
        {
            int met = 0;
            if (losses == 0) met++;
            if (FeelAnswered(s.Profile, 1, dominant)) met++;
            if (rounds > 0 && rounds <= FeelRoundLimit) met++;
            fr.ObjectivesOffered += 3;
            fr.ObjectivesMet += met;
            if (met == 0) return;
            int gold = (int)(stage.FirstClearGold * fr_share(met));
            int shards = (int)(stage.FirstClearShards * fr_share(met));
            s.Profile.Gold += gold;
            s.Profile.Shards += shards;
            d.ActiveGold += gold;
            d.ActiveShards += shards;
            d.Systems |= 1 << SysObjective;
        }

        private static float fr_share(int met) { return 0.34f * met; }

        /// <summary>What the next fight is built from, as comparable strings: the five slots, each deployed hero's
        /// talent, and each deployed hero's worn armor.</summary>
        private static string[] FeelSignature(PlayerProfile p)
        {
            List<string> sig = new List<string>();
            for (int s = 0; s < p.Team.Length; s++) sig.Add("L" + (p.Team[s] ?? ""));
            for (int s = 0; s < p.Team.Length; s++)
            {
                HeroInstance h = p.FindHeroByUid(p.Team[s]);
                sig.Add("T" + (h != null ? h.Uid + ":" + h.SelectedTalent : ""));
            }
            for (int s = 0; s < p.Team.Length; s++)
            {
                HeroInstance h = p.FindHeroByUid(p.Team[s]);
                sig.Add("A" + (h != null ? h.Uid + ":" + string.Join(",", h.EquippedArmor) : ""));
            }
            return sig.ToArray();
        }

        /// <summary>How many slots changed hero, talents changed, and armor loadouts changed, between two signatures.
        /// A talent or armor entry that moved only because its hero moved is not counted twice.</summary>
        private static int[] FeelDiff(string[] a, string[] b)
        {
            int[] n = new int[3];
            int slots = a.Length / 3;
            for (int s = 0; s < slots; s++)
            {
                if (a[s] != b[s]) { n[0]++; continue; }
                if (a[slots + s] != b[slots + s]) n[1]++;
                if (a[2 * slots + s] != b[2 * slots + s]) n[2]++;
            }
            return n;
        }

        // ------------------------------------------------------------------ the report

        private sealed class FeelCell
        {
            public FeelArch Arch;
            public FeelVariant Variant;
            public List<FeelRun> Runs = new List<FeelRun>();
        }

        private static int RunFeelStudy(string contentDir, int seeds)
        {
            Console.OutputEncoding = Encoding.UTF8;
            ContentDatabase db = LoadContent(contentDir);
            if (db == null) return 1;
            _walkStoreDb = db;
            FeelArch[] archs = FeelArchetypes();
            List<FeelVariant> variants = new List<FeelVariant>(FeelVariants());
            if (!string.IsNullOrEmpty(_feelOnly))
                variants.RemoveAll(x => Array.IndexOf(_feelOnly.Split(','), x.Key) < 0);

            Line("");
            Line("FEEL STUDY - " + archs.Length + " archetypes x " + variants.Count + " variants x " + seeds + " seeds, " + _feelDays
                 + "-day cap, answer walls at x" + FeelF(FeelCurveTarget, "0.00") + " of the engaged curve, answered share " + FeelF(FeelAnswerShare, "0.0") + ". Daily loop and Road as shipped: loop "
                 + (DailyLoopSwitch.Enabled ? "on" : "off") + ", Road " + (WayfarersRoadSwitch.Enabled ? "on" : "off") + ".");

            List<FeelCell> cells = new List<FeelCell>();
            for (int vi = 0; vi < variants.Count; vi++)
                for (int ai = 0; ai < archs.Length; ai++) cells.Add(new FeelCell { Arch = archs[ai], Variant = variants[vi] });
            FeelRun[] runs = new FeelRun[cells.Count * seeds];
            int modeWas = _walkLoopMode;
            bool wallsWas = AnswerWallSwitch.Enabled;
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                _walkLoopMode = 2;
                // The walls switch is one static the parallel walks share, so the modelled variants run first with it off
                // and the built one (G) after, with it on; no walk ever sees the other's setting.
                AnswerWallSwitch.Enabled = false;
                FeelCalibrate(db, seeds);
                for (int pass = 0; pass < 2; pass++)
                {
                    List<int> trials = new List<int>();
                    for (int i = 0; i < runs.Length; i++) if (cells[i / seeds].Variant.Built == (pass == 1)) trials.Add(i);
                    if (trials.Count == 0) continue;
                    AnswerWallSwitch.Enabled = pass == 1;
                    ForEachTrial(trials.Count, delegate(int k)
                    {
                        int i = trials[k];
                        FeelCell c = cells[i / seeds];
                        runs[i] = FeelWalk(db, c.Arch, c.Variant, WalkSeed(i % seeds));
                    });
                }
            }
            finally
            {
                _walkLoopMode = modeWas;
                AnswerWallSwitch.Enabled = wallsWas;
                lock (_loopTallies) _loopTallies.Clear();
            }
            for (int i = 0; i < runs.Length; i++) cells[i / seeds].Runs.Add(runs[i]);
            Line("  " + runs.Length + " walks in " + (sw.ElapsedMilliseconds / 1000) + " s");

            FeelReportPerDay(db, cells, archs, variants);
            FeelReportSummary(db, cells, variants);
            FeelReportWalls(cells);
            FeelReportScore(cells, variants);
            return 0;
        }

        /// <summary>
        /// The curve the answer walls are tuned to: the engaged player walked under A and under C with no ward,
        /// and every wall's factor set from the median entry power over its RecommendedPower, so the unanswered
        /// wall stands at FeelCurveTarget of where that player really arrives. A static retune per wall, the same
        /// for every player, read once; it is not a scaling to the player in front of it.
        /// </summary>
        private static void FeelCalibrate(ContentDatabase db, int seeds)
        {
            FeelArch engaged = FeelArchetypes()[2];
            FeelVariant[] all = FeelVariants();
            FeelVariant[] from = { all[0], all[2] };
            FeelRun[] cal = new FeelRun[from.Length * seeds];
            ForEachTrial(cal.Length, delegate(int i) { cal[i] = FeelWalk(db, engaged, from[i / seeds], WalkSeed(i % seeds)); });
            FeelCurve.Clear();
            Line("");
            Line("CURVE (answer walls): the engaged player's median entry power over recommendedPower, no ward, and the factor that puts");
            Line("  the unanswered wall at x" + FeelF(FeelCurveTarget, "0.00") + " of it. Answered: 1 + " + FeelF(FeelAnswerShare, "0.0") + " x (factor - 1).");
            StringBuilder head = new StringBuilder("  wall    ");
            StringBuilder[] rows = { new StringBuilder("  A ratio "), new StringBuilder("  A factor"), new StringBuilder("  C ratio "), new StringBuilder("  C factor") };
            for (int f = 0; f < from.Length; f++) FeelCurve[from[f].Key] = new Dictionary<string, float>();
            for (int s = EconomyTutorialStages; s < db.AllStages.Count; s++)
            {
                StageDef st = db.AllStages[s];
                if (!(st.IsBoss || st.IsMiniboss)) continue;
                head.Append(st.DisplayCode.PadLeft(7));
                for (int f = 0; f < from.Length; f++)
                {
                    List<double> xs = new List<double>();
                    for (int k = 0; k < seeds; k++)
                    {
                        float x;
                        if (cal[f * seeds + k].EntryRatio.TryGetValue(st.DisplayCode, out x)) xs.Add(x);
                    }
                    double med = FeelMedian(xs);
                    float factor = xs.Count > 0 ? (float)Math.Max(1.0, med / FeelCurveTarget) : 1f;
                    FeelCurve[from[f].Key][st.DisplayCode] = factor;
                    rows[f * 2].Append((xs.Count > 0 ? "x" + FeelF(med, "0.00") : "-").PadLeft(7));
                    rows[f * 2 + 1].Append((xs.Count > 0 ? "x" + FeelF(factor, "0.00") : "-").PadLeft(7));
                }
            }
            Line(head.ToString());
            for (int r = 0; r < rows.Length; r++) Line(rows[r].ToString());
        }

        private static string FeelPct(double v) { return (v * 100).ToString("0", CultureInfo.InvariantCulture) + "%"; }
        private static string FeelF(double v, string f) { return v.ToString(f, CultureInfo.InvariantCulture); }

        private static double FeelMedian(List<double> xs)
        {
            if (xs.Count == 0) return 0;
            List<double> s = new List<double>(xs);
            s.Sort();
            return s.Count % 2 == 1 ? s[s.Count / 2] : 0.5 * (s[s.Count / 2 - 1] + s[s.Count / 2]);
        }

        private static string FeelStageCode(ContentDatabase db, double stagesCleared)
        {
            int n = (int)Math.Round(stagesCleared);
            if (n <= 0) return "-";
            if (n >= db.AllStages.Count) return "done";
            return db.AllStages[n - 1].DisplayCode;
        }

        private static int Bits(int x) { int n = 0; while (x != 0) { n += x & 1; x >>= 1; } return n; }

        /// <summary>Per archetype under A, and per variant for the engaged player, week by week over days 1 to 60:
        /// the per-day mean of each count over the week's played days, median over seeds.</summary>
        private static void FeelReportPerDay(ContentDatabase db, List<FeelCell> cells, FeelArch[] archs, List<FeelVariant> variants)
        {
            for (int c = 0; c < cells.Count; c++)
            {
                FeelCell cell = cells[c];
                Line("");
                Line("PER DAY, " + cell.Arch.Name + " under " + cell.Variant.Key + " (" + cell.Variant.Name + "), median over seeds of each week's daily mean");
                Line("  days     sittings  taps  decisions  fight  systems/day  walled sit.  wall h  clears  choice clr  stage@end  power/rec  idle gold  conv  asc");
                for (int w = 0; w < 9; w++)
                {
                    int d0 = w * 7, d1 = Math.Min(60, d0 + 7);
                    if (d0 >= 60) break;
                    List<double> sit = new List<double>(), taps = new List<double>(), dec = new List<double>(), fdec = new List<double>(), sys = new List<double>(),
                                 walled = new List<double>(), wallH = new List<double>(), clr = new List<double>(), cclr = new List<double>(),
                                 stg = new List<double>(), rat = new List<double>(), idle = new List<double>(), conv = new List<double>(), asc = new List<double>();
                    for (int r = 0; r < cell.Runs.Count; r++)
                    {
                        FeelRun run = cell.Runs[r];
                        double n = 0, a1 = 0, a2 = 0, a3 = 0, a4 = 0, a5 = 0, a6 = 0, a7 = 0, ig = 0, all = 0, cv = 0, ac = 0, fd = 0;
                        for (int d = d0; d < d1; d++)
                        {
                            FeelDay day = run.Days[d];
                            n++;
                            a1 += day.Sittings; a2 += day.Taps; a3 += day.Decisions; fd += day.FightDecisions; a4 += Bits(day.Systems);
                            a5 += day.WalledSittings; a6 += day.Clears; a7 += day.ChoiceClears;
                            ig += day.IdleGold; all += day.IdleGold + day.ActiveGold; cv += day.Conversions; ac += day.Ascensions;
                        }
                        sit.Add(a1 / n); taps.Add(a2 / n); dec.Add(a3 / n); fdec.Add(fd / n); sys.Add(a4 / n); walled.Add(a5 / n);
                        wallH.Add(a5 / n * 24.0 / cell.Arch.SittingsPerDay); clr.Add(a6 / n); cclr.Add(a7 / n);
                        stg.Add(run.Days[d1 - 1].StageAtEnd); rat.Add(run.Days[d1 - 1].Ratio); idle.Add(all > 0 ? ig / all : 0);
                        conv.Add(cv / n); asc.Add(ac / n);
                    }
                    Line("  " + ((d0 + 1) + "-" + d1).PadRight(8) + FeelF(FeelMedian(sit), "0.0").PadLeft(9) + FeelF(FeelMedian(taps), "0").PadLeft(6)
                         + FeelF(FeelMedian(dec), "0.0").PadLeft(11) + FeelF(FeelMedian(fdec), "0.0").PadLeft(7) + FeelF(FeelMedian(sys), "0.0").PadLeft(13)
                         + FeelF(FeelMedian(walled), "0.0").PadLeft(13) + FeelF(FeelMedian(wallH), "0.0").PadLeft(8)
                         + FeelF(FeelMedian(clr), "0.00").PadLeft(8) + FeelF(FeelMedian(cclr), "0.00").PadLeft(12)
                         + FeelStageCode(db, FeelMedian(stg)).PadLeft(11) + ("x" + FeelF(FeelMedian(rat), "0.00")).PadLeft(11)
                         + FeelPct(FeelMedian(idle)).PadLeft(11) + FeelF(FeelMedian(conv), "0.0").PadLeft(6) + FeelF(FeelMedian(asc), "0.0").PadLeft(5));
                }
            }
        }

        /// <summary>One row per variant and archetype: where the player stands at day 60 and at the end.</summary>
        private static void FeelReportSummary(ContentDatabase db, List<FeelCell> cells, List<FeelVariant> variants)
        {
            Line("");
            Line("SUMMARY, median over seeds (days 1-60 unless named)");
            Line("  var arch          stage@30 stage@60 stage@cap  done day  stuck  out-of-things  fight/sit  build/sit  choice clr  idle gold  systems/wk  walled sit.  first conv  first asc  x@3-12  x@6-12  probes/run  objectives");
            for (int c = 0; c < cells.Count; c++)
            {
                FeelCell cell = cells[c];
                List<double> s30 = new List<double>(), s60 = new List<double>(), scap = new List<double>(), bps = new List<double>(), done = new List<double>(), outd = new List<double>(),
                             dps = new List<double>(), cc = new List<double>(), idle = new List<double>(), spw = new List<double>(),
                             ws = new List<double>(), fc = new List<double>(), fa = new List<double>(), r312 = new List<double>(),
                             r612 = new List<double>(), probes = new List<double>(), obj = new List<double>();
                int stuck = 0;
                for (int r = 0; r < cell.Runs.Count; r++)
                {
                    FeelRun run = cell.Runs[r];
                    s30.Add(run.Days[29].StageAtEnd); s60.Add(run.Days[59].StageAtEnd); scap.Add(run.Days[run.Days.Length - 1].StageAtEnd);
                    done.Add(run.DoneDay >= 0 ? run.DoneDay : 9999);
                    if (run.StuckAt >= 0) stuck++;
                    outd.Add(FeelOutOfThingsDay(run));
                    FeelWindow wnd = FeelWindowOf(run, 0, 60);
                    dps.Add(wnd.Sittings > 0 ? wnd.FightDecisions / (double)wnd.Sittings : 0);
                    bps.Add(wnd.Sittings > 0 ? (wnd.Decisions - wnd.FightDecisions) / (double)wnd.Sittings : 0);
                    cc.Add(wnd.Clears > 0 ? wnd.ChoiceClears / (double)wnd.Clears : 0);
                    idle.Add(wnd.Gold > 0 ? wnd.IdleGold / (double)wnd.Gold : 0);
                    spw.Add(wnd.SystemsPerWeek);
                    ws.Add(wnd.Sittings > 0 ? wnd.Walled / (double)wnd.Sittings : 0);
                    fc.Add(run.FirstFusionDay >= 0 ? run.FirstFusionDay + 1 : 9999);
                    fa.Add(run.FirstAscendDay >= 0 ? run.FirstAscendDay + 1 : 9999);
                    float x;
                    r312.Add(run.EntryRatio.TryGetValue("3-12", out x) ? x : double.NaN);
                    r612.Add(run.EntryRatio.TryGetValue("6-12", out x) ? x : double.NaN);
                    probes.Add(run.Probes);
                    obj.Add(run.ObjectivesOffered > 0 ? run.ObjectivesMet / (double)run.ObjectivesOffered : double.NaN);
                }
                Line("  " + cell.Variant.Key.PadRight(4) + cell.Arch.Name.PadRight(12) + FeelStageCode(db, FeelMedian(s30)).PadLeft(10)
                     + FeelStageCode(db, FeelMedian(s60)).PadLeft(9) + FeelStageCode(db, FeelMedian(scap)).PadLeft(10) + FeelDayText(FeelMedian(done)).PadLeft(10)
                     + (stuck + "/" + cell.Runs.Count).PadLeft(7) + FeelDayText(FeelMedian(outd)).PadLeft(15)
                     + FeelF(FeelMedian(dps), "0.00").PadLeft(11) + FeelF(FeelMedian(bps), "0.00").PadLeft(11) + FeelPct(FeelMedian(cc)).PadLeft(12) + FeelPct(FeelMedian(idle)).PadLeft(11)
                     + FeelF(FeelMedian(spw), "0.0").PadLeft(12) + FeelPct(FeelMedian(ws)).PadLeft(13)
                     + FeelDayText(FeelMedian(fc)).PadLeft(12) + FeelDayText(FeelMedian(fa)).PadLeft(11)
                     + FeelRatioText(r312).PadLeft(8) + FeelRatioText(r612).PadLeft(8) + FeelF(FeelMedian(probes), "0").PadLeft(12)
                     + FeelObjText(obj).PadLeft(12));
            }
        }

        private static string FeelDayText(double d) { return d >= 9999 ? "never" : FeelF(d, "0"); }

        private static string FeelRatioText(List<double> xs)
        {
            List<double> ok = new List<double>();
            for (int i = 0; i < xs.Count; i++) if (!double.IsNaN(xs[i])) ok.Add(xs[i]);
            return ok.Count * 2 < xs.Count ? "-" : "x" + FeelF(FeelMedian(ok), "0.00");
        }

        private static string FeelObjText(List<double> xs)
        {
            List<double> ok = new List<double>();
            for (int i = 0; i < xs.Count; i++) if (!double.IsNaN(xs[i])) ok.Add(xs[i]);
            return ok.Count == 0 ? "-" : FeelPct(FeelMedian(ok));
        }

        private sealed class FeelWindow
        {
            public long Sittings, Decisions, FightDecisions, Clears, ChoiceClears, Walled, Gold, IdleGold;
            public double SystemsPerWeek;
        }

        private static FeelWindow FeelWindowOf(FeelRun run, int d0, int d1)
        {
            FeelWindow w = new FeelWindow();
            double weeks = 0, sys = 0;
            for (int wk = d0; wk < d1; wk += 7)
            {
                int bits = 0; bool played = false;
                for (int d = wk; d < Math.Min(d1, wk + 7); d++) { bits |= run.Days[d].Systems; played |= run.Days[d].Played; }
                if (!played) continue;
                weeks++;
                sys += Bits(bits);
            }
            for (int d = d0; d < d1; d++)
            {
                FeelDay day = run.Days[d];
                w.Sittings += day.Sittings; w.Decisions += day.Decisions; w.FightDecisions += day.FightDecisions; w.Clears += day.Clears; w.ChoiceClears += day.ChoiceClears;
                w.Walled += day.WalledSittings; w.Gold += day.IdleGold + day.ActiveGold; w.IdleGold += day.IdleGold;
            }
            w.SystemsPerWeek = weeks > 0 ? sys / weeks : 0;
            return w;
        }

        /// <summary>The first day from which seven days in a row hold no stage clear and no decision, or the day the
        /// campaign ran out (cleared, or STUCK); the cap plus one when neither happens inside the cap.</summary>
        private static double FeelOutOfThingsDay(FeelRun run)
        {
            int quiet = 0;
            int end = run.LastDay;
            for (int d = 0; d < Math.Min(end, run.Days.Length); d++)
            {
                if (run.Days[d].Clears == 0 && run.Days[d].Decisions == 0) quiet++;
                else quiet = 0;
                if (quiet >= 7) return d - 6 + 1;
            }
            if (run.DoneDay >= 0 || run.StuckAt >= 0) return end + 1;
            return 9999;
        }

        /// <summary>How every wall fell, over every walk of a cell.</summary>
        private static void FeelReportWalls(List<FeelCell> cells)
        {
            Line("");
            Line("WALLS, every wall of every walk (free = never stopped the player; ahead = never stopped because the line was changed to the");
            Line("       answer first; choice = fell after a decision made since the last stop; wait = fell with no decision since the last stop;");
            Line("       stuck = never fell). Answered = the line carried the variant's answer when it fell.");
            Line("  var arch           walls   free  ahead  choice   wait  stuck   walled sittings/wall  answered  answer owned at entry");
            for (int c = 0; c < cells.Count; c++)
            {
                FeelCell cell = cells[c];
                int n = 0, free = 0, ahead = 0, choice = 0, wait = 0, stuck = 0, sittings = 0, answered = 0, reachable = 0, warded = 0;
                for (int r = 0; r < cell.Runs.Count; r++)
                {
                    FeelRun run = cell.Runs[r];
                    for (int i = 0; i < run.Walls.Count; i++)
                    {
                        FeelWall w = run.Walls[i];
                        n++;
                        if (w.Kind == 0) free++; else if (w.Kind == 4) ahead++; else if (w.Kind == 1) choice++; else if (w.Kind == 2) wait++; else stuck++;
                        sittings += w.WalledSittings;
                        if (w.Answered) answered++;
                    }
                    reachable += run.AnswerableWalls;
                    warded += cell.Variant.Ward ? run.Walls.Count : 0;
                }
                Line("  " + cell.Variant.Key.PadRight(4) + cell.Arch.Name.PadRight(12) + n.ToString().PadLeft(8) + free.ToString().PadLeft(7) + ahead.ToString().PadLeft(7)
                     + choice.ToString().PadLeft(8) + wait.ToString().PadLeft(7) + stuck.ToString().PadLeft(7)
                     + FeelF(n > 0 ? sittings / (double)n : 0, "0.0").PadLeft(23)
                     + (cell.Variant.Ward ? FeelPct(n > 0 ? answered / (double)n : 0) : "-").PadLeft(10)
                     + (cell.Variant.Ward ? FeelPct(warded > 0 ? reachable / (double)warded : 0) : "-").PadLeft(23));
            }
        }

        /// <summary>
        /// THE FEEL SCORE, 0 to 100, over days 1 to 60, defined in Docs/FEEL-STUDY-R80.md section 3. Every term is
        /// pooled over the seeds of a cell (sums, then the share), so a cell where few walls stop anyone is not
        /// decided by which seed happens to be the median.
        ///   D 25 x min(1, fight decisions per sitting)            a sitting asks something about the next fight
        ///   P 25 x share of stage clears that needed a choice     the stage stopped the player and fell after a decision,
        ///                                                         or an answer wall was answered by a line change first
        ///   W 20 x share of all walls met that were broken by    a choice (after a stop, or ahead); a wall that never
        ///          a choice                                       asked (free) or fell to waiting counts against it
        ///   V 15 x min(1, distinct systems touched per week / 9)
        ///   F 15 x friction: 1 at a walled share of sittings from 10% to 30%, falling to 0 at 0% and at 60%; a walk
        ///          that gives up before day 60 counts every sitting it would still have had as walled (a stuck
        ///          player is at the wall, not in good friction)
        /// </summary>
        private static void FeelReportScore(List<FeelCell> cells, List<FeelVariant> variants)
        {
            Line("");
            Line("FEEL SCORE (days 1-60, pooled over seeds; see Docs/FEEL-STUDY-R80.md section 3)");
            Line("  var arch          fight/sit  choice clr  walls by choice  systems/wk  walled  |  D    P    W    V    F   | score");
            Dictionary<string, double> byVariant = new Dictionary<string, double>();
            Dictionary<string, int> counted = new Dictionary<string, int>();
            for (int c = 0; c < cells.Count; c++)
            {
                FeelCell cell = cells[c];
                long sit = 0, fight = 0, clears = 0, choiceClears = 0, walled = 0, stopped = 0, byChoice = 0, frSit = 0, frWalled = 0;
                List<double> spw = new List<double>();
                for (int r = 0; r < cell.Runs.Count; r++)
                {
                    FeelRun run = cell.Runs[r];
                    FeelWindow w = FeelWindowOf(run, 0, 60);
                    sit += w.Sittings; fight += w.FightDecisions; clears += w.Clears; choiceClears += w.ChoiceClears; walled += w.Walled;
                    spw.Add(w.SystemsPerWeek);
                    frSit += w.Sittings; frWalled += w.Walled;
                    if (run.StuckAt >= 0 && run.LastDay < 60)
                    {
                        long lost = (60 - run.LastDay) * (long)cell.Arch.SittingsPerDay;
                        frSit += lost; frWalled += lost;
                    }
                    for (int i = 0; i < run.Walls.Count; i++)
                    {
                        // Every wall met counts, free ones too: one stop in twelve walks must not score like a full term.
                        if (run.Walls[i].Day >= 60) continue;
                        stopped++;
                        if (run.Walls[i].Kind == 1 || run.Walls[i].Kind == 4) byChoice++;
                    }
                }
                double fps = sit > 0 ? fight / (double)sit : 0, cc = clears > 0 ? choiceClears / (double)clears : 0,
                       wc = stopped > 0 ? byChoice / (double)stopped : 0, ws = frSit > 0 ? frWalled / (double)frSit : 0, sp = FeelMedian(spw);
                double D = 25 * Math.Min(1, fps), P = 25 * cc, W = 20 * wc, V = 15 * Math.Min(1, sp / 9), F = 15 * FeelFriction(ws);
                double score = D + P + W + V + F;
                Line("  " + cell.Variant.Key.PadRight(4) + cell.Arch.Name.PadRight(12) + FeelF(fps, "0.00").PadLeft(11)
                     + FeelPct(cc).PadLeft(12) + (FeelPct(wc) + " of " + stopped).PadLeft(17) + FeelF(sp, "0.0").PadLeft(12)
                     + FeelPct(ws).PadLeft(8) + "  |" + FeelF(D, "0").PadLeft(4) + FeelF(P, "0").PadLeft(5) + FeelF(W, "0").PadLeft(5)
                     + FeelF(V, "0").PadLeft(5) + FeelF(F, "0").PadLeft(5) + "   |" + FeelF(score, "0").PadLeft(6)
                     + (cell.Arch.Sensitivity ? "   (sensitivity, not in the mean)" : ""));
                if (cell.Arch.Sensitivity) continue;
                double had; int n;
                byVariant.TryGetValue(cell.Variant.Key, out had);
                counted.TryGetValue(cell.Variant.Key, out n);
                byVariant[cell.Variant.Key] = had + score;
                counted[cell.Variant.Key] = n + 1;
            }
            Line("");
            Line("  variant mean over the four archetypes:");
            for (int v = 0; v < variants.Count; v++)
            {
                double s; int n;
                if (byVariant.TryGetValue(variants[v].Key, out s) && counted.TryGetValue(variants[v].Key, out n) && n > 0)
                    Line("    " + variants[v].Key + "  " + FeelF(s / n, "0.0") + "  " + variants[v].Name);
            }
        }

        private static double FeelFriction(double walledShare)
        {
            if (walledShare <= 0) return 0;
            if (walledShare < 0.10) return walledShare / 0.10;
            if (walledShare <= 0.30) return 1;
            if (walledShare >= 0.60) return 0;
            return (0.60 - walledShare) / 0.30;
        }
    }
}
