# Emberfall progression: the one model (December 2026)

Decision record. What the game as built (`Docs/PROGRESSION-AS-BUILT.md`) and the Discord
brainstorm (`Docs/BRAINSTORM-MAPPING.md`) become: one progression model, decided, not a menu.
Where a call was close the runner-up stands in one line. The build order for it is the APPROVED
section of `DESIGN-BUILD-ORDER.md`; the curves are in `Reports/PROGRESSION-SIM.md`.

## 0. The model in ten lines

1. Heroes grow on four axes: Level (Gold), Tier (same-hero copies), Recollection (Gold and
   Recollection Stones) and talents (unlocked by Tier). Stars never change.
2. The team grows on three: gear (Slag), relics (Relic Dust), guild tech by role family (Waymarks).
3. The campaign, chapters 1 to 6, is a time ladder with walls at stages 6 and 12. Power must be in
   the band to climb; power above the band buys nothing there. That is kept on purpose.
4. The Labyrinth (the Deep Recital, renamed and widened) is where power above the band pays:
   deeper depth, more Stones, and from depth 31 a second line of five.
5. The Arena (the Proving, renamed) is the second destination: standing and Arena Coins.
6. Recollection is the growth channel for a player who never ascends. It continues the Level
   button past the Tier cap, with flat bundles that matter at Level 9 and fade at Level 103.
7. Seven currencies: Gold, Wishing Lilies, Recollection Stones, Arena Coins, Relic Dust, Slag,
   Waymarks. Attempts are unnamed pips. Nothing bought with money is random.
8. Aspect stays the damage chart and nothing else. Belief Resonance, Aspect Resonance and
   Splinters do not return.
9. One word, one meaning: Star is rarity, Tier is ascension, Role is the job, Aspect is the
   belief. The word Class is retired.
10. Player level gates nothing and stays a display rank. The walls are the gate.

## 1. Words

| Word | Means | Never means |
|---|---|---|
| Star | rarity, 1 to 5, fixed at summon (F1) | progress |
| Tier | ascension step 0, 1, 2 of a 5-star (F2, F5, F6) | a star |
| Copy | a second instance of the same hero | fodder of another hero |
| Aspect | the belief: Ember, Tide, Verdant, Gale, Umbra, Lumen; the damage chart | a team bonus |
| Role | one of ten jobs (Bulwark, Mender, ...); the guild tech family key | an aspect |
| Level | the hero's Level on the one stat ladder, 1 to 103 | account level |
| Rank | the account level shown in the save summary | a gate |
| Recollection | the per-hero flat-stat track | a relic, a rule |

Fusion rules F1 to F9 in `DESIGN-HERO-FUSION.md` stay law. F4 is reworded in the same sense:
conversion picks an Aspect, never a Role, and the word Class is not used anywhere in the game.
The brainstorm's Class system is the ten Roles plus guild tech (`Docs/BRAINSTORM-MAPPING.md`
thread 3), so nothing is lost by retiring the word.

## 2. The layers

Each layer: what it is for, what drives it, what it costs, what it touches, and what it does for
collection breadth and for team building.

### 2.1 Hero Level (Gold)

Purpose: the every-day spend; the first thing a new Gold coin does. Driver: idle Gold, stage
Gold, the daily loop. Cost: 600 + 470 x L Gold per Level (balance `levelCostA`, `levelCostB`),
unchanged. Caps: tier 0 stops at Level 9, tier 1 at 45, tier 2 at 103 (`StatMath.CapLevel`),
unchanged. Interactions: the cap is where Recollection takes over (2.3). Breadth: a bench hero is
cheap to bring to Level 9, so a second line costs little Gold. Team building: none by itself.

### 2.2 Tier (same-hero copies)

