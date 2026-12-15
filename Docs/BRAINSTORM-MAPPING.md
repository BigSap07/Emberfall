# Brainstorm mapping (December 2026)

Each of the ten threads in the Discord brainstorm (collected 30 October 2026) against what the
game has today (`Docs/PROGRESSION-AS-BUILT.md`). One verdict per thread: keep, merge, rewrite or
drop. The target design that results is `DESIGN-PROGRESSION.md`. "Guard" means
`CheckNoAspectKeyedBehaviour` in the DevHarness, which fails the build if a team's aspects change
anything but the damage chart.

| # | Thread | Verdict | Reason | Constraint hit |
|---|---|---|---|---|
| 1 | Belief Resonance | Drop as a combat rule | Every example (Steam, Ashes of Renewal, Known / Unknown) is behaviour keyed on the team's aspects. That is exactly what was built and reversed on 11 September 2026, when 675 of 714 campaign fingerprints moved. The idea survives as fiction (why mixed teams exist) and as Labyrinth flavour text, not as rules. | Aspect guard; fingerprint retune of nearly the whole campaign |
| 2 | Hero star system (Pink and Red stars) | Drop | A 12-step ladder fed by same-class fodder breaks F1 (1 to 4 stars never change) and F5 (above 5 stars only same-hero copies count). What the thread wants, exact copies at key milestones, is what ascension already is: 1 copy to tier 1, 4 copies to tier 2. More tiers come only with chapters 7 to 12, derived from the curve, never declared first. | Fusion rules F1 and F5; fusing player already at x5 to x7 power |
| 3 | Class system | Merge into Roles and guild tech | The game already has ten Roles (Bulwark, Mender, Marksman and so on), and the shared Class Level already exists as the four role families of guild tech (line, blade, grace, reach) with rungs and three talents each. Class Talents as a third tree are dropped; the guild family talents are that. The word Class is retired: one word, one meaning. | F4 (Class meant aspect); guild tech already built |
| 4 | Team composition system | Drop parts 1 and 2, keep part 3 | Aspect Resonance (count bonus) and Belief Resonance are aspect-keyed rules, see thread 1. Hero synergy through kits is how talents already work and stays. The Cinder as the lore reason for the team is kept in the story, not as a mechanic. | Aspect guard |
| 5 | Currencies and resources | Rewrite | Take the names that fit: Wishing Lilies for Shards, Arena Coins for Valor, Recollection Stones for Coda. Drop Gems (a premium currency that buys summons is not allowed), Knowledge Tomes (Gold already pays levels), Class Scrolls and Class Tomes (no Class), Summoning Orbs and Heroic Sigils (aspect-targeted 5-stars already come from conversion, F3), Soul Shards (conversion points already recycle low stars), Guild Statues and Guild Coins (Waymarks already), Friendship Petals and Dream Threads (social and cosmetics come later). Arena Vouchers and Brands and Echoes all become unnamed attempt pips. Full list in `DESIGN-PROGRESSION.md`. | Belgian rule on Gems; "fewest currencies that work" |
| 6 | Campaign and player EXP | Keep the 12-chapter shape, drop the gates | Twelve chapters of twelve stages is the long-term shape; six are built and the curve says each takes about 25 days. Player Level as a hard chapter gate is dropped: today the level gates nothing, F7 says caps come from stars not rank, and a level gate in an idle game is a timer the player cannot play against. Walls at stages 6 and 12 stay the gate. The 12 x 12 x 12 x 12 battle layout is dropped: 12 battles with 3, 6 or 12 waves is built and measured. AFK player EXP is dropped with the gate; idle pays Gold and Lilies. | F7; no coaching; walls already measured |
| 7 | Splinters | Drop | A team-wide rule that changes with how many heroes of an aspect are fielded (available at 0 to 2, locked at 3 or more) is aspect-keyed behaviour and the guard fails it, even though the rule says it "does not count as the aspect". `DESIGN-SPLINTERS.md` leaves acquisition and levelling open, so nothing is lost that was decided. Runner-up: Labyrinth floor conditions already carry "rules not stats" and key on roles and rarity, which the guard allows. | Aspect guard |
| 8 | Labyrinth | Rewrite the Deep Recital into it | The Recital already has endless floors, persistent HP, a Guardian every 10 floors, attempt-limited run starts, Coda and milestones. Rename it the Labyrinth, pay Recollection Stones, and add the two things the brainstorm asks for that are missing: floor conditions per band of depths (from `floor-conditions.json`, built for the guild dungeon, role-keyed not aspect-keyed) and a second and third team for deeper bands, which is what makes roster breadth worth having. Dropped: Gems as a reward, aspect conditions that change combat rules, branching paths (later). The seasonal leaderboard waits for the server (`Docs/DESIGN-LEADERBOARDS.md`). | Aspect guard; offline-first alpha |
| 9 | Name | Out of scope here | Aspectbound versus Emberfall changes no progression. Docs keep Emberfall until the owner decides; listed as an open question. | none |
| 10 | Story canon | Rewrite DESIGN-WORLD toward the trailer | The approved trailer already tells the rewind ("The world ended. Time turned back. They don't remember you. You remember them."). Recommendation: rewind and Voice are canon; the Keeper of the Cinder becomes the office of the one who remembers, and summoning stays "the Cinder recalls a pattern", which is the same sentence in both versions. Progression names follow: Recollection Stones, the Labyrinth as what the world forgot. Open question for the owner and Pinoy. | none; naming only |

## Where the merged ideas land

| Brainstorm idea | Lands in |
|---|---|
| Class Level (collection-wide bonus per role) | Guild tech role families, already built; opened earlier at 1-12 instead of 2-1 (see `DESIGN-PROGRESSION.md` layer 6) |
| Exact copies at milestones | Ascension tiers (F5), unchanged |
| Hero Shards to raise stars | Hero copies, unchanged; stars never change (F1) |
| Soul Shards (recycle 1 and 2 stars) | Conversion fodder points, unchanged |
| Aspect summons | Conversion by aspect (F3), unchanged |
| Arena Coins, Arena Shop | Valor renamed, Armory renamed Arena Shop |
| Recollection Stones | Coda renamed, paid by the Labyrinth and by campaign sweeps, spent on Recollection tiers and the Archive |
| Knowledge Tomes | Gold (hero levels and Recollection tiers) |
| Wishing Lilies | Shards renamed |
| Labyrinth, Guardian every 10, persistent runs, attempts per run | Deep Recital, already built |
| Labyrinth aspect conditions | Role and rarity floor conditions from `floor-conditions.json` |
| Several teams for deeper sections | New: team two from depth 31, team three from depth 61 |
| Seasonal leaderboard | Later, `Docs/DESIGN-LEADERBOARDS.md` |
| Player Level | Stays a display rank |
| Belief Resonance, Splinters, Aspect Resonance, Pink and Red stars, Gems, Class Talents | Dropped |
