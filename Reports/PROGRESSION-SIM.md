# Progression simulation: current curve and proposed curve, days 1 to 90

Companion to `DESIGN-PROGRESSION.md`. Free player and light spender, time to the key milestones,
on the content as it is today and on the proposed model. Every measured number names the report
and the harness flag that reproduces it; every proposed number is arithmetic on those
measurements and is marked estimate.

## 1. Method

No new simulator was written. The existing tools answer the current curve:

| Tool | What it gives | Used for |
|---|---|---|
| `DevHarness.exe --daily-loop-curve` (60 walks, two 40-battle sittings a day, diligent claims, never fuses) | day each stage is reached, entry ratios, summons, Road selectors | reference free player, `Docs/DAILY-LOOP-CURVE.md` |
| `DevHarness.exe --daily-loop-curve --daily-loop-fuse` | the same walk that converts and ascends | fusing free player power |
| `DevHarness.exe --feel-study` (12 seeds, five archetypes, 200 days) | stage by week, power over recommended, first conversion, first ascension, walled sittings, stuck | CASUAL and ENGAGED free players, answer walls E0, `Docs/FEEL-STUDY-R80.md` |
| `DevHarness.exe --wall-study` and the R24 whale curve (`--whale-curve`) | non-spender, spender and whale per chapter | light spender, `Docs/WALLS-OPTIONS.md`, `Docs/STORE-PRICE-PROPOSAL.md` |
| `DevHarness.exe --check SummonInflationStudy` | Lilies a day and days per 5-star by chapter, idle alone and with sweeps | summon changes |
| `Tools/economy_r4_*.py` | patch campaign.json rewards and walls for a study | not needed: the design changes no wall level |