Purpose: the big steps; the reason a duplicate is a prize. Driver: copies from summons, Road
selectors, the Arena Shop, the Archive and Hero Contracts. Cost: 1 copy to tier 1, 4 to tier 2
(balance `ascensionCopies`), unchanged. Interactions: unlocks talent slots (2.4) and the wider
Level caps (2.1). Breadth: F5 means only same-hero copies count above 5 stars, so a wide roster
does not feed one hero; that is deliberate, it keeps the 94-hero roster a roster and not fodder.
Team building: tier 2 is where a hero's third talent opens, so the line's talent mix is a Tier
decision. No third tier before chapters 7 to 12 exist; the fusing player already reaches x5 to x7
of recommended power by 3-6 (`Docs/DAILY-LOOP-CURVE.md`), and a third tier would be authored
against the chapter 7 to 12 curve, not declared now.

Runner-up: a third tier at 8 copies for chapters 7 to 12; it waits for those chapters.

### 2.3 Recollection (Gold and Recollection Stones)

Purpose: growth for the player who never ascends. The feel study's CASUAL archetype is stuck at
2-3 in 12 of 12 walks because its 5-stars sit at the Level 9 cap and it never taps ASCEND; the
same player with an ascend tap (CASUAL+) reaches 2-12 by day 60 (`Docs/FEEL-STUDY-R80.md`). The
owner has ruled out AUTO ASCEND and coaching, so the fix is a channel that needs no new decision:
the Level button keeps working. Once a hero is at its Tier's Level cap, the same button buys
Recollection tiers instead.

Rules (from `DESIGN-RECOLLECTION.md`, kept): one tier number per hero; every tier grants the same
flat bundle to every hero regardless of star or Level; the bundle is added after `StatMath.Build`
has scaled and rounded, the way Speed's flat term already is; it enters `PowerScore`; it never
touches `CombatSimulation` or any effect hook. It is numbers, never rules.

Sizing (built as below; the acceptance it shipped under follows the table):

| Item | Value | Why |
|---|---|---|
| Tiers at launch | 10 | more come with chapters 7 to 12 |
| Bundle per tier | +40 HP, +8 Attack, +4 Defense, +1 Speed | about 31 PowerScore a tier (`StatMath` power weights) |
| Ten tiers on a Level 9 5-star | about +310 power on about 2,060, +15% | lifts CASUAL from x0.92 to about x1.06 of recommended power |
| Ten tiers on a Level 103 tier 2 5-star | about +310 on about 12,100, +2.5% | fades for the fusing player, as intended |
| Gold price of tier n | n x 2 hours of frontier idle Gold (`GameSession.IdleYield`) | 110 hours for ten tiers, about 5 days of a hero's share of income |
| Stones price of tier n | tiers 1 to 3 Gold only; from tier 4, n x 0.05 Stone days (`SinkPricing`, Coda day = 5 x (6 + best depth)) | 2.45 Stone days for ten tiers; five heroes in about 20 days on sweeps alone at 6 Stones a sweep (PG2 pays 1 in chapter 1, so PG3 re-measures this); the first three tiers need no Labyrinth |

Interactions: absorbs the Gold surplus the Quartermaster was built against (2.78M by chapter 4,
35.9M held at 6-12, `Docs/DESIGN-QUARTERMASTER.md`); pays Stones into the Labyrinth's reason to
exist (2.9). Breadth: because the bundle is flat, a 3-star at Level 7 with ten tiers is a real
body on a second line, which is what the Labyrinth's second line needs. Team building: none; that
is the point, it is the safe spend.

Runner-up: Motes as a separate material (the original DESIGN-RECOLLECTION). Dropped so the game
does not gain an eighth currency; the Labyrinth's Coda is the same "what the world forgot".

**Acceptance (corrected 2026-12-16; `RecollectionSwitch` ships ON).** Read from `--feel-study`,
switch off against switch on, both arms on the same build. Both must hold:

1. For every archetype the on arm is not worse than the off arm on stage at day 30, stage at
   day 60, stage at the day cap and stuck seeds.
2. ENGAGED and OPTIMIZER x@6-12 are within 5% of the off arm.

This replaces "CASUAL reaches 2-12 by day 80", which measured something Recollection does not
control. Measured on 6 seeds with a 200-day cap, both rules pass: at the cap SPAMMER moves from
2-9 to 3-2 and CASUAL from 2-3 to 2-9 (stuck seeds 6 to 4), the other three archetypes reach the
same stages, ENGAGED x@6-12 reads x5.86 against x5.83 and OPTIMIZER x6.01 against x5.90.

