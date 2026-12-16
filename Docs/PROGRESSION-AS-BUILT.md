# Progression as built (December 2026)

What every progression axis is in the data today. Every number names its file and key, or the
symbol that computes it. Measured figures (days, ratios) name the report they come from and the
harness flag that reproduces them. No opinions here; those are in `DESIGN-PROGRESSION.md`.

Files: `Assets/Resources/Content/*.json` unless a path says otherwise. "balance" means
`balance.json`. "Hours" means hours of frontier idle income (`GameSession.IdleYield`), the
unit every price in this game is written in.

**Display names (PG1, 2026-12-15).** The tables below use the data and code names. On screen they read:
Shards = Wishing Lilies, Coda = Recollection Stones, Valor = Arena Coins, Deep Recital = Labyrinth,
Proving = Arena, Armory = Arena Shop, Echoes and Brands = attempts (no name), account level = Rank.
Save keys, content keys and symbols are unchanged. `CheckPG1Names` in `Tools/DevHarness` keeps the old
names out of screen text.

**Refreshed after PG1 to PG6 (2026-12-16).** The progression switches, all in
`Assets/Scripts/Core/Session`, and what each one ships as:

| Switch | Ships | Rolls back with | Run |
|---|---|---|---|
| `SweepStonesSwitch` | ON | `EMBERFALL_SWEEP_STONES_OFF` | PG2 |
| `SummonCostCurveSwitch` | ON | `EMBERFALL_SUMMON_COST_CURVE_OFF` | PG2 |
| `RecollectionSwitch` | ON | `EMBERFALL_RECOLLECTION_OFF` | PG3, PG3B |
| `LabyrinthSwitch` | ON | `EMBERFALL_LABYRINTH_OFF` | PG4 |
| `AnswerWallSwitch` | ON | `EMBERFALL_ANSWER_WALLS_OFF` | PG6 |
| `AnswerWallLinesSwitch` | OFF | built on with `EMBERFALL_ANSWER_WALL_LINES` | PG6 |

PG1 (names) and PG5 (Arena Shop, section 17) have no switch. Save version is 30
(`SaveSerializer.CurrentVersion`).

## 1. Team and combat frame

| Fact | Value | Source |
|---|---|---|
| Team size | 5 | balance `maxTeamSize` |
| Battles per stage | 12 | campaign.json `battleCount` |
| Waves per battle | 3 at 1-1 to 1-4, 6 at 1-5 to 1-12, 12 from 2-1 | campaign.json `waveCount` |
| Aspect in combat | damage chart only: x1.10 / x0.92, ring Ember > Verdant > Tide > Gale > Ember, Lumen and Umbra each hit the other | `AspectChart` in `CombatSimulation.cs`; guard `CheckNoAspectKeyedBehaviour` in `Tools/DevHarness/Program.cs` |
| Defense formula constants | 400, +24 per level | balance `defenseConstant`, `defensePerLevel` |

## 2. Hero level

| Fact | Value | Source |
|---|---|---|
| Stat growth per level | 1 + 0.115 x (level - 1), every hero | heroes.json `growth` (all 94 heroes) |
| Level-up cost | 600 + 470 x L Gold (first level 1,070) | balance `levelCostA`, `levelCostB`, `levelCostC` = 0 |
| Cap, 1 to 4 stars | 5, 6, 7, 8 | balance `levelCapsBelowFiveStars` |
| Cap, 5 stars by tier | tier 0: 9, tier 1: 18 tier levels, tier 2: 39 tier levels | balance `fiveStarLevelCaps` |
| Tier stride | tier 0 steps 1 Level, tier 1 steps about 2.035, tier 2 steps 1.5 | balance `ascensionCurveMultipliers`; `StatMath.Stride` |
| Levels covered | tier 0 Levels 1 to 9, tier 1 Levels 10 to 45, tier 2 Levels 46 to 103 | `StatMath.LevelAt`, `StatMath.CapLevel` |
| Cap depends on | stars and ascension tier only, never account level | `StatMath.HeroLevelCap`; fusion rule F7 |
| Past the cap (ON) | Recollection tiers, section 2a | `RecollectionSwitch`, `GameSession.RecollectionOpen` |