The content has not changed in any economy-relevant way since those reports were measured (the
Content folder's history since 23 October 2026 holds art, stage layout, R83 polish, the R81
answer and ward keys, six talent tunes and the Road's paid track), so the measured numbers are
the current curve. They were not re-run for this report; the feel study alone is a multi-hour run.

What the tools cannot answer, and why the proposed numbers are arithmetic: Recollection has no
code, so no walk can buy a tier; the Labyrinth's second line has no code; sweeps paying Stones
has no code. The proposed curve is therefore the measured arm plus the sized effect of each
change, and the PROPOSED build order makes each run re-measure with the same flags before its
switch flips.

Archetypes (feel study): CASUAL plays 3 sittings of 15 battles a day, does the daily loop, sweeps
when walled, never converts or ascends. ENGAGED plays 2 sittings of 40, uses every system, converts
and ascends. The reference walk plays 2 x 40, claims everything, never fuses. The light spender
is the wall study's spender column: Starter Pact, Growth Fund, Ember Ledger, Weekly and Monthly
Packs, pass premium, on the reference walk.

## 2. Current curve

Day of each milestone. "never" means not within 200 days (feel study) or 135 (walk).

| Milestone | CASUAL (free) | ENGAGED (free) | Reference walk (free) | Light spender |
|---|---|---|---|---|
| First 5-star | day 0: Kael, Kiva, Isara start the roster | day 0 | day 0 | day 0 |
| First summoned 5-star | 66% of players in the first three pulls (uniform over unowned, 27 of 91 are 5-star); otherwise 3% a pull | same | same | same; the Starter Pact adds a named 5-star when bought, about day 9 |
| Guaranteed 5-star copy | Road selector, day 24.7 | 24.7 | 24.7 | 24.7 (the paid Road adds a Sealed copy at tier 30) |
| First conversion | never | day 5 | never (by rule) | not measured |
| First ascension (tier 1) | never | day 9 | never (by rule) | not measured; the Pact's 5-star is not a copy of a starter, so no earlier than ENGAGED |
| 1-6 (first wall, no extra sittings) | about day 7 | about day 4 | day 3.0 | day 3.0 |
| 1-12 (first wall that costs extra sittings, median 2) | about day 21 | about day 10 | day 9.3 | day 9.3, entry +11.6% over free |
| 2-6 | never (stuck at 2-3 from about day 22) | about day 21 | day 21.1 | day 21 |
| 2-12 | never | about day 35 | day 33.5 | day 35.0 (chapter end) |
| 3-12 | never | about day 60 | day 58.7 | day 59.8 |
| 4-12 | never | about day 85 | day 83.5 | day 84.5 |
| Strong free team (entry power x2.0 of recommended, above the band top x1.25) | never (x0.92) | about day 25 (x2.39 in week 4, x5.8 by day 60) | never (x1.17 to x1.20) | never (x1.2) |
| Campaign done | never | day 130 | day 133 to 134.4 | day 133.8 |

Growth while waiting at a wall, chapter 2 onward: 0.06% to 0.5% a day for the non-spender
(`Docs/WALLS-OPTIONS.md`). Summons: 11,244 over the reference walk; Lilies a day grow x9.6 from
idle alone and x51 with sweeps between 1-12 and 6-12; days per random 5-star fall from 5.9 to
0.62 (idle) and 0.06 (with sweeps).

Walls a free player cannot pass in the intended time, today:

| Wall | Who | Why |
|---|---|---|
| 2-3 (not a wall stage) | CASUAL, 12 of 12 seeds | the line is at the tier 0 Level 9 cap, power x0.92 of recommended, and the player never taps ASCEND; nothing else grows |
| 2-4 | SPAMMER, 12 of 12 | same cap, no systems used at all; out of scope for the design (a player who opens no screen) |

ENGAGED, the reference walk and the spender pass every wall; the campaign's 24.7 days a chapter
is the ladder (144 battles a stage at 40 a sitting), not a wall.

## 3. Proposed curve (estimates)

Changes applied: Recollection (ten tiers, tiers 1 to 3 Gold only, Stones from tier 4, flat
bundle about +15% on a Level 9 5-star); sweeps pay Stones not Lilies; summon cost 120 to 530 by
chapter; answer walls on without lines; Labyrinth conditions and second line (no effect on the
campaign curve).

Sizing used:

| Quantity | Value | From |
|---|---|---|
| Level 9 5-star power | about 2,060; team of five about 10,300 against recommended 10,045 at 2-12 | heroes.json averages, `StatMath.StarMultiplier` 1.34, power weights |
| Ten tiers | about +310 power a hero, +15% | bundle +40 HP, +8 Attack, +4 Defense, +1 Speed at the `PowerScore` weights |
| CASUAL Gold a day at 2-3 | about 24 hours of frontier income (two 10-hour idle claims and the loop's 3.8) | balance `idleCapHours`, `Docs/DESIGN-DAILY-LOOP.md` |
| Gold for ten tiers on five heroes | 550 hours, about 23 days; tiers 1 to 3 on five heroes 60 hours, about 3 days | price n x 2 hours |
| CASUAL Stones a day | three sweeps a day at one fifth of a Stone day each, best depth 0: 18 Stones, 0.6 Stone days | `SinkPricing` Coda day 5 x (6 + depth) |
| Stones for tiers 4 to 10 on five heroes | 12.25 Stone days, about 20 days | price n x 0.05 Stone days |
| E0 walled sittings per wall | CASUAL 4.0 (about 1.3 days), ENGAGED 0.3 to 1.0 (about half a day) | feel study G2 and E0 rows |
| CASUAL ladder pace | 45 battles a day, 144 a stage: 3.2 days a stage from chapter 2 | `Docs/WALLS-OPTIONS.md` ladder |

| Milestone | CASUAL (free) | ENGAGED (free) | Reference walk (free) | Light spender |
|---|---|---|---|---|
| First 5-star, first summoned 5-star, Road copy | unchanged | unchanged | unchanged | unchanged |
| First conversion, first ascension | never (no new decision asked) | days 5 and 9 unchanged: they come from the start purse, first clears and the pity pulls, none of which change | never | as ENGAGED if the player fuses |
| 1-12 | about day 21 | about day 10 | 9.3 | 9.3 |
| Stall at the Level 9 cap | begins about day 22 at x0.92; Gold-only tiers by about day 25 lift it to about x0.96; Stones tiers by about day 45 lift it to about x1.06 and the line moves | none | none | none |
| 2-6 | about day 55 (3.2 days a stage from 2-3 plus 1.3 wall days) | about day 21 or 22 | 21.1 | 21 |
| 2-12 | about day 77 | about day 36 | 33.5 | 35 |
| 3-12 | about day 118 (out of the 90-day window; the ladder at 45 battles a day, not a wall) | about day 62 | 58.7 | 60 |
| Strong free team (x2.0) | never; Recollection tops out near x1.1 by design | about day 25 unchanged; by 6-12 estimated x3 to x4 instead of x5.8 because sweeps no longer pay Lilies and summons cost up to 530 | never; about x1.35 with ten Gold-only and Stones tiers bought by the walk's spend-Gold order | never |
| Campaign done | never within 200 days at 45 battles a day | about day 133 (E0 measured 133 against A's 130) | about 134 | about 134 |

Light spender: the Starter Pact's named 5-star and the time offers keep the measured +11.6% lead
at 1-12 and the same chapter days; the Growth Fund's sweeps now pay Stones, so the spender buys
Recollection tiers a few days before the free player. No offer buys anything random; the lead at
every wall stays inside the R24 limits because no change here adds a paid power source.

Walls a free player still cannot pass in the intended time, proposed:

| Wall | Who | Status |
|---|---|---|
| 2-3 plateau, days 22 to 45 | CASUAL | passes, but three weeks of x0.92 to x1.06 is still a long flat. Mitigations in order: price tiers 1 to 5 in Gold only; let the five daily orders pay a few Stones; both are content numbers and need no code beyond the Recollection run. Measured in the PG3 feel study before the switch flips |
| 2-4 | SPAMMER | unchanged and accepted: no system opened, nothing can reach it without coaching |
| 3-12 by day 90 | CASUAL | not a wall: 45 battles a day is 3.2 days a stage |

## 4. What this report could not verify

- First ascension and first conversion for the spender are not printed by any current flag;
  the ENGAGED days are the best measured stand-in.
- The ENGAGED x@6-12 under the summon changes (x3 to x4) is an estimate from the Lilies share of
  sweeps (79% to 91% from 3-12 on) and the cost table; `SummonInflationStudy` prints pulls, not
  power. PG2 re-measures with `--feel-study`.
- CASUAL's Stone income assumes it sweeps three times a day once walled, which is the feel study's
  CASUAL rule; a casual who never sweeps earns no Stones and sits at x0.96 on Gold-only tiers.
  That is the strongest argument for the first mitigation above.
- No number here was produced by a run of the harness during this design pass.

## 5. Reproduce

```
Tools\DevHarness\bin\DevHarness.exe --daily-loop-curve
Tools\DevHarness\bin\DevHarness.exe --daily-loop-curve --daily-loop-fuse
Tools\DevHarness\bin\DevHarness.exe --feel-study
Tools\DevHarness\bin\DevHarness.exe --wall-study
Tools\DevHarness\bin\DevHarness.exe --check SummonInflationStudy
```