**OPEN: the CASUAL stall.** With Recollection on, CASUAL still does not reach 2-12. The cause seen
is team choice and ascension: CASUAL+, the same player picking the best team and ascending, clears
2-12 by day 60 in both arms. It is to be solved without AUTO BEST, AUTO ASCEND or coaching hints
(standing rule).

**OPEN: the power band with Recollection bought.** The campaign power band, the Quartermaster's
sizing and the `recommendedPower` solver read their walks with the switch off, which is how
`recommendedPower` was authored, so those guards do not see a change to the tier bundle or prices.
A reference walk that buys Recollection reads 2-6 to 6-12 at x1.28 to x1.42 of `recommendedPower`
against a top of x1.250 (55 stages), and holds less than half a stock of surplus Gold in chapters 4
and 5 (the guard asks 0.5 to 2.5). Not decided: re-author `recommendedPower` and the surplus target
against buying walks, or keep them as the reference for a player who never buys a tier.

### 2.4 Talents (Tier)

Unchanged: slot count is min(MaxTalents, Tier + 1) (`HeroInstance.TalentSlotsUnlocked`),
switching is free. Team building lives here: three talents per hero, one to three slots, and
guild family talents on top. Breadth: a talent is per hero, so a different hero is a different
set of choices.

### 2.5 Gear (Slag, Gold)

Unchanged: drops at 0.45 per first clear, four tempers, salvage, reroll and combine for Slag, the
Quartermaster at 3-12 for Gold (armor.json, quartermaster.json). Set bonuses stay per aspect and
flat (a 2-piece Ember set is +8% Attack on the wearer). That is allowed: it is a stat on a piece,
not a rule keyed on the team's aspects, and the guard's single-aspect arena runs do not wear
armor. Breadth: pieces move freely between heroes. Team building: a set is a choice per hero.

### 2.6 Relics (Relic Dust)

Unchanged: one slot, ten relics, tiers to 3 with `RelicEndgameSwitch`, Dust from repeat clears
and milestones (relic-shop.json). Relics are the one place a different rule, not a bigger number,
is bought. Team building: which relic on which hero.

### 2.7 Guild tech (Waymarks)

Unchanged: four role families, three rungs each, three talents each (guild-tech.json). This is
the brainstorm's Class Level: investment that follows a Role across every hero of it. Breadth:
owning a Marksman and a Tinkerer makes the reach family worth buying. Guilds as social features
stay later; the Path and tech are offline today and stay so.

### 2.8 Campaign (the gate)

Chapters 1 to 6 are a time ladder: 12 battles of 3, 6 or 12 waves per stage, 40 battles a
sitting, about 2 days a stage and 24.7 days a chapter for every buyer (`Docs/WALLS-OPTIONS.md`,
option A, kept). Recommended power is flat from 2-1 to 6-12 (8,604 to 11,349). Power in the band
climbs; power under x1.0 is stuck. Walls stay at stages 6 and 12, set by enemy level floor and
ceiling in campaign.json.

Decisions:

- No player-level gate. Player level gates nothing today, F7 forbids caps by rank, and a level
  gate is a timer the player cannot play against. Brainstorm thread 6 is dropped here.
- Answer walls (`AnswerWallSwitch`, on since PG6) go on, lines stay off (owner R86). The feel study
  reads 30.6 for E0 against 18.4 for the plain walls. They go on only after Recollection ships
  and is measured, because without a growth channel a wear-down wall is a pure wait for CASUAL
  (E0 CASUAL ends at 2-2, A at 2-3).
- Chapters 7 to 12 later are the power ladder: recommended power rises with the fusing player's
  measured entry power (ENGAGED enters 6-12 at about x5.8), authored by the campaign solver then,
  not now.

Runner-up for the walls: option B (1 to 2 days a wall). Dropped: it strands 39 of 60 non-spender
walks because the non-spender grows 0.06% to 0.5% a day while waiting.