## 2a. Recollection (PG3)

| Fact | Value | Source |
|---|---|---|
| What | at the Level cap the Level button buys a tier instead of a Level | `GameSession.RecollectionOpen`, `Recollect` |
| Tiers | 10, one number per hero, saved | `BalanceConfig.RecollectionTiers` (balance key `recollectionTiers`, not authored, so the code default), `HeroInstance.Recollection` |
| Bundle per tier | +40 HP, +8 Attack, +4 Defense, +1 Speed, flat, added after `StatMath.Build`, about 31 PowerScore | `BalanceConfig.RecollectionHp`, `RecollectionAttack`, `RecollectionDefense`, `RecollectionSpeed`; `StatMath.ApplyRecollection` |
| Gold price of tier n | n x 2 hours of frontier idle Gold, rounded up to 10 | `BalanceConfig.RecollectionGoldHours`, `RecollectionGoldRound`; `GameSession.RecollectionGoldCost` |
| Stones price of tier n | tiers 1 to 3 none; from tier 4, n x 0.05 Stone days, rounded up, at least 1 | `BalanceConfig.RecollectionStonesFromTier`, `RecollectionStoneDays`; `GameSession.RecollectionStoneCost`, `SinkPricing.CodaDay` |
| Never touches | combat rules, enemies, ghost opponents | `StatMath.ApplyRecollection` |
| Opens | with the first hero at its cap; no feature gate | `GameSession.RecollectionOpen` |

Measured (6 seeds, 200-day cap, `DevHarness.exe --feel-study`, `DESIGN-PROGRESSION.md` 2.3): SPAMMER
ends 3-2 against 2-9 without it, CASUAL 2-9 against 2-3 (stuck seeds 4 against 6), ENGAGED x@6-12
x5.86 against x5.83. The CASUAL stall short of 2-12 is open there.

## 3. Stars

| Fact | Value | Source |
|---|---|---|
| Star stat multiplier | 1: 0.70, 2: 0.85, 3: 1.00, 4: 1.16, 5: 1.34 | `StatMath.StarMultiplier` |
| Roster by stars | 5-star 30, 4-star 26, 3-star 18, 2-star 12, 1-star 8 (94 heroes) | heroes.json `stars` |
| Roster by aspect | Ember, Tide, Verdant, Gale 19 each; Umbra 9; Lumen 9 (five 5-stars per aspect) | heroes.json `aspect` |
| Roster by role | Bulwark 14, Vanguard 14, Mender 13, Tinkerer 13, Marksman 12, Breaker 9, Stalker 6, Striker 5, Binder 5, Warden 3 | heroes.json `role` |
| Stars change | never for 1 to 4 stars (rule F1) | `DESIGN-HERO-FUSION.md` |
| Starting heroes | Kael the Unyielding, Kiva of the Forsaken Oath, Isara the Second Chance, all 5-star | heroes.json `startingHero` |

## 4. Fusion: conversion and ascension

| Fact | Value | Source |
|---|---|---|
| Conversion | fodder points by star 15 / 10 / 10 / 18 for 1 to 4 stars; 100 points give one random 5-star of the chosen aspect (F3) | balance `conversionFodderPoints`, `conversionPointsRequired` |
| Umbra and Lumen conversion | needs one own-aspect seed copy (F9) | balance `conversionSeedAspects` |
| Ascension copies | tier 0 to 1: 1 same-hero copy; tier 1 to 2: 4 copies (F5) | balance `ascensionCopies` |
| Tier change resets tier level | to 1 on the wider stride (F6) | `DESIGN-HERO-FUSION.md` |
| Duplicate pull of an owned hero | 150 Gold + 30 Shards, or kept as a copy | balance `duplicateGold`, `duplicateShards` |
| Sealed copies | bought copies (hero_contract, paid Road) ascend but never convert, reroll or combine | `SealedGrants`, `PurchaseGrants.Apply` |
| Measured effect | fusing player power vs reference: 1-12 x1.04, 2-1 x1.35, 2-6 x2.15, 3-6 x5.15; final 74,654 vs 12,779 | `Docs/DAILY-LOOP-CURVE.md`; `DevHarness.exe --daily-loop-curve --daily-loop-fuse` |

