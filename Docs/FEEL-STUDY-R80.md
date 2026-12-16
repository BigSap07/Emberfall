# Feel study R80: what would make the campaign a choice and not a tap loop

Measurement record of 2026-10-27. It answers one question: which rule change makes the campaign ask the player
for choices that matter, without stranding the player who never makes any? It changes no game file and no
content. The instrument is a new harness study, `RunFeelStudy` in `Tools/DevHarness/FeelStudy.cs`, which plays
the real Core rules headless. Every variant is a switch inside the study only.

## The short answer

- **Today the campaign asks nothing.** The engaged player is stopped by 1 of 144 walls in 12 walks. Fight
  decisions (a changed line, talent or armor) come at about 0.4 per sitting, and the clears that needed a choice
  are 0%. Idle pays 79 to 95% of all gold. Feel score **A = 18.4** of 100.
- **The casual stall is the level cap, not the walls.** A player who never ascends is held by
  `levelCapsBelowFiveStars` and `fiveStarLevelCaps` in `balance.json` near chapter 2. CASUAL is stuck in 12 of
  12 walks at 2-3, SPAMMER at 2-4. The same casual with two more buttons, AUTO BEST and a tap on ASCEND whenever
  it lights (row CASUAL+), reaches 2-12 by day 60 and 6-6 by day 200, stuck in 1 of 12. That fixes the stall. It
  does not make a single choice, so it does not move the feel score, and it is outside the variant list.
- **Walls that need a specific answer are the only lever that moves the score** (plus 10 to 13 points). Fusion
  caps (C) and stage objectives (D) move it by 1.3 points or less.