### 2.9 The Labyrinth (Recollection Stones)

The Deep Recital becomes the Labyrinth. Kept as built: endless depths, enemy level 20 + 2 a
depth, no HP reset, fallen heroes stay out, a Guardian every 10 depths, five banked attempts
recharging one per 4 hours, Gold and Lilies per depth, Dust milestones, personal best. Coda is
renamed Recollection Stones and keeps its field. Added:

| Addition | Rule | Why |
|---|---|---|
| Depth conditions | from depth 11, each band of 10 draws one condition from floor-conditions.json (One of Each, No Mending, No Legends, Unattended, Dead Air, Primed to Burst), seeded by band and personal best | "rules not stats"; these key on roles and rarity, which the guard allows; already built for the guild dungeon (`FloorConditions`) |
| Second line | from depth 31, the band's Guardian is fought by five heroes who did not fight that band's ordinary depths | the one rule that makes ten heroes worth having |
| Stones | unchanged pay (5 + depth, Guardian 25 + 3 x depth); now also the price of Recollection tiers | the Labyrinth becomes the source of growth, not only of a shop |

As built (PG4, 2026-12-16): No Legends is not drawn in the Labyrinth, because it allows only
heroes under five stars and their Level cap walls depth 21 (`LabyrinthRules.Drawable`). The second
line records the heroes of each first clear and bars those with the most cleared depths first.

Not added: Gems (not allowed), aspect conditions that change rules (guard), branching paths
(later), the seasonal leaderboard (needs the server, `Docs/DESIGN-LEADERBOARDS.md`). Fiction:
campaign is what happened, Recollection is who they were, the Labyrinth is what the world forgot.

Runner-up: a separate Labyrinth beside the Recital. Dropped: two endless modes split one
audience.

### 2.10 The Arena (Arena Coins)

The Proving becomes the Arena, Valor becomes Arena Coins, Brands become unnamed attempts (five
banked, one per 3 hours). The Armory becomes the Arena Shop and loses one item: the Echo. Today
the Echo is the one item that turns Valor into Gold, Shards and Dust (`Docs/DESIGN-SINKS.md`);
with attempts unnamed there is nothing to sell, and the leak closes. Extra Arena attempts for
Coins stay (3 a day). Presets, the monthly 4-star copy and Road tiers stay.

### 2.11 Daily loop and the Road

Unchanged (orders.json, wayfarers-road.json): the loop pays about 3.8 hours a day, the Road pays
a 4-star selector at tier 15 and a 5-star at tier 30 every 28 days. The Road's 5-star selector is
the non-spender's steadiest copy source and therefore the steadiest path to tier 1.

### 2.12 Summoning (Wishing Lilies)

Shards become Wishing Lilies. Two changes to stop the measured inflation (summons a day grow x51
from 1-12 to 6-12, `SummonInflationStudy`):

- Repeat clears and sweeps stop paying Lilies and pay Recollection Stones instead (campaign.json
  reward keys). Idle Lilies, stage first clears, duplicates and Labyrinth depths keep paying them.
  Sweeps were 79% to 91% of a committed player's Lilies from 3-12 on.
- Summon cost rises by chapter: 120, 120, 200, 300, 410, 530 Lilies at 1-12 to 6-12 (balance
  `summonCost` becomes a per-chapter table). PG2 measured this at 2.67 to 2.73 days per random
  5-star for an idle player from 2-12 to 6-12, and 5.88 at 1-12, where the price is unchanged.
  The rule is 2.56 to 2.84 days from 2-12 on with 1-12 unchanged. Both switches are on
  (`SweepStonesSwitch`, `SummonCostCurveSwitch`); a repeat clear pays 1 Stone in chapter 1 and 6 from chapter 2
  (campaign.json `stones`), so sweeping 12 stages three times a day never pays more than 1.5 times
  what the Labyrinth pays that player at the same frontier.

Pity stays at three uniform unowned pulls. No premium currency, no paid pulls.

Runner-up: flatten idle Lilies to 74 an hour. Dropped: it punishes the idle player to catch the
sweeper.