## 5. Talents

| Fact | Value | Source |
|---|---|---|
| Talents per hero | up to 3 (talentI, talentII, talentIII) | heroes.json |
| Slots unlocked | min(MaxTalents, ascension tier + 1): tier 0 one, tier 1 two, tier 2 three | `HeroInstance.TalentSlotsUnlocked`; `PlayerProfile.TierUnlockingTalent` |
| Switching cost | free | `PlayerProfile` |

## 6. Gear (armor)

| Fact | Value | Source |
|---|---|---|
| Drop chance per stage clear | 0.45, none on repeat-capped clears | armor.json `dropChance`; `GameSession.RollArmorDrop` |
| Tempers | Rough 0.55, Honed 0.75, Gilded 1.00, Radiant 1.30 primary scale | armor.json `tempers.primaryScale` |
| Drops | Rough weight 72 falling 0.42 per stage index; Honed weight 20 rising 0.16; Gilded and Radiant never drop, only combine | armor.json `tempers.dropWeight`, `dropWeightPerStageIndex` |
| Slag per salvage | 4 / 9 / 20 / 45 | armor.json `tempers.salvageSlag` |
| Slag per reroll | 12 / 24 / 48 / 96 | armor.json `tempers.rerollSlag` |
| Slag per combine | Honed 30, Gilded 90, Radiant 260 | armor.json `tempers.combineSlag` |
| Set bonuses | per aspect, 2 pieces and 4 pieces, flat stat only | armor.json `attunements` |
| Quartermaster | 6 slots; Rough 30 h, Honed 90 h of frontier idle Gold; opens at 3-12 | quartermaster.json; onboarding.json |

## 7. Relics

| Fact | Value | Source |
|---|---|---|
| Slots | 1 per hero | balance `relicSlotsPerHero` |
| Relics | 8 Legendary stat relics, 2 Mythic (Unbroken Ledger, Mirrored Wound) | relics.json |
| Shop price | Legendary 5,000 Dust, Mythic 20,000; tier 2 x2 price, tier 3 x4; stat scale 1.25 / 1.50 | relic-shop.json (overrides balance `relicShopPrice`, `relicMythicShopPrice`) |
| Max tier | 1, or 3 with `RelicEndgameSwitch` (on) | balance `relicMaxTier` |
| Dust per repeat clear | 6 + 2 x stage index | balance `relicDustPerRepeatClear`, `relicDustPerStageIndex`; `RelicDustForRepeatClear` |
| Dust per day, committed player | 1,548 at 3-1; 3,204 at 4-12; 4,932 at 6-12 | `Docs/DESIGN-RELIC-ENDGAME.md` |
| Full set cost | all ten relics 80,000 Dust; all to tier 3 560,000 | relic-shop.json totals |
| Opens | 3-1 | onboarding.json |

## 8. Guild tech (Guild Path)

| Fact | Value | Source |
|---|---|---|
| Currency | Waymarks | guild-tech.json `currency` |
| Families | line (Bulwark, Vanguard), blade (Striker, Breaker, Stalker), grace (Mender, Binder, Warden), reach (Marksman, Tinkerer) | guild-tech.json `families.roles` |
| Rungs | 3 per family, 217 Waymarks per rung, +0.651% of two stats per rung | guild-tech.json `rungsPerFamily`, `rungUnit`, `rungScale`, `rungStats` |
| Guild talents | 3 per family, unlocked by guild level grants | guild-tech.json `families.talents`, `grants` |
| Guild level | 1,028 XP per level, exponent 0.5 | guild-tech.json `level.xpPerLevel`, `level.exponent` |
| Guild dungeon | 5 floors, 3 attempts per floor, floor one 21,000 power, +5% per floor, heroes at level 40 | balance `guildDungeon*` |
| Opens | 2-1 | onboarding.json |

## 9. Campaign gating and walls