- **On its own, an answer wall strands the player who never chooses** (B: CASUAL+ stuck in 12 of 12 walks at
  2-8, against 1 of 12 under today's rules). A wall that **wears down** while the player sits at it keeps almost
  the whole gain and strands nobody.
- **Ship first: E0, answer walls that wear down.** Each wall names one answer and shows it before the fight.
  Without the answer the wall is harder. With it the wall is at most a little harder than today. Over 6 walled
  sittings the extra fades back to today's stage, so waiting always gets through. Score **E0 = 30.6**, against 18.4 today. The
  extras built on top of it (more sweep gold and idle shards while walled, fusion caps, objectives) add nothing
  the 12 seeds can tell apart from noise. Cost: about 7 Core files, 2 UI files, one additive save field, and
  content for 12 walls. Section 7 has the list.

## 1. What was measured, and how

**The rules are the game's own.** Each walk is a fresh `GameSession` on the shipped content, played with the
same steps as the reference walk (`SimulateEconomy`): the stage ladder through `CampaignWaveGenerator.BuildBattle`
and `CombatSimulation.Run`, idle through `ClaimIdle`, summons, level-ups through `SpendGold`, conversion and
ascension through the session's own buttons, and the daily loop and free Road through `DailyLoopWalkStep` with
the loop on. A sitting fights a fixed battle budget and ends after 8 losses in a row
(`EconomyMaxConsecutiveLossesPerSession`), like the reference walk. Walks run 200 days so the done day and the
stuck day can be seen. **Every table and the score cover days 1 to 60.** 12 seeds per cell (`WalkSeed`). The
whole grid, 8 variants by 5 archetypes by 12 seeds, is 480 walks in about 155 seconds. A rerun gives the same
bytes.

**The archetypes.** "Uses" is everything the archetype touches beyond pulls, level-ups and AUTO FILL, which all
of them press. AUTO FILL is the game's only automatic line button: `OnAutoFillA2` calls
`PlayerProfile.NormaliseTeam`, which fills empty slots and nothing more.

| Archetype | Sittings a day | Battles a sitting | Uses |
|---|---|---|---|
| SPAMMER | 6 | 60 | nothing: clears the next stage the moment it may, never opens another screen |
| CASUAL | 3 | 15 | daily loop, sweep of the last cleared stage when walled |
| ENGAGED | 2 | 40 | everything: line by aspect and role (`FeelChooseLine`), formation order, talents, armor, conversion, ascension |
| OPTIMIZER | 4 | 40 | everything, plus a probe: when a battle stopped it, it tries other lines and talents on that battle with fixed seeds and keeps the best |
| CASUAL+ | 3 | 15 | CASUAL plus a pretend AUTO BEST (five highest-Power heroes) and a tap on ASCEND whenever it lights. A sensitivity row, kept out of every mean |

**What counts.** A *tap* is any press. A *decision* is a tap that changes the outcome: a changed line, talent or
armor (a *fight decision*, compared by a signature of the line before and after the sitting's choices), or a
conversion or ascension (a *build decision*). Pulls and level-ups are taps. A *system* is one of 12 (campaign,
idle, summon, levels, line, armor, talent, fusion, ascension, sweep, daily loop, objectives). A sitting is
*walled* when 8 losses in a row stop it. *Wall h* is the hours of a day the player's next stage is walled.
*Stuck* means 10 days with no power growth and no decision; the walk gives up there. *Out of things* is the
first day of 7 in a row with no clear and no decision, or the stuck or done day.

**The walls** are the stages flagged boss or miniboss from stage 4 on: 1-6, 1-12, and so on to 6-12, 12 in all.

**How a wall is made to want an answer.** The game has no "answer" rule yet, so the study models one. Stage 6
walls want two front-role heroes in the two front slots. Stage 12 walls (and 1-12) want two heroes whose aspect
beats the wall's main aspect (`AspectChart.Beats`). An unanswered wall is warded: each enemy is raised to the
lowest level whose `StatMath.PowerScore` reaches m times its own (`FeelApplyWard`). The factor m comes from a
calibration pass (`FeelCalibrate`): the engaged player walks without any ward, the study takes the median entry
power over `recommendedPower` at each wall, and sets m so the unanswered wall sits at 0.85 of what that player
brings. Answered, the wall keeps only 0.6 of the extra. So the ward does not test the stage's own numbers, which
the engaged player outgrows by x6. It tests whether the line carries the answer.

| Wall | 1-6 | 1-12 | 2-6 | 2-12 | 3-6 | 3-12 | 4-6 | 4-12 | 5-6 | 5-12 | 6-6 | 6-12 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| engaged entry power over recommended, today | x1.06 | x0.97 | x1.91 | x2.88 | x4.32 | x6.01 | x6.16 | x6.05 | x6.11 | x6.17 | x6.34 | x5.96 |
| same, on C's capped fusion | x1.06 | x0.92 | x1.68 | x2.72 | x3.06 | x3.08 | x3.85 | x4.74 | x5.64 | x6.19 | x6.27 | x5.84 |

## 2. Today, per day

Each line is the median over 12 seeds of a week's daily mean. *fight* is fight decisions a day. *power/rec* is
team power over the stage's `recommendedPower`. *idle gold* is idle's share of all gold earned.

**SPAMMER**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 5.9 | 202 | 0.0 | 0.0 | 4.0 | 3.1 | 12.6 | 1.57 | 0.00 | 1-11 | x0.91 | 85% | 0.0 | 0.0 |
| 8-14 | 6.0 | 182 | 0.0 | 0.0 | 3.3 | 4.2 | 16.9 | 0.57 | 0.00 | 2-3 | x0.93 | 94% | 0.0 | 0.0 |
| 15-21 | 6.0 | 100 | 0.0 | 0.0 | 3.0 | 5.4 | 21.4 | 0.07 | 0.00 | 2-4 | x0.92 | 99% | 0.0 | 0.0 |
| 22-28 | 2.3 | 29 | 0.0 | 0.0 | 1.5 | 2.3 | 9.1 | 0.00 | 0.00 | 2-4 | x0.92 | 100% | 0.0 | 0.0 |
| 29-35 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 36-42 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 43-49 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 50-56 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 57-60 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |

**CASUAL**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 2.9 | 48 | 0.0 | 0.0 | 5.0 | 0.0 | 0.0 | 0.71 | 0.00 | 1-5 | x1.11 | 84% | 0.0 | 0.0 |
| 8-14 | 3.0 | 57 | 0.0 | 0.0 | 5.0 | 0.0 | 0.0 | 0.57 | 0.00 | 1-9 | x1.10 | 87% | 0.0 | 0.0 |
| 15-21 | 3.0 | 58 | 0.0 | 0.0 | 4.1 | 0.0 | 0.0 | 0.43 | 0.00 | 1-12 | x1.02 | 91% | 0.0 | 0.0 |
| 22-28 | 3.0 | 60 | 0.0 | 0.0 | 4.0 | 0.0 | 0.0 | 0.29 | 0.00 | 2-2 | x0.92 | 93% | 0.0 | 0.0 |
| 29-35 | 3.0 | 58 | 0.0 | 0.0 | 4.5 | 0.9 | 6.9 | 0.07 | 0.00 | 2-2 | x0.92 | 91% | 0.0 | 0.0 |
| 36-42 | 1.6 | 30 | 0.0 | 0.0 | 3.0 | 0.8 | 6.3 | 0.00 | 0.00 | 2-3 | x0.92 | 93% | 0.0 | 0.0 |
| 43-49 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-3 | x0.92 | 0% | 0.0 | 0.0 |
| 50-56 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-3 | x0.92 | 0% | 0.0 | 0.0 |
| 57-60 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-3 | x0.92 | 0% | 0.0 | 0.0 |

**ENGAGED**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 1.9 | 81 | 2.0 | 1.8 | 5.9 | 0.0 | 0.0 | 1.14 | 0.00 | 1-8 | x1.05 | 74% | 0.3 | 0.0 |
| 8-14 | 2.0 | 90 | 2.6 | 1.4 | 6.6 | 0.0 | 0.0 | 0.71 | 0.00 | 2-1 | x1.26 | 82% | 0.8 | 0.3 |
| 15-21 | 2.0 | 91 | 2.0 | 0.6 | 6.4 | 0.0 | 0.0 | 0.57 | 0.00 | 2-5 | x1.83 | 83% | 1.1 | 0.4 |
| 22-28 | 2.0 | 96 | 2.6 | 0.3 | 6.7 | 0.0 | 0.0 | 0.43 | 0.00 | 2-8 | x2.39 | 83% | 1.4 | 0.7 |
| 29-35 | 2.0 | 100 | 2.9 | 0.4 | 6.6 | 0.0 | 0.0 | 0.57 | 0.00 | 2-12 | x2.95 | 82% | 1.9 | 0.7 |
| 36-42 | 2.0 | 109 | 3.9 | 0.6 | 6.6 | 0.0 | 0.0 | 0.43 | 0.00 | 3-3 | x3.77 | 83% | 2.6 | 1.1 |
| 43-49 | 2.0 | 112 | 4.3 | 0.5 | 6.9 | 0.0 | 0.0 | 0.57 | 0.00 | 3-7 | x4.43 | 83% | 2.8 | 0.7 |
| 50-56 | 2.0 | 123 | 5.4 | 0.6 | 7.0 | 0.0 | 0.0 | 0.43 | 0.00 | 3-10 | x5.72 | 82% | 3.7 | 1.1 |
| 57-60 | 2.0 | 122 | 5.4 | 0.3 | 6.5 | 0.0 | 0.0 | 0.50 | 0.00 | 3-12 | x5.82 | 84% | 4.0 | 0.8 |

**OPTIMIZER**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 3.9 | 158 | 3.5 | 2.6 | 6.7 | 0.1 | 0.9 | 1.71 | 0.00 | 1-12 | x1.14 | 71% | 0.6 | 0.1 |
| 8-14 | 4.0 | 175 | 3.6 | 1.4 | 7.5 | 0.0 | 0.0 | 1.00 | 0.00 | 2-7 | x1.95 | 79% | 1.6 | 0.6 |
| 15-21 | 4.0 | 187 | 4.9 | 0.9 | 7.3 | 0.0 | 0.0 | 1.00 | 0.00 | 3-2 | x3.06 | 78% | 2.9 | 1.2 |
| 22-28 | 4.0 | 208 | 7.3 | 1.2 | 7.1 | 0.0 | 0.0 | 1.00 | 0.00 | 3-9 | x4.22 | 79% | 4.3 | 1.6 |
| 29-35 | 4.0 | 232 | 9.6 | 1.1 | 7.6 | 0.0 | 0.0 | 1.00 | 0.00 | 4-4 | x5.98 | 80% | 6.3 | 1.9 |
| 36-42 | 4.0 | 237 | 11.1 | 0.5 | 6.5 | 0.0 | 0.0 | 1.00 | 0.00 | 4-11 | x6.12 | 79% | 8.7 | 1.9 |
| 43-49 | 4.0 | 269 | 13.7 | 0.9 | 6.1 | 0.0 | 0.0 | 1.00 | 0.00 | 5-6 | x6.16 | 79% | 12.0 | 1.0 |
| 50-56 | 4.0 | 310 | 17.7 | 0.8 | 5.5 | 0.0 | 0.0 | 1.00 | 0.00 | 6-1 | x6.25 | 77% | 16.4 | 0.1 |
| 57-60 | 4.0 | 335 | 21.0 | 1.8 | 5.5 | 0.0 | 0.0 | 1.00 | 0.00 | 6-5 | x6.34 | 81% | 19.0 | 0.0 |

**What the rows say.**
- SPAMMER and CASUAL stop growing in the third and sixth week: no ascension, so the level cap holds them. Their
  only "wall" is that cap. Spam sittings after that are pure time at a wall (21 hours a day for SPAMMER in week 3).
- ENGAGED is never walled. Its power runs from x1.05 to x5.8 of recommended, so every stage falls at the first
  try. Its decisions grow (2 to 5.4 a day), but nearly all of the growth is conversion and ascension, which
  the walls never ask for. Fight decisions fall from 1.8 a day in week 1 to 0.3 by week 9.
- OPTIMIZER clears a stage a day from week 2 and is done on day 66.
- **Campaign pace is set by the battle count, not by power.** A stage costs about 160 battles of ladder at any
  power. ENGAGED (80 battles a day) and OPTIMIZER (160 a day) are each one stage a day or every two days,
  whatever their power.

## 3. The feel score

The score is 0 to 100 over days 1 to 60, from five terms. Each is pooled over the seeds of a cell: sums first,
then the share.

| Term | Weight | Measures | Formula |
|---|---|---|---|
| D, decisions | 25 | a sitting asks something about the next fight | min(1, fight decisions per sitting) |
| P, progress by choice | 25 | stage clears that needed a choice | share of clears that fell after a stop and a decision made since it, or an answer wall answered before the first loss |
| W, walls by choice | 20 | walls broken by a choice, not by waiting or by power | (choice + ahead) over every wall met before day 60 |
| V, variety | 15 | how much of the game a week touches | min(1, distinct systems a week / 9) |
| F, friction | 15 | walls that stop, but not for long | 1 at 10 to 30% of sittings walled, falling to 0 at 0% and at 60%; a walk stuck before day 60 counts each sitting it would still have had as walled |

**What it cannot measure, plainly.**
- **Fun, surprise and readability.** It counts choices; it cannot tell whether a choice was interesting, or
  whether the player understood why the line lost. A wall that wants "two front heroes" may read as a chore.
- **The answer preview.** The answer-wall variants assume the game shows each wall's answer before the fight.
  Most of the engaged player's choice clears are "ahead" (answered before the first loss), and they only happen
  with a preview. Without it, those walls would cost a loss first, or a guide. The owner dropped this assumption in
  R86 (the game does not tell the player what a wall needs); section 7, "As built (R86)", has the walk without it.
- **The model of an answer.** The ward is a power multiplier on enemy level that the answer partly removes. A
  real rule (a shield only the front can break, a damage type) would fight differently. Raising enemy level also
  raises enemy speed (0.35 a level), so a warded wall changes turn order a little.
- **The aspect tiebreak.** `AspectChart.Advantage` is 1.10 and `Disadvantage` 0.92. `DESIGN-ASPECTS.md` meant aspect
  as a tiebreak, not an answer. A counter-aspect answer pushes it into a role the design record did not intend.
- **The decision model.** The study's line picker (`FeelChooseLine`) and probe (`FeelProbe`) are a ceiling and a
  floor of real skill, not a player. A real engaged player will miss answers and find ones the picker cannot.
- **One calibration pass.** The ward factors come from today's engaged curve; a variant that changes power
  (C) gets its own pass, but no factor is tuned per variant after that.
- **Social, collection and story pull.** None of it is in the walk.
- **Time per sitting.** A sitting is a count, not minutes.

## 4. Results per variant and archetype

The variants:

| Key | Name | What it switches on |
|---|---|---|
| A | current rules | nothing |
| B | walls want an answer | the answer ward on every wall |
| C | fusion pacing capped | at most one conversion every 4 days, ascension tier capped by chapter |
| D | stage objectives | 3 optional objectives a stage (no lost battle, two counter heroes, last battle within 8 rounds), each paying 0.34 of the first-clear purse once |
| E | answer walls that wear down, waiting pays | B, plus the ward fades to 1 over 6 walled sittings, plus 1.5 times sweep gold and idle shards while walled |
| F | E on the capped curve, plus objectives | E, C and D together, ward calibrated on C's curve |
| E0 | answer walls that wear down | E without the sweep and idle bonus |
| F0 | F without objectives | F without D |

Belgian rule: no variant buys or rolls anything for money. D's objectives pay from the stage's own first-clear
purse. E's bonus is ordinary sweep gold and idle shards.

### Summary, median over 12 seeds

`stage@cap` is the stage on day 200 (`done` when the campaign is cleared). `walled` is the share of sittings
walled. `x@3-12` and `x@6-12` are entry power over recommended at those walls.

| var | arch | stage@30 | stage@60 | stage@cap | done day | stuck | out of things | fight/sit | build/sit | choice clr | idle gold | systems/wk | walled | first conv | first asc | x@3-12 | x@6-12 | probes | objectives met |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A | SPAMMER | 2-4 | 2-4 | 2-4 | never | 12/12 | 17 | 0.00 | 0.00 | 0% | 95% | 3.5 | 75% | never | never | - | - | 0 | - |
| A | CASUAL | 2-2 | 2-3 | 2-3 | never | 12/12 | 29 | 0.00 | 0.00 | 0% | 91% | 4.7 | 10% | never | never | - | - | 0 | - |
| A | ENGAGED | 2-9 | 3-12 | done | 130 | 0/12 | 131 | 0.39 | 1.33 | 0% | 83% | 8.6 | 0% | 5 | 9 | x6.01 | x5.96 | 0 | - |
| A | OPTIMIZER | 3-11 | 6-5 | done | 66 | 0/12 | 67 | 0.32 | 2.12 | 1% | 79% | 8.3 | 0% | 4 | 5 | x4.57 | x5.94 | 16 | - |
| A | CASUAL+ | 2-3 | 2-12 | 6-6 | never | 1/12 | never | 0.00 | 0.00 | 0% | 90% | 5.2 | 0% | never | 25 | x2.95 | - | 0 | - |
| B | SPAMMER | 1-11 | 1-11 | 1-11 | never | 12/12 | 3 | 0.00 | 0.00 | 0% | 96% | 3.5 | 88% | never | never | - | - | 0 | - |
| B | CASUAL | 1-11 | 1-11 | 1-11 | never | 12/12 | 20 | 0.00 | 0.00 | 0% | 82% | 5.4 | 25% | never | never | - | - | 0 | - |
| B | ENGAGED | 2-7 | 3-10 | done | 134 | 0/12 | 135 | 0.42 | 1.21 | 9% | 83% | 8.7 | 4% | 9 | 10 | x5.86 | x5.77 | 0 | - |
| B | OPTIMIZER | 3-7 | 5-12 | done | 71 | 0/12 | 72 | 0.43 | 1.76 | 11% | 79% | 9.2 | 8% | 5 | 8 | x5.07 | x5.86 | 342 | - |
| B | CASUAL+ | 2-2 | 2-6 | 2-8 | never | 12/12 | 38 | 0.00 | 0.00 | 0% | 87% | 5.4 | 13% | never | 31 | - | - | 0 | - |
| C | SPAMMER | 2-4 | 2-4 | 2-4 | never | 12/12 | 17 | 0.00 | 0.00 | 0% | 95% | 3.5 | 75% | never | never | - | - | 0 | - |
| C | CASUAL | 2-2 | 2-3 | 2-3 | never | 12/12 | 29 | 0.00 | 0.00 | 0% | 91% | 4.7 | 10% | never | never | - | - | 0 | - |
| C | ENGAGED | 2-9 | 3-12 | done | 131 | 0/12 | 132 | 0.35 | 0.26 | 0% | 83% | 7.9 | 0% | 5 | 13 | x3.08 | x5.84 | 0 | - |
| C | OPTIMIZER | 3-10 | 6-4 | done | 67 | 0/12 | 68 | 0.33 | 0.22 | 0% | 79% | 8.6 | 2% | 4 | 10 | x3.05 | x5.72 | 80 | - |
| C | CASUAL+ | 2-3 | 2-12 | 6-6 | never | 1/12 | never | 0.00 | 0.00 | 0% | 90% | 5.2 | 0% | never | 25 | x2.95 | - | 0 | - |
| D | SPAMMER | 2-4 | 2-4 | 2-4 | never | 12/12 | 16 | 0.00 | 0.00 | 0% | 95% | 4.0 | 75% | never | never | - | - | 0 | 23% |
| D | CASUAL | 2-2 | 2-2 | 2-2 | never | 12/12 | 29 | 0.00 | 0.00 | 0% | 89% | 5.2 | 10% | never | never | - | - | 0 | 43% |
| D | ENGAGED | 2-9 | 3-12 | done | 130 | 0/12 | 131 | 0.36 | 1.52 | 0% | 81% | 9.6 | 0% | 5 | 10 | x6.02 | x5.86 | 0 | 70% |
| D | OPTIMIZER | 3-11 | 6-5 | done | 66 | 0/12 | 67 | 0.31 | 2.72 | 0% | 76% | 9.2 | 1% | 3 | 6 | x4.97 | x6.00 | 24 | 68% |
| D | CASUAL+ | 2-3 | 2-12 | 6-6 | never | 2/12 | never | 0.00 | 0.00 | 0% | 89% | 6.2 | 0% | never | 23 | x2.94 | - | 0 | 71% |
| E | SPAMMER | 2-4 | 2-4 | 2-4 | never | 12/12 | 19 | 0.00 | 0.00 | 0% | 95% | 3.5 | 75% | never | never | - | - | 0 | - |
| E | CASUAL | 2-1 | 2-2 | 2-2 | never | 12/12 | 35 | 0.00 | 0.00 | 0% | 88% | 5.2 | 13% | never | never | - | - | 0 | - |
| E | ENGAGED | 2-8 | 3-11 | done | 133 | 0/12 | 134 | 0.45 | 1.26 | 7% | 83% | 8.8 | 3% | 7 | 11 | x5.85 | x5.87 | 0 | - |
| E | OPTIMIZER | 3-8 | 6-2 | done | 69 | 0/12 | 70 | 0.44 | 1.92 | 11% | 79% | 9.2 | 4% | 4 | 7 | x4.91 | x5.84 | 234 | - |
| E | CASUAL+ | 2-2 | 2-10 | 5-12 | never | 2/12 | never | 0.00 | 0.00 | 0% | 89% | 5.6 | 3% | never | 23 | x3.21 | - | 0 | - |
| F | SPAMMER | 2-4 | 2-4 | 2-4 | never | 12/12 | 16 | 0.00 | 0.00 | 0% | 95% | 4.0 | 74% | never | never | - | - | 0 | 23% |
| F | CASUAL | 2-1 | 2-2 | 2-2 | never | 12/12 | 34 | 0.00 | 0.00 | 0% | 88% | 5.8 | 12% | never | never | - | - | 0 | 44% |
| F | ENGAGED | 2-7 | 3-10 | done | 135 | 0/12 | 136 | 0.43 | 0.26 | 7% | 81% | 9.3 | 5% | 7 | 16 | x3.17 | x5.83 | 0 | 75% |
| F | OPTIMIZER | 3-8 | 6-2 | done | 69 | 0/12 | 70 | 0.44 | 0.25 | 11% | 75% | 10.3 | 6% | 4 | 12 | x3.10 | x5.76 | 244 | 71% |
| F | CASUAL+ | 2-2 | 2-11 | 6-2 | never | 1/12 | never | 0.00 | 0.00 | 0% | 88% | 6.4 | 2% | never | 24 | x3.52 | - | 0 | 61% |
| E0 | SPAMMER | 2-4 | 2-4 | 2-4 | never | 12/12 | 17 | 0.00 | 0.00 | 0% | 95% | 3.5 | 75% | never | never | - | - | 0 | - |
| E0 | CASUAL | 2-1 | 2-2 | 2-2 | never | 12/12 | 34 | 0.00 | 0.00 | 0% | 89% | 5.2 | 14% | never | never | - | - | 0 | - |
| E0 | ENGAGED | 2-8 | 3-11 | done | 133 | 0/12 | 134 | 0.42 | 1.24 | 9% | 83% | 8.8 | 3% | 8 | 10 | x5.87 | x5.84 | 0 | - |
| E0 | OPTIMIZER | 3-8 | 6-2 | done | 69 | 0/12 | 70 | 0.43 | 1.84 | 11% | 79% | 9.3 | 5% | 5 | 7 | x4.90 | x5.80 | 282 | - |
| E0 | CASUAL+ | 2-2 | 2-10 | 6-1 | never | 1/12 | never | 0.00 | 0.00 | 0% | 89% | 5.6 | 3% | never | 23 | x2.95 | - | 0 | - |
| F0 | SPAMMER | 2-4 | 2-4 | 2-4 | never | 12/12 | 18 | 0.00 | 0.00 | 0% | 95% | 3.5 | 74% | never | never | - | - | 0 | - |
| F0 | CASUAL | 2-1 | 2-2 | 2-2 | never | 12/12 | 34 | 0.00 | 0.00 | 0% | 87% | 5.2 | 12% | never | never | - | - | 0 | - |
| F0 | ENGAGED | 2-7 | 3-10 | done | 136 | 0/12 | 137 | 0.39 | 0.24 | 7% | 83% | 8.2 | 7% | 7 | 19 | x3.06 | x5.69 | 0 | - |
| F0 | OPTIMIZER | 3-8 | 5-12 | done | 71 | 0/12 | 72 | 0.47 | 0.22 | 12% | 78% | 9.5 | 7% | 4 | 11 | x3.09 | x5.70 | 358 | - |
| F0 | CASUAL+ | 2-2 | 2-11 | 6-2 | never | 0/12 | never | 0.00 | 0.00 | 0% | 89% | 5.6 | 2% | never | 25 | x3.20 | - | 0 | - |

### How the walls fell, every wall of every walk

*free* never stopped the player. *ahead* never stopped it because the line was changed to the answer first.
*choice* fell after a decision made since the last stop. *wait* fell with no decision since the last stop.
*stuck* never fell.

| var | arch | walls | free | ahead | choice | wait | stuck | walled sittings a wall | answered at the fall | answer owned at entry |
|---|---|---|---|---|---|---|---|---|---|---|
| A | SPAMMER | 31 | 4 | 0 | 0 | 26 | 1 | 10.3 | - | - |
| A | CASUAL | 27 | 25 | 0 | 0 | 2 | 0 | 0.4 | - | - |
| A | ENGAGED | 144 | 143 | 0 | 1 | 0 | 0 | 0.0 | - | - |
| A | OPTIMIZER | 144 | 135 | 0 | 6 | 3 | 0 | 0.1 | - | - |
| A | CASUAL+ | 121 | 121 | 0 | 0 | 0 | 0 | 0.0 | - | - |
| B | SPAMMER | 26 | 1 | 0 | 0 | 14 | 11 | 51.8 | 0% | 77% |
| B | CASUAL | 24 | 1 | 0 | 0 | 12 | 11 | 11.8 | 0% | 92% |
| B | ENGAGED | 144 | 37 | 89 | 5 | 13 | 0 | 0.5 | 97% | 96% |
| B | OPTIMIZER | 144 | 40 | 69 | 18 | 17 | 0 | 1.6 | 97% | 94% |
| B | CASUAL+ | 43 | 17 | 0 | 0 | 14 | 12 | 9.0 | 12% | 91% |
| C | SPAMMER | 31 | 4 | 0 | 0 | 26 | 1 | 10.3 | - | - |
| C | CASUAL | 27 | 25 | 0 | 0 | 2 | 0 | 0.4 | - | - |
| C | ENGAGED | 144 | 138 | 0 | 3 | 3 | 0 | 0.3 | - | - |
| C | OPTIMIZER | 144 | 130 | 0 | 3 | 11 | 0 | 0.4 | - | - |
| C | CASUAL+ | 121 | 121 | 0 | 0 | 0 | 0 | 0.0 | - | - |
| D | SPAMMER | 31 | 6 | 0 | 0 | 24 | 1 | 9.6 | - | - |
| D | CASUAL | 26 | 25 | 0 | 0 | 1 | 0 | 0.5 | - | - |
| D | ENGAGED | 144 | 141 | 0 | 3 | 0 | 0 | 0.0 | - | - |
| D | OPTIMIZER | 144 | 135 | 0 | 4 | 5 | 0 | 0.2 | - | - |
| D | CASUAL+ | 112 | 111 | 0 | 0 | 1 | 0 | 0.0 | - | - |
| E | SPAMMER | 31 | 0 | 0 | 0 | 30 | 1 | 12.5 | 10% | 68% |
| E | CASUAL | 27 | 1 | 0 | 0 | 25 | 1 | 4.3 | 4% | 96% |
| E | ENGAGED | 144 | 47 | 80 | 4 | 13 | 0 | 0.3 | 94% | 94% |
| E | OPTIMIZER | 144 | 47 | 56 | 31 | 10 | 0 | 0.9 | 93% | 94% |
| E | CASUAL+ | 104 | 20 | 0 | 0 | 84 | 0 | 2.3 | 8% | 100% |
| F | SPAMMER | 31 | 0 | 0 | 0 | 30 | 1 | 12.1 | 10% | 77% |
| F | CASUAL | 26 | 2 | 0 | 0 | 23 | 1 | 3.5 | 4% | 88% |
| F | ENGAGED | 144 | 56 | 66 | 6 | 16 | 0 | 0.6 | 97% | 97% |
| F | OPTIMIZER | 144 | 36 | 72 | 23 | 13 | 0 | 1.1 | 94% | 96% |
| F | CASUAL+ | 112 | 29 | 0 | 0 | 83 | 0 | 1.5 | 8% | 96% |
| E0 | SPAMMER | 31 | 0 | 0 | 0 | 30 | 1 | 13.0 | 10% | 65% |
| E0 | CASUAL | 26 | 1 | 0 | 0 | 25 | 0 | 4.0 | 4% | 96% |
| E0 | ENGAGED | 144 | 42 | 84 | 7 | 11 | 0 | 0.3 | 97% | 94% |
| E0 | OPTIMIZER | 144 | 39 | 69 | 25 | 11 | 0 | 1.0 | 93% | 94% |
| E0 | CASUAL+ | 110 | 17 | 0 | 0 | 93 | 0 | 2.4 | 7% | 100% |
| F0 | SPAMMER | 31 | 0 | 0 | 0 | 30 | 1 | 12.3 | 10% | 68% |
| F0 | CASUAL | 27 | 2 | 0 | 0 | 25 | 0 | 3.8 | 4% | 96% |
| F0 | ENGAGED | 144 | 38 | 76 | 9 | 21 | 0 | 0.8 | 99% | 95% |
| F0 | OPTIMIZER | 144 | 33 | 66 | 31 | 14 | 0 | 1.3 | 88% | 94% |
| F0 | CASUAL+ | 120 | 36 | 0 | 0 | 84 | 0 | 1.3 | 11% | 100% |

### The score

| var | arch | fight/sit | choice clr | walls by choice | systems/wk | walled (F) | D | P | W | V | F | score |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A | SPAMMER | 0.00 | 0% | 0% of 31 | 3.5 | 88% | 0 | 0 | 0 | 6 | 0 | 6 |
| A | CASUAL | 0.00 | 0% | 0% of 26 | 4.7 | 37% | 0 | 0 | 0 | 8 | 11 | 19 |
| A | ENGAGED | 0.38 | 0% | 1% of 72 | 8.6 | 0% | 10 | 0 | 0 | 14 | 0 | 24 |
| A | OPTIMIZER | 0.33 | 1% | 5% of 125 | 8.3 | 1% | 8 | 0 | 1 | 14 | 1 | 24 |
| A | CASUAL+ | 0.00 | 0% | 0% of 44 | 5.2 | 3% | 0 | 0 | 0 | 9 | 5 | 14 (not in mean) |
| B | SPAMMER | 0.00 | 0% | 0% of 26 | 3.5 | 94% | 0 | 0 | 0 | 6 | 0 | 6 |
| B | CASUAL | 0.00 | 0% | 0% of 24 | 5.4 | 63% | 0 | 0 | 0 | 9 | 0 | 9 |
| B | ENGAGED | 0.43 | 8% | 57% of 60 | 8.7 | 5% | 11 | 2 | 11 | 14 | 7 | 46 |
| B | OPTIMIZER | 0.42 | 10% | 64% of 117 | 9.2 | 8% | 11 | 3 | 13 | 15 | 12 | 53 |
| B | CASUAL+ | 0.00 | 0% | 0% of 32 | 5.4 | 29% | 0 | 0 | 0 | 9 | 15 | 24 (not in mean) |
| C | SPAMMER | 0.00 | 0% | 0% of 31 | 3.5 | 88% | 0 | 0 | 0 | 6 | 0 | 6 |
| C | CASUAL | 0.00 | 0% | 0% of 26 | 4.7 | 37% | 0 | 0 | 0 | 8 | 11 | 19 |
| C | ENGAGED | 0.36 | 1% | 4% of 68 | 7.9 | 3% | 9 | 0 | 1 | 13 | 4 | 28 |
| C | OPTIMIZER | 0.33 | 1% | 2% of 121 | 8.6 | 2% | 8 | 0 | 0 | 14 | 3 | 26 |
| C | CASUAL+ | 0.00 | 0% | 0% of 44 | 5.2 | 3% | 0 | 0 | 0 | 9 | 5 | 14 (not in mean) |
| D | SPAMMER | 0.00 | 0% | 0% of 31 | 4.0 | 88% | 0 | 0 | 0 | 7 | 0 | 7 |
| D | CASUAL | 0.00 | 0% | 0% of 25 | 5.2 | 41% | 0 | 0 | 0 | 9 | 10 | 18 |
| D | ENGAGED | 0.36 | 1% | 4% of 71 | 9.6 | 0% | 9 | 0 | 1 | 15 | 0 | 25 |
| D | OPTIMIZER | 0.31 | 1% | 3% of 124 | 9.2 | 1% | 8 | 0 | 1 | 15 | 2 | 25 |
| D | CASUAL+ | 0.00 | 0% | 0% of 42 | 6.2 | 7% | 0 | 0 | 0 | 10 | 11 | 21 (not in mean) |
| E | SPAMMER | 0.00 | 0% | 0% of 31 | 3.5 | 88% | 0 | 0 | 0 | 6 | 0 | 6 |
| E | CASUAL | 0.00 | 0% | 0% of 26 | 5.2 | 36% | 0 | 0 | 0 | 9 | 12 | 21 |
| E | ENGAGED | 0.45 | 7% | 48% of 61 | 8.8 | 3% | 11 | 2 | 10 | 15 | 4 | 41 |
| E | OPTIMIZER | 0.45 | 11% | 66% of 120 | 9.2 | 4% | 11 | 3 | 13 | 15 | 7 | 49 |
| E | CASUAL+ | 0.00 | 0% | 0% of 34 | 5.6 | 9% | 0 | 0 | 0 | 9 | 13 | 22 (not in mean) |
| F | SPAMMER | 0.00 | 0% | 0% of 31 | 4.0 | 88% | 0 | 0 | 0 | 7 | 0 | 7 |
| F | CASUAL | 0.00 | 0% | 0% of 25 | 5.8 | 37% | 0 | 0 | 0 | 10 | 11 | 21 |
| F | ENGAGED | 0.43 | 6% | 43% of 60 | 9.3 | 6% | 11 | 2 | 9 | 15 | 9 | 45 |
| F | OPTIMIZER | 0.44 | 12% | 73% of 120 | 10.3 | 6% | 11 | 3 | 15 | 15 | 8 | 52 |
| F | CASUAL+ | 0.00 | 0% | 0% of 37 | 6.4 | 6% | 0 | 0 | 0 | 11 | 9 | 20 (not in mean) |
| E0 | SPAMMER | 0.00 | 0% | 0% of 31 | 3.5 | 88% | 0 | 0 | 0 | 6 | 0 | 6 |
| E0 | CASUAL | 0.00 | 0% | 0% of 25 | 5.2 | 35% | 0 | 0 | 0 | 9 | 12 | 21 |
| E0 | ENGAGED | 0.45 | 9% | 62% of 60 | 8.8 | 3% | 11 | 2 | 12 | 15 | 5 | 45 |
| E0 | OPTIMIZER | 0.43 | 11% | 69% of 120 | 9.3 | 5% | 11 | 3 | 14 | 15 | 8 | 50 |
| E0 | CASUAL+ | 0.00 | 0% | 0% of 35 | 5.6 | 6% | 0 | 0 | 0 | 9 | 9 | 18 (not in mean) |
| F0 | SPAMMER | 0.00 | 0% | 0% of 31 | 3.5 | 88% | 0 | 0 | 0 | 6 | 0 | 6 |
| F0 | CASUAL | 0.00 | 0% | 0% of 26 | 5.2 | 35% | 0 | 0 | 0 | 9 | 12 | 21 |
| F0 | ENGAGED | 0.39 | 7% | 44% of 59 | 8.2 | 8% | 10 | 2 | 9 | 14 | 11 | 45 |
| F0 | OPTIMIZER | 0.49 | 11% | 68% of 118 | 9.5 | 7% | 12 | 3 | 14 | 15 | 10 | 54 |
| F0 | CASUAL+ | 0.00 | 0% | 0% of 37 | 5.6 | 2% | 0 | 0 | 0 | 9 | 3 | 13 (not in mean) |

## 5. How sure the numbers are

- **Seeds.** At 6 seeds and at 12 seeds (on an earlier draft of the score) the order is the same: the
  answer-wall family (B, E, E0, F, F0) on top, A, C and D together at the bottom. Inside the family the gaps
  moved by up to 1.5 points between 6 and 12 seeds, so a gap under 2 points is noise.
- **The curve target.** The ward was set at 0.85 of the engaged curve. At 0.70 and 1.00:

| Variant | mean at 0.70 | mean at 0.85 | mean at 1.00 | CASUAL on day 60 at 0.70 |
|---|---|---|---|---|
| A | 18.4 | 18.4 | 18.4 | 2-3 (no ward) |
| B | 31.0 | 28.4 | 27.9 | 1-5, stuck 12 of 12, 63% of sittings walled |
| E | 34.7 | 29.1 | 27.5 | 2-2 |
| E0 | 34.3 | 30.6 | 28.4 | 2-2 |
| F | 34.4 | 31.1 | 31.1 | not run |

  A harder ward helps the score until it strands the casual: at 0.70, B holds CASUAL at 1-5. The wear-down
  variants keep CASUAL where the level cap holds it and gain 4 points. A softer ward (1.00) stops fewer players
  and costs the family 2 to 3 points; F loses least, because its ward is calibrated on C's own slower curve.
- **Determinism.** Two runs of the same cells give the same bytes, and the final grid's summary and wall tables
  match the run before the last score change line for line (that change touched the score only).

## 6. Ranking

The rule: rank by the mean score of the four archetypes, then drop any variant that **strands a non-choosing
archetype**, meaning CASUAL, SPAMMER or CASUAL+ is stuck in more walks than under A plus one, or ends day 60 more
than one stage behind A. One walk in 12 is the margin because stuck counts moved by one between 6 and 12 seeds.

| Rank | Variant | Mean score | Over A | Guard | Note |
|---|---|---|---|---|---|
| 1 | F0, E on the capped curve | 31.4 | +13.0 | passes (CASUAL+ 0 of 12 stuck) | needs C's fusion caps |
| 2 | F, F0 plus objectives | 31.1 | +12.7 | passes (1 of 12) | needs C and D |
| 3 | **E0, answer walls that wear down** | **30.6** | **+12.2** | passes (1 of 12) | **ship first** |
| 4 | E, E0 plus the waiting bonus | 29.1 | +10.7 | at the edge (2 of 12) | the bonus moves walls to waiting |
| out | B, answer walls | 28.4 | +10.0 | **fails**: CASUAL+ 12 of 12 stuck at 2-8, CASUAL ends 1-11 | |
| 5 | C, fusion pacing capped | 19.7 | +1.3 | passes | cuts build decisions by four fifths |
| 6 | D, stage objectives | 18.9 | +0.5 | passes | met by accident |
| 7 | A, current rules | 18.4 | | | |

The top three are inside 0.8 points of each other, under the noise. Among equals the cheapest wins.

**B fails the guard.** CASUAL+ is stuck in 12 of 12 walks at 2-8, against 1 of 12 under A (which reaches 6-6),
and CASUAL ends at 1-11 instead of 2-3. An answer wall with no way round it is a gate for anyone who does not read it.

**The wear-down family passes.** CASUAL and SPAMMER end where the level cap already holds them, at most one stage
earlier, and CASUAL+ reaches 5-12 to 6-2 by day 200 with 0 to 2 stuck walks of 12. The engaged player pays for
it with one or two stages by day 60 (3-11 against 3-12) and 3 to 6 days on the done day.

**Inside the family the extras do not earn their cost.** E against E0 says the walled sweep and idle bonus
adds nothing or a little less (waiting pays more, so more walls fall to waiting). F against F0 says objectives
add nothing. F0 against E0 says the capped fusion curve adds a point or two, through friction: on the slower
curve the engaged player meets the walls more often. That is inside the noise, and C on its own changes the
score by 1.3 points while it cuts build decisions from 1.3 to 0.26 a sitting.

## 7. Ship first: E0, answer walls that wear down

**Why this one.** It carries nearly all of the measured gain (plus 12.2 points over A, against plus 13.0 for
the best scoring and more expensive F0), it passes the stranding guard, it gains at a harder ward and keeps plus
10 at a softer one, and every piece added on top of it measured inside the noise. It is also the smallest of the answer-wall family to
build: it needs no economy change, no fusion change and no new reward.

**What it is, for a player.** Each of the 12 walls names one answer on its stage card and its loss screen: "two
front heroes in front" or "two heroes strong against Ember". The answer is something the roster can usually do
without a pull: the engaged and optimizer rosters owned it at entry in 94% of walls or more, a spammer's in about
two of three. When it is not owned, the wear-down still gets the player through. A line that carries the answer
meets the wall at most a little harder than today's stage. A line that does not meets a harder wall. Each
walled sitting at the stage wears the extra down, and after 6 the wall is today's stage again. Waiting always
works; choosing works faster.

**What it costs.**

| Part | Files | Notes |
|---|---|---|
| the flag | new `AnswerWallSwitch.cs` in `Assets/Scripts/Core/Session` | the `Enabled` pattern of `DailyLoopSwitch` and the other switches |
| the answer and the ward on a stage | `StageDef` in `Definitions.cs`, and its JSON read in the same file | two optional fields, answer kind and ward factor |
| the content | `campaign.json` | answer and factor on 12 wall stages; this changes `ContentVersion` once, the day it ships, as every content edit does |
| applying the ward | `CampaignWaveGenerator.BuildBattle` | raise enemy level to m times PowerScore, as `FeelApplyWard` does; off when the flag is off, so today's fights stay byte-identical |
| the answer check | a new Core helper beside `AspectChart` | the two checks in `FeelAnswered` |
| the wear-down count | `PlayerProfile`, `GameSession` | one additive save field, walled sittings per wall stage (a small map, default empty). Old saves load unchanged; nothing is migrated |
| the preview | `CampaignScreen.cs` (the stage card) and `WaveResultScreen.cs` (the loss) | one line of text each, plus a `PlayModeScreenshot` capture of both |
| the guard | a harness check | that the reference walk with the flag on is never stuck at a wall, and the wall stays answerable from the owned roster |

Effort: about two days of builder time and one of review and captures. The save gains a field only when a
player is first walled; a save without it loads as "never walled", so nothing is migrated.

**Before it ships, tune one number.** The factor curve is the study's calibration, not a design. The cheapest
path is to put the 12 factors from section 1 in `campaign.json` and let the playtest move them.

**As built (R81).** E0 is in Core behind `AnswerWallSwitch`, default off then and on since PG6 (2026-12-16); `DESIGN-BUILD-ORDER.md` has the entry.
Three things differ from the cost table above. The ward is applied in `GameSession.ResolveLadderBattle`, after
`CampaignWaveGenerator.BuildBattle`, so the generator and every fingerprint stay as they were. The save holds one
wall record (`AnswerWallState`), not a map, because only the first uncleared stage can be fought for a first
clear. A real player has no sittings, so a walled sitting is 8 losses in a row at the wall, counted at least 2
hours apart (`AnswerWalls.SittingGapSeconds`). The study's variant G walks the built code with the switch on.

**As built (R86): no preview, by owner decision.** The game does not tell the player what a wall needs. Players
find out by testing lines, from other players and from community guides. So the cost table's "preview" row is
not shipped: `AnswerWalls.StatusLine` returns nothing unless `AnswerWallLinesSwitch` is on too (default off,
define `EMBERFALL_ANSWER_WALL_LINES`), and with it off no screen names an aspect, a role or a hero count for a
wall. The lines stay behind that switch for testers and for the `WallCardLines` and `WallLostLines` capture
twins. The rule, the ward, the wear-down and the save are R81's, unchanged. `CheckR86NoGuide` proves both halves.

Variant G2 is G with no archetype reading the answer before a fight. ENGAGED picks its line by its own aspect and
role rule only, OPTIMIZER still probes every candidate line (the counter and the two front lines included) after a
loss stops it, and CASUAL and SPAMMER are unchanged. 12 seeds, days 1 to 60:

| Archetype | A | E0 | G | G2 | G2 walls: ahead / choice / wait | walled sittings a wall, G to G2 |
|---|---|---|---|---|---|---|
| SPAMMER | 6 | 6 | 6 | 6 | 0 / 0 / 30 of 31 | 13.0 to 13.0 |
| CASUAL | 19 | 21 | 21 | 21 | 0 / 0 / 25 of 26 | 4.0 to 4.0 |
| ENGAGED | 24 | 45 | 45 | 44 | 2 / 87 / 14 of 144 (G: 84 / 7 / 11) | 0.3 to 1.0 |
| OPTIMIZER | 24 | 50 | 51 | 55 | 2 / 87 / 9 of 144 (G: 64 / 31 / 13) | 1.1 to 1.5 |
| mean | 18.4 | 30.6 | 30.9 | 31.4 | | |
| CASUAL+ (sensitivity) | 14 | 18 | 18 | 18 | 0 / 0 / 90 of 111 | 2.4 to 2.4 |

Without the preview the wear-down still strands nobody. The stuck counts are the same in G2 as in G and in A for
every archetype (SPAMMER 12 of 12 walks short of done, its stall at `2-4` from before any wall rule; CASUAL 12 of
12, the level cap stall; ENGAGED and OPTIMIZER 0 of 12; CASUAL+ 1 of 12). The only wall never fallen is the
spammer's one of 31, as in A. What the preview bought was the "ahead" clear: without it a wall costs a loss
first, the engaged player falls with the answer in 31% of walls (97% with the preview), walls 1.0 sittings a
wall instead of 0.3 and finishes on day 141 instead of 133. The score does not fall, because a loss followed by a
change is still a choice clear and a little more friction lands inside the F band; it cannot see whether losing
first feels worse (section 3), which is a playtest question.

**Not this, but cheap and separate: AUTO BEST and AUTO ASCEND.** They do nothing for choices and everything for
the casual stall (CASUAL+ against CASUAL, every variant). They are worth their own small run.

## 8. What the first closed playtest should measure

The sim's claims, each with what would prove it wrong:

1. **Walls today stop no one who plays the line.** Log every stage attempt with the line and the result.
   Expect fewer than 1 in 20 walls to stop a player who opens the formation screen. If walls stop them more
   often, the study's line picker is too good and the case for answer walls is weaker than it reads.
2. **The casual stall is the level cap.** Log, for each player who stops progressing for 3 days, their highest
   hero level against its cap and whether ASCEND was available. Expect most stalls with ASCEND lit and untapped.
3. **Fight decisions per sitting.** Count changed lines, talents and armor per sitting (the same signature as
   the study). Expect about 0.4 today, falling after week 1.
4. **With the flag on (a split of the cohort):** the share of walls answered before the first loss (the study
   says about 60% for engaged players with a preview), walled sittings per wall (study: 0.3 to 1), and how many
   players wait out the full 6 sittings (study: most CASUAL walls). If players wait out most walls even when they
   choose elsewhere, the preview is not read. Since R86 there is no preview in the shipped build: compare
   with G2 (2 of 144 walls ahead, 1.0 to 1.5 walled sittings a wall for the engaged and optimizer players).
5. **Out-of-things day.** The first day of 7 with no clear and no change. The study says day 17 to 29 today for
   players who never ascend, day 131 for engaged players.
6. **What the score cannot see.** Ask after each wall: did you know why you lost, and did the answer feel like
   yours or like a chore. A choice the player does not feel is not the choice the score counts.

## 9. Other findings

- **The ascension curve note in the run prompt is stale.** `ascensionCurveMultipliers` is already [1, 2.035,
  1.5], R13's candidate A. The engaged player reaches 6-12 at about x5.9 of recommended, not x15.
- **Idle is 75 to 96% of gold for every archetype, in every variant.** A waiting bonus moves that by a point.
  Making waiting useful is not the problem; the walk already lives on it.
- **Objectives are met by accident.** D's objectives are met 68 to 75% of the time by engaged and optimizer players,
  whose picker never aims at them, because they meet the stage at several times its power. They add a system a week, not a choice.
- **Fusion caps flatten the middle but not the end.** C cuts entry power at 3-12 from x6.0 to x3.1, and it is
  back at x5.8 by 6-12. It cuts build decisions by four fifths and changes nothing else measured.
- **The earlier walls record still holds.** `Docs/WALLS-OPTIONS.md` found that walls which cost a non-spender
  time become a roster lottery. Answer walls that wear down are the other way round: they ask for a line change
  the roster can already make, and time alone always gets through in a fixed number of sittings.

## 10. How to rerun

`Tools\DevHarness\bin\DevHarness.exe --feel-study 12` runs the whole grid. `--feel-only A,E0` limits the variants,
`--feel-days 120` the cap, `--feel-ward 0.7` the curve target. The output has a per-day table for every variant
and archetype; this record quotes A's in section 2 and E0's in the appendix.

## Appendix: E0, per day

**SPAMMER**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 5.9 | 198 | 0.0 | 0.0 | 4.0 | 3.1 | 12.3 | 1.57 | 0.00 | 1-11 | x0.90 | 85% | 0.0 | 0.0 |
| 8-14 | 6.0 | 190 | 0.0 | 0.0 | 3.3 | 4.1 | 16.6 | 0.57 | 0.00 | 2-3 | x0.93 | 94% | 0.0 | 0.0 |
| 15-21 | 6.0 | 102 | 0.0 | 0.0 | 3.0 | 5.3 | 21.1 | 0.14 | 0.00 | 2-4 | x0.91 | 99% | 0.0 | 0.0 |
| 22-28 | 3.6 | 50 | 0.0 | 0.0 | 2.1 | 3.6 | 14.3 | 0.00 | 0.00 | 2-4 | x0.92 | 99% | 0.0 | 0.0 |
| 29-35 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 36-42 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 43-49 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 50-56 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |
| 57-60 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-4 | x0.92 | 0% | 0.0 | 0.0 |

**CASUAL**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 2.9 | 48 | 0.0 | 0.0 | 5.1 | 0.1 | 0.6 | 0.71 | 0.00 | 1-5 | x1.11 | 82% | 0.0 | 0.0 |
| 8-14 | 3.0 | 55 | 0.0 | 0.0 | 5.2 | 0.2 | 1.7 | 0.43 | 0.00 | 1-8 | x1.19 | 85% | 0.0 | 0.0 |
| 15-21 | 3.0 | 57 | 0.0 | 0.0 | 4.4 | 0.3 | 2.3 | 0.43 | 0.00 | 1-11 | x0.95 | 86% | 0.0 | 0.0 |
| 22-28 | 3.0 | 59 | 0.0 | 0.0 | 4.3 | 0.4 | 3.4 | 0.29 | 0.00 | 2-1 | x0.98 | 87% | 0.0 | 0.0 |
| 29-35 | 3.0 | 60 | 0.0 | 0.0 | 4.0 | 0.0 | 0.0 | 0.21 | 0.00 | 2-2 | x0.92 | 93% | 0.0 | 0.0 |
| 36-42 | 3.0 | 59 | 0.0 | 0.0 | 4.4 | 0.9 | 7.4 | 0.00 | 0.00 | 2-2 | x0.92 | 89% | 0.0 | 0.0 |
| 43-49 | 1.0 | 19 | 0.0 | 0.0 | 1.9 | 0.4 | 3.4 | 0.00 | 0.00 | 2-2 | x0.92 | 85% | 0.0 | 0.0 |
| 50-56 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-2 | x0.92 | 0% | 0.0 | 0.0 |
| 57-60 | 0.0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.00 | 0.00 | 2-2 | x0.92 | 0% | 0.0 | 0.0 |

**ENGAGED**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 1.9 | 74 | 1.6 | 1.6 | 5.9 | 0.4 | 5.1 | 0.86 | 0.00 | 1-6 | x1.17 | 73% | 0.0 | 0.0 |
| 8-14 | 2.0 | 90 | 2.4 | 1.3 | 6.6 | 0.1 | 0.9 | 0.86 | 0.00 | 1-12 | x1.23 | 77% | 0.9 | 0.3 |
| 15-21 | 2.0 | 89 | 2.1 | 0.7 | 6.4 | 0.0 | 0.0 | 0.57 | 0.00 | 2-3 | x1.63 | 85% | 1.0 | 0.4 |
| 22-28 | 2.0 | 95 | 3.0 | 0.9 | 6.9 | 0.0 | 0.0 | 0.43 | 0.14 | 2-7 | x2.23 | 83% | 1.4 | 0.6 |
| 29-35 | 2.0 | 97 | 2.7 | 0.4 | 6.6 | 0.0 | 0.0 | 0.57 | 0.00 | 2-10 | x2.87 | 83% | 1.7 | 0.7 |
| 36-42 | 2.0 | 106 | 3.9 | 0.7 | 6.9 | 0.0 | 0.0 | 0.43 | 0.14 | 3-2 | x3.34 | 82% | 2.4 | 0.9 |
| 43-49 | 2.0 | 112 | 4.3 | 0.6 | 6.9 | 0.0 | 0.0 | 0.57 | 0.00 | 3-5 | x4.20 | 84% | 2.6 | 0.9 |
| 50-56 | 2.0 | 121 | 5.1 | 0.9 | 7.0 | 0.0 | 0.0 | 0.43 | 0.14 | 3-9 | x5.16 | 82% | 3.4 | 1.0 |
| 57-60 | 2.0 | 122 | 5.4 | 0.6 | 7.1 | 0.0 | 0.0 | 0.50 | 0.00 | 3-11 | x5.71 | 85% | 3.8 | 1.0 |

**OPTIMIZER**

| days | sittings | taps | decisions | fight | systems | walled sittings | wall h | clears | choice clears | stage at end | power/rec | idle gold | conv | asc |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1-7 | 3.9 | 143 | 2.9 | 2.1 | 6.9 | 1.0 | 6.0 | 1.57 | 0.00 | 1-11 | x0.93 | 67% | 0.6 | 0.1 |
| 8-14 | 4.0 | 168 | 4.4 | 2.6 | 7.5 | 0.4 | 2.1 | 0.86 | 0.14 | 2-5 | x1.69 | 76% | 1.3 | 0.5 |
| 15-21 | 4.0 | 182 | 4.6 | 1.3 | 7.6 | 0.0 | 0.0 | 1.00 | 0.14 | 2-12 | x2.61 | 78% | 2.4 | 1.2 |
| 22-28 | 4.0 | 199 | 6.4 | 1.4 | 7.5 | 0.0 | 0.0 | 1.00 | 0.14 | 3-6 | x3.46 | 79% | 3.7 | 1.4 |
| 29-35 | 4.0 | 218 | 8.6 | 1.4 | 7.7 | 0.0 | 0.0 | 1.00 | 0.00 | 4-1 | x5.17 | 80% | 5.4 | 1.6 |
| 36-42 | 4.0 | 236 | 10.6 | 1.2 | 7.2 | 0.0 | 0.0 | 1.00 | 0.14 | 4-8 | x6.25 | 79% | 7.5 | 2.0 |
| 43-49 | 4.0 | 265 | 13.6 | 1.5 | 6.7 | 0.0 | 0.0 | 1.00 | 0.14 | 5-3 | x5.98 | 79% | 10.4 | 1.6 |
| 50-56 | 4.0 | 285 | 15.9 | 1.6 | 6.5 | 0.0 | 0.0 | 1.00 | 0.14 | 5-10 | x6.17 | 77% | 13.7 | 0.4 |
| 57-60 | 4.0 | 335 | 19.1 | 1.8 | 6.4 | 0.0 | 0.0 | 1.00 | 0.25 | 6-2 | x6.13 | 80% | 17.3 | 0.0 |