### 2.13 Store (money)

Unchanged in shape (store.json): time, Sealed copies by name, Dust, the paid Road. Every offer
is deterministic and every bought currency or copy is Sealed. Nothing here changes with this
design except display names.

## 3. Currencies

| Currency | Was | Sources | Sinks |
|---|---|---|---|
| Gold | Gold | idle, stages, Labyrinth, loop, hourglasses | Levels, Recollection tiers, Quartermaster |
| Wishing Lilies | Shards | idle, first clears, duplicates, Labyrinth depths, orders | summons |
| Recollection Stones | Coda (and the unbuilt Motes) | Labyrinth depths and Guardians, repeat clears and sweeps | Recollection tiers, Archive, Road tiers |
| Arena Coins | Valor | Arena wins and losses | Arena Shop, Road tiers |
| Relic Dust | Relic Dust | repeat clears, Labyrinth milestones, Road, store | relic shop |
| Slag | Slag | salvage, wall chests, Road, events | reroll, combine |
| Waymarks | Waymarks | Guild Path | guild tech rungs |

Not currencies: Labyrinth and Arena attempts (pips, were Echoes and Brands), hero copies, account
XP, hourglass hours (a reward unit). Dropped: Echoes and Brands as names, Ledger Marks, Gems,
Knowledge Tomes, Class Scrolls, Class Tomes, Summoning Orbs, Heroic Sigils, Soul Shards, Guild
Statues, Guild Coins, Friendship Petals, Dream Threads.

The names are the owner's proposal taken as given (Wishing Lilies, Arena Coins, Recollection
Stones, Labyrinth). They fit the rewind canon (section 9, question 1): the player remembers, the
heroes do not, and what is bought with Stones is remembering.

## 4. Gating

| Gate | By | Not by |
|---|---|---|
| Next stage | the previous stage cleared | player level |
| Walls (6 and 12 of each chapter) | power in the band; answer walls wear down over six walled sittings once on | hints, buttons |
| Features | onboarding.json unlock table, unchanged | player level |
| Labyrinth depth | the run; from 31 a second line | nothing else |
| Hero Level cap | Star and Tier (F7) | account rank |
| Chapters 7 to 12 (later) | rising recommended power | player level |

## 5. Aspect: what returns

Nothing. Aspect remains the damage chart (`AspectChart`), the Umbra and Lumen conversion seeds
(F9), armor set names and story. `CheckNoAspectKeyedBehaviour` stays as written. Any later
proposal that keys behaviour on the team's aspects owes the three things the owner asked for:
exactly which rule returns, why it will not move most of the campaign fingerprints again (the
2026 reversal moved 675 of 714), and the retune and guard cost. None of the brainstorm's aspect
ideas can pay that today; the Labyrinth's role and rarity conditions give "rules not stats"
without it.

## 6. Migration

| Change | Code or content | Save | Fingerprints | Switch |
|---|---|---|---|---|
| Renames (Lilies, Stones, Arena Coins, Labyrinth, Arena, Arena Shop) | display strings only; save keys `coda`, `valor`, `recitalEchoesBanked`, `provingBrandsBanked` unchanged | none | none | none, strings |
| Echo item removed from the Arena Shop | sinks.json | none | none | `SinksSwitch` already exists |
| Recollection | one int per `HeroInstance`, default 0; `StatMath.ForHero` takes the bundle; `PowerScore` reads it; Level button continues | `SaveSerializer.CurrentVersion` 28 to 29; old saves load at tier 0; server `save_limits` row follows by an SQL file, never applied by an agent | none at tier 0; a new guard proves tier 0 is byte-identical | `RecollectionSwitch`, on since PG3B |
| Sweeps pay Stones not Lilies | campaign.json reward keys, `GrantBattleResult` | none | none (rewards are not fight inputs); ContentVersion changes, replays retire | `SweepStonesSwitch` |
| Summon cost by chapter | balance `summonCost` to a table | none | none; ContentVersion changes | `SummonCostCurveSwitch` |
| Labyrinth conditions and second line | `GameSession` Recital path reads `FloorConditions`; one new line rule | run state gains the band's condition id and the band's fought hero ids | none in the 714 stage sweep; the Recital checks (`CheckRecitalDifficultyEscalates`, `CheckRecitalGuardians`) re-baseline | `LabyrinthSwitch` |
| Answer walls on | `AnswerWallSwitch` default flips (done, PG6) | none (built) | the 12 wall stages fight at ward before first clear; the sweep baseline must be recorded ward-aware or with a cleared profile | the switch itself, lines stay off |
| Chapters 7 to 12 | later, solver run | none | new stages only | none |