| Fact | Value | Source |
|---|---|---|
| Layout | 6 chapters x 12 stages (72) | campaign.json |
| Recommended power | 1-1 2,977; 1-12 9,639; 2-12 10,045; 3-12 10,150; 4-12 10,555; 5-12 10,618; 6-12 11,349 | campaign.json `recommendedPower` |
| Walls | stages 6 and 12 of every chapter, set by enemy level floor and ceiling | campaign.json `floor`, `ceiling`; `Docs/WALLS-OPTIONS.md` |
| Wall squeeze | 2-12 floor 20 ceiling 21; 3-12 22 to 23; 4-12 24 to 25; 5-12 21 to 22; 6-12 23 to 24 | campaign.json |
| Repeat clears | 3 full clears a day, then capped (no reward, no drop) | balance `repeatFullClearsPerDay`, `repeatRewardFloor` |
| Repeat clear pay (ON) | Recollection Stones instead of the stage's Lilies, section 12 | `SweepStonesSwitch`, campaign.json `stones` |
| Daily reset | 04:00 UTC | balance `dailyResetHourUtc` |
| Answer wall | `AnswerWallSwitch` ON (PG6): the 12 wall stages ask one answer; a line without it meets a ward, 1.14 to 7.46, that wears off over 6 walled sittings and is gone after the first clear | campaign.json `answer`, `ward`; `AnswerWalls.WearSittings`; `Docs/FEEL-STUDY-R80.md` |
| Answer wall lines | OFF: no screen names or hints at the answer | `AnswerWallLinesSwitch` |
| Player level gates | nothing | `GameSession.GrantAccountXp`; `PlayerLevel` only shown in save summaries (`SaveComparison`) |
| Feature unlocks | friends 1-4, fusion 1-6, talents and armor and forge 1-12, guilds 2-1, Proving and shop doors 2-4, Recital 2-8, relics 3-1, Quartermaster 3-12 | onboarding.json |

Measured arrival days, reference walk (60 walks, two 40-battle sittings a day,
`DevHarness.exe --daily-loop-curve`, `Docs/DAILY-LOOP-CURVE.md`; measured before PG2, PG3 and PG6
and not re-measured since):

| Stage | 1-6 | 1-12 | 2-1 | 2-6 | 2-12 | 3-12 | 4-12 | 5-12 | 6-12 |
|---|---|---|---|---|---|---|---|---|---|
| Day | 3.0 | 9.3 | 10.8 | 21.1 | 33.5 | 58.7 | 83.5 | 108.3 | 133.0 |

Non-spender power growth from chapter 2 on: 0.06% to 0.5% a day (`Docs/WALLS-OPTIONS.md`).

## 10. Account level

| Fact | Value | Source |
|---|---|---|
| XP to next level | round(120 x level^1.35) | balance `playerXpBase`, `playerXpExponent`; `StatMath.PlayerXpForNextLevel` |
| Sources | stage clears only (1-1 pays 26, 6-12 pays 3,220); no idle XP | campaign.json `accountXp` |
| Effect | none in play; display rank only | `GameSession.GrantAccountXp` |

## 11. Idle income

| Fact | Value | Source |
|---|---|---|
| Floor | 140 Gold/h, 7 Shards/h; cap 10 h | balance `idleGoldPerHourFloor`, `idleShardsPerHourFloor`, `idleCapHours` |
| Per stage | 1-1 96 g/h 9 s/h; 1-12 670 / 34; 2-12 2,960 / 74; 3-12 7,580 / 125; 4-12 15,400 / 185; 5-12 27,600 / 250; 6-12 45,100 / 325 | campaign.json `idleGoldPerHour`, `idleShardsPerHour` |
| Idle Lilies vs summons (ON, PG2) | idle player: today's days per random 5-star at 1-12, then 2.56 to 2.84 at every chapter end from 2-12; sweeps add no Lilies | `DevHarness.exe --check SummonInflationStudy` |
| Days per 5-star, committed player | 5.88 / 2.70 / 2.67 / 2.70 / 2.73 / 2.72 by chapter end | `DESIGN-BUILD-ORDER.md` PG2 row; same check |

## 12. Summoning

| Fact | Value | Source |
|---|---|---|
| Cost (ON) | 120, 120, 200, 300, 410, 530 Lilies at the chapter of the furthest cleared stage; 120 flat with the switch off | `SummonCostCurveSwitch`, balance `summonCostByChapter` and `summonCost`, `GameSession.SummonCost` |
| Weights by star | 20 / 30 / 30 / 17 / 3 (5-star 3%) | balance `summonWeight1` to `summonWeight5` |
| Pity | first 3 pulls are uniform over unowned heroes (27 of the 91 unowned are 5-star) | `GameSession.PityGuaranteedSummons`, `RollUnownedHero` |
| Start purse | 400 Gold, 120 Shards | balance `startingGold`, `startingShards` |
| Measured | 11,244 summons over a 135-day reference walk (before PG2) | `Docs/DAILY-LOOP-CURVE.md` |
| Paid summons | none; no premium currency exists | store.json |
| Repeat clear pay (ON) | 1 Recollection Stone in chapter 1 and 6 from chapter 2, instead of the stage's Lilies, under the same daily repeat cap | `SweepStonesSwitch`, campaign.json `stones` |
| Stones a day from sweeps | 36 in chapter 1, 216 from 2-12 (12 stages three times), at most 1.41 times the Labyrinth's Stones a day at the same frontier | `DevHarness.exe --check LabyrinthStonesStudy`; `DESIGN-BUILD-ORDER.md` PG2 row |

## 13. Deep Recital (endless; on screen the Labyrinth)

| Fact | Value | Source |
|---|---|---|
| Entry | 1 Echo; 5 max, 1 back every 4 h | balance `recitalEchoesMax`, `recitalEchoesRechargeHours` |
| Enemy level | 20 + 2 per floor, +3 per cycle; Guardian every 10 floors at +5 | balance `recitalBaseLevel`, `recitalLevelsPerFloor`, `recitalBonusLevelsPerCycle`, `recitalGuardianInterval`, `recitalGuardianBossLevelBonus` |
| Pay per floor | 200 + 20 x floor Gold; 10 + floor Shards; 5 + floor Coda (Guardian 25 + 3 x floor) | balance `recitalReward*`, `recitalCoda*` |
| Milestones | every 10 floors 150 Dust x tier; every 50 floors a relic or 1,000 Dust | balance `recitalMilestone*`, `recitalDeepMilestone*` |
| Run | no HP reset between floors; personal best, no leaderboard | `DESIGN-DEEP-RECITAL.md` |
| Depth conditions (ON, PG4) | from depth 11 each band of 10 draws one floor condition, the same for the same band and personal best; conditions admitting only heroes under 5 stars are not drawn | `LabyrinthSwitch`; `LabyrinthRules.ConditionFromFloor`, `ConditionFor`; floor-conditions.json |
| Second line (ON, PG4) | from depth 31 the heroes who cleared a band's ordinary depths may not fight its Guardian; nobody is barred if that would shrink the line the roster can field | `LabyrinthRules.SecondLineFromFloor`, `Barred` |
| Opens | 2-8 | onboarding.json |

## 14. Proving (arena)

| Fact | Value | Source |
|---|---|---|
| Entry | 1 Brand; 5 max, 1 back every 3 h | balance `provingBrandsMax`, `provingBrandsRechargeHours` |
| Pay | 30 + 2 x standing Valor per win; loss pays 25% | balance `provingRewardValorBase`, `provingRewardValorPerStanding`, `provingLossRewardFraction` |
| Standing | +3 per win, -2 per loss; 3 ghost opponents to start | balance `provingStandingPerWin`, `provingStandingPerLoss`, `provingGhostBootstrapCount` |
| Opponents | async snapshots, offline | `DESIGN-PVP.md` |

## 15. Daily loop and Wayfarer's Road (battle pass)