Ship order and what goes behind a switch first: APPROVED section of `DESIGN-BUILD-ORDER.md`.
Every switch has the project's rollback form (an environment define that restores the build
before).

## 7. What makes breadth and team building worth it, in one place

| Question | Answer |
|---|---|
| Why own more than five heroes | the Labyrinth's second line from depth 31; guild tech families reward each Role owned; the Arena's presets; depth conditions that ban a Role or a rarity |
| Why a 3-star | Recollection's flat bundle makes a Level 7 3-star a real second-line body; conversion fodder (F3) |
| Why a duplicate | Tier (F5); 150 Gold and 30 Lilies otherwise |
| Why think about the line | talents by Tier, guild family talents, relics, depth conditions, answer walls that reward a Role or an aspect counter without saying so |
| Why keep playing after 6-12 | the Labyrinth and the Arena; chapters 7 to 12 later |

## 8. Fusion and the brainstorm, resolved

Star is rarity and never moves (F1). Tier is the only ascent and eats only same-hero copies above
5 stars (F5). The brainstorm's Pink and Red ladder is dropped. Its "exact duplicates at
milestones" is what Tier already is. Its "same-class fodder" is conversion (F3), which turns
other heroes into a random 5-star of an Aspect, never into progress on a named hero. One word,
one meaning (section 1).

## 9. Open questions for the owner and Pinoy

| # | Question | Recommendation | Owner answer |
|---|---|---|---|
| 1 | Canon: the Keeper of the Cinder (`DESIGN-WORLD.md`) or the Voice and the rewind (trailer, brainstorm thread 10)? | The rewind. The trailer is approved and public. Fold the Keeper in: the Keeper is the office of the one who remembers, the Cinder is what the rewind left behind, summoning is still the Cinder recalling a pattern. DESIGN-WORLD gets a short amendment, not a rewrite. | Approved as recommended, 2026-12-15 |
| 2 | Adopt the names now: Wishing Lilies, Recollection Stones, Arena Coins, Labyrinth, Arena? | Yes, as display strings in one run; save keys do not change. | Approved as recommended, 2026-12-15 |
| 3 | Game name: Emberfall or Aspectbound? | Keep Emberfall through the alpha; a rename is a store listing decision and changes no design. | Approved as recommended, 2026-12-15 |
| 4 | Sweeps pay Stones, not Lilies? | Yes. It cuts the x51 to the idle x9.6 and gives the casual player Stones without entering the Labyrinth. | Approved as recommended, 2026-12-15 |
| 5 | Summon cost by chapter, 120 to 530? | Yes, with question 4; about 2.7 days per random 5-star from 2-12 on is the measured result (1-12 stays at 5.9). | Approved as recommended, 2026-12-15 |
| 6 | Recollection: ten tiers, flat bundle, Level button continues? | Yes; measured in the feel study before the switch flips. | Approved as recommended, 2026-12-15 |
| 7 | Labyrinth second line from depth 31? | Yes. Runner-up: alternate two lines every depth from 31. | Approved as recommended, 2026-12-15 |
| 8 | Answer walls on, lines off, after Recollection? | Yes. | Approved as recommended, 2026-12-15 |
| 9 | The Archive keeps selling a monthly 4-star copy for Stones? | Yes; it is the casual player's one copy source outside the Road. | Approved as recommended, 2026-12-15 |
| 10 | Player level shown as "Keeper rank" or hidden? | Keep it shown, rename to Rank, gate nothing. | Approved as recommended, 2026-12-15 |