| Fact | Value | Source |
|---|---|---|
| Orders | 5 a day; loop pays 3.81 to 3.84 h a day; 13.1% of Gold, 5.7% of Shards | orders.json; `Docs/DESIGN-DAILY-LOOP.md` |
| Road season | 28 days, 30 tiers, 46 points a tier; order 8, daily chest 12, weekly chest 40 | wayfarers-road.json `seasonDays`, `tierPoints`, `points` |
| Free track | 22 h of hourglasses, 420 Slag, 140 sweeps, 4-star selector at tier 15, 5-star selector at tier 30 | wayfarers-road.json |
| Paid track | 9.99, Sealed 5-star copy at tier 30, fixed rewards shown first | wayfarers-road.json; store.json `pass_premium` |
| Measured | first 4-star selector day 12.3, first 5-star day 24.7 | `Docs/DESIGN-WAYFARERS-ROAD.md` |
| Buy a tier | Valor or Coda, priced in days of income | wayfarers-road.json `buyTier`; `SinkPricing` |

## 16. Store (real money)

All deterministic. Nothing random is sold. Every bought currency or copy is Sealed.

| Offer | Price | Grants | Source |
|---|---|---|---|
| starter_pact | 2.99 | 6 h + choice of one 5-star (Brenna, Vaelis, Nereia) | store.json |
| weekly_pack | 1.99 | 24 h + 10 sweeps | store.json |
| monthly_pack | 9.99 | 120 h + 60 sweeps | store.json |
| ember_ledger | 4.99 | 30 days x 2 h, +10% idle | store.json |
| growth_fund | 14.99 | 12 h / 10 sweeps at 2-12 up to 72 h / 30 sweeps at 6-12 | store.json |
| pass_premium | 9.99 | Road paid track | store.json |
| hero_contract | 19.99 | one Sealed copy; 2 a month per hero, 4 per account; from 4-1 | store.json |
| relic_dust_satchel / chest / relic_of_choice | 4.99 / 19.99 / 19.99 | 5,000 Dust weekly / 25,000 twice a month / one relic, 20,000 Dust cap monthly | store.json |

Measured: spender lead at 1-12 +11.6%; whale 235.60 EUR over 30 days finishes 133.6 vs 133.0
reference (`Docs/STORE-PRICE-PROPOSAL.md`, `Docs/WALLS-OPTIONS.md`).

## 17. Sinks (Armory and Archive)

| Fact | Value | Source |
|---|---|---|
| Price unit | days of purse income; Valor day = 5 x (30 + 2 x best standing); Coda day = 5 x (6 + best floor); rounded to 5 | `SinkPricing` |
| Armory (Valor) | 6 Honed presets 6 d each (3 a month shared); Brand 0.25 d (3 a day); 4-star copy 12 d (1 a month, 14 ids) | sinks.json |
| Archive (Coda) | 4-star copy 12 d (1 a month, 12 ids) | sinks.json |
| Note | eight items; no Echo is sold (removed by PG5), so no item turns Valor into Gold, Shards or Dust | sinks.json; `Docs/DESIGN-SINKS.md` |
| Wall chests | wall 1 h + 12 Slag x chapter; finale 3 h + 30 Slag x chapter | wall-chests.json |

## 18. Every currency

| Currency | Sources | Sinks | Hashed into fights |
|---|---|---|---|
| Gold | idle, stage clear, full clear, Recital floors, duplicates, orders, hourglasses | hero levels, Recollection, Quartermaster, forge | no |
| Shards | idle, stage clear, full clear, Recital floors, duplicates, orders (no repeat clears or sweeps) | summons (120 to 530 by chapter) | no |
| Slag | salvage, wall chests, Road, events | reroll, combine | no |
| Relic Dust | repeat clears, Recital milestones, Road, store | relic shop | no |
| Valor | Proving wins and losses | Armory, Road tiers | no |
| Coda | Recital floors and Guardians, repeat clears and sweeps | Recollection from tier 4, Archive, Road tiers | no |
| Waymarks | Guild Path | guild tech rungs | no |
| Echoes | time (4 h) | Recital entry | no |
| Brands | time (3 h) and Armory | Proving entry | no |
| Hero copies | summons, selectors, Armory, Archive, contracts | ascension, conversion fodder | no |
| Account XP | stage clears | nothing | no |
| Ledger Marks | events.json ledgers_week (placeholder) | nothing built | no |

Gold surplus a committed player holds with nothing to spend it on: 2.78M by chapter 4, 12.2M by
chapter 5, 20.9M by chapter 6, 35.9M held at 6-12 (`Docs/DESIGN-QUARTERMASTER.md`).
