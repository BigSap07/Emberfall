# Emberfall - build order

## Now / Next

Current state, checked against the repo on 2026-09-21, not against the rest of this document.

### All thirty 5-star heroes are authored

`heroes.json` carries 94 heroes. **The thirty 5-stars have real kits** — a basic, an active, the
two described passives (usually authored as more than two, one per trigger a described passive
answers) and three talents each, 90 talents in total. The remaining 64 are 1-4 star placeholders
carrying a one-effect basic and a one-effect active, and their designs are already written in
`import/Heroes.json` waiting to be authored.

Nothing in this document is blocked on 5-star authoring any more. Everything the eleven records
under **Already done** describes is on `main` and observable in the files.

**One branch is open: `fix/build-polish`.** It carries a Windows desktop player for handing the
game to somebody on a PC — Mono, windowed 1600x900, Development Build — the portrait rule below
changing from `spriteStatus` to the portrait file, the repair that actually puts `DevArena.unity`
into the development player, and the hub map labels that ran off the screen edge at 16:10.
Nothing in it touches content or the simulation.

`feat/guilds` and `fix/kit-defects` are no longer open: both are merged into `main` and
`git log main..<branch>` is empty for each, so their sections below are history rather than
status and their branch names have stopped being the only thing that can describe them. The
three efforts this section used to head "In flight" - the placeholder mannequins, the Dev Arena,
and accounts with the friendly duel - are all on `main` too; each is retitled below and their
branch names are gone, because an unmerged branch is the only thing a pointer can say that the
files cannot.

The engine grew to meet those kits rather than the kits being trimmed to fit the engine. That was
the standing rule of the authoring passes and it is why the roster authored cleanly: where a
description could not be said, the pass built the thing that says it and recorded the measurement.
Nothing in the thirty was reworded to avoid an engine change.

### The harness is RED on 1 check: a coverage note

**The 34 dormancy tripwires are GREEN now, turned around rather than deleted, and that flip is
what took the count from 37 to 3.** Each opened as "no shipped content reaches X" - the claim an
engine pass makes when it builds X and has to say that no existing battle could have moved. All 34
fired when the roster was authored, which is what they exist to announce, and a fired tripwire is
normally deleted, which throws away the only line that would ever notice X going unreached again.
Each now asserts that X IS used and NAMES the content using it, so it goes red the day that
content stops; twenty-eight of them had only counted usages and dropped the owner on the floor,
and now carry a parallel label list. Seventeen features are still unreached and stay guarded as
dormant: `LinkedUnit`, `AllLinkedUnits`, `OnLinkedUnitTargeted`, `OnFunnelConvertFired`,
`linkAmountPower`, `linkFromCaster`, `ScaleByLastMoved`, `ShieldBrokenByCaster`, `EvasionUp`,
`AccuracyDown`, `GuaranteedCrit`, `Interrupt`, `Splash`, `OnDodge`, `PerTarget`, `LedgerMitigates`
and `HpTransfer`. The flip moved nothing it measures: all 72 stage fingerprints, all 150
hero-sweep lines and all 450 talent-sweep lines are byte-identical across it.

**The one red is a coverage note, not a tripwire and not a fault:** *"20 of 90 talents are EXECUTED
but never observed doing anything here — each waits on something this arena does not provide."*
The talent sweep runs every talent and fingerprints the result; twenty of them need a Taunt enemy,
a particular aspect matchup, a second copy of their own hero or an ally the fixed arena does not
field, so they execute without changing anything measurable. It is red because the sweep refuses
to call "nothing happened" a pass. It read 29 when the roster was authored, 27 after the
dark-talent pass repaired six, and 20 after the kit-defect pass repaired eight more.

**The two balance instruments are GREEN again, and the chapter-2 repass is what returned them.**
Both went red on the kit-defect repairs rather than on tuning: five engine repairs turned on
clauses several shipped kits had been authored around and had never once run, so the same line at
the same power finished the same stages more often, and ten of the twelve chapter-2 stages left
the CEIL band in the same direction - too easy. The repass moved `ceilingLevel` first and an
authored level only where a level was too coarse, and it moved nothing in chapter 1: `1-6` through
`1-12` read 90, 87.5, 88, 87, 82, 84 and 57 before it and after it. `2-1` at 90.5% and `2-9` at
88.5% were already inside the band and were left alone. The pinned five-body curve discriminates
between stages again for the same reason.

**A 2nd failure would be a regression.** If the count goes above 1, diagnose it — do not add it to
this list. Two caveats that are not regressions: the seventeen still-dormant guards above will
fire as the 64 lower-star kits adopt those features, and a turned-around tripwire goes red if the
content it names stops using what it names. A new red that NAMES its adopters, or names what
stopped, belongs on this list; anything else does not.

### Landed: eight kit defects, repaired

The dark-talent pass found defects in shipped kits it was not allowed to repair, because each of
them moves the 150 hero-sweep lines. This branch moves them, deliberately, and states what moved
and why. **Forty-four of the 150 hero-sweep lines and 138 of the 450 talent-sweep lines are
rebaselined here**, across ten and fifteen heroes; the 24 stage fingerprints did not move, because
none of these repairs touches an enemy.

**Five were engine rules the engine claimed in a comment and did not keep.**

- `ResolveAbility` cleared `_lastTarget` at every depth, and a passive's effects run inside a
  wrapper ability — so every passive naming `LastTarget`, as a destination or as a condition
  subject, resolved it to nobody. The clear is gated on depth 0 now, which is what the method's
  own closing comment had always said it did. Elyra banks 24 Patience in the dark arena where she
  banked none, Edrin banks 22 Record, Kael's What Breaks Forward lands at all, and Kiva's
  Severance Paid has a body to aim at.
- `OnAllyHpBelowThreshold` and `OnEnemyHpBelowThreshold` read no Threshold and fired on every
  point of damage any ally took, at any health. Both now fire on the CROSSING their watcher's own
  Threshold names, once per crossing; a heal back over the line re-arms it, because the rule is
  two readings of one blow and nothing is remembered between blows. Four shipped passives change:
  Edrin's Still Here, Aminah's No Wasted Recovery, Caldus's Final Verdict and Isara's What
  Survives — which had no authored threshold at all and was taking the 0.5 default, so it is
  given the 0.2 its own Seedling names.
- A per-target budget charged the CASTER's own id when an effect aimed at Self landed, so a
  budgeted passive dropped its Self-aimed lines on every firing after the first in a round. Rheia
  lost her Energy, her Revision and her second talent's rider that way. A self-aimed effect pays
  no per-target budget now.
- A delay aimed at a unit that had already acted was dropped, and every "delay that enemy" clause
  in the roster is written on a trigger that fires because the enemy just acted. Delays carry to
  the top of the target's next round now. Advances deliberately do not: no text asks for one to be
  carried. Merek, Aeron, Oris's Disrupted and Seraphine's third talent all land where they did not.
- A Ledger's `storedCapBasis: "maxHp"` resolved against the APPLIER, so Brenna's "each ally can
  record up to 8% of their Max HP" wrote a Bulwark's bar onto a Marksman's ledger. The maxHp basis
  reads the holder now; the attack basis still reads the applier, because "80% of MY Attack" is a
  number about the applier and the holder is an enemy.

**Three were content that could not run.** Kiva's active and her Severance Paid gated on
`StatusStacksAtLeast` with no status named, which answers false unconditionally — the same defect
her third talent was repaired for. Edrin's Record carried no duration and took the default two
rounds, so the four his third talent waits on could never be held at once. Nysera's Vanishing Mark
removed its own mark in its first effect and then asked, twice, whether that mark was there.

**Seven text mismatches, each followed back to `import/Heroes.json`.** Hale's Closing Radius asks
whether an ALLY hit the Quarry rather than whether anybody did; Kael's Clear the Debris applies
Fault Line where the active REMOVED something rather than where a mark already sat; Isolde's Final
Revelation pays out the record rather than a slice of Attack; Mireth's No Record Remains fires
below 30% for 80% of Attack and strips the Focus, once a battle; Rheia's Counterrevision reads
DefenseDown and her Perfect Reversal costs her 10 Energy; Nysera's Last Known Position conceals
her again on the kill it names. Two new `EffectCondition` members carry the first two — appended
at 48 and 49, so no authored ordinal moves.

**Two more defects of the same shape were found by a check written for the first eight** and
repaired with them: Brenna's Survival of the Stubborn removed the Guard its next effect is gated
on, and Kiva's Severance Paid consumed every Broken Link where its text says one.

**The harness gained a KIT DEFECTS section of ten checks** — five synthetic arenas, one per engine
repair, each asserting a count rather than a direction and each naming the number the old code
produced; plus two shipped-content tripwires: no effect gates on `StatusStacksAtLeast` without
naming a status or a counter, and no ability removes a named status a later effect of the same
ability then reads. That second one is the defect shape that accounted for five of the six talents
the dark pass repaired, two more here, and it reads talent appends at the index they declare.
Five new dark-talent checks cover the four the previous pass could not build and Nysera's second
concealment.

**Two things stay dark and are named rather than cleared.** Kiva's Unclaimed Victory pays no
Shield any more: repairing Severance Paid turned its spend on, and she banks at most one Broken
Link a round while spending one on every basic against a Forsaken body — the same basic whose own
mark banked it — so she opens every turn at zero. That is a rate her two descriptions name, not an
engine fault, and changing either is a balance decision about Kiva. And Seraphine's Volume Closed
asks about `MarkAlt` on `Target` inside an effect aimed at HERSELF, so the 15 Energy it promises
cannot land; it is a wrong subject rather than a strip, and it is not repaired here.

### Landed: guilds, phase one

A player can found a guild, hand out its code, let people in or leave it open, promote and
demote, hand it over, remove somebody, leave, disband, talk to everybody in it, and go and fight
any guildmate's line. The Hub has a GUILD button beside FRIENDS.

**The database was built first and alone, and the ordering is the point.** Every rule guilds
have is a rule about who may do what to whose rows, and a rule like that is either enforced by
Postgres or it is not enforced; writing the client first would have meant choosing which rules
to trust the client for. Three migrations — `0004_guilds.sql`, `0005_guild_rpcs.sql` and
`0006_guild_team_snapshots.sql` — with RLS on all four tables and `anon` revoked on all four.
They are applied to the live project.

**Three rules are constraints, not code.** *One guild per player* is `guild_members.user_id`
being the primary key — two guilds accepting the same applicant in the same instant lock
different rows, so nothing makes them queue and nothing needs to: the key refuses the second
insert whatever the timing. *At most one leader per guild* is a partial unique index, which is
why transferring leadership demotes before it promotes — a partial index is checked per statement
and cannot be deferred to commit. *The alphabet a guild code is drawn from* is a CHECK that
restates it rather than trusting the generator, exactly as `profiles.friend_code` does.

**Two rules are locks, not counts.** The 30-member cap takes the guild's own row `for update`
before counting the roster; the one-message-every-two-seconds chat limit takes the poster's
membership row the same way. Neither row is modified by the lock — each is the thing two callers
have to agree about.

**No table carries an INSERT grant, and `guild_members` carries no UPDATE grant either.**
Creating, joining, accepting, promoting, transferring, posting and stamping presence are all
functions, so there is no statement a client can send that promotes itself, backdates its own
last-seen or posts around the rate limit. It is the shape `saves` and `push_save` already have,
applied to five more rules.

**Guilds are deliberately NOT readable by every signed-in user, and that is where this is
tighter than `profiles`.** 0001's own note calls "any signed-in user may read any profile" the
widest rule in those migrations and says the tightening, when there is a population to protect,
is an exact-match lookup. A guild table anybody can page is a list of every guild code in the
project, and with auto-accept on, a list of codes is a list of guilds anyone can walk into — so
guilds start at the tightening rather than arriving there later. `guilds` is readable by its own
members and by somebody holding a request to it; any other guild is found through
`guild_by_code()`, one exact code at a time.

**A guildmate's team snapshot became readable by ADDING a policy, not by replacing 0003's.**
Permissive policies are OR'd, so friends keep their access without the new file restating a rule
it does not own, and there is no window in which the old rule is gone and the new one is not yet
there. That one policy is the whole of what "guildmates may duel without being friends" needed:
the combat engine is a pure function of its request, so who may fight whom reduces entirely to
whose line may be read. The duel reuses the friend team screen unchanged.

**Three instruments, and none substitutes for another.** The harness proves the CLIENT offers
the right things — 62 new checks covering the whole role matrix as a table rather than as the
cases a screen happens to use, the code alphabet, the validators, the chat window's ordering and
overflow, and the row reader. `Tools/supabase-guild-rules-test.py` proves the SERVER refuses the
wrong ones with the client out of the way entirely: **113 ok, 0 FAILED** against the live
project, including a cap race where thirty accounts fire at one open guild from a thread barrier
and exactly twenty-nine get in. And the editor run with a second real account is what shows the
screens doing it, which is the only instrument that can see a layout.

**The last six harness checks read the SQL.** The client's copies of the cap, the name bounds,
the description and message ceilings and the chat cooldown are duplicated from the migrations on
purpose — neither side can be the other's source — and a duplicate nobody compares is a lie
waiting to happen: a cap of 30 on the server and 25 on the client looks like a working game
until a guild has 26 members.

**Five faults were found by photographing real screens, and none of them could have been found
any other way.** They all compiled and all passed the harness: a roster that put a member above
the leader because `order=role.desc` sorts text and 'officer' beats 'leader' alphabetically; a
chat that rendered backwards because a row's own background Image was sent to the front of the
list; chat rows 230 units tall because `preferredHeight` was read before the label was placed; a
screen that never loaded again after being left mid-load, because deactivating it killed the
coroutine that would have cleared the in-flight latch; and a Hub badge reading "GUILD — SOON"
directly beneath a working GUILD button.

**The harness count did not move.** `balance/retune` merged while this branch was open, taking
the failure count from 36 to 35; `feat/guilds` was merged up and re-run, and it is 35 there too,
with all 62 guild checks green and none of the 35 failures a guild one. All 24 stages still
fingerprint stably and the 150 hero-sweep and 450 talent-sweep baselines still match.

**Phase one excludes** a guild shop, currency, raids, rewards, guild levels and leaderboards,
and nothing here adds economy of any kind. Chat has no edit and no delete for anybody, including
a leader: moderation is a real feature with real rules and it is not this one.

**What is not built:** a badge on the GUILD button counting pending requests, any notification
that somebody joined or spoke, and a capture of the no-guild screen's "waiting on them" row —
the flow exists and the rule test covers it, but no photograph does.

### Landed: placeholder mannequins for undrawn heroes

This makes "this hero has not been drawn yet" a thing the game can say, separately from
"this hero's art is broken". Those were the same thing before it, and since 63 of the 94 heroes
have no art, the broken case had nowhere to be heard - a magenta square per undrawn hero is the
same as no signal at all.

**A new content field, `visual.spriteStatus`.** `"pending"` means the art is deliberately absent;
anything else (normally absent) means the hero owns their art and a failed load is a bug. It is
declared rather than inferred from the missing file, because the two cases share that symptom -
see the reasoning on `VisualDef.SpriteStatus`. It is NOT expressed by clearing `visual.sprite`:
an empty `sprite` already means "build the procedural primitive body", which is what nine of the
twelve enemies do and what gives a Grave Moth a beast silhouette rather than a mannequin.

**One placeholder file**, `Assets/Resources/Sprites/Units/placeholder_dummy.png`, drawn by
`Tools/make_placeholder_dummy.py` and sized to the median of the thirty-one delivered heroes
(body 0.558 of the canvas, feet 0.219 above its bottom edge), so a line of drawn and undrawn
heroes keeps its proportions. `UnitRig` tints it by the hero's aspect and hangs the hero's name
under its feet; everything else about the unit - idle sway, lunge, hit flash, floating numbers,
death fade, and the per-side mirror through `SpriteFlipped` - is the path a static sprite already
took, unchanged.

**The magenta square is now loud.** `BattleAssets.UnitSprite` takes the unit's name, logs an
ERROR naming the hero and the path it looked in, and the harness fails on any unit that declares
art it does not have, or that is still marked pending after its art landed. A deliberate broken
hero is asserted to be detected, and the same missing file declared pending is asserted to be
silent, so the detector is known to be capable of firing rather than merely never having fired.

Portraits take the same idea in their own rendering path: a hero with no portrait art shows their
initial in the aspect colour instead of the shared sigil.

**That rule was originally `spriteStatus == "pending"` and is now the portrait file itself**, and
the difference is thirty-one heroes. `spriteStatus` is a claim about BATTLE art, and the two
deliveries are independent: the thirty-one heroes who have battle sprites are not marked pending
and have no portrait either, so they kept resolving to the handful of shared sigils in the
collection — the exact repeat the initial exists to prevent, in the one screen that shows the
whole roster at once. `Widgets.Portrait` asks `HasPortraitArt` instead, which is the question the
widget is actually answering, so a hero's collection cell no longer changes the day their battle
sheet lands. Enemies are excluded by type rather than by the file check, because most of them are
never going to be drawn and are not meant to be — a Grave Moth's emblem is its intended look.
Both portrait tiers are empty in shipped content today, so in practice every hero shows an
initial and every enemy a sigil. Presentation only; no content and no simulation touched.

Presentation only. No `CombatSimulation` change and no content numbers touched: the 72 stage
fingerprints are byte-identical to `main`'s, the 150 hero-sweep and 450 talent-sweep baselines
match, and the failure count is unchanged at 36.

### In flight: a Windows desktop player and two build defects, on branch `fix/build-polish`

For putting the game in front of somebody who has a PC and not an Android device. Android is
still the target and nothing here changes a layout: the same landscape screens, the same
`UITheme.ReferenceResolution`, the same safe-area rect. What a desktop build adds is a window
whose shape the player owns, so the settings are all about the window.

**Mono, not IL2CPP, and it is the machine rather than a preference.** This editor install has no
Windows IL2CPP module: `PlaybackEngines/windowsstandalonesupport/Variations` holds only the six
mono variations (win32, win64 and win_arm64 × development and nondevelopment), while
`AndroidPlayer/Variations` has an `il2cpp` folder beside its `mono` one. Asking for IL2CPP on this
machine fails the build rather than falling back. For a development build handed to one person it
costs nothing that matters — Mono builds faster, and managed stripping is off either way.

**Windowed at 1600x900, resizable, Alt+Enter for fullscreen.** Windowed because a player that
seizes a stranger's whole display before they have pressed anything is hard to get out of if it
misbehaves; 1600x900 rather than the 1920x1080 ProjectSettings carries for Android because it is
the same 16:9 and it fits inside a 1920x1080 desktop with the title bar and taskbar still
visible. Alt+Enter is `PlayerSettings.allowFullscreenSwitch`, Unity's own Windows handler, not
something the game binds. Development Build is on and Script Debugging is off — they are separate
flags and only the first is wanted, since the second opens a managed debugger port and makes the
player wait on it.

**Landscape holds at 16:9 and at 16:10, and the label that used to clip no longer does.**
`_map` carries an `AspectRatioFitter` in `EnvelopeParent` mode set to the painting's authored
aspect (1536x828, so 1.855). Envelope means COVER, so at any window narrower than 1.855 - which is
every shape this game targets, 16:9 included - the map is WIDER than the window and overhangs it
on both sides. Markers are anchored by fraction of the MAP, deliberately, because anchoring them
to the SCREEN would slide every structure off its building as the aspect changed; so `PROVING` at
`ProvingX` 0.915 is 91.5% across something that overhangs, and at 16:10 it sat past the right edge
and read "PROVIN". 16:9 had simply kept enough slack that it still cleared.

Measured in logical units, with a 150-wide plate: at 1920x1080 the canvas is 1920 wide, the map
2003, and the plate's right edge 1866 - clear. At 1920x1200 the canvas is 1821 wide, the map 2112,
and the right edge 1862 - over by 41. 2560x1600 is the same aspect and so the same logical canvas
and the same overhang, which is why the two 16:10 sizes fail and pass together.

`HubMarkerClamp` slides a marker back inside by the smallest amount that fits and shifts its tail
back by the same amount, so the plate moves and the building it points at does not. A marker that
already fits is not touched. Captured at all three sizes - `Tools/Screenshots/hub_clamp1080.png`,
`hub_clamp1200.png`, `hub_clamp1600.png` - and checked again on the built exe at 1920x1080 and at
1440x900, which is the same 16:10 logical canvas as 1920x1200 and 2560x1600 because the scaler's
0.5 match makes the logical canvas a function of aspect alone.

**The save cannot be shared between two people, and that was checked rather than assumed.**
`Application.persistentDataPath` resolves to
`%USERPROFILE%\AppData\LocalLow\Emberfall Studio\Emberfall\`, holding `emberfall_save.json` and
`Player.log`; `PlayerPrefs` is `HKCU\Software\Emberfall Studio\Emberfall`, holding the save
mirror, `emberfall.cloud.v1` and the window size. Both are per-Windows-user and per-machine, and
the identity inside `CloudLocalState` is a random per-install `DeviceId` plus a refresh token that
only ever exists in that machine's HKCU. Nothing in the distributed folder carries a save or a
token, so a second PC's first launch makes its own anonymous account. The one way two people
share a save is both attaching the same email in the Account screen, which is the feature working
as designed.

**Presentation and build configuration only.** No content file and no `CombatSimulation` change;
the harness is 37 failures before and after, the same 37.

### Landed: the Dev Arena

Two things. **A live battle session in the engine** — `CombatSimulation.Begin`
returns a `BattleSession` holding a fight that has not finished, and `Run()` is now literally
`Begin()` followed by `StepNatural()` until the fight ends. There is no second resolution path:
a hand-driven action runs the same `TakeTurn` body a natural turn does, and the harness asserts
that a fight stepped one action at a time is the same record, event for event, that `Run()`
produces. **And a Dev Arena** — a runtime scene under `Assets/Scripts/Dev` that presents that
session with the real battle presentation, so a fight can be driven by hand or watched playing
itself, and switched between the two at any moment.

**The semantics of a hand-driven action**, decided once and stated here because a tool that
resolves actions differently from the game is worse than no tool:

- It is a **turn**, not a free swing. It ticks that unit's damage-over-time, repays its turn debt,
  fires its `TurnStart` passives, resolves the ability, fires the after-action passives, raises the
  turn-end broadcasts and expires that unit's statuses — the whole pipeline, in order.
- It **spends that unit's natural turn for the round**. A unit driven by hand does not then act
  again when the walk reaches it. A unit that has *already* acted naturally can still be driven,
  and that is an extra turn on purpose.
- **Stun and Silence refuse out loud.** The natural path silently substitutes a basic for a
  silenced active; a tool that did the same would hide the status from the person asking why the
  active did not happen.
- An active still **empties the bar**. The ignore-energy toggle lets a cast happen below cost; it
  does not make the cast free.
- A **forced target replaces the single-enemy pick made by that unit's own ability, and nothing
  else.** Ally modes, link modes and every multi-target mode resolve as authored. `Provoked` and
  the Taunt anchor still win, and a `Restricted` or `Concealed` body is refused. Each of those
  outcomes is reported to the caller rather than swallowed.
- **`EndRound` ends the round where it stands and opens the next.** Units that had not acted do
  not act. This engine has no separate end-of-round work — durations come off in `ExpireStatuses`
  at the close of each unit's own turn, and the per-round bookkeeping happens in `BeginRound` at
  the top of the next round — so opening the next round *is* the round-end processing.
- A **direct state edit** (set HP, set energy, kill, revive) is a cheat, not an event in the
  fiction. It moves the number and emits the plain event so a view keeps up; it fires no passive
  and opens no death dispatch. Nothing the game can do produces one.

Applying a status by hand was considered and **not built**: statuses are constructed inside
`Sim.ApplyEffect` with landing rolls, source stamping and per-stack rules, and `CombatUnit` has no
add-a-status entry point. Exposing one would be a new engine surface rather than a tool feature.

The change moved **nothing**: the whole harness output is byte-identical with the work stashed and
restored, which includes all 72 stage fingerprints, the 150 hero-sweep lines and the 450
talent-sweep lines, and the failure count stays at 36. No `BattleEventType` was added — the reason
a refusal is an `ActionReport` returned to the caller rather than an event is that the record is
the permanent thing, and "why did the engine refuse my pick" is a question about a tool.

**The arena itself** is `Assets/Dev/DevArena.unity` with its scripts in `Assets/Scripts/Dev`,
opened from **Emberfall → Dev Arena**. It is a `BattleStage` with `UnitActor`s on it — the same
camera, rigs, sprite clips, flash and death the game uses — and it plays the session's event list
incrementally: the player loop shows whatever has arrived and then either waits for a person
(Manual) or asks the engine for one more action (Auto). Switching between the two mid-fight costs
nothing, because it is one session either way.

`BattleScreen` was deliberately **not** reused. It is a player for an event list welded to the
campaign chrome around it — `App.Session`, the router, the prologue, the recital, the proving —
and the second half would drag the whole game into a dev scene. The arena plays the list itself
over the same presentation primitives, and `BattleScreen` is untouched, so the real battle behaves
exactly as it did.

**It cannot reach a release build, and that is checked rather than intended.** Every file under
`Assets/Scripts/Dev` is wrapped in `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, which is a compiler
gate: a release player does not contain the classes. The scene is absent from `EditorBuildSettings`
in the committed state. `Tools/build-check.ps1` has a `[dev-arena]` step that asserts all of it
from the files, including that the one shipped file which mentions the arena — the hub's `DEV`
button — mentions it only inside the same guard.

**`DevArenaMenu.BuildHook` does not put the scene in the player, and the Windows build is what
found that out.** The hook amends `EditorBuildSettings.scenes` from `OnPreprocessBuild`, and that
callback fires from inside `BuildPipeline.BuildPlayer` *after* the pipeline has already resolved
which scenes this build contains — so the amendment lands in the settings asset and never in the
player, and then the postprocess puts the asset back. It is too late whether or not the caller
named its own scenes: two Windows builds proved it, one naming `BuildPlayerOptions.scenes` and one
leaving them null so the list would be read from `EditorBuildSettings`, and both produced a player
holding `level0` and no `level1`. The DEV button was compiled in, because `DEVELOPMENT_BUILD` was
set, and pressing it did nothing but log that the scene was missing — which is exactly the failure
`OpenDevArena`'s `CanStreamedLevelBeLoaded` guard was written to report rather than swallow.

So `EmberfallBuild.BuildWindows` names the arena scene outright, gated on the same Development
condition the hook tested. The hook is kept rather than deleted because its release-side half
still does something — it strips the scene if somebody added it to the settings by hand — but it
is no longer described as the thing that delivers the arena. **None of this was ever the
guarantee.** The guarantee is the compiler gate on every file in `Assets/Scripts/Dev`, which no
build script can bypass and which is why a hook that silently did nothing for this long cost
nothing but a confused evening. The Android path carried the same gap - `EmberfallBuild.Run` named
only `Main.unity`, so a development APK never held the arena either. Both paths now take their list
from one `EmberfallBuild.ScenesFor(bool development)`, so the rule is stated once: a development
build gets the arena, a release build cannot get it whatever sits in `EditorBuildSettings`, and the
gate reads the caller's own build flag so the list and the `BuildOptions.Development` bit beside it
cannot disagree.

**The chrome is anchored, not placed.** The first version invented its own reference resolution
(1600x900) and positioned every control by measuring from the screen origin, which is why it did
not fit a 16:9 screen: a button hidden in Manual mode left its baked-in gap behind, the drawers
were positioned off the edge they were anchored to, and the log had no mask and painted itself up
over the fight. It now uses the game's own scaler - `ScaleWithScreenSize` at
`UITheme.ReferenceResolution` with match 0.5, read from `UITheme` rather than restated - and every
piece is anchored to an edge: the bar stretches across the top, the log across the bottom, the
drawers to their own side at full height, and the four corner buttons to their corners. Rows of
controls are `HorizontalLayoutGroup`s, so a hidden control takes its gap with it. Everything but
the battlefield hangs off one rect sized to `Screen.safeArea`. Health bars are placed by the same
arithmetic `BattleScreen` uses - `HeadPosition`, a 0.12-world-unit rise, and a ceiling clamp - so
they sit where they sit in a real battle.

Three traps are worth naming because each cost a capture cycle. A layout group only sizes its
children when `childControlWidth/Height` is on; `childForceExpand` alone merely reserves the space
and leaves the child at Unity's 100x100 default. A horizontal group with `childForceExpandHeight`
reports a flexible height of its own, so every row in a drawer claimed a share of the leftover
space and a row of 48-unit buttons came out 200 tall. And a rect stretched horizontally keeps
`sizeDelta.x = 100` until something clears it, which hung the log column 50 units off each side
and chopped the first seven characters off every line.

**Verified at four sizes with pixels**: 1600x900, 1920x1080, 1280x720 and 2400x1080 (20:9),
drawers closed and open, captured through `Assets/Editor/DevArenaShots.cs` which drives the Game
view at a fixed resolution and writes PNGs to `Tools/DevArenaShots` (gitignored). The arena
rebuilds its world when the screen's aspect changes, because `BattleStage` sizes the backdrop off
the live camera once and a tool is looked at on several shapes.

**Assets/Scripts/Dev has no asmdef, and could not have one.** `Assets/Scripts/Battle` depends on
`Emberfall.UI`, which lives in the default assembly, and an asmdef assembly cannot reference the
default assembly. Giving the arena one would mean giving Battle and UI one too, which is a
restructuring of the whole project and not something a tool should cause. The development define
achieves what the asmdef was wanted for — nothing in a release build — more directly than an
asmdef's `defineConstraints` would.

### Landed: accounts, cloud save, friends and the friendly duel

A backend, the client half of one, three screens and one new thing a player can do. A player who
has never seen a login screen now has an account, a save that survives losing the phone, a friend
code, and a friend's line they can fight for nothing.

**The backend is Supabase, reached over plain REST.** Three numbered migrations under
`Server/supabase/migrations` create four tables - `profiles` (display name and a six-character
friend code), `saves` (the SaveSerializer document unchanged, in a `jsonb` column, with its save
version, a revision counter and the writing device beside it), `team_snapshots` (the resolved
five-hero line a friend duels) and `friendships`. The Supabase C# SDK was considered and not
taken: it is a NuGet package that would have to be vendored along with Newtonsoft, Postgrest-csharp
and a websocket stack, and then proven against IL2CPP managed stripping on a device, because those
libraries serialise by reflection. What the game actually needs is six auth endpoints and
PostgREST, which is ordinary HTTP with two headers against a JSON reader the project already has.
`SupabaseClient` records the reasoning and names the one thing that would reopen it - realtime
subscriptions, which are the only shape this decision makes awkward.

**Every table is protected twice, and the two locks answer different questions.** Row Level
Security decides which *rows* a signed-in user may touch; grants decide which *verbs and columns* a
role may use at all. Where a rule can be a missing privilege rather than a policy, it is one:
`friend_code` carries no UPDATE grant, so no client statement can rewrite a friend code;
`saves` grants SELECT only, so every write goes through `push_save` and the revision check cannot
be gone around; `friendships` grants UPDATE on `status` alone, so accepting a request cannot also
rewrite who the request is between.

**Concurrency is compare-and-swap, in the database.** The caller sends the revision it believes is
stored, the update lands only where that is still true, and the *new* revision is computed inside
`push_save` rather than sent - so a client cannot skip, reuse or wind back a revision, because it
never names one. A refusal comes back as a plain HTTP 409 through PostgREST's PT-prefixed SQLSTATE
convention, so the client branches on a status rather than parsing a message.

**Accounts are anonymous first.** The first launch with a network creates an anonymous user
silently and the player never sees a login wall; an email can be attached later and keeps the same
`auth.users` id, so nothing the player owns has to migrate when they convert. Anonymous users hold
the `authenticated` role, so every policy applies to them unchanged. Signing out is *refused by the
service* while an account is anonymous, not merely warned about in UI - an anonymous account is
reachable only through the refresh token on that device, and discarding it destroys the player's
access to their own save with nothing that can recover it. The Account screen dims the button and
says why; `AccountService.SignOut` is what makes it true.

**The conflict rule, in two sentences.** Nothing is ever silently overwritten: every case where
both sides hold work the other does not ends by asking the player, with both saves described -
there is no timestamp tie-break, no biggest-save-wins and no merge, because all three are ways of
picking a loser without telling anybody. And a save from a newer build is refused rather than read,
which is the same refusal `SaveSerializer.Deserialize` already makes, moved one step earlier so it
happens before the document is parsed - which is why `save_version` is its own column rather than a
field inside the blob. The load-bearing input is not a clock but a *base revision*: the cloud
revision this device last agreed with, kept in device-local state rather than in the save, because
a save copied to a second phone must not arrive claiming to have already synced.

**`ConflictChooser` is the one screen that asks it, and it is its own overlay rather than a
`ModalPopup` with a longer body.** A paragraph cannot put two saves beside each other, and a player
choosing between "level 24, 31 stages, 11 heroes" and "level 24, 33 stages, 11 heroes" needs the
two columns aligned or they are remembering rather than comparing. It has no default, no button
styled as the safe one, no dismiss and no merge - each of those would be a way of answering the
question without a person.

**`CloudCoordinator` owns WHEN, and the three services own HOW.** It is the only object in the
project that holds both a `GameApp` and a service: sign in at boot, sync on sign-in and on
pause and quit and on Sync Now, publish the line, and ask the player when two saves disagree.
Nothing blocks on it and nothing waits on it. A sync cut off at pause costs one sync and nothing
else, by construction rather than by luck - the disk already holds the save, an upload that never
lands leaves the cloud as it was, and the base revision only moves once the server has answered.

**The published team line has exactly one hook: the local save.** Every action that can change what
a friend sees - levelling, gear, relics, talents, the team itself - already ends in a
`GameApp.SaveNow`, because that is how this project has recorded "something the player owns moved"
since before there was a cloud. So hooking the save catches all of them, cannot be forgotten by a
new screen, and cannot fire for a change that was not saved. It rebuilds the snapshot and compares
it against the last published one, so claiming idle income touches no network.

**Offline first is unchanged, and a build with no config has no cloud object at all.**
`GameApp.Cloud` is null when `Assets/Resources/Config/supabase.json` is absent or unfilled, every
caller checks for it, and the offline case is therefore the ABSENCE of the online code rather than
a path through it. Nothing in the cloud path sits on the path of a battle, a summon or a level-up.

**A duel needs no server logic, and that is measured rather than assumed.** The combat engine is a
pure function of its request, so a friend's line fetched from `team_snapshots` and rebuilt into a
`BattleLoadout` resolves the same fight on either device. The harness proves it the only way worth
proving: a line published to the snapshot column and read back fights the same fight, *event for
event*, as the same line built locally - and moving one hero's level by one changes the record, so
the comparison is capable of failing. The duel is a fifth discriminator on the battle screen and
the only one that costs nothing and pays nothing: no Brand, no Valor, no standing, no attempt, no
write to the save. It is checked BEFORE the Proving branch, so it can never reach that spend point.
It shows its seed, because the seed plus the two lines IS the fight.

**Talents now reach the far side of a fight, which closes the one thing the snapshot recorded and
could not pass on.** `LoadoutUnit` had no talent field, so a Proving ghost of your own team fought
without the talents you had picked for it and a friend's line fought without theirs - the fight on
offer was not the line it named. `LoadoutUnit.SelectedTalent` carries the selection and
`CombatSimulation` resolves it on the opponent side with the same three lines it already ran on the
player's. Generated Proving rosters stay at no talent: there is no player behind one to have picked
anything. **Save version 14** records the selection on a pending opponent; a version 13 opponent has
no key, reads as 0, and 0 is exactly what it fought with, so the default is the whole migration.

**Where the code lives is itself a decision.** Everything that *decides* anything is in
`Assets/Scripts/Core/Cloud`, engine-free - the conflict rule, the friend code alphabet, the
snapshot builder and codec, the cloud row shape - so the harness exercises all of it on every
build. Everything that *talks* is in `Assets/Scripts/Game/Cloud`, where `UnityWebRequest` lives. A
rule that decides whether a player loses a week of progress has to be measured by something that
runs every time, not demonstrated once against a live database.

**Found and fixed on the way, a pre-existing save bug.** `SaveSerializer.Deserialize` read a hero's
uid with `AllocateUid()` as the *default argument* to `GetString`. C# evaluates that argument
before the call that may not use it, so the allocator ran for every hero on every load and
`NextHeroUid` grew by the size of the roster each time. Nothing broke visibly - uids only ever
skipped forward, so no hero was confused with another - which is why it survived. It matters now
because a cloud save compares documents across devices, and a save that changes every time it is
read is a save two devices can never agree about. The round-trip check that caught it is permanent.

**Three instruments, and none substitutes for another.** The harness proves the *client* cannot
lose a save: the conflict decision for every case, the save round trip through the cloud row shape,
the friend code alphabet, the duel fingerprint, and the talent now travelling into the loadout the
simulation consumes. `Tools/supabase-rules-test.py` proves the *server* cannot be talked into
handing one over - it creates two throwaway anonymous users against the real project and checks
each rule with the game client out of the way entirely, reporting **42 ok, 0 FAILED**.
`Tools/accounts-live-drive.py` is the third and it proves neither: it is a second real player on
the real project - create an account, publish a line, send a friend request, push a save from off
the device - so the whole client can be watched doing the whole thing against real data, which is
the only way the screens and the conflict chooser can be seen at all.

**The harness is unchanged apart from the sections it gained: 36 failures before and after**, all
150 hero-sweep fingerprints and all 450 talent-sweep fingerprints still matching their committed
baselines, and all 24 stages still fingerprinting stably across sampled seeds. The sweeps could not
move: a stage never carries a loadout, so the new opponent-talent branch is unreachable from one.

**What is not built**: a badge on the Hub's Friends button counting pending requests, and any way
to see a friend's line without opening their screen. Both are additions rather than gaps.
`ShotOnDemand` is new beside `PlayModeScreenshot` and exists because the account screens cannot be
reached by a schedule - a signed-in Account screen needs a live account, a pending friend request
needs a second one, and the conflict chooser needs a third device to have written in between; all
of it is lost the moment Play mode restarts, which is how `PlayModeScreenshot` begins.

### The clip data audit

Every sprite delivery was read straight out of its zip and compared, per clip, against the tracked
sidecar the runtime loads (`Tools/clip_audit.py` reproduces it). **204 sprite entries across all 31
deliveries carry `fps: 30`, and not one carries an `animation`/`sections` object**, which is the
only place the delivery format puts per-section fps. There is no per-clip fps, impact frame or foot
fraction in any delivery, so the loader is not dropping anything and nothing was changed.

What the deliveries do not carry, the project derives or chooses, and **that is where the real
inconsistency is**: 26 heroes have per-clip `impactFraction` values ranging 0.028–0.986 and no
`playbackSpeed` at all, while the 36 clips belonging to the five most recently wired heroes (Kael,
Kiva, Seraphine, Hale, Marrow) carry a hardcoded `impactFraction 0.5` and `playbackSpeed 1.30`
written by `Tools/rewire_sprites.py`. That is why Kael reads the same on every clip. It is a
presentation decision rather than a defect, so it was reported rather than retuned. The only other
differences found were two clips whose `end` frame is 69 against the delivery's 71 (Kael's skill,
Kiva's basic), which is the importer's trailing-transparent-frame trim doing its job.

### Next

1. **The retune: RUN, on branch `balance/retune`.** All 24 stages are inside their CEIL bands and
   the band check is green; the table and every judgement call are in task 13's entry. The
   judgement this item used to say was owed WAS taken rather than discovered: the pass ran against
   a partly-stubbed bench, because two of the yardstick's five bodies (`adric_the_blank_map`,
   3-star, and `maera_the_tidewatcher`, 4-star) are still placeholder kits. **What remains is the
   re-pass after item 2.** Authoring the 64 lower-star kits strengthens those two bodies and will
   shift the whole curve upward, so the bands will need re-measuring then. The pinned line's
   composition is recorded in task 13 precisely so that re-pass can be measured against this one;
   do not change it.
2. **The 64 placeholder kits**: 26 four-star, 18 three-star, 12 two-star, 8 one-star. Designs are
   written and waiting in `import/Heroes.json`. Four- and three-star entries carry full skill
   descriptions; two- and one-star entries carry empty active descriptions, which is the star
   contract rather than missing work. This is also what closes `validate_heroes.py`'s 57 findings,
   every one of which is a placeholder missing the passives or talents its star shape requires.

### Instrument limits, load-bearing and not visible in the checks

The harness is strong where it measures and silent where it does not. These two silences are
worth more than most of the green lines, because a green run does not distinguish "this works"
from "this was never run".

- **Talents are measured now, and measuring them found ten broken ones.** This limit is closed
  and the entry is kept because what closing it turned up is the point. `SelectedTalent` still
  defaults to 0, so the 150 hero-sweep lines and the 72 stage fingerprints remain measurements of
  kits with **no talent selected** - but a second sweep beside them runs all 90 talents at five
  seeds each and pins 450 fingerprints in `talent-sweep-baseline.txt`, comparing each against the
  same hero at the same seed with nothing picked. **59 of the 90 change the fight. The other 31
  split three ways:** three are authored as an id and a name with no rule in them at all; seven
  carry an override or append naming an effect index that does not exist, which
  `ApplyTalentOverrides` silently drops; and 25 are wired correctly but wait on a gate the sweep
  arena never opens - a kill, a mark, `OnLedgerCapped` - and are named in the report with what
  each waits on. **Two residual limits stand.** An override naming a wrong but IN-RANGE effect
  index still lands somewhere and is invisible at authoring time, though the baseline now pins it
  against later drift. And the stage fingerprints still field no talents, so the campaign is still
  measured without them.
- **The source sprite material exists on one machine and is outside version control.**
  `D:\Emberfall\import\sprites` is **4.9 GB across 26 per-hero zips**, sibling to the repo rather
  than inside it — the repo's own `import/` holds only the tracked `Heroes.json`. The *processed*
  output is tracked (794 files under `Assets/Resources/Sprites/Units`), so the game builds from a
  fresh clone, but **the material that produced it does not survive this disk.** Coverage is also
  uneven: the 26 zips cover 25 of the 30 authored 5-stars, and Hale, Kael, Kiva, Marrow and
  Seraphine have no zip there at all — `.gitignore` records that Kael's set exists only on the
  `feat/sprite-sheet-player` branch. `/Assets/_Incoming/` is ignored for a stated and still-valid
  reason (committing raw sheets doubles history permanently and git cannot forget a blob later),
  so the answer is not "commit them" — it is that a deliberate off-repo backup does not currently
  exist and one disk failure is the whole of the risk.

### Placeholder-period notes (until abilities are authored)

- **`validate_heroes.py` is red on 57 findings, all of them star-shape.** Every hero still on a
  placeholder is missing passives and/or talents the star contract requires. This is the expected
  state while abilities are placeholders and closes as real kits are authored: it was 86 before
  any kit was written and 70 before this pass. Every authored hero now reads OK, including the
  seven the validator could not previously see at all.
- **Twelve 2-star heroes carry neither an active nor a passive.** The star contract says 2-star
  heroes should have passive1; placeholder bodies have no passive at all. These twelve are a
  subset of the findings above.
- **Two heroes carry weapon `"spellbook"` which is not in `UnitRig.BuildWeapon`'s switch.**
  `AttacksAtRange` recognises spellbook for range detection, but `BuildWeapon` does not build a
  visual for it — they fall through to the default. Either add a spellbook case to `BuildWeapon`
  or remap them to `staff` in the content.
- **OnKill, Dispel and Resolve** are proven synthetically. Shipped content does not reach them
  (no hero authors OnKill, no hero applies a beneficial status, no hero uses GainResolve). Each
  harness section prints a `[note]` for the gap. The checks resume against shipped content when
  abilities land.
- **Resolve counter independence** (two carriers on one line, each starting at stack 1) was
  covered by CheckEmberHeroKits, now deleted. The synthetic Resolve arena proves the mechanic
  for one carrier; independence resumes when authored kits put two carriers on the same line.
- **CheckEmberHeroKits is deleted.** Its five named subjects were the old Ember kits. The
  equivalent for 94 heroes is a different check written after abilities are authored.

**Open items, recorded so they are not rediscovered:**

- **25 heroes have animated sprites; Nereia does not.** The sprite delivery covered 24 non-Ember
  5-stars plus Celen (4-star Tide). `nereia_the_field_medic` (5-star Tide Mender) was not in the
  delivery and remains procedural. She is in the prologue squad, so the prologue's step-1 battle
  shows a procedural body alongside four sprite-based allies. Pinoy: Nereia needs a sprite
  delivery or a placeholder sheet before the prologue can ship.
- **All 25 sprite heroes need `spriteBodyFraction`, `spriteFootFraction` and `spriteMirror`
  hand-measured.** They currently share Aeron's placeholder values (0.53 / 0.23 / true), which
  means every hero whose proportions or facing differ from Aeron will float, sink, or face
  backward. Per-clip `impactFraction` is also unset (defaulting to 0.5). This is a separate
  art-measurement pass, not a code task.
- **Rheia has no skill clip.** Her delivery included `idle2` where `skill` should be. The game
  requests `"skill"` for active abilities — Rheia's active will play with no animation (silent
  no-op, idle continues) until a replacement clip is delivered.
- Six orphaned sprite PNGs remain under `Assets/Resources/Sprites/Units` for the deleted heroes,
  referenced by nothing now that their `visual.sprite` entries are gone.
- The pinned five-body line spans five aspects (Ember, Gale, Tide, Lumen, Ember) and five roles
  (Bulwark, Vanguard, Mender, Breaker, Stalker). Its FLOOR/CEIL/BLOCK numbers are a real
  measurement now, unlike the all-Ember line it replaced.

- **Shipped: `HeroRole` widened from seven members to ten.** The taxonomy the incoming 94-hero
  roster is authored against, in five pairs: Bulwark/Vanguard, Binder/Breaker,
  Warden/Mender, Marksman/Tinkerer, Striker/Stalker. Verified against the roster itself, which
  uses exactly those ten and no others (Bulwark 14, Vanguard 14, Mender 13, Tinkerer 13,
  Marksman 12, Breaker 9, Stalker 6, Striker 5, Binder 5, Warden 3).
  - **`Ranger` was removed, not deprecated in place**, which is the one deviation from the
    append-only rule every other enum here follows. Two things make it safe and both are now
    asserted rather than argued: it was the LAST member, so nothing declared before it renumbers,
    and **a role reaches no persisted record at all** - it is absent from the save format and from
    every battle event, living only on `HeroDef`, `CombatUnit` and the per-battle `UnitSnapshot`,
    each rebuilt from content on load. `CheckHeroRoleOrdinals` pins the six surviving ordinals,
    pins the four new ones at 6-9, and serialises a real profile to confirm no role appears in it.
    The day a role does get written to a save, that check fails and reusing ordinal 6 has to be
    answered properly.
  - **Two of the five heroes were re-roled.** Kael Breaker -> **Vanguard**: he is the fattest body
    left (1850 HP, the highest Defense of the five) and his only passive is a BattleStart self
    DefenseUp, which is a durability passive rather than a damage one; his HP-to-Attack ratio of
    11.2 sits on the roster's Vanguard band (11.7) rather than its Breaker band (9.3), and calling
    him Breaker alongside Seraphine was the one duplicated role among five heroes. Orren Ranger ->
    **Marksman**, because Ranger no longer exists and the roster's Marksman exemplar carries a bow
    and leads with a mark, which is Orren exactly. Seraphine stays **Breaker** (area damage plus
    Burn on both basic and active), Marrow stays **Mender** (the only healer in the game), Veska
    stays **Striker** (highest Attack, lowest HP, hook blades, an OnKill trigger).
  - **One consumer assumed exactly seven, and it was prose, not code.** `FirstRun.ShowRoles` said
    the starting squad "does NOT cover all seven roles" and its on-screen card read "Five heroes,
    four jobs"; both were corrected, and with Kael on Vanguard the squad now fills five distinct
    roles. Everything else was already shape-agnostic: `UITheme.RoleName` and `CombatLogger`
    stringify, `CheckContent` iterates `Enum.GetValues`, and nothing anywhere indexes an array by
    role ordinal. `UITheme.RoleColor` was a switch over six of the seven - Ranger fell through to
    grey - and now names all ten in paired hues, with the fallthrough kept but unreachable.
  - **A new guard, because the failure mode here is silence.** `EnumUtil.Parse` falls back to
    `Striker` rather than throwing, so a roster authoring a role this enum does not know loads
    clean and is wrong. The check reads the `role` strings straight out of `heroes.json` and
    asserts each round-trips through the enum. **It shipped broken once and the fix is part of
    this branch:** the first version paired each role with the nearest preceding `"id"`, which
    after the first hero is an ABILITY id, so it resolved no `HeroDef`, compared nothing and
    passed. A guard against a silent fallback that can itself go quiet is worth nothing, so the
    scan now asserts it read every hero before it reports a verdict.
  - **Harness: still the same three reds, and the first is now wider by design.** Role coverage
    reports 5 of 10 empty (Bulwark, Warden, Stalker, Binder, Tinkerer) where it reported 3 of 7.
    It was not weakened and must not be: the two new empties are roles the taxonomy added that no
    current hero fills, which is the same gap the import closes. Summon pity and the CEIL band are
    unchanged.
- **Shipped: tier-five ability mechanics.** The six mechanics the read-only pass scoped,
  and nothing else. All six are a no-op against shipped content: **0 of 678 fingerprints move**,
  and the harness report is a strict superset with no existing line changed. 35 new checks,
  six standing guards, ordinal pins extended to five enums.
  - **Turn progress is a DERIVED POSITION, not a gauge, and that was the decision worth making.**
    `Sim.TurnProgressOf` reads a unit's place in the round's live order: the unit about to act is
    1, the one at the back of the remaining tail is 0, and a unit that has already acted is 0
    because its next turn is a round away. **An ATB gauge was rejected**, and the cost of rejecting
    it is stated rather than hidden: a gauge is a per-unit float filling with Speed, which turns
    the round from a sort walked once into a scheduler, moves every existing fingerprint, and
    invalidates the 24-stage balance table outright. That is a larger change than all six
    mechanics together. **What the derivation costs instead:** progress is quantised to the turns
    left, so with four still to act the only readable values are 1, 0.75, 0.5, 0.25 and 0, and
    51% is indistinguishable from 74%. "Above 50% turn progress" becomes "in the front half of
    what is left", which is what the two abilities asking for it want.
  - **Turn Debt is a status the engine reads**, like Burn and Regen, not a passive. `StatusKind.
    TurnDebt` carries the debt in `Stored` and the exchange rate in `Magnitude`; the debtor pays
    Energy at its own turn start and the entry clears. It has to be an engine rule because the
    repayment happens on the DEBTOR, an enemy that knows nothing about the hero who pushed it.
    `EffectDef.ShiftBanksAs` is what makes "delays by 12%, applies Turn Debt equal to the progress
    removed" one effect: the debt is the REALISED shift after the ceil and both clamps, not the
    authored fraction, because an effect that asked for 12% on a two-unit tail moved one place and
    took 50%.
  - **The round ordinal is a counter on the STATUS, not on the passive.** `PassiveLimit.
    OncePerRound` already answers "this passive fires once a round" and is the wrong instrument:
    the thing being counted happens to a status's carrier, and the status can move, expire or be
    dispelled mid-round. `StatusInstance.UsesThisRound` counts up and resets in `BeginRound`,
    against `EffectDef.UsesPerRound`; `EffectCondition.StatusUseAvailable` reads it and SPENDS it,
    because a condition that is true every time it is asked is not an ordinal.
  - **Concealment reuses `StatusKind.Stealth`**, declared inert in an earlier pass, so it costs no
    ordinal and no save byte. A Concealed unit is skipped by every single-target pick and by the
    Taunt anchor, and is NOT skipped by `AllEnemies` - which is what "cannot be targeted directly"
    says and what keeps concealment from being immunity. **The last living body is never
    concealed:** a side nobody can hit produces a battle that runs to maxRounds and reports a
    defeat no decision caused, so the exclusion is dropped when it would empty a side.
  - **Per-target limits gate where an effect LANDS.** `PassiveDef.PerTargetLimit` with
    `PerTargetPerRound` for the window. It could not be folded into `PassiveLimit` because that is
    answered from the owner's clock before a passive fires, and this needs the target's identity,
    which does not exist until targeting has run. A passive whose budget is spent against one body
    still resolves normally against another, which is the shape all four descriptions have.
    **Caldus's identity condition was already expressible** and is not part of this: `HasMyMark`
    on a `LastAttacker` target is "whenever the Declared Target attacks me".
  - **The non-numeric ledger is four TYPED fields, not four conventions on one float.** `Stored`
    can say "247 damage" and cannot say "the buff was AttackUp", "the last action was an Active",
    "the ally was a Mender" or "the lowest this ever went was 38%". `EffectKind.RecordFact` plus
    `RecordKind` writes them; four conditions read them back. `StoredStatusMatches` compares the
    record against what the subject holds NOW rather than against a constant - a constant would be
    a condition whose answer the author already knew, and would make the record decorative.
    Everything recorded travels through `MoveStatus`, because a record that forgets what it
    recorded when it changes carrier is not a record.
  - **Mark-jump-on-death cost what the read-only pass said it would, and the shortcut it offered
    does not exist.** The suggestion was that a non-death trigger might serve five of the six.
    **It serves one.** Only Rovan's says "when Covered expires OR its bearer is defeated"; the
    other five say defeated and nothing else. So the death path was built. What it took: the
    `Statuses.Clear()` moved after a new dispatch point, two broadcast triggers
    (`OnEnemyDefeated`, `OnAllyDefeated` - split because four abilities watch an enemy die and one
    watches an ally), `TargetMode.DefeatedUnit` and `ConditionSubject.Defeated` to name the corpse,
    a re-entrancy guard so a death inside a death does not overwrite the corpse being dispatched,
    and the one Alive gate in the engine that a corpse may pass - `MoveDebuffs`/`MoveBuffs`, since
    taking a status off a dead unit is the entire point. `OnKill` could not serve any of them: it
    reaches the killer, and the mark's owner is usually not the unit that landed the blow.
  - **Measured expressibility: 277 of 374 before, 353 after (74.1% to 94.4%).** Re-derived against
    this branch rather than carried over. The 21 that remain are 17 the read-only pass put out of
    scope as description changes at import time - adjacency, accuracy, guaranteed crit, buff
    suppression, interrupt, cross-unit stat comparison and Edrin's four marks - and **4 genuinely
    blocked**: intercepting a would-be event before it resolves (2, Oris and Aeron), and extending
    a live status's duration (2, Demos and Celen). Counterattack is not among them:
    `OnDamaged` plus `TargetMode.LastAttacker` is a counterattack today.
  - **Note on the earlier estimate.** The read-only pass reported 287 expressible and an 87-ability
    gap. Re-measuring with the same method against this branch gives 277 and 97. The difference is
    tighter matching on the round-ordinal and record families, not work that went missing; the
    earlier number was the estimate, this one is the measurement.
- **Shipped: the first half of the roster swap.** Six placeholder heroes are deleted from
  `heroes.json` - `orrin_kaal`, `kalyx_emberwright`, `wren_ilyra`,
  `ryn_solvarr`, `maeve_corrin`, `nyx_serrow`. Five remain: Kael, Seraphine, Marrow, Veska, Orren.
  A 94-hero roster replaces the six; nothing here is retuned for the gap in between.
  - **Three starters, one per role: Kael (Breaker), Marrow (Mender), Veska (Striker).** All three
    original starters were deleted, so a fresh account had none. Marrow is not optional - he is the
    only healer in the game now, a new account has to be able to win stage 1, and the economy pass
    measures healing by fielding him twice. Kael is the fattest body left (1850 HP and a BattleStart
    DefenseUp) and is the nearest thing to a front line; Veska is the single-target finisher.
    Seraphine duplicates Kael's role and Orren duplicates Veska's shape, so neither adds coverage.
  - **What named a deleted hero, and what happened to each.** The pinned five-body line (both curve
    instruments, now one shared `PinnedLine`), the three `startingHero` flags, the economy pass's
    healer clone, `CheckDispel`'s two heroes, `CheckOnKillPassive`'s Ryn, the Effect Hit block's
    Nyx, the version-1 save fixture's three `defId`s, the hero-count assertion, and five prose
    references in `UnitRig`, `MainMenuScreen`, `SummonScreen`, `make_portraits.py` and
    DESIGN-HERO-GENERATOR. No check was deleted.
  - **Two checks could not survive as written, and say so rather than being re-pointed at a
    stand-in.** The Effect Hit block asserted that Nyx held the roster's highest Effect Hit, so her
    mark landing was a stat rather than an unfilled field; the five heroes left have no specialist
    at all (highest hero value 0.15, below four enemies), and "somebody is highest" is true of any
    list, so it is now a loud `[note]` instead of a passing assertion. Known trap 4 - an implicit
    1.0 chance evaluating to 0.99999994 when Effect Hit equals Effect Resist - was written about
    Nyx's Hollowing because it was the only harmful status in the game authored that way. It is
    restated against content rather than a name, and reports that it currently has **no subject**:
    every harmful `ApplyStatus` left carries an explicit chance below 1.0. It starts checking again
    by itself the moment the roster authors a certain harmful status.
  - **Three checks were widened, and two engine-independent flaws fell out of that.** `CheckDispel`,
    `CheckProvokeTargeting` and `CheckStatusExpiry` were all pinned to stage 1 and to a hero that no
    longer exists, and all three now sweep stages until they find their subject. Provoke also became
    side-agnostic - `FindTargetAnchor` answers for whichever side holds the Taunt, and the Stone
    Warden is the only Taunt left in the game - and moving it to the enemy side exposed two bugs in
    the CHECK that had been unreachable while it watched a player tank who rarely died: it never
    dropped a dead taunter from its active list, and it read an ability's target set as a contiguous
    run of `Damage` events, so any multi-target ability whose first victim died read as
    single-target and was graded a violation. It grades per turn now. Neither was an engine bug.
  - **Harness state: three red, and only one of them is a test artefact.** The CEIL band check is
    inherited from the aspect removal and was not retuned alongside. The other two are genuine
    content gaps, left failing deliberately: **three combat roles - Bulwark, Warden, Stalker - now
    have no hero at all**, and **summon pity cannot be satisfied**, because it guarantees three
    distinct unowned heroes and a fresh profile leaves two. Both are arithmetic consequences of a
    five-hero roster and both close when the import lands. Weakening either would hide the thing
    the import most has to fix. These are the three reds listed at the top of this section.
  - **The balance numbers are stale on purpose and the yardstick is worse than it was.** The pinned
    line is now Veska, Seraphine, Orren, Kael and Marrow - **all five Ember**, because the roster is.
    A six-aspect game measured by a line that can be neither at an advantage nor at a disadvantage
    against anything is measuring with an axis missing, and `PinnedLine`'s own comment says so at
    length. Against the line the aspect removal was measured on, 17 of 24 stages read easier, 2
    harder, 5 unchanged; 4 of the 19 non-pinned rows sit inside their band, against 5 before; 2-1 now blocks
    at battle 119 where nothing blocked on that line. **None of it is a statement about the game.**
    The table task 13 was tuned against was measured on a Stalker, a Striker, a Breaker, a Bulwark
    and a Warden across five aspects, and all five of those heroes are now deleted, so the
    continuity the pin existed to protect is already broken. Retuning against a mono-aspect
    five-hero roster would bake that in.
  - **Orphaned art, reported and not deleted.** Six single-image sprites remain in
    `Assets/Resources/Sprites/Units` for the deleted heroes, referenced by nothing now that their
    `visual.sprite` entries are gone. All five remaining heroes have full sheets and portraits.
    `Tools/HeroValidator/fixtures/regression-batch-1.json` still carries a synthetic hero with
    Orrin's id; it is self-contained and reads nothing from `heroes.json`, so it still passes.
- **Shipped: the six engine-owned aspect rules are gone.** **NOT a no-op, and by far the largest
  behavioural change of the whole sequence.** They are deleted. An Aspect is now the damage chart,
  armor attunement and flavour, and nothing else.
  - **What came out.** Ember's Burn stacking (a status now refreshes for every source alike);
    Tide's energy redirect on overflow (overflow is discarded again); Verdant's overheal banking
    as Regen; Gale's turn re-entry on kill AND its intra-round Slow shift; Umbra's uncleansable
    statuses AND the mark jumping to the highest-Attack survivor on death; Lumen's targeting
    anchor. Seven private methods went with them - `TryGaleReentry`, `TryGaleSlowShift`,
    `CollectUmbraMarks`, `TryUmbraSpread`, `FindMarkHeir`, `IsUmbraSourced`,
    `FurthestFromCasting` - along with `AddEnergy`'s redirect body, the `_inRedirect` guard and
    `VerdantBankRounds`.
  - **Dead config removed, and it is removed rather than left inert:** `emberBurnStackCap` and
    `galeExtraTurnsPerRound` are gone from `balance.json` and from `BalanceConfig`.
    `CombatUnit.ExtraTurnsThisRound` went too - nothing could write it once re-entry was gone.
  - **What stayed, deliberately.** `FindTargetAnchor` still exists and still answers for a side;
    only the Lumen clause came out, so **Taunt and Provoked behave exactly as they did**.
    `MoveStatus` stayed - Umbra's death-jump wrote it, but `MoveDebuffs` and `MoveBuffs` are its
    callers now. `AddStack` stayed; `GainResolve` is its only caller. `BattleEventType.ExtraTurn`
    and `TargetAnchored` stay in the enum with their ordinals: they are in the permanent record of
    every battle resolved before this, and deleting a member renumbers every type after it.
    Neither is emitted any more, and both say so in their own doc comment.
  - **18 harness functions deleted, 76 assertions with them** - not commented out. `CheckOnKillPassive`
    survived the deletion of its caller and is called from `Main` now: Ryn's OnKill wiring is a
    property of the passive, not of Gale. `CheckAnchorStillOverridesNewModes` was rewritten to
    vary a Taunt instead of an aspect, and its arena's `lumenAnchor` flag became `tauntAnchor`.
  - **The standing guard that replaces them is two-part, because neither half is sufficient.**
    *Aspect-swap invariance*: one arena is built six times, once per aspect, with every unit on
    both sides carrying that one aspect. `AspectChart.Multiplier(X, X)` is 1.0 - asserted, not
    assumed - so the chart cancels and all six fights must be byte-identical. Any rule keyed on a
    unit's aspect shows up as a run that diverges, and the failure names which aspect. The arena
    is built to REACH each removed rule's trigger, and each one is asserted reached rather than
    assumed: two Burns from two sources on one body, a heal that lands short of what was authored,
    granted energy hitting the cap, a Slow on a unit that has not acted, a Cleanse stripping a
    harmful status, a unit dying while carrying one, and no Taunt anywhere on the field.
    *Source scan*: the engine's own text is read, and every mention of the `Aspect` type in
    `CombatSimulation.cs` and `CombatUnit.cs` must be one of a fixed, named list - the chart
    lookup, the multiply, the plumbing that carries that one float into the event, and three
    assignments in `CombatUnit`. The scan exists because invariance cannot see a rule keyed on the
    RELATIONSHIP between two aspects ("if mine equals my target's"), which a single-aspect field
    satisfies identically in all six runs. It is deliberately brittle: it matches whole trimmed
    lines, so reformatting an allowed line brings a human here to re-approve it. It degrades to a
    `[note]` when the source is not found next to the binary; invariance does not degrade.
  - **Measured cost, and it is severe. 675 of 714 fingerprints move** (94.5%): every one of the
    648 campaign fingerprints, and 27 of the 66 solo-hero ones. 21 battles flip outcome, all of
    them win-to-loss. On the geared curve, **19 of 24 stages get harder, none gets easier, and two
    now BLOCK** - 1-12 at battle 41 and 2-5 at battle 46 - which violates the standing "no stage
    may BLOCK" requirement. The five unchanged rows are 1-1 to 1-5, which are over-geared enough to
    sit at 100% either way. Chapter 1 CEILs fall from a 64.5-90% band to 0-49%; 2-2 goes 89% to 3%,
    2-5 goes 90.5% to 0%; the smallest move is 2-7 at -2.5 points. Eleven stages now open below a
    90% FLOOR, against zero before. **That change committed the
    harness red on exactly one check** - the CEIL band - and the retune was deliberately NOT
    landed with it, so the cost is legible as one number rather than smeared across a tuning
    pass. It is still the only red of its kind; the other 34 on `main` today are dormancy
    tripwires that authored content has since adopted. See **Now / Next**.
  - **The Lumen anchor is the bulk of it**, and that was visible before the change: across the 144
    battles of shipped content it fired 1177 times and put 36.2% of all damage onto a Lumen body.
    Removing it stops routing single-target enemy damage onto Orrin, the line's only tank, and
    chapter 1 was tuned with that routing in place. Verdant's banking (115), Ember's stacking (58),
    Gale's re-entry (54), Tide's hand-off (27) and Umbra's jump (5) are real but small beside it.
    Gale's intra-round Slow shift fired **0** times in shipped content and was already unreachable.
  - **One content consequence to own:** Kalyx Emberwright's identity was the Ember stacking rule -
    DESIGN-ASPECTS 3 cut his passive and left the aspect to carry him. He now has nothing on his
    sheet but numbers and targeting. Giving him a passive is content work this change did not do,
    and he has since been deleted with the rest of the placeholder roster, so it is moot.
- **Shipped: named marks, trigger limits, a stored ledger and own-outcome triggers.** Third-tier
  inventory work, all of it a no-op against the content that existed when it landed.
  - **Named marks: one kind, told apart by who applied it.** `StatusKind.Mark` and `MarkAlt` are
    inert, and "my mark" is the kind plus `StatusInstance.SourceId`, which every status entry
    already carries. **`StatusKind.Stealth` was NOT used and no MarkA..MarkH bank was added:**
    Stealth gives exactly one anonymous mark, and 48 abilities across 36 heroes need marks that
    must not collide, with any 5 of 94 heroes able to stand on one team. A fixed slot pool would
    need ~94 members and a global assignment nobody could keep unique; source identity is already
    unique per hero and costs nothing. `TargetMode.EnemyWithMyMark` and the `HasMyMark` /
    `LacksMyMark` conditions are the targeting half. The cost, stated plainly: every mark renders
    as "Mark" on a status bar, because a StatusKind has no per-instance display name. That is a UI
    problem for the day a screen wants to print "Quarry".
  - **Trigger limits: `PassiveLimit` layered on `OncePerBattle`, not replacing it.** Unlimited,
    OncePerBattle, OncePerRound, EveryNRounds, with the bool keeping its trigger-dependent default
    and still being checked first. **Deferred: "once per target"** - it reads like a sibling of
    these but is not one. These are answered when a passive FIRES, from the owner's own clock; a
    per-target limit is answered when an effect LANDS and needs the target's identity carried into
    the check. It is a limit on an effect, not on a trigger.
  - **The ledger lives on the status, not on the unit.** `StatusKind.Ledger` banks its Magnitude
    fraction of every hit its holder takes, into `StatusInstance.Stored`, capped by `StoredCap`,
    accrued at the single damage funnel. `EffectKind.LedgerRelease` pays it out through that same
    funnel and zeroes it; `EffectCondition.LedgerAtLeast` thresholds on it. On the status because
    that is what the descriptions describe - a Footnote, a Watcher's Ledger and a Scar Record are
    all a mark that happens to be counting, and they expire, move and get dispelled exactly as any
    status does. A parallel per-unit store would need its own lifetime rules kept in step by hand.
  - **Stacking counters: `PerStack` widened, not replaced.** `PerStackStatus` picks which counter
    and `PerStackOn` picks whose. Caster keeps the snapshot-once-per-effect behaviour PerStack
    always had; Target cannot and is read per target, which is a real difference in meaning and why
    Caster stays the default. Threshold payoffs were already reachable through
    `StatusStacksAtLeast`, which the conditionals work below had already added.
  - **Own-outcome triggers:** `OnHealApplied`, `OnStatusRemoved` and `OnStatusExpired`, all firing
    on the actor. The heal trigger is skipped for a Regen tick, so a heal-over-time does not
    re-raise its caster's trigger every round; the expiry trigger fires only for a genuine duration
    expiry, since a cleanse, a dispel, an absorbed ward and a death are each a different thing
    happening on their own path.
  - **Expire hooks: the expiry half only.** `OnStatusExpired` is built. The "or breaks" half of
    those 33 abilities waits on the Shield decision below, because a break hook on a pool that
    outlives its own status would fire while the ward is still absorbing.
  - **No existing battle moved:** the same 714-fingerprint sweep, byte-identical to the merge base,
    and the whole harness report a strict superset with no existing line changed. 36 new checks,
    seven standing guards, and the ordinal pins extended again. No new `BattleEventType`.
- **Shipped: action history, ally triggers, forced targeting, charges and target-HP scaling.**
  Fourth-tier inventory work, all of it a no-op against the content that existed when it landed.
  It was built deliberately clear of the Shield fix below, which is a balance change whose harness
  was red by design and which no-op work must not inherit; both are on `main` now.
  - **Action history costs the save nothing.** A `CombatUnit` is built fresh from a `HeroDef` and a
    `HeroInstance` at the start of every fight, and the save stores the instance - uid, defId,
    level, copies, relic, armor, selected talent - and nothing about how a battle went. So the new
    per-unit state (`PreviousTargetId`, `ActedThisRound`, `LastTurnRound`, `LastDamagedRound`,
    the two action-kind flags, `ActionsTaken`, and a per-round `DamagedThisRound` list) is zero
    save bytes and **needed no version bump, which is why this pass carried none.** Seven new
    `EffectCondition` members read it.
  - **`PreviousTargetId` had to exist.** `LastTargetId` is overwritten in `ApplyDamageEffect` as
    the hit is set up, so by the time anything asks "a different target than last turn" it already
    names the new target. Note also that with no previous target at all the condition reads FALSE:
    a hero that has attacked nobody has not switched.
  - **"Since my last turn" is round-granular** and the code says so. It compares the round the
    subject was last damaged in against the round the caster last acted in, so two units acting
    inside one round are not ordered against each other.
  - **Ally triggers reuse the broadcast**, and **"would die" is built, not deferred.**
    `OnAllyWouldDie` is raised in `DealRawDamage` while the unit is still flagged alive and its HP
    is at or below zero, and the condition is then RE-CHECKED: a passive that healed it above zero
    has saved it. No new effect kind was needed, because `ApplyHealValue` refuses a dead target and
    this one is not dead yet. The harness proves the interception as an outcome rather than an
    event: the same battle kills one unit with no watcher and none with one.
  - **A single-target provoke, not Taunt on Self.** `StatusKind.Provoked` sits on one ATTACKER and
    constrains that attacker alone, which is the opposite direction to Taunt - Taunt sits on a
    protector and makes it answer for its whole side against everyone. For the four abilities that
    say "Taunts the front enemy", Taunt on Self is wrong in both directions at once: too wide,
    since every other enemy is redirected too, and too narrow, since it says nothing about what
    that one enemy does when the caster is not its side's anchor. **The anchor still outranks it**,
    consistent with every earlier pass, and that is recorded at the call site.
  - **`Covered` splits a hit before the shield pool**, so a protector soaks its share and the ward
    underneath meets only the remainder. Bounded to one hop by `_inCover`, the same shape Tide's
    energy redirect used and Mirrored Wound still uses.
  - **Charges are their own field, not the ledger's.** `StatusInstance.Charges` is an int counting
    DOWN to removal; `Stored` is a float accumulating UP toward a cap. One status can legitimately
    want both - a mark that records damage and also wears off after three hits - and sharing one
    field would make that unauthorable. `StatusKind.Guard` is the first carrier.
  - **`Vulnerable` is source-keyed**, which is the whole of what makes it different from
    `DefenseDown`: the harness shows the applier's damage rising while a bystander's is unchanged.
  - **Target-HP scaling** is three fields added on top of the Attack-scaled amount, so an effect
    can be part flat, part Attack-scaled and part HP-scaled at once.
  - **Deferred, with counts:** "cannot target the same ally twice" (1 ability) needs the exclusion
    threaded through every pick path and interacts with the anchor; "ends its turn" as an ally
    trigger (1 ability) has no turn-end dispatch point that is not also the status-expiry sweep.
  - **No existing battle moved:** the same 714-fingerprint sweep, byte-identical to the merge base,
    and the whole harness report a strict superset with no existing line changed. 44 new checks,
    five standing guards, ordinal pins extended, and `BattleEventType` untouched for a third pass.

- **Shipped: the Shield pool and the Shield status now empty together.** Two commits: a behaviour
  change, then the retune it forced. **This is the first time a fix in this project has moved the balance numbers,**
  so both halves are recorded here rather than left to be rediscovered from a diff.

  **Commit 1, the behaviour change.** A Shield status removed by duration expiry or by Dispel left
  `CombatUnit.Shield` behind; only absorption and death emptied the pool. So the ward tag left the
  status bar while the ward kept working - the one place in the engine where what the player is
  shown and what the simulation does genuinely disagreed. The reverse direction was already
  correct, since the damage funnel removes the status the moment the pool empties, so this is the
  missing half of a rule the engine already half-kept. **Measured before the fix: 26 absorptions
  across 16 of 144 shipped battles happened after the status was already gone, soaking 2673 damage
  invisibly.**

  **What it cost, and why the fingerprint count was the wrong instrument.** 78 of 714 fingerprints
  moved, one victory flipped and that one was a synthetic solo sweep - which reads like a small
  change and is not. The geared curve is where the cost showed: 11 of 24 rows moved, all downward,
  concentrated in late chapter 2. Chapter 2 is the Tide chapter and Orrin's ward was quietly
  carrying those fights.

  ```
  stage                    CEIL            FLOOR
  2-7   Kelp Vault         94%  -> 73.5%   94%   -> 82.5%
  2-8   Hollow Anchorage   96%  -> 60%     84%   -> 91.5%
  2-9   The Shifting Berm  94.5% -> 73.5%  82.5% -> 92%
  2-10  Wrackline Reach    97%  -> 73.5%   87.5% -> 89%
  2-11  The Deep Reckoning 96.5% -> 84%    85.5% -> 70.5%
  ```

  Five ordinary stages left the [78%, 92%] CEIL band and `build-check.ps1` went red on 2-7.

  **Commit 2, the retune.** `recommendedPower` was re-derived for all 24 stages against the
  corrected engine, using the definition this document already carries: the power at which a
  geared five-body line clears the stage's CEILING battle about 85% of the time, 65% for a finale.
  **The number alone was enough for five of the six broken stages.** No roster was touched.

  Only the six stages the fix actually broke were moved. The full derived table also proposed new
  numbers for 1-12, 2-2, 2-4, 2-5 and 2-12, and applying those was tried and reverted: each of
  those stages was already in band, and re-seating it on a fresh reading of the same 200-sample
  measurement pushed 1-12 to 74.5% and 2-5 to 93.5%, both out of band. **Two independent
  200-sample reads of the same stage differ by up to nine points**, so moving an in-band stage is
  the random walk over a noisy measurement that `DeriveRecommendedPower`'s own notes warn against.
  1-1 through 1-5 are untouched and are floor-pinned anyway: a level-1 geared line already clears
  them, so their derived number is the line's own minimum rather than a target.

  **One stage still needs roster work: 2-7 Kelp Vault.** Its CEIL is back in band at 84%, but its
  FLOOR is 89% and cannot reach 95% by the number alone. Measured at three powers:

  ```
  15993  FLOOR 89%    CEIL 84%     ceiling in band, floor short
  16400  FLOOR 97.5%  CEIL 95%     floor met, ceiling now above the band
  16800  FLOOR 100%   CEIL 98.5%   stage stops discriminating at all
  ```

  Power is quantised by hero level, and for 2-7 there is no setting between "floor too low" and
  "ceiling too high". That is roster information: 2-7's wave-1 roster is too close in difficulty to
  its wave-12 roster for one power to satisfy both ends. Worth noting it never met the 95% floor -
  it read 94% before the fix - so this is a pre-existing property the fix exposed rather than
  created.

  **Where it landed:** 0 of 24 stages BLOCK, every CEIL in band, soft floors down from 3 to 1, and
  `build-check.ps1` green at the time. It deliberately MOVES fingerprints, unlike every other
  change in this sequence - it is a content retune, and byte-identity is not the standard it is
  held to. Those numbers are superseded: the aspect removal landed after it and moved every one of
  them, which is why the CEIL band is red on `main` today.

- **Shipped: turn-order effects, status operations, and enemy-action triggers.** Second-tier
  inventory work: turn order, status operations, and the first triggers that are not owner-centric.
  - **Turn progress, and the honest account of it.** There is no ATB. A round is a speed sort
    walked once, so a unit has no continuous gauge to move a percentage of - it has a POSITION
    among the turns not yet taken. `EffectKind.TurnShift` reads a signed fraction as a fraction of
    that remaining order and moves the unit that many places, ceiled so a nonzero shift always
    moves at least one. **This is the Gale rule generalised, not a new concept:**
    `TryGaleSlowShift` already moves a unit later inside the round a Slow lands in, and
    `TryGaleReentry` already splices a unit into the tail. `EffectKind.SwapTurnOrder` exchanges
    the side's earliest and latest remaining turns, which is what Merek's active asks for.
  - **Of the 34 turn-progress abilities, roughly 19 are a shift, 6 are a Speed buff, and 9 need
    something this pass did not build.** The 6 are the "advances my own NEXT turn" family: the
    caster has already acted, so it has no position left to move, and a round-scoped `SpeedUp`
    from the stat-status work below is what "my next turn comes sooner" actually means. The 9 that
    do not
    fit are Aeron's Turn Debt (5), which is a stored quantity with a turn-start payout hook and
    therefore the ledger mechanic rather than turn progress; and reading progress as a QUANTITY
    (2: "targets above 50% turn progress", "acts before the slowest enemy"), which needs a gauge
    that does not exist. The remaining 2 record how much progress was lost, which is again a
    ledger. **The translation is lossy in one direction and says so:** on a short remaining order
    every nonzero shift is one place, so 5% and 30% differ only when there is enough round left
    to tell them apart.
  - **Status operations reuse Umbra's mover rather than adding a second one.** `MoveStatus` is
    extracted from `TryUmbraSpread`, and both the death-jump and the new `MoveDebuffs` /
    `MoveBuffs` go through it. That preserves the jump's guarantee that a move CREATES NO VALUE -
    duration and magnitude cross untouched - in one place instead of two. Also
    `EffectKind.RemoveStatus` (by name, where Cleanse and Dispel remove by class and recency; 28
    abilities, the largest group here) and `EffectKind.InvertStatus`, which flips a buff into its
    pair through a new `StatusInfo.Opposite` table. A buff with no pairing is skipped, never
    removed, so an inversion cannot quietly act as a Dispel. **Deferred: swapping two units'
    statuses** (1 ability), which is a compound of moves.
  - **Three broadcast triggers, none of which needs new state.** `OnEnemyActive`,
    `OnEnemyBuffGained` and `OnEnemyDamagedAlly` fire on every living unit of a side rather than
    on one owner - a new dispatch shape, `BroadcastPassive`, at points the simulation already
    reaches. Depth is threaded from whatever raised the broadcast, so the existing
    `MaxPassiveDepth` bounds the cascade. `OnTurnDelayed` fires on the source of a shift.
  - **Deferred, with counts, rather than inventing state:** "an enemy misses" (2 abilities) needs
    an accuracy system that does not exist at all - Block is the only avoidance and it is not a
    miss. "An enemy changes target" (5) needs the previous target compared before
    `ApplyDamageEffect` overwrites `LastTargetId`, which is the history mechanic rather than a
    trigger. "An enemy loses a buff" (2) would need a hook in every removal path - Cleanse,
    Dispel, expiry and the new RemoveStatus - with different meanings in each.
  - **`OnEnemyDamagedAlly` is "damaged", not "targets".** Six abilities say targets; a heal, a
    debuff or a miss all target without damaging. Damage is the half with a single funnel, so it
    is the half that can be raised once and correctly rather than at four call sites with four
    meanings.
  - **No existing battle moved:** the same 714-fingerprint sweep, byte-identical to the merge
    base, and the whole harness report a strict superset with no existing line changed. 43 new
    checks, both standing guards, and the ordinal pins extended to `EffectKind`, `PassiveTrigger`
    and `BattleEventType`. This pass adds **no** new `BattleEventType`: an authored shift reuses
    `TurnOrderShift` and is told apart from Gale's by carrying `Status` None.
- **Shipped: 15 stat statuses and 8 new target modes.** Two additive gaps from the inventory, no
  structural change to anything.
  - **15 new stat statuses, in TWO shapes, not one.** The eight stats asked for split along the
    line `RelicStatMode` and `ArmorStatMode` already draw. **Speed is the only MULTIPLY stat**:
    `Speed * (1 + SpeedUp - Slow)`, the AttackUp shape. The other seven - Block, Damage Reduction,
    Effect Hit, Effect Resist, Crit Damage, Skill Damage, Armor Break - are **ADD**:
    `raw + Up - Down`, the Focus shape, because they are small fractions never scaled by level or
    rarity and a multiplicative bonus on a stat sitting at 0 is exactly 0.
  - **There is no SpeedDown, deliberately.** Slow already is the speed debuff, it is the term
    `EffectiveSpeed` subtracts, and Gale's intra-round turn-order shift keys on `StatusKind.Slow`
    specifically. A second speed debuff would be a duplicate mechanism silently bypassing that
    rule, so SpeedUp joins Slow's term instead of bringing a mirror.
  - **Crit Damage needed a getter before it could be buffed at all.** It was the one stat in the
    damage pipeline still read straight off the unit (`raw *= source.CritDamage`), which is why no
    status could move it. `EffectiveCritDamage` now exists and the pipeline reads it.
  - **8 new target modes**, all appended: `EnemyWithStatus` (plus `EffectDef.TargetStatus`),
    `HighestEnergyEnemy`, `HighestSpeedEnemy`, `LowestSpeedEnemy`, `LowestEnergyAlly`,
    `TwoLowestHpAllies`, `SecondLowestHpAlly`, `AllyWithMostDebuffs`.
  - **There is deliberately no `AllEnemiesWithStatus`.** `AllEnemies` plus an `EffectCondition` of
    `HasStatus` already does exactly that, per target, from the conditionals work below. Only the
    single-target half needed a mode.
  - **Deferred: "the enemy that last damaged an ally"** (1 ability) - it needs a side-level memory
    the Sim does not keep; `LastAttackerId` is per unit, so this is new state rather than a new
    pick rule. **Deferred: "adjacent enemies"** (3 abilities) - adjacency is relative to a primary
    target the effect does not know, so it is the splash mechanic rather than a target mode.
  - **THE ANCHOR, reported and NOT changed here.** Every single-enemy mode is overridden by the
    side's anchor, and the four new enemy-side modes inherit that, while the four ally-side modes
    are untouched because the anchor only answers for the enemy side. The harness proves both
    halves: with no anchor `EnemyWithStatus` picks the marked body, and with an anchor standing the
    same mode collapses onto it. **This pass flagged that it reads badly for `EnemyWithStatus`
    specifically** - "deal 245% to a Forsaken enemy" hitting an unmarked tank is an ability doing
    something other than what it says - and left the decision to a human, because the anchor was
    then a living Lumen unit first and a Taunt holder second, so an exemption would have been a
    change to an aspect rule. **That has since been answered by removing the Lumen half outright**
    (see the aspect-removal entry above). The anchor is Taunt and
    nothing else now, which is a deliberate, visible claim by an ability rather than a property of
    a unit's colour, and the check here varies a Taunt instead of an aspect.
  - **Enum ordinals are pinned by a check.** Both enums were appended to, never inserted into,
    because `BattleEvent.Status` and the `(int)mode` a `TargetAnchored` event carries are in the
    permanent record of every battle. A renumbering would rewrite what past battles said with no
    simulation change at all, so the pre-existing ordinals are now asserted.
  - **No existing battle moved:** the same 714-fingerprint sweep, byte-identical to the merge base,
    and the whole harness report a strict superset with no existing line changed. 77 new checks,
    including both standing guards.
- **Shipped: a condition on `EffectDef`, and nothing else.** It was built on top of the
  multi-passive work below rather than separately, because both touch `CombatSimulation` and
  `Definitions`. 111 of the incoming roster's 374 abilities
  carry a conditional clause, the single largest gap in the inventory, and the only conditional
  the engine had was `PassiveTrigger.OnHpBelowThreshold` reading the passive owner's own HP.
  - **Seven condition kinds, one shape.** `EffectCondition` is `HasStatus`, `LacksStatus`,
    `HpBelow`, `HpAbove`, `HasShield`, `LacksShield`, `StatusStacksAtLeast`, plus `None`. Every one
    is one subject, one property, one comparison against an authored constant, and
    `ConditionSubject` picks whether the subject is the effect's target or its caster - so "if it
    is below 35% HP" and "while Hale is below 50% HP" are the same kind with a different subject.
  - **Evaluated after targeting, before the effect.** `CombatSimulation.ConditionMet` is public and
    static like `ResolveLandingChance`, reads no RNG and mutates nothing, and is asked once per
    target, so a conditional AoE tests each enemy on its own. A failing condition skips the effect
    whole: no hit loop, no landing roll, no Block, crit or variance draw, and no `ConsumesResolve`,
    since spending the counter emits a `StatusExpired` and a skipped effect must not move the
    status row.
  - **Two boundary decisions worth knowing.** `HpBelow` and `HpAbove` are INCLUSIVE at the
    threshold, matching `PassiveTrigger.OnHpBelowThreshold`, because two meanings of "below" in one
    engine is a worse trap than the expressive difference. `HasShield` reads the absorbing POOL,
    not `StatusKind.Shield` on the status row; the two genuinely disagree, since the status expires
    on a round clock while the pool is only emptied by absorption or death, and the pool is what
    stops damage. A kit wanting the status row authors `HasStatus` with `conditionStatus` Shield.
  - **Deferred: cross-unit stat comparison** ("the target has more Attack than the caster"). It
    needs a stat selector and a two-sided operand model rather than a subject and a constant, and
    it is 2 of the 374 incoming abilities - Dahlia reading Energy and Oris reading Speed - against
    dozens for every kind above. Also deferred, and for the same
    proportionality reason: composing two conditions on one effect. Every conditional clause in the
    roster is a single clause, and a kit that needs two tests can carry two effects.
  - **No existing battle moved, measured against the merge base.** The same sweep the multi-passive
    multi-passive work used - 24 stages at nine resolved ladder positions each at 3 seeds, plus
    every hero
    fought solo across 6 stages, 714 fingerprints - all byte-identical. The whole harness report is
    a strict superset of the base's: not one existing line changed, because no save version moved
    this time either. 71 new checks, including the standing guard that no shipped effect carries a
    condition.
- **Shipped: multiple passives per unit, and a selectable talent layer.** The base everything
  above was built on. It removes the structural gate in front of the 94-hero roster: a unit held exactly one passive and the engine had no talent concept at all,
  which blocked 120 of that roster's abilities (30 second passives, 90 talents) before any new
  combat mechanic was even considered. It adds **no new combat mechanic** - a talent is an
  additional passive and nothing else, so everything a talent can express today is what a passive
  could already express.
  - **`UnitDef.Passives` is a list**, and the single `PassiveDef` field is gone. Parsing reads the
    flat `passive` key every shipped unit uses, flat `passive1`/`passive2`, and the nested
    `skills.passive1`/`skills.passive2` the new roster authors, so current content loads
    unchanged. `CombatSimulation.TriggerPassive` walks the list; every gate that used to sit above
    the single read (trigger, threshold, empty effects, `oncePerBattle`) moved inside the walk.
  - **`oncePerBattle` is now per passive, not per unit.** `CombatUnit.PassiveFired` was one bool,
    written when a unit had one passive, so "this unit's passive has fired" and "this passive has
    fired" were the same sentence. With two they are not: the first to fire would have silenced
    the second for the rest of the battle even on an unrelated trigger, so a hero with a
    `BattleStart` buff and a once-per-battle survival passive would lose the save outright. It is
    a parallel flag list now, appended in step with the passive list by `CombatUnit.AddPassive`.
  - **`HeroDef.Talents`**, up to `HeroDef.MaxTalents` (3), authored in the same shape as a passive
    because a selected talent IS a passive. Which one is live is per-owned-hero save state
    (`HeroInstance.SelectedTalent`, 0 for none), resolved once in `BuildUnits` exactly where a
    relic id is resolved and appended as one more passive. An unselected talent is not merely
    quiet: the harness proves a hero with three talents authored and none selected fingerprints
    byte-identically to a hero authoring no talents at all.
  - **Save version 13**, zero-default migration, `selectedTalent` written per hero only when
    non-zero. `GameSession.SelectTalent` is the whole selection rule - free, no cooldown, refuses
    a slot the hero does not author, and clearing to none always succeeds.
  - **No existing battle moved, measured rather than asserted.** Every one of the 24 stages
    resolved to nine real positions on its wave ladder (first, middle and last battle of the
    first, middle and last wave) at 3 seeds each, plus every hero in content fought solo across 6
    stages: 714 fingerprints over event type, source, target, value, crit, status, duration,
    ability id and round, all byte-identical to `main`. The full harness report is identical line
    for line apart from the 17 lines that print a save version number. 38 new checks cover the new
    behaviour, and one of them is the standing guard: no shipped unit carries more than one
    passive and no shipped hero authors a talent, so the day either stops being true the
    no-fingerprints-move claim has to be re-earned rather than assumed.
  - **`Tools/doc-lint.ps1` gained `EMBERFALL_SKIP_DOC_LINT`.** Both of its git-backed classes ask
    what resolves, so a `--depth 1` clone reports every hash and every branch in the docs as dead.
    The variable says "this clone cannot answer that", prints it and exits 0. CI checks out at
    full depth and sets no environment, so it never fires there - and a baseline must still never
    be regenerated from a clone that needed it.
  - **Not in this pass, deliberately:** the talent selection UI, and carrying a talent selection
    into a Proving opponent snapshot (`BattleLoadout` holds a relic and armor but not a talent, so
    a snapshot opponent currently fights without one).
- **Both balance-instrument branches have landed on `main`.** They were written from the same base
  and merged economy-first, ladder-second. Between them they close the last of the floor-pinned
  instruments and re-run the retune against what those instruments now actually measure.
  - **The geared curve, the construction guard, the task 13 retune.** The GEARED CURVE reports
    FLOOR/CEIL/BLOCK at 200 samples instead of one number describing battle 1 of 144;
    `BuildBattleRequest` refuses any unresolved multi-battle stage, so floor-pinning is impossible
    by construction rather than caught by audit; 18 stage ceilings are retuned against the CEIL
    column. **0 of 24 stages block, against 4 before.** Eleven stages sit below the 80-90% band and
    cannot be raised into it without re-authoring rosters - `floorLevel` is not a lever, and CEIL is
    bounded above by FLOOR.
  - **The economy re-model.** `RunCampaignBalancePass` derived session count, idle income and the
    gold sink per ATTEMPT, when an attempt was one battle and a stage is now 144. It simulated the
    whole campaign in 54 battles and finished at rank 9 with a hero cap of 44; it now walks the real
    ladder through the game's own progression API - 3594 battles, 96 sittings, 49 days, rank 14,
    hero cap 64. The late-chapter "underpowered player" symptom was the instrument: 2-10 through
    2-12 read x0.88/x0.87/x0.85 before and x1.79/x1.70/x1.58 after, with no content changed.
    `CheckEconomyRespondsToIncome` asserts the model responds to its own input.
  - **One claim did not survive the merge, and it is called out where it appears below.** The
    retune branch recorded that it left the economy column alone because the economy model was
    "still one-session-per-attempt and wrong for a 144-battle stage". That was true when written.
    The re-model is precisely that fix and landed alongside it, so the reasoning is preserved as
    the diagnostic it was, not as current status.
  - **Still open:** whether the corrected economy ratios need content tuning at all. They are a
    different set of numbers from the ones any earlier entry argues about.

- **Task 13 (campaign retune): DONE, on `main`.** The 2026-08-29 status line below still says it
  is not; that sentence is stale, task 13's own entry is right.
- **Open: `retune/ch2-late-stages`** - unmerged. One commit changing 6 lines of `campaign.json`
  and 6 of `enemies.json`: a first pass at the `ch2_12` boss defect recorded under task 13. Its
  own message says "task 14", which is the OLD numbering for the retune, i.e. today's task 13.
- **Parked: `wip/battlefield-bg`** - unmerged. One edited `ashen.png` and a note that it needs
  more work.
- **Known gap: the Campaign chip row does not fit 12 chapters.** `CampaignScreen.BuildChipRow`
  sizes the row at 1600px wide (`UIBuilder.Box(_chipRow, 0f, ..., 1600f, 84f, ...)`) and
  `RefreshChips` gives every chip `UIBuilder.Sized(chip, 300f, 84f)` inside an `HStack` with 16px
  spacing. That is `12 * 300 + 11 * 16` = 3776px for a full 12-chapter roster against 1600px of
  row: it fits five chapters exactly (`5 * 300 + 4 * 16` = 1564) and overflows at six. Not a
  problem today with two chapters shipped, and not fixed here - it needs either a scrolling row or
  narrower chips, which is a design call rather than a number to nudge.
- **Hero portraits: DONE, on `main`.** Framed portrait art shipped for the five Ember heroes:
  Kael, Marrow, Seraphine, Veska, Orren. Observable in `Resources/Sprites/Portraits`, which holds
  exactly those five files and no others. It adds a SECOND
  portrait convention rather than replacing the first, and the folder is what distinguishes them:
  `Resources/Sprites/Portraits/{heroId}.png` is a finished badge that carries its own gold frame,
  while the older `Resources/Sprites/Units/portrait_{heroId}.png` is a frameless crop that
  `Widgets.Portrait` grounds itself with a disc, glows and an inset. Both are resolved in
  `Widgets.cs`; dropping a file into either folder is what decides how a hero renders, so there is
  no flag in `heroes.json` to keep in sync.
  - **Framed art skips the aspect ring, by design.** It also skips the disc and the 14.65% inset.
    The art already has a frame and four cardinal spikes that reach the edge of the image, so a
    game-drawn ring around it would sit immediately outside a gold border and clip the spikes. The
    cost is real and accepted rather than overlooked: these five lose the aspect-colour read every
    other badge carries. All five are Ember, so the ring was telling the player nothing the art
    does not. **Revisit this if a non-Ember hero is ever delivered framed.**
  - **Still sigil-only, pending art:** Orrin Kaal, Kalyx Emberwright, Wren Ilyra, Ryn Solvarr,
    Maeve Corrin, Nyx Serrow. They render an aspect-tinted sigil disc with the aspect ring, exactly
    as before - the fallback is untouched and is what any hero without a portrait file gets.
  - The five superseded 256px `portrait_*` files were deleted with it, which leaves
    `Sprites/Units/portrait_*` with **no files at all**. The frameless tier is still live code and
    still the right home for any future frameless delivery, but note that `Tools/make_portraits.py`
    now writes into a path that framed art shadows: re-running it would regenerate five files that
    nothing would display.
- **Superseded:** one commit carrying two branch names, `feat/sprite-sheet-poc` and
  `fix/battlevfx-blend-one-minus-src-alpha`. Its `SpriteSheetPlayer` lost to the shipped
  `SpriteAnimator`, and its "blend fix" turned out to be comment-only - main's blend value was
  never wrong. Nothing in it is worth landing.
- **Do not merge:** `feat/sprite-sheet-player` - 244 MB of raw source sheets under
  `Assets/_Incoming/`, which is now gitignored. That branch is the only copy of those sheets;
  keep it, do not land it.

Supersedes the previous version, which predates DESIGN-ASPECTS, DESIGN-WORLD, DESIGN-COMBAT-STATS
and DESIGN-ART-BIBLE. Single ordered plan for the whole project, reconciled against those four plus
DESIGN-RELICS and the surviving originals (FIRST-TEN-MINUTES, IDLE-PROGRESSION, REPLAY-ECONOMY). No
new design here, sequencing only.

**Status, as of tonight's audit (2026-08-29).** Tasks **1 through 12, and now 14, are done on
`main`; 13 is not** — verified against the actual code and content and against a live
`Tools/build-check.ps1` run tonight (compiles clean, `RESULT: all checks passed`, re-run again
just now after task 14 landed, still all-clear), not against this document's own prior claims —
several of those were found stale and are corrected in place below. Task 14, new since the last
pass through this document, is the events engine and its two starter events — content-driven,
not a special case, and folded into the numbered list below rather than tracked separately the
way Chapter 2 and the art pipeline are, per instruction. See task 14 for the full account,
including one thing worth flagging up front: `events.json`'s two windows are real calendar dates
already sitting in the file, not sentinel placeholders, but the file's own comment still calls
them first-pass and un-tuned — they are not a confirmed announcement schedule, and nobody should
treat them as one without a deliberate decision to do so.
`build-order-7-effect-hit-resist` and `sprite-path-orrin` were merged and green;
`build-order-8-team-size-5` and `build-order-9-landscape` merged together with task 10's
`campaign.json` refill riding on `build-order-9-landscape` rather than its own branch, exactly as
this document called for. `build-order-1-3` (task 1, the starting purse) also landed. Task 12 was
split into 12a and 12b in a prior revision of this document; both are now done. **12b was wrongly
marked "written, not built" until tonight** — that was stale by the time it was written: `RelicGrade`
exists (`Enums.cs:111`), `relics.json` carries a `grade` field on all ten relics, and a live harness
run passes 51 dedicated RELICS checks. It has also moved again since DESIGN-RELICS was last
reconciled with the code: the two grades were renamed **Legendary/Mythic** (`7819bf2`, `dff5f22`),
and the two Mythic (formerly Legendary) relics were promoted to also carry a stat block on top of
their hook. See task 12b below for the full account; DESIGN-RELICS.md still describes the
superseded Common/Legendary naming and has not been re-reconciled against this rename — that is a
separate, smaller doc debt this pass does not fix. Task 13, the retune, **has since been done** (2026-09-01,
`retune/task-13-campaign-balance`; the sentence that stood here said it was not, and was true when
written). A small, unmerged first pass exists on branch
`retune/ch2-late-stages` (one commit, `a91a2f6`, touching only the Tideturned boss and three late
chapter-2 stages) — not on `main`, so it does not change task 13's status, but it is active work
worth knowing about. Chapter 2 shipped (12 more stages, `f1f5b71`), entirely outside this document's
numbered order until a prior audit added it — see the chapter 2 entry under "Already done." CI runs
`build-check.ps1` on every push and pull request (`.github/workflows/build-check.yml`, confirmed
present), so status claims below about compiling or running are claims about an actual run, not a
reading of a diff, wherever a branch has actually been pushed through it.

Task 9 grew far beyond its original one-line description while unmerged, through several rounds
of Play mode feedback the document did not originally anticipate: portrait to landscape pulled in
a full projection change (perspective to orthographic), a full formation rebuild (a depth-staggered
V, then a flattened two-plane line, then left/right clusters in a three-row taper), a facing
correction (allies were rendering with their backs to the camera after the rearrangement, caught
late), and a battle background loader that did not exist in the plan at all. See task 9 below for
the full account. None of this changes what shipped structurally for task 8 or the content shipped
for task 10; it is scoped to presentation.

- **Star contract (the authoritative kit rule).** Heroes have 1 to 5 stars. Kit completeness
  varies by tier:

  | Stars | Kit |
  |-------|-----|
  | 1 | basicAttack only. No active, no passive, no talents. |
  | 2 | Adds passive1. No active, no talents. |
  | 3 | Adds activeSkill. passive1 required. No passive2, no talents. |
  | 4 | activeSkill and passive1 required. passive2 optional. No talents. |
  | 5 | Full kit: activeSkill, passive1, passive2, all three talents. |

  `validate_heroes.py` enforces this at import time (severity fail). The DevHarness enforces what
  the engine model can see (basicAttack always present, active at 3+, passive at 2+; passive2 and
  talents are import-format fields not yet in `HeroDef`). `CheckEnumParity` keeps the Python and
  C# enum sets in sync.

- **Recital Guardians and Coda: shipped.** Two additions to The Deep Recital.
  - **Guardians** — every 10th floor (`recitalGuardianInterval` in `balance.json`) is a
    boss-plus-escorts encounter, the same shape the campaign finales use. One enemy at a raised
    level (`recitalGuardianBossLevelBonus`, default 5) with the rest at the floor's base level.
    The Aspect cycle is unbroken across Guardian floors. `RecitalGenerator.IsGuardian` and
    `BuildFloor` express the shape; `StageDef.IsBoss` is set on Guardian floors. Harness checks
    prove every 10th floor is a Guardian and no other is, the cycle is unbroken, the boss is
    measurably stronger, and a Guardian floor is still winnable.
  - **Coda** — the Recital's own currency, isolated from Gold/Shards/Dust/Slag/Valor. Earned on
    every Recital clear (larger on Guardian floors), rates in `balance.json`. Save version
    **11 to 12**, additive. **There is no sink yet** — the purse, accrual and save field exist so
    a player can see the balance accruing. See DESIGN-DEEP-RECITAL.md section 8 for what Coda is
    expected to buy later. The Coda balance is shown on the Recital screen. The CurrencyStrip
    (shared across four screens) does not yet carry a Coda cell — adding a 7th cell exceeds the
    1500px strip width and needs layout work.

**Legend.** `[H]` build-check.ps1 / DevHarness only, no Unity needed. `[U]` needs Unity Play mode to
verify, because it fails silently rather than with a compile error. `[D]` a decision, not code.
`[H+U]` the logic is harness-provable, the presentation or feel still wants a look in the editor.

## Already done, do not rebuild

**Audit stamp, 2026-09-01.** All seventeen numbered tasks and the four systems below were checked
against code rather than against this document's own prior claims. The result was that this
section was already accurate: fifteen of seventeen tasks were done as claimed, task 6 is correctly
recorded as superseded-and-never-built, and task 13 was correctly recorded as outstanding at the
time (it has since been done - see task 13). Two
things were corrected, both below — the Umbra death-spread was described as living on an unmerged
branch when it is on `main`, and task 13 had no explicit status marker of its own. Nothing else
needed changing.

The audit also confirmed, directly rather than by inference, that four systems this document
describes as built do have working screens wired into `ScreenRouter` (`ScreenRouter.cs:84-94`
creates all eleven), because "the engine exists" and "a player can reach it" have drifted apart on
this project before:

- **Relic shop** — `RelicShopScreen.cs` (197 lines). Reads `Session.RelicPrice`, calls
  `Session.BuyRelic`. Both grades purchasable.
- **Deep Recital** — `RecitalScreen.cs` (210 lines). Shows current and highest floor, the
  floor's generated Aspect and level, and Echo affordability via `PeekRecitalEchoes`; the fight
  button routes through `Battle.SetRecitalFloor` into a real battle, and `GameSession.
  GrantRecitalResult` pays it out. A complete loop, not a placeholder.
- **Inventory** — `InventoryScreen.cs` (541 lines). `AssignRelic`/`UnassignRelic` and
  `EquipArmor`/`UnequipArmor`. Carries both the relic and the armor halves.
- **Forge** — `ForgeScreen.cs` (396 lines). `SalvageArmor`, `RerollArmor` and `CombineArmor`
  with their three cost queries. This is task 16/17's armor Forge, not task 6's dead
  idle-income mechanic — see task 6 for why the word moved.

- The full playable loop: collection, leveling, banner, campaign, summon, save, idle cache.
- Combat pipeline: speed-jitter turn order, the Provoke/LastAttacker bypass fix.
- DevHarness checks: content validation, determinism, stage winnability, ability potency, status
  expiry timing, aspect-direction, per-hero damage share and healer-impact probing.
- Battle readability: the round turn strip, `AspectFactor`/`AbilityName` on `Damage` events,
  WEAK/RESIST tags, cause-before-effect targeting.
- Debrief: the one-line cause sentence, Adjust Line, Rematch.
- Chapter 1's first aspect-identity tuning pass. Superseded, not final: it predates the wheel
  narrowing in DESIGN-ASPECTS 4 and everything below it, and gets folded into task 13, not treated
  as sacred.
- DESIGN-RELICS, DESIGN-ASPECTS, DESIGN-WORLD, DESIGN-COMBAT-STATS, DESIGN-ART-BIBLE,
  DESIGN-HOOK-CONFLICT, DESIGN-RECOLLECTION. All committed to `main`, all decided. DESIGN-RELICS
  is now fully implemented, both halves: task 12a (the relic/aspect hook resolution and the
  original four-relic implementation) and task 12b (the grade split). ⚠️ Corrected: a prior
  revision of this document called 12b "design-only, not yet implemented." Verified tonight against
  a live harness run, it is built — see task 12b below. One thing DESIGN-RELICS.md itself has not
  caught up to: the grade names it documents (Common/Legendary) were renamed to Legendary/Mythic
  after it was last reconciled with the code (`7819bf2`); that document is stale on naming, not on
  substance. The rest of the list above is still design-only.
- CI. `.github/workflows/build-check.yml` runs `Tools/build-check.ps1` on every push and every
  pull request, on `windows-latest`. It doesn't stop at compiling, it runs DevHarness, so a green
  run covers content validation, determinism, stage winnability, ability potency and status expiry
  timing, the same checks listed above, on every push rather than whenever someone remembers to
  run it locally.
- **All six aspect identities have been REMOVED. Read the aspect-removal entry in Now / Next
  before using anything in this bullet.** The description below is true of every release built
  before that change, and it is kept for that reason - a reader of an old battle record needs it.
  It is not a description of the live engine. An Aspect is now the damage chart, armor attunement
  and flavour; a standing guard in the harness asserts that nothing in `CombatSimulation` or
  `CombatUnit` reads `Aspect` for anything else.
- All six aspect identities, as they were wired into `CombatSimulation` before the removal:
  - **Ember**: each Burn from an Ember source stacks as its own entry via `AddStack` rather than
    overwriting (`AddOrRefresh`), so multiple Ember attackers pile independent Burn entries at
    their own magnitudes. Capped at `EmberBurnStackCap` (3); a fourth application refreshes the
    weakest existing entry instead of adding a new one.
  - **Tide**: energy overflow from a Tide-sourced grant redirects to the living ally furthest from
    full (`AddEnergy` keyed on `sourceId`); one hop, bounded by `_inRedirect`. The cascade guard
    is wired but latent — no current grant is large enough to overflow a recipient and trigger it.
  - **Verdant**: healing overflow from a Verdant source banks onto the recipient as Regen, split
    across `VerdantBankRounds` (2) so the bank pays out at most what overflowed. The Regen tick
    itself cannot bank, preventing a self-feeding loop.
  - **Gale**: a Gale unit's kill re-inserts it into the current round's live initiative list at
    the speed-sorted position among remaining turns, capped at `GaleExtraTurnsPerRound` (1) per
    unit per round. A Slow from a Gale source also shifts the target's pending turn later in the
    current round, not only the next. The Slow half is latent in shipped content (no Gale unit
    authors Slow today); proven in DevHarness against a constructed case.
  - **Umbra**: harmful statuses whose `sourceId` traces to an Umbra unit are skipped by
    `EffectKind.Cleanse` without consuming a Hits count. The persistence half — not ticking down
    while the applier lives — is explicitly not built (that belief belongs to Verdant in
    DESIGN-ASPECTS, not Umbra). The team-size-5 half — the mark spreading on the
    marked unit's death — was left open here and is **now built and merged to `main`** (a prior
    revision of this document called it "built on `feat/aspect-identities` (unmerged)"; corrected
    by the 2026-09-01 audit, which found `BattleEventType.StatusSpread` at `BattleEvent.cs:104`
    and its emit at `CombatSimulation.cs:1464` on `main`, and no `feat/aspect-identities` branch
    left anywhere in the repo): the dying unit's Umbra-sourced harmful statuses jump to the
    highest-attack living unit on its own side, carrying duration and magnitude unchanged, and
    chain on each further death. Uncapped on purpose — a hop costs a death and grants nothing new, unlike Gale's
    re-entry. Emits a distinct `StatusSpread` event rather than a second `StatusApplied`, so
    Debrief's status clause does not count a jump as an Umbra unit landing a debuff it never cast.
  - **Lumen**: a living Lumen unit unconditionally answers every single-target question aimed at
    its side (`FindTargetAnchor`). Taunt is a secondary tier inside the same method, not the
    primary rule. Emits `TargetAnchored` when Lumen (not Taunt) produced the redirect, so the
    record is distinguishable. Outranks Taunt from any non-Lumen ally to preserve determinism.
- **Orrin Kaal relabeled Ember → Lumen.** `heroes.json` `aspect` field changed; the harness
  proves the aspect-targeting rule holds under the new identity. The cost of the relabel — which
  harness checks had to be updated and which passed without changes — is recorded in `f6021a4`.
- **14 combat stats and their wired behaviors.** All read from JSON into `UnitDef`, propagated
  through `CombatUnit.EffectiveX` accessors, and exercised in `CombatSimulation`.
  Phase A (shipped with the combat pipeline):
  `hp` (health pool) · `attack` (scales damage and non-`selfHpRatio` healing) ·
  `defense` (mitigation: `DefenseConstant / (DefenseConstant + defense + DefensePerLevel·level)`) ·
  `speed` (turn-order sort key, jittered within `SpeedVariance`) ·
  `critChance` (RNG draw; on success multiplies by `critDamage`) · `critDamage` (crit multiplier) ·
  `effectHit` (flat addition to harmful `ApplyStatus` landing chance) ·
  `effectResist` (flat subtraction from harmful `ApplyStatus` landing chance).
  Phase B (added on `feat/stat-fields-phase-b`, all zero-defaulted so existing fingerprints are
  unaffected):
  `skillDamage` (source-side multiplier on Active/Passive damage only, never Basic Attack) ·
  `block` (target-side RNG draw before all other steps; negates the hit entirely and fires
  `OnBlock`) · `armorBreak` (source-side multiplicative reduction of the target's mitigation
  ratio) · `controlImmunity` (target-side flat reduction of Silence/Stun landing chance only,
  no other status) · `damageReduction` (target-side flat % reduction applied after Defense
  mitigation) · `holyDamage` (source-side flat bonus added after Defense/ArmorBreak, never
  reduced by Defense).
- **Silence, Stun, Dispel, Block, Control Immunity** wired into live combat behavior.
  Silence blocks the holder's Active on the turn it would resolve; Basic Attack fires instead.
  Stun skips the holder's entire turn — no Basic Attack, no Active, no energy.
  Both clear via `RoundsLeft` decay; Gale re-entry is gated so a Gale carrier does not shed
  statuses at double rate on its extra turn.
  Dispel (`EffectKind.Dispel`) removes beneficial statuses from the target, respecting the
  `Hits` count and skipping Umbra-sourced harmful entries correctly.
  Block and Control Immunity are stats (phase B above), not `StatusKind` entries.
- **HeroValidator** (`Tools/HeroValidator/validate_heroes.py`). Standalone Python tool for
  vetting ChatGPT-generated hero JSON before it enters the codebase. Validates stat keys against
  `VALID_STAT_KEYS` (updated each phase-B pass), ability shapes, aspect/role enum membership,
  required fields, and fixture format. Two fixture families: `chatgpt-batch-1.json` and
  `chatgpt-batch-2.json` (raw AI output under review) and `regression-batch-1.json` (known-good
  heroes from the shipped roster).
- **UI theme consolidation.** `UITheme` gained three semantic groups — `Ink*` (text edge
  treatments: `InkPanel`, `InkArt`, `InkStrong`), `Scrim*` (backdrop overlays), and
  `Interactive*` (tappable-element tints) — replacing 11 drifted raw `new Color(0,0,0,a)`
  literals at 11 different alphas across the screens. Two intentionally per-screen edges (main
  menu logo warm rim, battle result title) were left in place and documented as deliberate
  exclusions.
- **Chapter 2: The Wandering Coast.** 12 stages (`ch2_1`–`ch2_12`), Tide-themed per DESIGN-WORLD's
  "single-aspect chapter, not single-aspect roster" rule, shipped in `f1f5b71`
  ("build-chapter-2: content authoring pass"). Two new enemies in `enemies.json`: `riptide_channeler`
  (Tide elite) and `tideturned` (chapter 2 boss — `Backwash`, an `OnDamaged` passive, and
  `Undertow`, an Active built on a new `EffectKind`). `campaign.json` now carries **24 stages
  total**, not twelve; chapter 2 mirrors chapter 1's enemy-count ramp exactly (3/3/3/3, 4/4/4/4,
  5/5/5/5). Numbers are provisional by the shipping commit's own admission ("provisional economy
  numbers throughout") — chapter 2 has not been through the retune (task 13) any more than chapter
  1 has. This entry did not previously exist anywhere in this document; the whole chapter landed
  outside the numbered order.
  - **`EffectKind.SwapPositions`**, added for Undertow (`c597e29`, "implement SwapPositions
    EffectKind for Tideturned Undertow") and **implemented, not a stub**:
    `CombatSimulation.cs:652`. Picks a second living unit on the same side as the resolved target
    and swaps their `Slot`. Reshuffles who `FrontEnemy` resolves to; turn order is speed-sorted,
    not slot-sorted, so initiative is unaffected. Emits `BattleEventType.PositionSwapped`.
- **Events engine, and two starter events (The Recollection Rite, The Ledger's Week).** Task 14,
  below - a generic, content-driven engine (`events.json`, an `EventActivityKind` enum
  `GameSession.RecordEventActivity` dispatches on rather than switches over), not two hardcoded
  special cases. Save version 5 to 6 for `PlayerProfile.EventProgress`. See task 14 for the full
  evidentiary account, including the two starter events' actual `events.json` windows and the
  DevHarness EVENTS section (46 checks) that proves the activity hooks, the isolation between
  events, and the milestone-versus-currency claim semantics.

### The eleven efforts that finished the 5-star roster

Recorded here as they landed, in order. Each was a branch while it was live; what follows is
what is now observable in the files, and the branch names are gone because the work is not.

### The linked-targeting primitive

**The linked-targeting primitive. Engine only; no hero is authored on it.** One concept covering
the four uses the 14-hero survey identified, so it is a primitive rather than a mechanism built
for whoever asked first: **two units bound together so that an action on one causes an effect on
the other.** `StatusKind.Linked` is the binding, and it is the only status in the enum that names
a THIRD unit — `SourceId` is still the hero that created it, and `StatusInstance.LinkedToId` is
the partner, which for Talren are three different bodies.

- **All 24 stage fingerprints are unmoved: 72 of 72 byte-identical** (24 stages × 3 seeds, the
  set `CheckEffectHitResistNoOp` reproduces, dumped as text before and after and compared). The
  harness report is a strict superset — 43 new checks, no existing line changed except the
  PassiveTrigger parity label, which reads 41 members instead of 39. The 11 red checks are the
  same 11, line for line: the CEIL band plus ten guards the authored batch-five kits already
  tripped.
- **Three of the four uses touch the damage funnel, and that is what the `_anyLinks` bool is
  for.** Every link dispatch point tests one bool that is false until a link is created, so a
  battle with no link in it pays nothing. Redirect, echo and the hit trigger all sit inside
  `DealRawDamage`, which every point of damage in the game passes through; without the gate the
  cost would be paid by every battle ever resolved.
- **Rovan's Covered and Nysera's Linked redirect are one path, and the harness measures the
  claim rather than asserting it.** `Sim.RedirectShare` is the split; Covered names its
  destination with the applier's id and a link names it with `LinkedToId`, which is the entire
  difference. The arithmetic was extracted from the Covered block **without changing** — same
  rounding, same clamp, same two early exits in the same order — which mattered because
  **Covered is authored by six effects in `heroes.json`** and is the one part of this work that
  shipped content reaches. `CheckCoverAndLinkAreOnePath` runs the same arena twice at the same
  seed, once with each mechanic, and asserts every unit's damage total matches.
- **Redirect and Echo are the same split with opposite bookkeeping.** Redirect subtracts the
  moved share from the holder; Echo does not. That is the whole of "instead" versus "as well",
  and it is why they are one `LinkTransfer` enum rather than two mechanics. A third member,
  `None`, is a real authoring and not an absence: Vaelis's binding exists so her passive can hear
  about a hit on the far end, and a link that also moved damage would be a different ability.
- **`_inCover` became `_inRedirect` and is now shared by all three.** One guard, so a Covered hop
  onto a Linked protector does not then echo and a link redirect onto a Covered partner does not
  split again. Separate guards would let alternating mechanics chain as deep as the pairings
  allowed, and a pair of units linked to each other is exactly Talren's active. The echo arena
  builds that mutual pair deliberately and proves the bound with a number: the front enemy's
  total is the control's exactly, not more.
- **What a redirect moves is the damage, not the calculation.** `DealRawDamage` is handed a
  number already through the attacker's crit roll, the aspect chart and the HOLDER's Defense, so
  redirecting it does not re-run any of that against the partner. That is precisely how Covered
  has always behaved; a link that recomputed would be a second differently-shaped redirect rather
  than the same one twice. The aspect source scan lists the three new lines that carry
  `aspectFactor` into a redirected or echoed share, because keeping the original blow's chart
  reading is a decision and the scan is meant to make one say so out loud.
- **"Targeted" and "hit" are two triggers, not one with a flag.** `OnLinkedUnitTargeted` fires at
  the top of `ApplyDamageEffect` before the miss check; `OnLinkedUnitHit` fires below the funnel
  once damage has landed. An arena whose bound enemy carries `EvasionUp` at 1.0 separates them
  with counts: the aim trigger fires four times and nothing lands at all.
  - **The targeted half is deliberately narrow and covers DAMAGE effects only.** A heal, a buff
    and a cleanse all name a target too, and `ResolveTargets` is the point they share — but
    firing a passive from inside targeting means firing between targets being chosen and the
    effect resolving, where a passive that kills the target leaves the caller holding a corpse it
    has committed to acting on. Same argument `OnEnemyDamagedAlly` settled the same way.
- **Neither is a broadcast, which is a third dispatch shape.** `Sim.DispatchLinkPassive` walks the
  units looking for an entry naming the subject, because a link is not a side: Rovan's partner is
  an ally, Talren binds two enemies to each other, and a side-scoped dispatch would be wrong for
  at least one of them.
- **`PassiveDef.TriggerSourceIsAlly`, because no condition can ask which side a unit is on.**
  Vaelis's "when an ALLY hits the bound enemy" needed it: `TriggerSourceIsSelf` is the wrong
  half, and `ConditionSubject.LastAttacker` names the attacker while every `EffectCondition` then
  asks about its HP, statuses or stats. The arena is a differential — the same fight run twice,
  differing only in whether the watcher attacks the bound enemy herself — and her fire count is
  the ally's alone in both, so the filter is measured excluding something rather than untested.
- **`EffectKind.EchoDamage` reads a realised number, not a recomputed one.** It repeats a fraction
  of `_lastDamageDealt`, which is what the last hit actually took off a bar after Guard, Cover,
  the pool and the Ledger, and it pays through `DealRawDamage` so the pipeline is not applied
  twice. Cleared at every ability boundary exactly as `_lastTarget` is. The arena gives the echo's
  victim real Defense, so a recomputed hit would land on a different figure and the 40% equality
  would fail.
  - **An echo does not become what later echoes read.** The funnel writes `_lastDamageDealt` for
    every hit it carries, so without saving and restoring it an echo aimed at `AllEnemies` would
    compound down the line — the third body taking a fraction of a fraction of a fraction.
- **`TargetMode.PreviousTarget` and `TargetMode.LinkedUnit`.** Previous is a sibling of
  `LastTarget` in every respect and sits in the same post-anchor family; `LinkedUnit` resolves
  BEFORE the anchor alongside `BroadcastVictim`, because a link names one specific body that may
  stand on either side and a Taunt holder intercepting it would make the mode mean nothing. The
  PreviousTarget arena puts a bystander in slot 0 that the mode's FrontEnemy fallback would hit:
  it takes zero in the treatment and the whole third effect in the control.
- **A drift was found in `validate_heroes.py` and the check that should have caught it could
  not.** `CheckEnumParity` compares a list hardcoded in the harness against the C# enum, which
  answers whether the harness knows the enum and NOT the question its label asks.
  `HighestMyMarkStacksEnemy` was in `Enums.cs` and in the harness list and had never reached the
  python file, so a kit authoring it validated as a bad TargetMode while the section reported
  parity. Fixed, and `CheckValidatorFileParity` now **reads `validate_heroes.py` itself** and
  parses its five sets — the same lesson the role-ordinal scan that passed by comparing nothing
  already taught once.
- **No new `BattleEventType` for a sixth pass.** A link reuses `StatusApplied` and an echo reuses
  `Damage`. The one deviation is recorded rather than left to be found: a Linked `StatusApplied`
  writes the PARTNER'S ID into `Value` where every other status writes a stack depth, because a
  link's identity is who it names and a `StatusKind` carries no per-instance name. No existing
  battle records a Linked event, so nothing reading `Value` for a stack depth is affected.
- **Not built, and named rather than approximated:** targeting-time redirection. Nysera's
  "an attack aimed at her is redirected" is served at the funnel at a magnitude of 1.0, which
  produces the same outcome; a second, targeting-level redirect would be two ways to say one
  thing, which this engine has refused before (see the absent `AllEnemiesWithStatus`). The
  visible cost is that the log shows the blow aimed at her and the damage landing on the partner.

### The nine gaps that blocked the first authoring passes

**All nine gaps the blocked authoring attempt named. Engine only; still no hero authored.** 72 of
72 fingerprints unmoved, the same 11 harness reds line for line, 42 new checks with a count-based
arena per gap. Several of the nine read the linked-targeting primitive above and were built on
top of it.

- **Gap 1, charges.** `SpendLinkCharge` decrements and removes at zero, emitting `StatusExpired`
  the way a spent Guard charge does. 0 charges stays UNLIMITED, which every link authored before
  this has. Spent BEFORE the share is delivered, so a one-charge link cannot fire again from
  inside the recursion its own delivery starts.
- **Gap 2, a flat echo.** `StatusInstance.LinkAmount`, Attack-scaled once at creation like Burn's
  magnitude and the Ledger's cap. An echo pays `share + flat`. **Echo only** — a redirect is a
  SPLIT that must create no value, and a flat addend on one would hand the destination more than
  was ever struck.
- **Gap 3, the attacker filter.** `LinkFromCasterOnly`, the same test and deliberately the same
  spelling as the Ledger's `BankFromCaster`, folded into `FindLink` so every link reader honours
  it at once.
- **Gap 4, the other end and the set.** `OtherLinkedUnit` is the caster's highest-HP partner
  excluding the one the dispatch is about — one mode for both shapes that asked, because with two
  records "highest HP among one" IS the other one, and with three it is the sentence a talent asks
  for in as many words. `AllLinkedUnits` is the set, deduplicated.
- **Gap 5, attacker-keyed deflect.** `LinkTransfer.Deflect`, its own rule beside `RedirectShare`
  rather than a loosened Provoked: Provoked's same-side refusal is correct for what Provoked means
  and is untouched. It fires FIRST in the funnel, ahead of Guard, and that placement is the rule's
  meaning rather than a convenience — the blow never reaches this body, so none of the victim's
  own defences may spend themselves on it.
- **Gap 6, four triggers.** `OnTargeted`, `OnStatusGained` (TriggerStatus-filtered, and
  deliberately NOT raised by MoveStatus or TransferStatus — a status changing carrier is its own
  event with its own record), `OnLinkEchoFired` on the link's creator, `OnRedirectReceived` on the
  protector. The last fires for Covered as well as for a link, because they are one path and a
  trigger serving only one would be the two drifting apart at the first opportunity.
- **Gap 7, the moved amount.** `ScaleByLastMoved` reading `_lastMoved`, a **Dictionary keyed per
  caster from the start**, joining `_lastLedgerRelease` rather than the three single-field scalars
  beside it. `LastMovedAboveHpFraction` is the threshold half. A second scalar,
  `ScaleByLastDamage`, reads the broadcast-window `_lastDamageDealt`.
  - **What the arena can and cannot prove, stated rather than glossed.** It proves the scalar
    tracks the amount: halving the ward's share halves the follow-up strike, and the strike equals
    the share. It does NOT prove the per-caster keying, and no arena can — every write immediately
    precedes its own read, so one global would answer identically in any ordering a battle can
    produce. The keying is structural, against a failure mode this harness cannot construct.
- **Gap 8, the causing unit.** `TargetMode.BroadcastSource` and `ConditionSubject.BroadcastSource`.
  Distinct from `LastAttacker`, which resolves through the subject's `LastAttackerId` and so
  answers correctly only for a broadcast raised by a hit, naming the wrong body for one raised by
  a heal or a shield.
- **Gap 9, the wrong sign.** `SubjectNotDamagedByMeThisRound`, the exact mirror of
  `AlreadyDamagedSubjectThisRound`. **A general `negate` flag was rejected**: three fields that
  silently re-point all forty conditions, including the twenty-odd whose negation nobody has
  reasoned about — what "not TurnProgressAbove" means for a unit with no position left, or "not
  StoredRoleMatches" when nothing was recorded.

**A bug in the previous pass, found by an arena rather than by reading.** `DispatchLinkPassive`
was handed depth 0 at the funnel, matching the broadcasts beside it — but a passive answering "my
partner was hit" by striking its OTHER partner walks straight back in at 0 again. The gap-4 arena
overflowed the stack the first time it authored that with `oncePerBattle` false, which is the
natural shape of the link triggers rather than an exotic case. `_linkDispatchDepth` bounds it and
is handed to `TriggerPassive` as the depth, so one cap governs instead of two that could disagree.

**`ScaleByLastRemoval` carried a COUNT where every description says an amount, and that was the
real defect.** Verified before repairing, on real content at level 40: Cyrra's active healed **791**
before the `ScaledTerm` change (0.8 × Attack, the flag inert) and **1** after (0.8 × one entry
removed). Her text says *"the removed damage is converted into healing equal to 100% of that
amount"*; her talent I says *"converts only 60% of its removed damage"*. **Audited the whole
roster: two users, both hers, both wanting an amount, and nothing anywhere reading it as a
count** — which is what made changing the meaning the right repair rather than adding a sibling
scalar. A sibling would have left the mis-named one in place for the next author to reach for.
- `_lastRemovedStacks` became `_lastRemovedValue`, summed at all three removal sites (Cleanse,
  Dispel, RemoveStatus) as `RemainingDotDamage` — per-tick Magnitude × rounds left. Zero for
  anything carrying no damage, rather than a stand-in nobody authored.
- The JSON key keeps its spelling. `scaleByLastRemoval` always meant "scale by what the last
  removal took"; only the unit was wrong, and renaming it would have broken the two effects the
  repair exists to fix.
- `CheckRemovedValueScalar` measures it: a Burn of known magnitude and duration stripped and
  converted, healing **3216** at two rounds and **1608** at one. Halving the duration halves the
  heal, which is what proves it reads the REMAINING damage rather than one tick or a constant.

**Cyrra's active was stripping the FRONT enemy, not the most-burdened one.** `HighestDoTDamageEnemy`
meant "the enemy that has DEALT the most DoT this round"; her text asks for *"the enemy with the
highest remaining Burden damage"*. Different question — and because she converts what the removed
DoT would have dealt into healing, the pick decided how much she healed, not merely where she aimed.
- **Audited both damage-dealt modes.** `HighestDamageDealtEnemy` has one user, Hale, and he reads it
  correctly: *"move Quarry to the enemy that dealt the most damage that round"*. `HighestDoTDamageEnemy`
  had only Cyrra, who wanted the opposite. **So the meaning was sound and its use was wrong** — the
  reverse of the `ScaleByLastRemoval` case, and the audit is what told them apart.
- **Worse than a near miss.** `DoTDamageDealtThisRound` resets for everybody at `BeginRound` and only
  fills when a unit carrying that enemy's Burn takes its own turn, so at Cyrra's turn it is normally
  zero across the whole enemy line and the mode collapses onto the first living body. She was not
  stripping the wrong burning enemy; she was stripping the front one, and often one carrying nothing.
- **Added `TargetMode.HighestPendingDoTEnemy`** — the enemy carrying the most DoT damage still
  queued on it, ranked with `Sim.RemainingDotDamage`, the same helper `_lastRemovedValue` sums when a
  removal happens, so "which enemy has the most to remove" and "how much was removed" cannot drift
  apart. Nobody when no enemy carries any, rather than falling through to the front body.
- **Renamed `HighestDoTDamageEnemy` to `HighestDoTDealtEnemy`**, same ordinal, meaning untouched.
  That name was the trap and it caught somebody; it now cannot be misread for the carried-DoT
  question sitting next to it. No content uses it.
- **A new guard, because the rename made a silent failure live.** `EnumUtil.Parse` falls back to the
  default rather than throwing, so a file still naming the old spelling would aim at the front enemy
  without a word. `CheckTargetModeStringsParse` reads the content JSON as text — the parsed database
  is where the evidence has already been destroyed — and asserts every authored target string
  round-trips through `TargetMode`. It read 554 strings, and asserts it read some before reporting,
  for the reason the role scan does.

**The sweep was blind to all of single-target targeting, and the Cyrra fix is what found it.**
Correcting her mode moved **none** of her sweep lines. Measured, not assumed, by reverting her and
re-running. Two faults in the arena, both now repaired, and all 105 baseline lines move as a result:
- **The warden's Taunt was permanent** — re-applied every turn — and **the anchor overrides every
  single-enemy target mode there is**. Every hero that picks one enemy was resolving onto the warden
  regardless of what its kit asked for. Its Taunt is now a BattleStart application lasting two
  rounds and never renewed: the anchor path is still exercised, and the rest of the fight lets a kit
  aim where it says it aims.
- **Every enemy carried identical DoT**, so a carried-DoT pick and a front-enemy fallthrough
  resolved to the same body. The back enemy now carries a long shallow self-Burn nobody else has,
  which costs it about 2000 HP of 300000 across a fight and makes a whole axis of targeting visible.
- **Re-verified after the repair:** reverting Cyrra's mode now moves exactly her five lines and
  nobody else's. That is the sweep doing the job it was built for, on the change that exposed it.

**Shipped: the authored-hero sweep, and the reason it had to exist.** The 24-stage fingerprint
sweep fields a fresh profile, which deploys three starters — so it measured **three of the
twenty-one authored heroes**. "0 of 72 fingerprints moved" was therefore true of a change that
altered two other heroes outright. The criterion was weaker than it read.
- `Tools/DevHarness/hero-sweep-baseline.txt`, 105 lines: every authored hero × 5 seeds, in one
  fixed arena, hashed FNV-1a over the whole event stream with the hero id in plain text.
- **A golden file, deliberately.** The stage sweep re-runs a seed twice and asserts the two agree,
  which proves reproducibility within one build and says nothing about whether this build differs
  from the last. Only a committed record answers that. It sits beside `doc-lint-baseline.txt`.
- **A MOVED LINE IS A BEHAVIOUR CHANGE AND NEEDS A STATED REASON, NOT A REGENERATE** — which hero,
  which clause, why the new behaviour is right. `EMBERFALL_REGEN_HERO_SWEEP=1` exists so an
  intended change lands in one step; reaching for it to quiet a surprise is how a guard stops
  guarding.
- **Neutral purpose-built fillers, not heroes from the roster.** Four stat-sticks with no passive,
  no talent and an unaffordable active, loaded from their own database and handed over on the
  `HeroInstance`, so they never enter `heroes.json`. Real heroes as fillers would mean a change to
  any filler's kit moved all 21 lines at once. A standing check asserts no two heroes share a
  fingerprint at the same seed, which is what proves each line measures its subject rather than
  the squad around it.
- **Real balance, not a zero-variance one** — the opposite of what the small mechanic arenas use
  and right for the opposite reason. Those isolate one rule and want no noise; this wants
  sensitivity, so every hit draws from the RNG stream and a change that merely shifts consumption
  moves the hash instead of hiding inside a zeroed term.
- **Cost, measured:** 105 battles, **~25 ms**, against a harness that runs in 6.9 s. Full
  build-check went 9.0 s to **10.4 s**. The baseline file is 4.6 KB.
- **The honest limit, stated in the check's own output:** it covers each hero's behaviour IN THAT
  ARENA — one squad, one enemy line, five seeds. A clause needing a Taunt enemy, a particular
  aspect matchup, a second copy of its own hero or an ally it does not have here is still
  unmeasured. It raises coverage from three heroes to twenty-one; it is not proof that a kit does
  everything its description says.

**THE OTHER BEHAVIOUR CHANGE, and it is larger than it first looked.** `Heal` and `Shield` now
honour the `ScaleBy*` family through a shared `ScaledTerm`. They read it nowhere before, so a Heal
or Shield authoring one of those flags computed off plain Attack and the flag did nothing at all.
**Six shipped effects author one, across four heroes, and TWO ARE LIVE ABILITIES** —
`brenna_deep_resolve` (passive1, a Shield off `scaleByLastBanked`) and `cyrra_bury_the_burden`
(active, a Heal off `scaleByLastRemoval`). The other four are talents, inert until selected. Every
battle Brenna or Cyrra fights changes; no fingerprint moves only because neither stands in the
sweep's starter squad, which is coverage rather than safety. The count is pinned, so another
cannot appear unnoticed. Left in rather than reverted, because the flags are authored
intent and silently ignoring them is the older bug.

**The pin moved from 6 to 7 when Rovan was authored**, which is what a pin is for.
`rovan_deflected_conversion` is a live passive Shield off `scaleByLastDamage` and the first entry
on that list written AFTER the flag started working, rather than caught by it. An eighth still
means somebody authored a flag that used to be inert.

### Batch six: three gaps built

Two things shipped on it, in order: the three loose ends the nine-gap pass left unwired, and
then the four heroes those fixes unblocked.

**First, the three loose ends.**

Three of the eleven were the same mistake in the nine-gap pass — a mechanism built, its hook left
unwired — and they are fixed here. 72 of 72 fingerprints unmoved, 105 sweep lines unchanged, the
same 11 harness reds, three new count-based arenas.

- **A link's charge is now spent by the TRIGGER path.** `SpendLinkCharge` was called only from the
  Redirect, Echo and Deflect funnel branches, so a link read by `OnLinkedUnitHit` kept its charge
  and answered every hit for the link's whole life. `TriggerPassive` now reports whether anything
  fired — one caller reads it — and `DispatchLinkPassive` takes a charge **only when a passive
  actually answered**. A holder with nothing listening, or whose listener was refused by its own
  once-per-round clock, has not used its record and does not pay for the event. Measured: one fire
  against the uncharged control's five, one `Linked` expiry, and **zero** expiries in a third run
  where the link is charged and nobody listens.
- **`EffectKind.EchoDamage` now raises `OnEchoFired`** on its caster, and the trigger is renamed
  from `OnLinkEchoFired` and widened to cover both routes — same ordinal, nothing authors it.
  "Whenever his attack triggers against a secondary target through Redirecting Shot **or** Change
  the Course" is one sentence and one passive; a trigger that heard the link half and not the
  effect half split one description in two. Measured: four fires against four echoes, and zero in
  a one-enemy control where the echo never fires.
- **`Deflect` now goes through `RedirectShare`** instead of calling the funnel itself, which is the
  divergence the extraction existed to end. **Covered's six shipped effects are unaffected: the
  helper's body is untouched, this adds a third caller.** Two deliberate consequences of going
  through it — the share is delivered with `critical` false, as Cover's and Redirect's always have
  been, and the rule owner is recorded as the link's creator. The remainder is still discarded
  after the call, which is the one thing a deflect does that a ward does not. Measured: four
  `OnRedirectReceived` fires against four shares, and the aimed-at hero still takes zero.

### Batch six: Talren, Vaelis, Nysera and Rovan authored

Talren, Vaelis, Nysera and Rovan carry full kits. The ten clauses two passes stopped on were
closed three ways — **three engine additions, five description edits, two authoring idioms** — and
what could not be closed is named at the end rather than approximated into the content.

**72 of 72 stage fingerprints unmoved**, and that claim is now reproducible rather than
remembered: `EMBERFALL_DUMP_STAGE_FP=1` prints all 72, so before-and-after is a diff of two runs.
**The sweep went from 105 lines to 125** — the four new kits, each distinct from every other hero
at every seed. Harness reds went from 11 to 32; all 21 new ones are dormancy tripwires reading
"no shipped effect uses X", and every one of them now has a user, which is what authoring these
four means. No check that measures behaviour is red.

#### Three built, and each one is measured

- **The redirect's OWNER hears it: `PassiveTrigger.OnRedirectSent`.** A redirect has three parties
  — the body it came off, the body it landed on, and the hero whose ward or link moved it — and
  only the second had a hook. Raised in `RedirectShare` beside `OnRedirectReceived`, with
  `_lastMoved` for the owner already holding the share, and **skipped when the owner IS the
  destination**, which is every ordinary Covered ward: that unit has already been told, and firing
  both would have one hero answer one event twice. Measured at four fires against four shares in
  the split arena and zero in the ward control.
- **`moveDuration`: a moved status can be re-clocked as it lands.** Zero keeps the entry's own
  remaining rounds, which is every move authored before this and the guarantee that a move creates
  no value. Six abilities move an UNKNOWN set of statuses and name a duration in the same breath,
  and the remove-and-reapply idiom cannot serve them — an `ApplyStatus` has to name the kind it
  applies, and these do not know it. Magnitude, `Stored`, charges and every record still cross
  untouched: only the clock is authored. Measured at 1 round against the control's 6, same
  magnitude both ways.
- **`EffectCondition.SubjectRoleIs`: the engine can ask what a unit IS.** It could test HP,
  statuses, stacks, energy, speed, shields, action history, turn position and what a mark recorded,
  and it could not ask whether a body is a Mender. The nearest thing, `StoredRoleMatches`, compares
  a role somebody previously WROTE DOWN against a constant. Reads `CombatUnit.Role`, rebuilt from
  content every battle, so it reaches no save byte. Measured by a role-gated bonus landing on the
  Bulwark and not on the Striker in the same blow.

#### Five description edits, in `import/Heroes.json`

Pinoy's words, changed only where the clause asked for something the engine does not have and the
nearest true sentence is as good a hero. Each is a REWORDING, not a deletion.

- **Talren II** recorded "one additional enemy with the lowest HP" — a third body that the first
  two records must not already have taken, and nothing can exclude an already-recorded body from a
  pick. Now records **the highest-HP enemy**, which no other clause of his competes for, and the
  extra strike goes to the recorded target with the highest present HP.
- **Nysera's first passive** read "each Absence increases her damage **against enemies below 50%
  HP** by 5%". `OutputModStatus` filters on marks and nothing else, and expressing the HP gate as
  a separate additive hit runs into the linear-per-stack problem instead. Now "each Absence
  increases her damage by 5%", which is the in-pipeline modifier and so rides a crit.
- **Rovan's basic** turned part of a Deflected enemy's blow into a Shield on him **instead** — an
  attacker-keyed damage REDUCTION, which nothing in the engine does (`Vulnerable` is source-keyed
  and only increases). The "instead" is gone: he gains a Shield equal to 20% of the damage dealt,
  the first time that enemy damages an ally each round.
- **Rovan III** sent the expiring Shield to the next-lowest-HP ally "instead of returning it to
  himself". `ApplyDelta` moves numeric fields only, so a talent cannot override a `TargetMode`.
  Now he **also** grants that ally a Shield worth 8% of his Max HP, and the return still happens.
- **Vaelis's first passive and talent III.** A fact about one unit cannot be stored on another —
  `RecordFact` writes the subject's fact onto the subject's own entry — so "records the triggering
  ally's role" and then "an ally in a different role than the previously recorded role" could not
  be brought together. The passive now names its three role groups outright
  (Bulwark/Vanguard, Mender/Warden, any damage role), which `SubjectRoleIs` banks into three
  counters at the moment Departure triggers, and talent III fires **from a Mender or Warden ally**.

#### Two closed by authoring rather than by engine work

- **Linear per-stack scaling.** `PerStack` is `Power x (1 + p*n)` and "35% of Attack per Route" is
  `0.35n`. Talren III is three gated effects at 0.35 each, one per Route threshold — the shape
  Kael's Rubble already uses. No engine change, and no description change either.
- **`EnergyGain` reads no `ScaleBy*`.** Rovan II grants "8 Energy for every 10% Max HP Shield
  moved, up to 16", which is two grants gated on `LastMovedAboveHpFraction` at 0.10 and 0.20. The
  cap is that there are two of them.

#### The three live approximations, measured before and after

Each was a shipped clause saying "when damage is redirected" wired to `OnDamaged`, which fires on
every blow. `CheckRedirectApproximations` runs each on the real roster in the sweep arena, twice —
as it ships, and with the same definition patched back in memory to what it replaced. The pair is
the evidence; a fire count alone says nothing.

- **Marrow II, "the attacker loses 5 Energy":** 105 fires against 110 blows before — every blow
  that did not kill him — and **16** after. Eighty-nine drains the clause never asked for.
- **Nereia's first passive, "receives redirected damage OR heals an ally below 40% HP":** one
  `OnDamaged` passive counting 171 blows and **no heal at all**. Now two halves of one sentence:
  **22** on shares received, **87** on heals to an ally under 40%.
- **Nereia III, "80% of the redirected damage":** it was 80% of ATTACK, the flag absent. 19275
  total across five seeds before, **12255** after, now that `scaleByLastRedirect` reads what
  Change of Course actually moved.

#### The sweep's seed is keyed to the hero ID now, and that cost one regenerate

The seed was `4400000 + index * 97 + seed`, and the list is sorted by id — so **authoring a hero
re-seeded every hero alphabetically after it**. These four moved twenty lines belonging to Rheia,
Seraphine, Velis and Zella, whose kits nobody had touched. Measured rather than assumed: with the
four still placeholders, the same engine change moved **exactly Nereia's five lines and nobody
else's**, which is also the proof that the Marrow/Nereia rewiring touched only its own heroes.
Marrow's own lines did not move because his is a talent and the sweep selects none.

A guard that cries wolf on every insertion gets regenerated, and a baseline regenerated to quiet a
surprise has stopped guarding. Keyed to the id, a hero's seeds are its own for as long as it keeps
its id. Every line in the baseline moved once, on this pass, and that is the last time an
insertion moves one.

#### Named, not approximated

- **Nereia III's cap.** "This damage cannot exceed 15% of Nereia's Max HP" has no field to live
  in: `MaxHpCap` ceilings the `TargetMaxHpRatio` term against the TARGET's health, and nothing
  bounds an amount against the CASTER's. Measured before leaving it: at level 40 in the sweep
  arena the cap is 1955 and the largest single hit the talent dealt is 1383, so it does not bind
  there — but it is uncapped, and an overkill big enough would pass it.
- **Vaelis's basic re-arms on a stale body.** "If Vaelis attacked a different enemy on his previous
  turn" is guarded with `SubjectIsMyPreviousTarget`, which tests that a previous target EXISTS.
  `PreviousTargetId` is only written when the target actually changes, so on a turn where he
  strikes the same body as last turn the engine cannot tell that from having struck it once, and
  Departure re-arms on the older body. The engine's own target history collapses repeats; the
  difference is not expressible against it.
- **Nysera's concealment chain is unexercised by the sweep arena.** `AUTHORED-KIT EXERCISE` reports
  `nysera_unaccounted_for 0`: her Mark goes on the highest-Attack enemy, that enemy aims at the
  lowest-HP ally, and at level 40 she is never it — so Vanishing Mark's condition is false all 80
  times its trigger reaches her. The concealment rule itself is engine code with its own arena;
  what is unmeasured is her chain through it. `vaelis_opening_moves 0` is the same kind of fact:
  no enemy dies in that arena.

#### Tooling repaired along the way

- **The enum-string scan covered one enum of fourteen.** It existed because a `TargetMode` rename
  made a silent failure live — `EnumUtil.Parse` falls back to the default rather than throwing —
  and the same trap is set on `condition`, `trigger`, `status` and eleven others: a misspelled
  condition never gates, a misspelled trigger never fires, and both look authored. It is
  structural now rather than textual, because `kind` means `EffectKind` inside an effect and
  something else on a unit. **554 strings scanned before, 2534 now**, all of them members.
- **`validate_heroes.py` was blind to every hero using the nested `skills` block.** `_get_skills`
  returned that block wholesale, so an engine-format hero carrying one had no `basicAttack` as far
  as the validator could see — it reported that, then checked the star shape against a hero it
  could not read. Seven heroes were authored that way before anyone noticed. The block is an
  overlay that cannot shadow a flat slot now: 70 findings became 62, and all seven read OK.
- **`AUTHORED-KIT EXERCISE`**, a report and deliberately not a guard. The sweep proves a line is a
  kit's own and has not moved; it cannot say the kit DID anything, because a passive wired to a
  trigger nothing raises fingerprints exactly like one that fires every round. Four kits on six
  triggers this roster had never used is where that distinction matters most.

### Batch seven: four gaps built, and Kiva, Sylven, Merek and Oris authored

Kiva, Sylven, Merek and Oris carry full kits, and Zella's shipped `Nothing Stays Settled` was
repaired alongside them. Off batch six with `main` merged in, so the roster source file is
tracked here.

**The 72 stage fingerprints MOVED for the first time in these passes, and the reason is Kiva.**
She is one of the three starters the 24-stage sweep deploys, so replacing her placeholder with a
real kit necessarily moves every stage battle. Attributed rather than assumed: reverting Kiva
alone to her placeholder and re-running reproduces batch six's 72 fingerprints **byte for byte**,
so nothing else in this pass — five engine changes, three other heroes, Zella — moves a stage
battle. **The sweep went 125 → 145 lines**, the twenty being the four new kits, with no existing
line moved.

#### Four gaps built, each measured

- **`TargetMode.LowestEnergyEnemy`.** The enum had `HighestEnergyEnemy` and `LowestEnergyAlly` and
  never the third corner. Two of Oris's clauses ask for it by name.
- **`transferDuration`.** The single-kind sibling of `moveDuration`, missed when that was built.
  Measured at 2 rounds against a control's 7.
- **`preventExtend`.** Stamps the entry, not the caster, so the refusal travels with the status.
  Refused silently: a skipped entry is not counted, so the extension event still reports what
  actually moved.
- **`OnKill` fires inside the defeat window.** It used to fire after `Statuses.Clear()` and after
  `_defeated` had been restored, so it could not ask one question about the body it had just
  killed. Raised at the call site rather than moved into the `!_inDefeatDispatch` block, because
  that block is skipped for a re-entrant death and OnKill must still fire for one. Measured: a
  payout gated on the corpse's mark pays out, and pays nothing when the mark is absent.

**Nothing authors OnKill in shipped content, and that was measured rather than asserted:** with
all four gaps built and the content untouched, 72 of 72 stage fingerprints and 125 of 125 sweep
lines were unchanged.

#### Two things the build found that were not on the list

- **`EffectDef.Clone()` was dropping nine fields.** Clone is not a debug helper — talent overrides
  and appends rebuild a modified ability through it — so a field missing from it is silently lost
  for exactly the players who select that talent. Vaelis's talent I appends to a basic whose
  `LinkUnits` sets `linkMutual` and `linkTransfer`, so Departure stopped being a mutual link for
  anyone who took it; his talent II overrides the two `MoveBuffs` effects carrying `moveDuration`,
  the field that talent is about. A reflection guard now sets all 81 public fields to non-default
  values, clones, and compares, so this class of bug cannot come back.
- **`TransferStatus` refused a corpse, which is the only thing content uses it for.** `!target.Alive`
  turned away every transfer off a defeated body — and `TargetMode.DefeatedUnit` is the only target
  Zella's and Sylven's transfers name. **Her passive has been in the game since batch five and has
  never once moved a status.** The pre-clear defeat window exists precisely so a status can survive
  its carrier's death; the door into it was bolted. Now the one dead unit accepted is the one the
  window is currently about, so every other transfer refuses a corpse exactly as before.

#### Zella's repair, measured — and why her sweep lines did not move

Her text: *"transfer its Residue and recorded action history to the highest-HP enemy **for 2
rounds**. Transferred Residue **cannot be extended**."* Neither clause was in her content, because
`TransferStatus` had no field for either, and the omission was silent.

On her real kit, in an arena where a body actually dies, with the two fields stripped back off in
memory for the control:

- the transfer fires in both runs (1 / 1)
- **BEFORE: the moved Residue landed with 6 rounds. AFTER: 2.**
- **BEFORE: an ExtendStatus stretched it — 1 entry. AFTER: 0**, with the other Burn on the same
  body still extended, so the refusal is the entry's and not the caster's.

**Her five sweep lines did not move, and that is a fact about the arena rather than the repair.**
The sweep's enemies have 180,000 HP and more; nothing dies in it, so `OnEnemyDefeated` is never
raised and her passive is never reached. The authored-kit exercise report says the same about
Sylven's `persistent_edge 0`. **The sweep is blind to the whole defeat-triggered family** — Kiva's
two talents, Zella, Sylven, Vaelis, Merek, Rovan — which is the same shape of blindness the Cyrra
pass found in single-target targeting. It is named here and deliberately NOT fixed in this commit:
giving the arena a killable body moves all 145 lines, and this commit's claim that nothing but the
four new kits moved would stop being checkable.

#### One reorder, asked rather than chosen

Sylven's Bleed *"records the target's last positive effect **before** it takes damage"*, and the
engine recorded after the tick. Put to the author as a four-line reorder or a two-word edit; the
reorder was chosen, so the record is now taken on the board as it stood before the tick landed and
a Shield the Bleed destroys is still what gets recorded. No Burn in shipped content carries a
`TickRecord`, so nothing moved underneath anyone.

#### One scalar, because Sylven's core needed it

`LedgerDeposit` kept its own inline list of `ScaleBy` flags and had never gained
`ScaleByLastRemoval`, so a Scar Record deposited "the Bleed's remaining damage" would have banked
a number from a different question. **Not** routed through the shared `ScaledTerm`, which would be
the tidier fix: the inline list multiplies by Power for release and banked and does not for
redirect, and `brenna_deep_resolve` is a shipped `LedgerDeposit` authoring `scaleByLastRedirect`.
Sharing the resolver would have changed a live passive. The divergence is left standing and named.

#### Five description edits, in `import/Heroes.json`

Eight of the file's 374 descriptions moved; the diff is eight lines.

- **Merek's basic** drained 15 Energy after an active resolved. Casting sets Energy to 0, so it
  took nothing from an empty bar: now a 10% turn-progress delay. **His talent I fell with it** —
  it answered "when Anticipated removes Energy" and gated on an absolute Energy threshold, which
  is a gap left unbuilt.
- **Kiva's talent II** named an ability she does not have: *No Way Back* → *Cut the Escort*.
- **Kiva's basic** gave Forsaken immunity to redirection "from another enemy"; nothing in
  `enemies.json` applies Covered or creates a link, so it guarded nothing. Forsaken is a marker,
  which is what the rest of her kit reads it as.
- **Oris** measured time in "% of the normal turn interval" where every other hero says "% turn
  progress", and the engine has one primitive behind both.
- **Oris's talent III** asked for the enemy whose Energy moved most during the sequence — per-unit
  delta tracking plus a ranking mode, the most expensive gap on the list, for one talent. It now
  names the body the second altered attack struck, which is that body.

#### Ten sub-clauses authored as nothing, each blocked on a gap left unbuilt

Named rather than approximated into the content, and listed in `Tools/_author_batch_seven.py`:
Kiva's "since Kiva's last turn" and her "up to 130% of Attack" cap; Merek's two swap riders (one
of them his whole talent II), his recorded-progress payout, and his round-start designation;
Merek's basic answering `OnEnemyActive`, which is raised before the cast resolves where his text
says after; Oris's talent II, both halves gating on absolute Energy; Oris's "once every 2 rounds";
Sylven's Healing Reduction and his "+20% on a transferred Bleed".

### The sweep can see a defeat

**All 145 sweep lines moved, and the cause is the arena.** The commit contains one source file
and the baseline it regenerates — no content, no engine — so nothing else could have moved one.
Proved rather than argued: the PREVIOUS harness binary, run against this same content, still
reports *"all 145 sweep fingerprints match"*. Old arena plus this content is the old baseline; new
arena plus the same content is 145 new lines.

**Nothing ever died in it.** Every body in the enemy line had 180,000 HP or more, so
`OnEnemyDefeated` was raised in none of the 145 runs and the sweep was blind to every clause that
answers a defeat. Three shipped passives live there — Zella's `Nothing Stays Settled`, Sylven's
`Persistent Edge`, Vaelis's `Opening Moves` — and all three read **0** in the exercise report.
Zella's had been inert in the engine for two batches and the sweep had no opinion about the repair,
because it had never once reached the rule.

**The self-buffer is now the body that dies, rather than a sixth body being added.**
`_cfg.MaxTeamSize` caps an enemy line at five and takes the first five, so a sixth entry is not a
sixth enemy — it is the warden silently dropped, and with it the Taunt anchor and the long shallow
Burn the previous two repairs to this arena put there. That was tried first and measured: the line
kept five bodies and the warden was gone. The straggler carries the buffer's self-AttackUp, so the
buff-gained path is raised as often as before; it stands first in the line and lowest in HP, which
is what makes it the body `FrontEnemy` and `LowestHpEnemy` clauses find, so the corpse carries the
marks and Bleeds that the defeat clauses then read.

**It dies on a schedule, not on hero damage, and that is the part worth stating.** Hero output in
this arena is far smaller and far more varied than it looks — a whole fight puts about 7,000 damage
into a front body — so no fixed HP both survives a Striker's opening blow and falls to a Mender's
whole fight. Measured at 15,000, 40,000 and 80,000 authored HP: nothing died at any of them. It now
carries a `TurnStart` passive that deals four times its own Attack to itself, so it falls on its
second turn in **every** run regardless of who is standing opposite, and a new check asserts that
per run rather than in aggregate — one hero failing to finish it is exactly the failure this is
tuned against. Self-damage rather than a self-Burn, deliberately: a heavy Burn on it would have
made it the enemy carrying the most pending DoT and taken that distinction off the warden, undoing
the Cyrra repair.

**What now fires that did not:** `zella_nothing_stays_settled` 0 → **5**, `sylven_persistent_edge`
0 → **5**, `vaelis_opening_moves` 0 → **5**, once per seed. Rovan's `OnAllyDefeated` half already
fired and still does (18). **Kiva's and Merek's defeat clauses are talents and still cannot fire
here**, and no arena change fixes that: the sweep selects no talent, which is why the exercise
report excludes them.

The 72 stage fingerprints are untouched — the hero-sweep arena is not the campaign — and the harness
red list is identical, line for line, at 35.

### Target restriction, and the field-by-field copier audit

**A rule saying a unit may not pick a particular body.** Engine only; no hero is authored on it.
**72 of 72 stage fingerprints unmoved and 145 of 145 sweep lines unchanged**, both dumped and
diffed against `main` rather than recalled — which is the claim that matters, because this sits on
the path every fingerprint measures and all 29 authored heroes and every enemy resolve targets
through it.

**The primitive, not one clause.** Three descriptions say a unit may not pick something — the same
target twice in a row, a unit carrying a status, the unit it picked last round — and all three are
one shape: a predicate on a candidate, owned by the picker, asked at pick time. `TargetBan` is
`None / LastTarget / LastRoundTarget / CarryingStatus`, declared on a `PassiveDef` and adopted onto
the unit the way `OutputModStatus` already is, because a rule of this kind is a property of the
unit and not of one ability.

`LastRoundTarget` needed a third memory. `LastTargetId` is overwritten as each blow is set up, so
it names the body being hit right now; `PreviousTargetId` is the last DIFFERENT body and is not
written at all when a unit hits the same one twice. `LastRoundTargetId` is snapshotted in
`BeginRound`. The arena proves the two are not one rule twice: over the same fight, `LastTarget`
changes body **7** times and `LastRoundTarget` **3**.

#### Where it sits: with concealment, before the anchor, and able to veto it

The filter rides with `Concealed` at all eleven single-target sites — one helper, `Rejected`, asks
both questions — and is applied to the Provoked branch and to the Taunt anchor as well.

**A Taunt holder the picker may not pick stops answering for its side.** That is the placement
concealment already has in the same method, for the same reason; a restriction the anchor outranked
would be a rule any enemy could suspend by taunting, and a compulsion to attack a body you are
forbidden to attack is a contradiction the engine already resolves in favour of the exclusion.
Measured: with the front enemy taunting, the control puts 1608 into it and 0 into the back body;
with the restriction naming the taunter, 0 and 1608.

**It governs picks, not sweeps.** `AllEnemies` takes a side rather than picking, and a ban that
thinned a sweep would be damage immunity wearing a targeting rule's clothes — again the rule
concealment already set. `RandomEnemy` is the one single-target mode that goes through the
multi-target collector, so it filters before the draw: the roll is over the legal set.

#### What a unit with no legal target does: it picks anyway

The restriction is dropped for that one pick. The alternatives were a turn that evaporates and a
pick made arbitrarily; a fight where one side cannot act does not end, it runs to `maxRounds` and
reports a result no decision produced, and an arbitrary pick is not definable in a simulation that
must replay identically. **This is exactly the trade concealment makes one method down** — "the
last body is always targetable" — decided the same way and for the same reason.

The retry runs only when the ban actually refused somebody, so a mode that legitimately resolves to
nobody does not resolve twice, and only for a unit carrying a restriction at all, so nothing in
shipped content reaches the second call and no mode that draws from the RNG stream can draw twice.
Measured: with every enemy carrying the forbidden status, the blow lands for **1608**, the same as
the unrestricted control — the rule is dropped, not bent.

#### It was not a second copy. It was a third, and now the audit is standing

Asked before merge whether `ClonePassive` and `EffectDef.Clone` were the complete set, the answer
was no. Searching for the SIGNATURE of the bug — a run of assignments whose left and right sides
name the same member — turns up sixteen such runs in six files. Split by whether the copy is
same-type or a projection:

**Same-type copies, where every field must be assigned — four of them, now all complete:**

| copier | type | was |
|---|---|---|
| `EffectDef.Clone` | EffectDef, 81 fields | dropped 9 |
| `ClonePassive` | PassiveDef, 26 fields | dropped 3, then 2 more |
| `CloneAbility` | AbilityDef, 7 fields | complete |
| `MoveStatus`'s carry block | StatusInstance, 32 fields | **dropped 9** |

**`MoveStatus` is the one shipped content can reach.** `Ledger` is not harmful, so `MoveBuffs`
moves it; Vaelis's active moves positive effects between two enemies and Sylven's Scar Record IS a
Ledger. A moved one arrived with its stored damage and with `AutoRelease` off, along with every
other rule about how it banks and what it mitigates — **a record that still remembered the number
and had forgotten it was supposed to pay it out.** The carry block's own comment promised that
everything the entry recorded travels with it; what it recorded did, what it was told to do with
it did not. Measured now: a Ledger left alone pays 500 into its holder, and a Ledger moved to
another body pays the same 500 into the new one.

The other two, `Overrides` and `Appends` on `ClonePassive`, no passive in content carries — a
passive that is the TARGET of a talent is not itself a talent. Copied anyway, because "complete
except where somebody has checked that it does not matter" is how the other three got into the
state they were in.

**Cross-type projections are deliberately NOT in the table** — `CombatUnit.FromDef`,
`StatMath.Build`, `CampaignWaveGenerator.BuildBattle` (21 fields) and `ProvingGenerator.GhostOf`
all read one type and write another, and a field they leave behind may be correct. They are named
here so the next reader knows they were looked at rather than missed.

The audit that found the third one is kept as a check: it reads each type's public fields and each
copier's body out of the sources and asserts every field is assigned — 149 fields across the four —
with the four `AddOrRefresh` sets whitelisted for `MoveStatus` and a list counted as copied when
the body adds to it.

### Batch eight: ten gaps built because a clause asked

**Every clause batch seven authored as nothing is authored now.** 72 of 72 stage fingerprints
unmoved; **5 of 145 sweep lines moved, all of them Merek's**, and that is the whole of the
movement in this pass.

#### Ten gaps, built because a clause asked and not because enough clauses asked

The judgement that some of these were not worth building for a single want was withdrawn, so
where a gap serves one clause it was built anyway and is marked here:

| gap | built as | wants |
|---|---|---|
| absolute Energy | `EnergyAtLeast` / `EnergyBelow` | Oris II, both halves |
| partial healing reduction | `StatusKind.HealingReduction`, read beside `HealSuppression` | Sylven III, Demos |
| readable turn-shift amount | `_lastTurnShift` per caster + `scaleByLastShift` | Merek p1 — **one clause** |
| naming the unit a swap moved | `SwapAdvancedUnit` / `SwapDelayedUnit` | Merek's active and II |
| magnitude change on transfer | `transferMagnitude` | Sylven p1 — **one clause** |
| healed-or-shielded since my turn | `SubjectHealedSinceMyTurn` / `SubjectShieldedSinceMyTurn` | Kiva's active — **one clause** |
| a cap in the caster's currency | `attackCap` | Kiva's active, Merek p1 |
| the round's own boundary | `PassiveTrigger.RoundStart` | Merek p2 — **one clause** |
| the far end of an enemy cast | `PassiveTrigger.OnEnemyActiveResolved` | Merek's basic — **one clause** |
| a cadence on a one-off blow | **no engine work** — `PassiveLimit.EveryNRounds` already existed, and the talent carries both the marker it reads and the limit | Oris III |

**`SubjectRoleIs` stays at ordinal 40.** The first attempt inserted the four new conditions before
it and moved it to 44; ten shipped effects of Vaelis's read that member, so they were moved to the
end of the enum and a pin now asserts it.

#### What moved, and what did not

**Merek's five lines**, for four changed clauses at once: First Claim is designated at the start of
the round rather than at his turn (`merek_first_claim` 25 → 28 fires), Anticipated answers the far
end of a cast, the swap now marks the body it pushed back, and his basic carries the
recorded-progress blow (`merek_unsettled_timing` fires twice in the sweep).

**Kiva is a starter and her stage fingerprints did not move**, which is worth stating rather than
assuming: her changed gate is "shielded or healed since my last turn", and she acts before the
arena's healer every round, so the stamp it reads is always the previous round's and the gate is
false either way. The `attackCap` under it does not bind at that scale either.

**Sylven's and Oris's lines did not move** because everything they gained is a talent, and the
sweep selects none.

#### Two gaps from the list that are NOT here

Gaps 12 and 13 of the batch-seven survey — redirect immunity and Energy-delta ranking — serve
clauses that no longer exist: batch seven's description edits removed Kiva's "cannot receive
damage redirection" (nothing in `enemies.json` can protect another enemy, so it guarded nothing)
and reworded Oris III away from "the enemy whose Energy changed the most". Building them would
mean restoring two clauses of Pinoy's text that were deliberately retired. Named here rather than
done quietly; if those clauses come back, both gaps are still unbuilt.

### Cast cancellation

**An active is now a thing with a state between declaration and resolution.** Engine only.
**72 of 72 stage fingerprints unmoved and 145 of 145 sweep lines unchanged**, dumped and diffed
against `origin/main` — and this is the first pass where that was in genuine doubt, because it
changes the turn loop rather than something hanging off it.

**The declaration event already existed.** `AbilityCast` has been emitted before a single effect
ran for the life of the project; what it did not do was leave anything behind that could be
stopped. Three fields on the simulation are that thing — the caster, the ability, and whether it
has been cancelled — set at declaration, readable by anything that wants to answer a cast, and
cleared on every exit from the turn. **No event is added to an existing battle and none is
reordered**, which is why the two numbers above hold.

#### The three decisions, and why

- **Declaration is the caster and the ability, not the targets.** Targeting in this engine is
  per-effect and happens as each effect runs: `AllEnemies` resolves at the second effect against
  whoever is standing by then, and half the roster depends on that. Snapshotting "the cast's
  target" at declaration would mean moving targeting out of the effects and into the declaration,
  which is a different engine and would move every fingerprint in the game.
- **A cancelled cast refunds nothing.** The energy is spent at declaration, three lines before the
  window opens, and it stays spent. That is what makes an interrupt worth a turn rather than a
  delay, it is the reading `EffectKind.Interrupt` already has — it empties a bar and gives nothing
  back — and a refund would be the only path in the engine that hands energy to a unit nobody
  granted it to.
- **A cast that loses its target mid-flight is not cancelled by that.** Only `CancelCast` cancels
  one. A body that is gone resolves to nobody for the effect that wanted it and the rest of the
  ability carries on, which is exactly what every AoE that kills something with its first effect
  has always done. Cancelling on target loss would change the behaviour of shipped content.

#### What it buys, and it is four things rather than one

`CancelCast` is the interrupt. `PassiveTrigger.OnCastDeclared` is the window, raised on **every**
living unit rather than broadcast to one side — `OnEnemyActive` is the same moment shown to the
caster's opponents, and a declaration is a fact about the board. Anything the window raises
resolves before the cast does, so "damage that lands before the cast it answers" is an ordering
rather than a new mechanism. `PassiveDef.TriggerAbilityId` names the ability a reaction answers,
because an id is the only thing that identifies one uniquely. `EffectCondition.SubjectIsCasting`
lets an ordinary effect ask whether the body in front of it is mid-cast, which is "an ability that
changes based on what the enemy is about to do".

`BattleEventType.CastCancelled` is appended at 21, the only place a member can go: the fingerprint
folds `(int)Type`. Three older guards claimed the event enum was "untouched"; their pins were
right and their prose was not, and both now say what they actually guarantee.

### The three Displaced primitives

**The three things Dahlia was stopped on.** Engine only. **72 of 72 stage fingerprints unmoved,
145 of 145 sweep lines unchanged**, dumped and diffed against `origin/main`.

- **A restriction that arrives mid-battle.** `TargetBan` was the right rule attached to the wrong
  thing: adopted from a `PassiveDef` in `AddPassive` and written nowhere else, so it was a standing
  property decided at battle start. `StatusKind.Restricted` carries `BanKind` and `BanStatus` on
  the ENTRY — the shape `Disrupted` already uses, where a status instance holds its own parameters
  and the site that enforces them reads it there. **The passive-declared form is untouched** and
  its arenas still pass; `TargetBanned` consults the standing form first and the entries only if
  there is none, so the two share one switch rather than growing a second copy that could disagree.
  Measured: the holder moves off the body it just hit while the entry lives, and goes back to a
  three-blow run on one body once it expires.
- **The declaration window names its caster.** `OnCastDeclared` was raised with no broadcast
  context, so a passive could neither test the caster nor aim at it. Two lines. Measured: a passive
  gated on a status on the caster pays 1608 into it and nothing when the caster is bare.
- **A target change is heard.** `PreviousTargetId` updates silently inside `DealRawDamage` and was
  readable only by the picker. `OnEnemyChangedTarget` is raised where that line already decides a
  change happened, with the switcher as the SOURCE and the body it turned on as the SUBJECT. **A
  unit's first blow is not a change** — acquiring a target is not changing one.

The target-change arena is worth noting: aiming an enemy at the lowest-HP ally does not make it
switch, because the body it just hit is the lowest and it stays there. It is made to switch by a
`Restricted` entry from the same pass — which is both the arena that was needed and the exact
combination the hero waiting on these will author.


### Dahlia, the four gaps she needed, and two dead clauses found on the way

**The thirtieth 5-star, and the pass that finished the roster.** Four engine additions, each
because her description could not otherwise be said, and two live defects found while measuring:

- **`PassiveTrigger.OnEnemyEnergyDrained`.** "Whenever an enemy loses Energy because of Dahlia"
  names the CAUSER, and `AddEnergy` already carries the granter's id, so the trigger fires on the
  drainer at the one funnel every energy change passes through - a loss, across the line, and only
  when the bar actually moved. A re-entrancy flag guards it against a passive that itself drains.
- **A kit may carry more than five passives.** Four named JSON slots was a ceiling, not a design:
  a described passive becomes one authored passive per trigger it answers, and Dahlia's two
  described passives and one active want eight between them. `ReadPassives` reads a `passives`
  list after the named slots, so every existing hero parses identically and keeps its indices.
- **A talent may name a passive past the second.** Talents address a passive BY POSITION and the
  two spellings were hardcoded; `PassiveSlotIndex` resolves `passiveN` for any N, digit for digit
  the same for the two that already worked.
- **`LastAttacker` means something at `OnDamaged`.** The victim is its own broadcast subject
  there now, which is what that subject already meant at `OnEnemyDamagedAlly` a few lines below.
  Without it every ALLY of a body being hit could ask who was hitting it and the body itself
  could not.

**Two clauses that had never once paid out**, both found by measuring rather than by reading:

- **`scaleByLastDamage` inside a triggered passive always read zero.** `ResolveAbility` cleared
  `_lastDamageDealt` on entry at EVERY depth. For an ability a unit chose that is right - an echo
  with no damage ahead of it must not read a number from a previous turn - but a passive is the
  opposite case: it is running BECAUSE damage landed, and that flag was built to mean exactly that
  blow. Only the outermost ability clears it now. Measured: a passive answering a blow banks 900
  sized off it against 402 for a control sized off Attack, and reverting the one line takes the
  first to 0 and leaves the control untouched.
- **Rovan's Deflection Strike shield.** `rovan_deflected_conversion` gated both conditions on
  `BroadcastSource` at `OnEnemyDamagedAlly`, a trigger that sets no source id, so the condition
  was false every time and the passive banked nothing for its whole life. It reads `LastAttacker`
  now - the idiom Caldus already used at the same trigger, resolved through the victim's
  `LastAttackerId`. **0 shield before, 3744 after**, five seeds at level 40. Both halves were
  required: either fix alone still pays zero.

Her kit is the roster's only user of the restriction, the cast-cancellation window and the
target-change trigger, which is why the two tripwires guarding those now assert that she is their
SOLE occupant rather than that nobody uses them. Ten arena checks cover her clauses, each an A/B
against the same five seeds with one clause patched out, because she has four clauses that heal
and a total cannot attribute itself.

**Two arena premises were wrong before they were right**, and both are recorded where they were
fixed. The ban read as broken by five "repeats" that were all one enemy anchored at
`LowestHpEnemy`, whose candidate list a ban empties - and an emptied list falls back to the
unrestricted pick rather than costing the enemy its turn, so a Displaced enemy with nowhere else
to go does repeat. Her second-lowest heal read as dead when it was in fact landing on an ally
standing at full HP.

**Displaced bypasses Effect Resist.** Her text creates the state rather than rolling for it, and
the harness caught it rolling at 0.82 against `the_unmade`.


## `build-order-1-3` landed. This section is history, not status

Kept only so the correction is on the record. This section used to claim the branch was "local
only, never pushed," blocking task 3 and the final retune. That was wrong by the time of tonight's
audit: it was pushed and merged (`c5f54ce`), `startingGold`/`startingShards` are live on `main`
today, and task 1 above is marked done. Nothing is actually blocked on a push. See task 1 for the
current numbers, including the later `startingShards` retune to 120.

## Art pipeline, outside the numbered order

The battle-sprite work is not one of the fourteen tasks below and should not become one. It sits
outside the win-rate/economy chain the numbered order sequences, so it doesn't get a number; it
gets tracked here instead. Deliberately not numbered, so nothing here is ever mistaken for a
task-order cross-reference. Three parts, meant to land in this order:

- **The delivery spec.** `DESIGN-ART-DELIVERY.md`. Done, merged to `main`. The technical
  contract for anyone handing over a sprite: file location and naming, format, how a fixed
  height and a derived width replace a fixed box to draw into, where the ground line sits, and
  what the hit-flash/cast-glow/death-fade effects do to the art at runtime.
- **A standalone art check screen.** Not built. The intended second step: somewhere to load and
  look at one sprite in isolation before it's ever wired into a real battle.
- **The loader.** Merged to `main`, green on CI. `[U]` only - nothing in the harness touches
  rendering, so a green run confirms it compiles and breaks nothing DevHarness checks, not that it
  looks right; the Play mode look is still completely unverified. Gives `VisualDef` an
  optional sprite field; when set, the battle screen renders that image on a billboard instead
  of building the procedural body. ⚠️ **No longer wired to exactly one hero.** That was true when
  this was written, as a pipeline test on Orrin Kaal alone; verified tonight, `heroes.json` now
  carries a `"sprite"` field on all **7 of 7 heroes** (Kael the Ashbound, added since the last
  count, carries one too — see his own entry below), and `enemies.json` on **3** of its 10 enemies
  (`hollow_husk`, `grave_moth`, `sundered_colossus`) — every file named has a matching PNG
  committed under `Assets/Resources/Sprites/Units/`. The remaining 7 enemies stay procedural — with
  one flagged exception: `campaign.json`'s own comment on chapter 2 says `riptide_channeler` and
  `tideturned` "have no sprite art" and "render as invisible units," which does not match how every
  other spriteless enemy (including chapter 1's own `tidecaller_wretch`, same "wisp" silhouette)
  falls back to the procedural rig. That claim is unverified either way without opening the editor
  — recorded here because it is the content's own comment, not a guess added by this audit.

The loader landing before the check screen exists is a reordering, not the plan. The intended
sequence was spec, then a way to look at what the spec produces, then the loader that makes it
real. What happened is the loader shipped second and the check screen hasn't shipped at all.
Recorded here so it isn't quietly read back later as the order that was always intended.

**A second loader arrived alongside task 9, for battle backgrounds, not part of the original
three-part plan above but following the same convention on purpose.** `BattleAssets.BackdropTexture`
loads `Resources/Backgrounds/{environmentId}.png`, mirroring the sprite path's
`Resources/Sprites/Units/{spriteId}.png`, cached the same way. It replaces what used to be a
generated sky quad, an arena ground plane and a ridge of rotated blocks - one painted image now
carries sky, ground and horizon together, sized and positioned off the live camera
(`orthographicSize`, aspect, the rig's own rotation) rather than hardcoded, specifically so it
cannot go stale the way the ridge and sky quad did across three camera changes in one session. The
environment ids chapter 1 authors are `ashen`, `ember` and `hollow`, four stages each (chapter 2
adds `coast`, `tidal` and `deep`, four stages each, and has no painting for any of them). ⚠️
**`ember.png` and `hollow.png` are no longer missing.** All three chapter 1 backgrounds are
committed under `Assets/Resources/Backgrounds/` (`ashen.png`, `ember.png`, `hollow.png`), plus an
undocumented `hub.png` this section never mentioned. Chapter 2's three environments still fall
back to a generated gradient built from that environment's existing colour palette, never to black
or to the sprite path's magenta (a missing environment painting is the ordinary case here, not a
content bug, so it does not get treated like one). Verified only against `build-check.ps1`, same
as the unit sprite loader - the Play mode look, and in particular whether painted ground lines up
with where units actually stand, is unconfirmed.

One real dependency worth naming despite this not being a numbered task: the loader fixes its
sprite's height to a constant chosen to read correctly against the original portrait camera. Task
9 turned out to change far more than that camera's distance (see task 9 below for the full
account: it went to orthographic projection, then through three re-framings, ending at
`orthographicSize` 4.74). The loader doesn't reference anything task 9 or task 8 touch, so nothing
broke structurally, but two things now need a look once someone can see Orrin in Play mode: his
sprite's fixed height against the final framing, and a second, newer mismatch task 9 introduced on
its own - `UnitRig.Build` now turns every unit `UnitRig.ThreeQuarterTurn` (30 degrees) off
camera-square so the two sides face each other, and a flat sprite turned that way foreshortens
while the art underneath still depicts a square-on character. `DESIGN-ART-DELIVERY.md` already
documents the fix (draw at 30 degrees toward the character's own left) for whenever Orrin's
placeholder gets redrawn; until then it will read visibly flatter than the procedural rigs beside
it, which now turn correctly because the rotation is geometric, not baked into art. Neither check
exists yet.

**A third loader arrived after this, for animated sprite-sheet clips - also outside the original
three-part plan, following the same convention on purpose.** `SpriteAnimator`
(`Assets/Scripts/Battle/SpriteAnimator.cs`) plays a per-unit set of clips - idle (looped), basic
attack, skill, hit reaction, death - by writing the active frame's UV rect into the same billboard
quad the static-sprite loader builds; `UnitRig.BuildSprite` takes the animated path only when a
unit's `{spriteId}_idle` clip exists, so every unit without one takes the exact static-sprite path,
unchanged. Two authored fields ride on the clip's own JSON sidecar rather than in `heroes.json`
(animation timing, not gameplay data): `ImpactFraction` (where in the clip the strike connects,
syncing the lunge and the Damage BattleEvent to that point instead of the clip's start or end) and
`PlaybackSpeed` (a per-clip speed multiplier, since a raw 30fps export runs far slower than this
game's attack pace). Two new `VisualDef` fields cover art the static-sprite loader's assumptions
don't fit: `SpriteFootFraction` (empty margin below the feet, which `spriteBodyFraction` alone
doesn't cover) and `SpriteMirror` (for art authored facing the opposite of what the rig's turn
expects). Merged to `main` from `claude/kael-hero-animations-se66qk`. `[U]` - and actually
Play-mode verified this time, on Kael, not left as the open question the static-sprite and
background loaders above still are.

Kael the Ashbound (`kael_the_ashbound`) shipped alongside this as the roster's **7th hero** and
the pipeline's first real animated hero, not a placeholder - Ember aspect, 5 stars, Breaker role,
`startingHero: false`. His kit is deliberately simplified to what `CombatSimulation` actually
supports today: Heavy Cleave (single-target Damage, 110% power) and Breaking Point (`AllEnemies`
Damage, 220% power, 100 energy). **Not built, and not scoped or sequenced as a task yet:** his full
designed kit's Ruin stacking resource, the HP-conditional bonus on Heavy Cleave, Breaking Point's
execute-below-25% bonus, both passives, and all three talents - none of that exists in code or
content today, and none of it is assumed by anything above.

## Undecided, needs a human

**Opening Gambit — explicitly cut.** A mandatory per-battle choice (one pre-battle decision,
every fight) is structurally incompatible with idle/auto-battle: the game resolves fights
unattended, and there is no moment to surface a choice. Reframings considered (per-stage
standing loadout, pre-stage modifier selection) were not judged worth building at this stage
of the prototype. This was a deliberate cut, not an oversight — do not re-add it without
revisiting whether the core loop has changed enough to make active pre-battle decisions viable.

**Smaller forks, not blocking yet.** Umbra at team size 5: DESIGN-ASPECTS flags it as diluted
(a third of the enemy line removed at team size 3, a fifth at 5) and offers a spread-on-death rule
or accepting Umbra as a boss-stage specialist. Decide when task 12 reaches Umbra, not before.
DESIGN-WORLD's chapter 3 (and optionally chapter 5) contested-region proposal: moot until chapters
3 to 6 exist, which they don't yet. ⚠️ Corrected: chapter 2 shipped (see "Already done" above),
so `campaign.json` is no longer chapter-1-only — the proposal is still moot, just one chapter
closer.

## One conflict to resolve, not silently pick

DESIGN-RELICS and DESIGN-ASPECTS both claim hooks in the same effect pipeline, and DESIGN-ASPECTS
section 6 names four direct collisions:

| Hook | Claimed by the relic | Claimed by the aspect | Collision |
|---|---|---|---|
| `AddEnergy` overflow clamp | Tidewrought Metronome (banks the excess) | Tide (redirects the excess) | Same hook, same wearer (Maeve). Metronome is a no-op if Tide gets it first. |
| `ApplyHealValue` overflow clamp | Green Hour Vessel (turns overflow into a ward) | Verdant (turns overflow into Regen) | Same hook, same wearer (Wren). |
| Kalyx's `Kindling` passive | Splitting Prism's stated cost depends on it existing | Cut outright, as a percentage stat stick | Cutting Kindling erases Prism's downside and leaves a pure-upside relic. |
| Orrin's aspect | Warden's Debt assumes a self-shielding Ember tank | Relabel Orrin to Lumen | A relic built to remove his interception stops being double-edged once interception is his identity, not a side effect. |

DESIGN-ASPECTS proposes a direction (aspects keep the hook, relics move off it: Metronome to
`EnergyGain` cost rather than cap, Green Hour Vessel to the `Shield` path Verdant doesn't take) but
that is a suggestion in the source doc, not a confirmed decision. **This needs resolving before
either Relics or Aspects is implemented** (task 12), not discovered mid-build.

**Resolved.** Aspects keep the hooks; the two conflicting relics are cut outright rather than
redirected: Tidewrought Metronome cut (Tide owns `AddEnergy` overflow), Green Hour Vessel cut
(Verdant owns `ApplyHealValue` overflow). `Kindling` is cut per §3, changing Splitting Prism's
stated cost to Burn-spread-lost. Orrin is relabelled to Lumen; `Warden's Debt` redirects `Shield`
effects, not targeting, so the relic is compatible with the Lumen identity. Task 12 is done:
`claude/relics-rework` merged to `main` (`f3d4936`), with relic progression shipped on top of it.
See task 12 below for the commit list, and DESIGN-HOOK-RESOLUTION for the full account.

### Relics move to a two-tier model. Decided 2026-08-26, and a deliberate reversal

⚠️ **The grade names below (Common/Legendary) are what was decided on 2026-08-26 and what
DESIGN-RELICS still documents. They are no longer what's shipped.** `relics.json` and the code
were renamed a second time, to **Legendary/Mythic** (`7819bf2`, "Rename relic grades to
Legendary/Mythic and promote two relics to Mythic", plus `dff5f22`) — what this section calls
"Common" is now called Legendary in the content and the code, and what this section calls
"Legendary" is now called Mythic and additionally carries a stat block on top of its hook. Nothing
about the mechanics below changed in that rename except that promotion; only the labels moved. See
task 12b for the shipped state, verified against a live harness run. This section is kept as
written because it is the record of the decision and its reasoning, not a description of current
naming.

This replaces DESIGN-RELICS' founding standard — *"A relic changes a **rule** in the effect
pipeline. No relic contains an attack percentage."* That standard is withdrawn knowingly, not
drifted away from. Relics are now two grades (see the naming note below; the axis is not
called "tier").

**Common** (now **Legendary** in the shipped content and code — see the ⚠️ above). Flat and
percentage stat relics — Attack%, HP%, Crit% and their like. Simple, numerous, easy to balance, and
needing no simulation hooks at all: they live entirely in `StatMath` / `UnitStats` and never reach
`CombatSimulation`. This grade exists to solve the two things the rule-only standard did not —
legibility for a player who does not read the effect pipeline, and enough distinct drops for a pull
to feel like it paid out.

**Legendary, and rare** (now **Mythic** in the shipped content and code — see the ⚠️ above).
Rule-breaking relics that alter simulation behaviour instead of adding a
number — the same *kind* of thing an aspect identity is, but never flavoured or paired to a
specific aspect. That last clause reaffirms the existing rule rather than bending it: a relic is
equipment on a hero, not a second way to be Ember. The one-slot-per-hero rule and the
state-it-as-one-sentence presentation rule both survive the reversal. Only the no-percentage
clause is gone, and only for the common (now legendary-named) grade — the rule-breaking (now
mythic-named) grade was later promoted to also carry a stat block (see task 12b), so as shipped the
no-percentage guarantee applies to that grade's `Rule` text specifically, not to the relic as a
whole.

**Hook contention is unchanged, and the resolution above is the tiebreak.** Aspects own the four
previously contested hooks by default: Tide's `AddEnergy` overflow redirect, Verdant's
`ApplyHealValue` overflow banking, Ember's Burn stacking, and Orrin relabelled to Lumen. A
legendary relic that needs simulation access must find a distinct hook, or justify one, and may
not compete for an aspect's. Common relics never enter that argument at all, which is a large part
of why the grade is worth having.

**Task 12 is not blocked by this and does not reopen.** ⚠️ One correction against the decision as
handed down: it unblocks task 12 to "build Aspects as specified", but Aspects are already built.
All six identities are live in `CombatSimulation.cs` today — Gale (`TryGaleReentry` at `:268`,
`TryGaleSlowShift` at `:316`), Ember's Burn stacking (`AddStack` at `:599`), Verdant's heal banking
(`AddOrRefresh(StatusKind.Regen...)` at `:902`), Tide's energy redirect (`_inRedirect` guard at
`:946`), Lumen's interception (`FindTargetAnchor` called at `:1226`, defined at `:1343`) and Umbra
(`IsUmbraSourced` at `:1364`). Line numbers drift as later commits (chiefly the relic hooks) add
code above them; re-verified tonight against the current file, not copied from a prior pass.
Nothing in the two-tier reversal touches any of them, so the intended effect holds either way:
Aspects stand as specified and stay built.

**DESIGN-RELICS has been rewritten to this model. Done, 2026-08-26.** This entry is the decision;
DESIGN-RELICS is the specification, and it now carries the grade split, a starting set of eight
common and two legendary relics (explicitly a starting set, unbalanced by admission), the
arithmetic rules, both entry points, and the presentation split. The ⚠️ banner that stood at the
top of it while it was stale is gone. ⚠️ **Since then, DESIGN-RELICS has fallen behind the code
again, on naming only.** The grades it documents as Common/Legendary shipped, then were renamed to
Legendary/Mythic (`7819bf2`) with the former-Legendary grade promoted to also carry a stat block —
DESIGN-RELICS was not updated for either change. This document's task 12b entry below describes the
current, shipped naming; DESIGN-RELICS.md is a separate cleanup this audit did not do.

**The axis is called "grade", not "tier" and not "rarity".** Both obvious words were already taken:
"tier" is a relic's upgrade level (DESIGN-RELIC-PROGRESSION §2, `balance.json`'s `relicMaxTier`),
and "rarity" is a hero's star rarity (`StatMath.Build`'s `rarityMultiplier`). So: common grade,
legendary grade, `RelicGrade { Common, Legendary }` at the time of this decision — see the ⚠️ above
for what it's actually called today. Grade and tier are orthogonal — a common relic
still upgrades tier 1 to tier 2 like any other. Do not write "tier 2 relic" for "legendary relic".
The heading above keeps its original wording because two documents cite it by name; read
"two-tier" there as "two-grade".

**Three code findings came out of that rewrite, and two of them moved the design:**

- **The status landing gate is no longer `_rng.Chance(effect.Chance)`.** Effect Hit and Effect
  Resist shipped; it is now `_rng.Chance(landing)` at `CombatSimulation.cs:575` (`:565` when this
  was written; line numbers drift as later commits add code above them), with `landing` built by
  `ResolveLandingChance` (`:59`) and further reduced by Control Immunity for Silence and Stun. It
  was unclaimed by any relic or aspect at the time this was written; it has since been claimed —
  The Unbroken Ledger hooks it (`ApplyLedger`, `CombatSimulation.cs:1060`, called at `:553`), by
  design, not by collision — it rebuilds `landing` via `ResolveLandingChance` with the target's
  Effect Resist forced to zero, rather than hooking the raw chance.
- **`PassiveTrigger.OnDamaged` is fired but is not unused.** Dispatched at `:853` (`:843` when this
  was written), and already consumed by `tideturned_passive` ("Backwash") in `enemies.json`. Since
  built to coexist with it, not just designed to: Mirrored Wound's `ApplyMirroredWound`
  (`CombatSimulation.cs:1093`) is called at `:862`, after Backwash, so a passive that heals or
  shields its owner resolves before the reflect can undo it.
- **Block is already implemented**, and not as DESIGN-COMBAT-STATS rejected it: full negation of
  the hit, with `PassiveTrigger.OnBlock` fired at `CombatSimulation.cs:726` (the RNG draw is at
  `:724`), which is the shape that document itself said would earn its place. Inert at 0 on every
  unit today; the shipped relic set does not touch it either — see task 12b.

**DESIGN-COMBAT-STATS.md still carries a banner, now saying something different.** Its Block
rejection is superseded twice — by the code above, and by the reversal recorded here, since half
its argument was that Block is "precisely the stat the constraint forbids" and that constraint is
gone. The banner records the open question (should Block be a common-grade relic stat?) with the
case both ways and **does not decide it**; DESIGN-RELICS' starting common set deliberately excludes
Block. The RNG-cost half of the original argument still stands on its own merits. The Effect Hit /
Effect Resist half of that document shipped and is accurate.

## Known traps, carried forward

1. **Resolved by task 10, kept for the record.** `MaxTeamSize` gates enemy spawns too, not just
   the player side. `BuildUnits` reads it for both. DESIGN-COMBAT-STATS predicted that raising it
   to 5 with `campaign.json` untouched makes
   every stage 5-versus-3: trivially winnable, near-total win rates in the balance pass, and
   `CheckUnderlevelledLoses` failing. That prediction assumed task 8 would ship with zero content
   changes and task 10 would do the refill afterward, alone. It did not ship that way, and CI now
   shows what actually happened instead of what was predicted.

   **What the real branch and a real run show.** `build-order-8-team-size-5` bundles a partial
   `campaign.json` refill into task 8 itself, commented in the diff as a first pass and explicitly
   not balanced: stage 1-1 drops from three enemies to two, 1-2 through 1-4 are untouched, 1-5
   through 1-8 gain one enemy each, and 1-9 through 1-12 gain two, reaching five.
   `recommendedPower` was not touched anywhere. Two different checks then disagree, for two
   different reasons.

   `RunCampaignBalancePass` confirms the prediction exactly, on the metric it actually describes:
   as the simulated player's roster grows toward five deployed heroes, every one of the twelve
   stages shows 100% win rate at roughly double `recommendedPower`. Trivially winnable, near-total
   win rates, as predicted.

   `CheckStageWinnability` is the one that fails, on the five stages named under task 8, and it is
   a stricter, different test: it only ever levels the profile's three starting heroes.
   `CreateNewProfile` still adds exactly `content.StartingHeroes`, three, and `NormaliseTeam` does
   not conjure heroes into the two empty slots on a fresh profile with nothing to summon, which the
   check's own log confirms directly ("a new profile deploys its 3 starters," "slots 4 and 5 start
   empty"). A hypothesis was raised that levelling a five-hero team to the same `recommendedPower`
   budget produces five much lower-level heroes than three would, and that `EffectiveDefense`'s
   `DefensePerLevel * source.Level` term compounds that. Checked against the actual code, this is
   refuted, not confirmed: `StatMath.cs` and `CombatSimulation.cs` have zero diff between `main`
   and this branch, and the team `CheckStageWinnability` levels is three heroes both before and
   after, so no per-hero power dilution happens in the check that is actually failing. The real
   mechanism is plainer: `BuildUnits` clamps enemy spawn count to `MaxTeamSize`, which this task
   also raised to 5, so the newly authored fourth and fifth enemy entries on the affected stages
   can now actually spawn where they were previously truncated at three. A three-hero team still
   levelled to the old, 3v3-tuned `recommendedPower` meets four or five enemies at that same figure
   on exactly the stages whose enemy count grew, 1-6 and 1-9 through 1-12, and loses.

   Neither document is factually wrong about a mechanism. DESIGN-COMBAT-STATS is confirmed for the
   balance pass and was never written to cover `CheckStageWinnability`'s fixed-three-hero test at
   all, its only comment on that check is about a different hazard, Effect Hit/Resist entering
   `PowerScore`. What is actually incorrect is the implicit premise that task 8 and task 10 stay
   cleanly separated: task 8 already contains a first, uneven slice of task 10's job, unbalanced by
   its own admission, and that slice, not a `StatMath` effect, is what `CheckStageWinnability` is
   catching. Task 10 was already the fix for this trap, and has since landed: all twelve stages
   pass `CheckStageWinnability`, including the five named above, and CI is green on `main`. The
   self-applied status duration failure named alongside it in task 8's entry below turned out to
   be a separate, unrelated bug (stage 1-1's enemy count, not team size), fixed in the same pass.
2. **Resolved. `Debrief.AspectFactorThreshold` has already moved.** It reads 1.01f today
   (`Debrief.cs` line 64), matching the narrowed wheel (`AspectChart.Advantage` 1.10,
   `AspectChart.Disadvantage` 0.92, `Enums.cs` lines 139-140), not the stale 1.2f this item used
   to warn about. `AspectDominantShare` is likewise already 0.35f (`Debrief.cs` line 54). No
   further action needed; kept here for the record rather than deleted.
3. **Gale's re-entry-on-kill must ship with `galeExtraTurnsPerRound` (1) in the same change**, never
   after. Team size will already be 5 by the time this is built; uncapped, a single Gale unit can
   resolve a round unilaterally, the same failure `MaxPassiveDepth` prevents one level down with no
   equivalent guard on turn re-entry. Task 12.
4. **Only Nyx's Hollowing gains an RNG draw when Effect Hit/Resist land.** Audited: it is the one
   `ApplyStatus` in shipped content whose `chance` defaults to 1.0 today. Every other harmful status
   already rolls. A zero-default phase is therefore bit-identical to today's battles, provable
   against the existing `BattleFingerprint`. Prove it; don't assume it. Tasks 7 and 11.
5. **Kalyx's Kindling is resolved.** Cut in the Ember implementation pass; both docs updated.
   Splitting Prism's stated downside is now about Burn spread lost, not a passive left hungry.
   See "One conflict to resolve" above for the full account.
6. **Content is `Resources.Load`, baked in at build time - there is no remote/live-ops channel.**
   Came up while building task 14 (events) and is written down here so the next person planning an
   event finds out going in, not by discovering it mid-plan. Confirmed tonight: `ContentService.cs`
   reads every content file - `heroes.json`, `enemies.json`, `campaign.json`, `balance.json`,
   `relics.json`, `events.json` - through `Resources.Load<TextAsset>` (`ReadText`/`ReadTextOptional`,
   `ContentService.cs:36/42`), and nothing under `Assets/Scripts` calls `UnityWebRequest` or any
   remote-config API - grepped for both, zero matches. A `Resources` folder is compiled straight
   into the build; scheduling or changing a live event therefore means shipping a new app build and
   getting it through platform review, not pushing a JSON update to players already on an older
   build. `events.json`'s own two windows (see task 14) already assume this: they are set weeks out
   from tonight, not tomorrow, which only makes sense if whoever set them already knew a build has
   to ship and reach players before the window opens. Nothing about this is a defect - it is simply
   how far a `Resources`-only content pipeline reaches, and it bounds what "schedule an event" can
   mean until a remote-config or CDN-fetched content path exists, which nothing today provides.

## Audit: what build-order-8-team-size-5 actually contains

**Historical.** Written while task 8 was still unmerged and task 10 was still unstarted; kept for
the reasoning, not as current status. Everything named as missing, unverified or still-to-be-done
below has since been done: task 10 landed the full refill (as commits directly on
`build-order-9-landscape`, not a branch of its own), task 9's Play mode pass (across several
rounds, well past a single eyeball check) is recorded in task 9's own entry further down, and both
`build-order-8-team-size-5` and `build-order-9-landscape` are merged to `main` and green. Do not
read anything below as an open question.

Read in full against `main`, ten files, every change categorised against the document's own
description of task 8: `maxTeamSize`, `PlayerProfile.Team`, `SaveSerializer` version,
`HeroDetailScreen._slotButtons`, `BattleStage` slot arrays. Inventory only, nothing here proposes
a fix or a re-sequence.

### Matches the document exactly

- `balance.json` / `Definitions.cs`: `maxTeamSize` 3 to 5, both the content value and the
  `BalanceConfig` field it deserialises into.
- `PlayerProfile.cs`: `Team` grows from `new string[3]` to `new string[TeamSize]`, `TeamSize` a
  new `public const int` at 5.
- `SaveSerializer.cs`: `CurrentVersion` 1 to 2, with a new downgrade guard, a save from a newer
  build is refused rather than silently truncated, which is what the document already called for.
- `HeroDetailScreen.cs`: `_slotButtons` sized to `PlayerProfile.TeamSize`, the deploy-button loop
  bound the same way.
- `BattleStage.cs`: two new ally and two new enemy slot positions, the original three left
  numerically untouched. The branch's own comment flags the new x-extents (2.6) as unverified
  against the real camera.
- `Tools/DevHarness/Program.cs`: a new `CheckTeamSizeStructure`, and `CheckDeterminism`'s
  hardcoded `6` replaced with a computed deploys-plus-spawns figure. Both directly verify task 8's
  own claims (profile shape, both save paths, the version guard, the fresh-account winnability
  floor) and belong to it.

### Present, and not in the document's description of task 8

**`galeExtraTurnsPerRound` (`balance.json`, `Definitions.cs`).** A new `BalanceConfig` field and
constant, 1, capping Gale's kill re-entry turns per round. This is Known trap 3's constant, and
Known trap 3 assigns it to task 12, not task 8. It ships two tasks early, for a mechanic (Gale
re-entry-on-kill) that does not exist anywhere in `CombatSimulation` yet, so the constant is
currently unread by anything. The code comment attached to it says "task 11," which matches
neither task 8 (where it shipped) nor task 12 (where the document assigns it), task 11 is Effect
Hit/Resist phase B and has nothing to do with Gale.

**`CampaignScreen.cs` and `MainMenuScreen.cs`.** Both re-lay out their team display for five slots
instead of three, real changes, not renames: `CampaignScreen`'s team strip shrinks each portrait
from 84f to 80f and loops to `PlayerProfile.TeamSize`; `MainMenuScreen`'s team row shrinks each
cell from 270f to 158f and narrows the name and power labels to match. Neither file appears
anywhere in the document's description of task 8, which names only `HeroDetailScreen._slotButtons`
for UI. Whether five cells fit either strip without clipping is exactly the kind of thing the
document already flags as unverified Play mode work for task 8's `[U]` half, it is simply
unverified in two more places than written down.

**Part of task 10 is already here.** See `campaign.json` below in full. In short: this branch does
not ship structural only, it ships a partial, admittedly unbalanced enemy-count refill on eight of
twelve stages, which is specifically task 10's job and not task 8's.

### campaign.json, stage by stage

Twelve stages, four categories of change.

**Untouched: 1-2, 1-3, 1-4.** Still three enemies each, same ids, same levels.

**Reduced: 1-1, Shardfall Verge.** Three enemies to two: `hollow_husk` L1, `hollow_husk` L1,
`grave_moth` L1 becomes `hollow_husk` L1, `grave_moth` L1. One `hollow_husk` removed outright,
nothing else changed. The only stage in either direction that got easier.

**Plus one, formulaically: 1-5, 1-6, 1-7, 1-8.** Each gains exactly one enemy, and the new enemy's
level is the stage's existing lowest level minus one, every time: 1-5 adds `hollow_husk` L8
(existing low was `ashen_revenant` L9), 1-6 adds `cinder_imp` L12 (existing low L13), 1-7 adds
`hollow_husk` L13 (existing low L14), 1-8 adds `cinder_imp` L14 (existing low L15). The original
three enemies on each of these four stages are untouched, same ids and levels. This is a
mechanical, formula-shaped pass, not four separately composed encounters.

**Plus two, uneven: 1-9, 1-10, 1-11, 1-12.** Each goes from three enemies to five, and this is
where the two stages worth naming specifically sit.

- **1-9, Mothlight Steps, subtitled "far too many of them."** Was three `grave_moth`, all level
  30, a deliberately uniform swarm the subtitle is written about. The three L30 moths are
  untouched. Two more `grave_moth` are added, both level 22, eight levels under the original trio.
  The stage stays monotype, so the subtitle's premise reads more true if anything, but the swarm
  is no longer level-uniform, it is a three-plus-two composition, not five equals, and the two
  additions read as a numeric top-up rather than a redesign of the swarm.
- **1-12, The Sundered Colossus, boss stage.** Was the boss (`sundered_colossus` L17) plus two
  `grave_moth` L16 escorts, a clean one-boss-two-adds shape. The boss and both original escorts
  are untouched. Two more enemies are added, both `hollow_husk` L14, the roster's lowest-tier
  trash, below even the existing escorts. The stage is now the boss plus four escorts, not two.
  That is a real change to what the encounter is, a boss fight framed by a small crowd instead of
  a boss fight framed by a pair. Nothing in the diff or its comments acknowledges this as a
  deliberate re-design; it reads as the same formulaic top-up as 1-5 through 1-8, applied twice
  instead of once, on the one stage where the original two-escort count was specifically doing
  work.

**One incidental fix, inside 1-10.** The Grey Bulwark's subtitle is "Two wardens. One narrow
bridge," but the original three-enemy roster spawned exactly one `stone_warden`. The new
five-enemy roster adds a second `stone_warden` (L24) alongside a `hollow_husk` (L22), so the enemy
list finally matches its own subtitle. Whether this was noticed and intended, or arrived as a side
effect of the count going up, cannot be determined from the diff.

**1-11, Pyre of Names.** Adds `hollow_husk` L23 and `cinder_imp` L23, both well under the existing
L26 to L27 trio (`ashen_revenant`, two `grave_moth`, untouched). Two different low-tier types
rather than one repeated, closer to the 1-5 through 1-8 pattern than to 1-9's monotype top-up, but
still filler relative to the stage's existing roster.

Total spawns: 36 before, 47 after, not the 60 a full ramp to five everywhere would need.
`recommendedPower` was not touched on any of the twelve stages.

### What this means for the 8/9/10 stack

Task 8 as written is structural only, and it is not that. It ships part of task 10's job,
unreviewed, alongside its own structural work, and it ships one constant
(`galeExtraTurnsPerRound`) that belongs to task 12's mechanic and is currently dead code. The
existing note that 8, 9 and 10 now land as one merge unit already covers the practical
consequence: this branch cannot go to `main` alone regardless, because its own
`CheckStageWinnability` failures are partly caused by the very enemy counts it already contains.
What this audit adds is that "10" in that stack is not entirely still to be written: a first,
explicitly unbalanced pass at it is already sitting in this branch, and whoever picks up task 10
needs to know they are revising eight already-changed stages, not writing net-new content for all
twelve.

### What could not be determined from the diff alone

Whether the new `BattleStage` slot x-extents, the resized `CampaignScreen` portraits, or the
resized `MainMenuScreen` cells actually render without overlap or clipping. All three are already
flagged `[U]` by the document, and nothing here confirms or refutes them without opening the
editor. Whether the specific enemy and level choices in the campaign.json additions were
deliberately composed or are closer to placeholder values chosen to hit a count, beyond what the
level-delta pattern itself suggests. Whether the 1-10 second `stone_warden` fixing the subtitle
mismatch was intentional. Whether `galeExtraTurnsPerRound`'s value of 1 reflects any actual
playtesting of a mechanic that does not exist yet in code. And whether the comment citing "task
11" for the Gale constant, instead of task 12, reflects a task renumbering that predates this
revision of the document or is simply a mistake, nothing in the diff says.

## Numbers already decided

`startingGold` 400 · `startingShards` 120 (retuned from 40 by `af13bb6`, one guaranteed pity
summon on day 0 — see task 1) · `idleCapHours` 10 · `repeatFullClearsPerDay` 3 ·
`repeatRewardFloor` 0.0 · `dailyResetHourUtc` 4 · Forge multiplier 0.9 (re-check it's still a real
choice against Collect, not always correct) · `maxTeamSize` 5 · `AspectChart.Advantage` 1.10 ·
`AspectChart.Disadvantage` 0.92 · `Debrief.AspectDominantShare` 0.35 ·
`Debrief.AspectFactorThreshold` 1.01. Unchanged: `summonCost` 120, the level curve, duplicate
conversion, summon weights.

## The build order

1. **Push `build-order-1-3`**, land the starting purse change it already contains. `[H]`
   **Done. On `main`.** ⚠️ Corrects a stale claim carried by this document until tonight's audit:
   the "Blocked on a push, not lost" framing this task used to have was wrong, and has been
   removed (see below) — the branch was pushed and merged (`c5f54ce`, "balance: retune starting
   purse"). `startingGold` is 400 in `balance.json`. `startingShards` is **120**, not the 40 this
   document quoted elsewhere: a later, deliberate commit (`af13bb6`, "startingShards 40 -> 120,
   one guaranteed pity summon on day 0") retuned it again, tying it to task 3's pity guarantee so
   the day-0 free pull can actually afford to hit it. See "Numbers already decided" below, also
   corrected.
   Blocked by: nothing remaining. Blocks: 3, and the final retune absorbs its win-rate shift.

2. **`idleCapHours` 8 to 10.** JSON only. `[H]`
   **Done.** `balance.json`: `idleCapHours` is 10.
   Blocked by: nothing. Blocks: nothing hard, bundle with 4 or 5 if convenient.

3. **Summon pity**: pulls 1 to 3 guaranteed from unowned heroes, plus enemy Aspects and a slot-1
   label on the campaign card. `[H+U]`
   **Done.** `GameSession.PityGuaranteedSummons` is 3 (`GameSession.cs:593`); `TotalSummons` is
   tracked and saved (`PlayerProfile.cs:125`, `SaveSerializer.cs:80/166`), and `RollUnownedHero`
   gates on it (`GameSession.cs:560`).
   Blocked by: 1, the guarantee fires on the day-0 free pull and a wrong purse wastes it. Both are
   done now, in the right order. Blocks: nothing hard.

4. **Idle rate resolved from best cleared stage.** Retire the four flat idle constants, add two,
   resolve the `StageDef` at `StagesCleared - 1`. `[H]`
   **Done.** `StatMath.IdleGoldPerSecond` / `IdleShardsPerSecond` resolve off
   `Content.GetStageByGlobalIndex(Profile.StagesCleared - 1)`, read in `GameSession.cs:500-503`.
   Blocked by: nothing. Blocks: 5.

5. **Repeat cap** (`dailyResetUnix`, `stageClearsToday`, cleared stages only, save version 1 to 2).
   `[H+U]` for the daily-reset UI feedback.
   **Done.** `SaveSerializer.cs` writes and reads both `dailyResetUnix` (line 78/164) and
   `stageClearsToday` (line 128/233), and `CurrentVersion` documents the 3 -> 4 bump for exactly
   this field pair (line 30, "the repeat cap's dailyResetUnix and stageClearsToday map
   (DESIGN-REPLAY-ECONOMY)"). `balance.json` carries `repeatFullClearsPerDay` (3). Note the save
   version has moved further since - `CurrentVersion` is 5 today, not 2; task 8's team-size bump
   (2) and this task's repeat-cap bump (4) are two separate version increments, not the same one,
   with a relic-inventory bump (3, then 5) landing between and after them. See `SaveSerializer.cs`
   lines 15-56 for the full version history.
   Blocked by: 4, reversed order leaves a stuck player no grind path. Blocks: 6.

6. **Collect vs Forge.** `[H+U]`
   ⚠️ **Superseded, not built.** This was an idle-income discount mechanic - "Forge" here meant
   collecting idle Gold/Shards at a reduced instant rate versus waiting for the full amount. It
   never got built, and nothing downstream ever ended up blocked on it in practice. The word
   itself has since been reclaimed: task 16's Armor system named its reroll-and-forge Anvil sink
   "The Forge" once this task's own use of the word was confirmed dead, and DESIGN-ARMOR.md
   documents that screen now. If an idle-income discount mechanic is ever built, it needs a
   different name - "Forge" belongs to the armor screen from here on.
   Blocked by: 4 and 5, the discount is only tunable once income is capped. Blocks: nothing hard.

7. **Effect Hit / Effect Resist, phase A.** Add both stats at zero default, wire the existing
   `_rng.Chance` gate to read them, prove the change is a no-op against the existing
   `BattleFingerprint`. `[H]`
   **Merged to `main`, green.** Both stats added at zero default, the gate wired, and a harness
   check proves the bypass is exact and that Nyx's Hollowing - the one status in shipped content
   that would otherwise gain a draw - still draws nothing. This was previously proven by
   construction and by the check's own logic, not by execution, because this environment has no
   C# compiler to run it with. CI does have one: it ran the check on `windows-latest` against
   `BattleFingerprint` across all twelve stages, and it passed. The no-op claim is proven by
   execution now, not only by construction.
   Blocked by: nothing, can run before team size. Blocks: 11.

8. **Team size 3 to 5, structural only, as written below.** See the audit section after Known
   traps for what the branch actually contains, which is more than this line describes.
   `maxTeamSize` stays a constant at 5. Every player has 5
   banner slots from the start, new account or old; a player does not need 5 heroes to deploy, an
   empty slot is simply empty, nobody needs granting extra starters. `PlayerProfile.Team`,
   `SaveSerializer` version (bumped, to protect the downgrade path: a 5-entry team read by 3-slot
   code truncates silently, dropping two heroes with no error), `HeroDetailScreen._slotButtons`,
   `BattleStage` ally/enemy slot arrays. `[H]` for Core and save, `[U]` for slot layout, which
   overlaps units silently rather than erroring.
   **Done. Merged to `main`, green on CI.** Shipped on `build-order-8-team-size-5`, which stayed
   unmerged until 9 and 10 landed alongside it (see below for why), then merged as one unit. The
   two DevHarness failures this branch carried while unmerged - the self-applied status duration
   sampler, and stage winnability failing on five stages - are both resolved; see Known trap 1 and
   task 10. The `[U]` half (five deploys fitting without overlap, an empty slot reading as open) is
   covered by task 9's Play mode pass below, which went through several rounds specifically because
   the first layout did not clear it.
   Blocks: 9, 10, 11, 12, 13 - all now unblocked on task 8's side.

**8, 9 and 10 landed together as one merge unit, not 8 and 9 alone, as planned.** Build order
already paired 8 and 9 for the slot layout, 9 re-lays out exactly the positions 8 builds, so
shipping one without the other would have left a broken screen either way. CI is why 10 joined
them: task 8 merged alone would have left `main` red on every push until 10 fixed the
recommendedPower-versus-enemy-count mismatch Known trap 1 described. All three merged together,
confirmed green on CI on `main` after the merge.

9. **Orientation: portrait to landscape.** Five-a-side is ten characters across a battle line;
   1080 of portrait width does not carry that read. Touches every screen, not only the battle
   screen, since the UI is built in code rather than laid out visually - there is no separate
   layout pass to redo, every screen's code is the layout. `[U]` heavy: nearly everything here
   fails silently or just looks wrong, long before it fails to compile.
   **Done. Merged to `main`, green on CI.** Grew well past what this line describes, through
   several rounds of Play mode feedback after the branch was actually seen rendering for the first
   time. In order:
   - **Portrait to landscape**, as planned: canvas reference resolution, camera reoriented, every
     screen's code-built layout redone for the wider frame.
   - **Perspective to orthographic projection.** Not in the original plan. Under perspective the
     far (enemy) side necessarily rendered smaller than the near (ally) side regardless of camera
     angle; orthographic removes that falloff so both sides read at identical size, matching the
     mobile-idle-RPG reference this was aimed at.
   - **The formation itself was rebuilt three times** as the camera and projection changed under
     it: a depth-staggered V (the original portrait shape), then a single flattened plane per
     side, then the shipped shape - left and right clusters, each a three-row taper (1 front, 2
     middle, 2 back) with the empty middle band running vertically down the screen rather than
     horizontally across it. Slot spacing was corrected once more after Play mode showed units
     overlapping at partial team sizes (three and four deployed, not only five) - the fix pays a
     real, derived screen-space clearance on both axes rather than assuming either axis alone was
     enough.
   - **The arena boundary stone ring was removed outright**, not retuned. Under orthographic
     projection, at any radius wide enough to clear the formation, the ring ends up sitting between
     the camera and the characters rather than framing them from behind - a structural mismatch
     with this projection and this formation depth, not a tuning error, so no radius fixes it.
   - **Unit facing was corrected**, catching a real bug: the left/right rearrangement above left
     allies rendering with their backs to the camera, unnoticed until specifically checked. Both
     sides now turn `UnitRig.ThreeQuarterTurn` (30 degrees, derived, mirrored by side) toward each
     other rather than standing camera-square, so the two lines read as facing off rather than
     standing to attention. `DESIGN-ART-DELIVERY.md` was updated on `main` with the resulting art
     spec: sprites are drawn at 30 degrees toward the character's own left, and the enemy side
     displays the same file mirrored, not separate art.
   - **A battle background loader was added**, not part of the original plan either: painted
     per-environment images replace the sky quad, ground plane and ridge geometry that used to
     dress the 3D scene. See "Art pipeline, outside the numbered order" above for the loader
     itself and the new `Resources/Backgrounds/{environmentId}.png` convention.
   Blocks: 10, 11, 12, 13 - all now unblocked on task 9's side. Two things are still genuinely
   unverified and belong to whoever looks next, not to this document: whether the painted
   backdrop's ground line matches where units actually stand, and Orrin's sprite against both the
   final framing and the new three-quarter rotation (see "Art pipeline" above).

10. **Refill `campaign.json` with enemy counts that ramp toward five.** Enemy count per stage is
    the scaling variable, not a flat five everywhere: early stages spawn fewer enemies, later
    stages fill out toward the `maxTeamSize` cap. Chapter 1 must stay winnable by the 3 starting
    heroes against whatever stage 1 spawns. Known trap 1. `[H+U]`
    **Done. Merged to `main`, green on CI.** Landed as commits directly on
    `build-order-9-landscape` rather than its own branch, alongside 8 and 9, then merged with
    them. All twelve stages pass `CheckStageWinnability`, including the five named in Known trap
    1. Enemy count ramps 3/3/3/3 (chapter 1), 4/4/4/4 (chapter 1 continued), 5/5/5/5 (the last
    third), not flat five everywhere. `recommendedPower` was raised on six of the twelve stages
    where the composition demanded it; nothing here is final, task 13 is still the real retune.
    Blocks: 11, 12a, 13 - all now unblocked on task 10's side.

11. **Effect Hit / Effect Resist, phase B.** Author values on six heroes and eight enemies, add
    `StatusResisted`, wire it into the battle screen and Debrief, add the direction check to the
    harness. `[H]` for the logic, `[U]` for the new event's presentation, which renders on the
    battle screen and so wants orientation settled first.
    **Done.** `heroes.json` carries non-zero `effectHit`/`effectResist` on all six heroes and
    `enemies.json` carries them on all ten enemies (more than the eight the task line named, not
    fewer). `StatusResisted` is emitted, not just declared: `CombatSimulation.cs` line 573
    (`Emit(BattleEventType.StatusResisted, ...)`), and read on the presentation side in
    `BattleScreen.cs` line 729, `Debrief.cs` line 210 (the resisted-status clause), and
    `CombatLogger.cs` line 135.
    Blocked by: nothing remaining. Blocks: 13.

12a. **Resolve the relic/aspect hook conflict**, then build whichever of Relics and Aspects follows
    from that. `[D]` for the decision, `[H+U]` for the code after, which renders in hero detail and
    on the battle screen.
    **Done.** `claude/relics-rework` merged to `main` (`f3d4936`), and relic progression shipped on
    top of it: the relic data model and the four surviving relics (`75f430f`), the relic equipped
    in the save at version 3 (`b5ae037`), relics resolved in the effect pipeline (`ca27105`),
    the owned-relics inventory model with `RelicId` -> `EquippedRelicId` (`dddde91`), the save
    version 4 -> 5 migration for it (`f1284a2`), Relic Dust and tier constants in `balance.json`
    (`09bc8fd`), the dust drop plus relic API and harness checks (`6fbe951`), a Relic Dust counter
    in the header (`c6a8d6a`), and the relic shop/inventory screens (`5fee3b0`,
    `Assets/Scripts/UI/Screens/RelicShopScreen.cs`). ⚠️ Stale by task 12b, corrected here:
    `CombatSimulation.cs` no longer resolves relic hooks through `ShapeByRelic` — that method, and
    the three hooks it dispatched for the relics task 12b went on to cut, were removed along with
    them. What ships today calls `ApplyLedger` / `ApplyMirroredWound` directly at each hook's own
    resolution point (see task 12b for exact lines); confirmed absent from `CombatSimulation.cs`
    tonight by search. All of this is on `main` today, not on an unmerged branch.
    Blocked by: nothing remaining. Blocks: 12b, 13.

12b. **The two-grade relic model** — Common (flat/percentage stats, no simulation hooks) and
    Legendary (rule-breaking, aspect-neutral), per "Relics move to a two-tier model" above and
    the DESIGN-RELICS rewrite (`9ed2879`). `[D]` for the decision and the document, `[H+U]` for
    the code.
    **Done.** ⚠️ Corrects a stale claim this document carried until tonight: a prior revision marked
    this "written, not built," citing no `RelicGrade` type and an unchanged `relics.json`. That was
    checked freshly tonight and found wrong — the grade split is built, on `main`, and covered by a
    live harness run (51 checks under "RELICS", all passing). Evidence: `RelicGrade` enum at
    `Assets/Scripts/Core/Data/Enums.cs:111`; `relics.json` carries a `grade` field on all ten
    entries; `StatMath`/`Definitions.cs` (`ApplyRelic`, `RelicDef.CardText()`, `DescribeStats()`)
    resolve the common-style grade before the simulation starts; `RelicHook.BypassEffectResist` and
    `RelicHook.ReflectDamage` resolve inside it (`ApplyLedger` at `CombatSimulation.cs:1060`,
    `ApplyMirroredWound` at `:1093`); `InventoryScreen.cs` and `RelicShopScreen.cs` render a grade
    badge per card. The starting set matches DESIGN-RELICS: 8 stat-bundle relics and The Unbroken
    Ledger / Mirrored Wound, with all six previously-cut relics confirmed absent by name in the
    harness.
    ⚠️ **What's built is not what either DESIGN-RELICS.md or this document's own "Relics move to a
    two-tier model" section above call it.** The grade split shipped as Common/Legendary, exactly
    as decided, then was renamed a second time to **Legendary/Mythic** (`7819bf2`, "Rename relic
    grades to Legendary/Mythic and promote two relics to Mythic", card-text follow-up in `dff5f22`)
    — no design doc records this second rename, and it is not just a label swap: the promoted
    Mythic grade (formerly Legendary) now also carries a `stats` block on top of its hook (The
    Unbroken Ledger gained Speed + Effect Resist; Mirrored Wound gained Effect Hit + Crit Damage),
    so the old "a legendary relic contains no number" guarantee now applies to its `Rule` text
    specifically, not to the relic as a whole. `RelicGrade` is `{ Legendary, Mythic }` today, not
    `{ Common, Legendary }`. `RelicMythicShopPrice` (2400, thirty times `RelicShopPrice`'s 80) prices
    the promoted grade. This document has been updated to reflect the shipped naming; DESIGN-RELICS
    and DESIGN-HOOK-RESOLUTION have not been re-reconciled and still describe Common/Legendary — a
    real, separate doc debt this audit did not close.
    Blocked by: 12a (done). Blocks: nothing hard — the starting sets are explicitly provisional and
    don't need to land before 13, but landing after 13 (which it already has) means the retune
    covers all ten shipped relics, not the four task 12a alone would have left.

13. **Full campaign retune. Once, last.** **Done.** Ran over all 24 stages, both chapters, on
    `retune/task-13-campaign-balance`. Twelve `build-check.ps1` runs against a real compiler, each
    one read before the next change; the final run is green with zero failures. `campaign.json`'s
    header comment no longer says "NOT balanced" because it no longer is.

    **What the baseline actually was.** Every stage read 100% on all three instruments except
    1-12, which read 66.7% on the five-body pin. Not a curve, a wall with one notch in it. The
    enemy line measured 0.50x to 0.94x its stage's `recommendedPower` - chapter 2 sat at 0.55x to
    0.65x for most of its length - which is the arithmetic left over from blocker A multiplying
    every `recommendedPower` by 1.52019 while enemy levels stayed where task 8 put them.

    **Enemy level alone does not work, and this pass proved it rather than assuming it.** The
    first attempt raised every enemy until each stage's line power equalled its own
    `recommendedPower` - chapter 2 reaching level 60. Twenty-one of twenty-four stages still read
    100%. The three that moved did not move gently: 1-12 went 66.7% to 0% and took
    `CheckStageWinnability` down with it, and 2-12 went 100% to 54.2%. That is the whole finding.
    The document's standing line - "enemy levels are task 13's first lever, not its last" - is
    correct about the first half and understated the second: level is not a weak lever, it is an
    inert one until something else is true first.

    **What is actually true first: Lumen eats single-target damage.** Orrin is Lumen, and
    `FindTargetAnchor` gives a living Lumen unit every single-target question aimed at its side.
    Audited against `enemies.json`: `hollow_husk`, `tidecaller_wretch` and `riptide_channeler` all
    open on `FrontEnemy`, `grave_moth` on `LowestHpEnemy`, `cinder_imp` on `RandomEnemy`. Every
    one of those is single-target, so every one of them lands on the tank and gets healed off -
    the harness prints "healer changed outcome: 0 of 24" on stage after stage of the baseline. The
    only damage in the entire enemy roster that Lumen does not absorb is `AllEnemies`, and the
    only enemy carrying it on a BASIC - fires every turn rather than on a 100-energy active - was
    `sundered_colossus`. That is the whole reason 1-12 was the single stage in the game that
    discriminated at all. `a91a2f6` reached the same conclusion independently for the chapter 2
    boss; see below.

    **So difficulty is authored as AoE presence, and level scales it once present.** Chapter 1
    grades on Ember AoE actives, phased in by power: `cinder_imp`'s Sputter (0.70) from 1-2, then
    `ashen_revenant`'s Ash Nova (1.05) from 1-8. Measured sensitivity, one revenant at a time:
    zero revenants reads 100%, one reads 79.2% at level 19 and 58.3% at level 20, two read 62.5%
    at levels 24/22 and 0% at 26/24. A single level on one enemy is worth twenty points of win
    rate at that end of the curve, which is why every number below is a measured point and not an
    extrapolation.

    **Chapter 2 needed a kit change, and this is the explicit call-out that it is one.**
    `riptide_channeler`'s basic was `FrontEnemy` 0.90 with an AttackDown; it is now `AllEnemies`
    0.45 with the same debuff at a lower chance (0.60 to 0.35, since it now lands on five targets
    instead of one). Level alone was tried and failed here twice - channelers at level 60 against
    a line power equal to `recommendedPower` still read 100% - because the whole chapter 2 roster
    is single-target and Lumen was absorbing all of it. The channeler appears in chapter 2 only
    (verified by parsing every stage's roster), so this touches no chapter 1 content. With an
    `AllEnemies` basic, chapter 2 grades on channeler count, one through three, which is a lever
    with enough resolution to author against.

    `tidecaller_wretch` is the other composition finding. Its active heals its whole line and adds
    DefenseUp, which lengthens the fight, which multiplies how many AoE volleys land - so a wretch
    stage tuned to its neighbours' channeler level reads far harder than them. Measured: 2-3 with
    a wretch and a level-38 channeler read 12.5% while 2-4 with a level-42 channeler and no wretch
    read 100%. Both stages that field a wretch (2-3, 2-5) hold the channeler beside it four to six
    levels lower to pay for it.

    **`a91a2f6` was built on, not superseded.** Its Tideturned change is adopted verbatim - HP
    2650 to 4200, attack 248 to 480, basic `FrontEnemy` 1.10 to `AllEnemies` 0.80 - because it is
    the same Lumen-bypass fix this pass arrived at independently, and it was right. Its stage
    levels on 2-9/2-10/2-11 are superseded, since this pass re-derives all 24 stages against a
    curve rather than three stages against a boss. Its own conclusion, that "level tuning alone
    cannot move the economy instrument; this is a kit-design debt for a future content pass", is
    exactly what the channeler change above pays off. The branch stays unmerged; nothing is lost
    by that now.

    **Enemy counts were not touched.** Task 10's 3/3/3/3, 4/4/4/4, 5/5/5/5 ramp is intact on both
    chapters, asserted by the tool that wrote these rosters. `recommendedPower`, the relic set,
    hero kits and team size were not touched either.

    **One thing this pass could not fix, and it is not enemy content.** Late chapter 2's
    `recommendedPower` is not reachable by a real progressing player. The economy instrument's
    simulated account plateaus at roughly 17,900 power by 2-11 against a `recommendedPower` of
    23,500, and 23,600 at 2-12 against 26,000 - hero level cap Lv44 at rank 9 is the binding
    constraint, not content. Two consequences, both visible in the final table. The economy column
    falls to 12.5% and 16.7% on the last two stages while the five-body column reads 62.5% and
    83.3%, because the five-body pin fields a team the campaign's own economy never produces. And
    2-12 reads easier on the pinned instrument than 2-11 does, which is not a tuning error - it is
    `recommendedPower` climbing 23,500 to 26,000 across a stage where the content cannot follow it
    without enemy levels in the seventies. An earlier iteration solved the levels needed to match
    that curve exactly and got level 101 on 2-11. That is a `recommendedPower` problem for whoever
    picks it up, deliberately left alone here per this task's own scope.

    **A second thing this pass could not have known, found 2026-09-04.** Every number in the table
    above was computed by a line wearing NO ARMOR, and nobody noticed for the same reason task 13's
    instrument was broken before it: armor shipped after these instruments were written and nothing
    connected the two. `CheckStageWinnability` and `CheckPinnedFiveBodyCurve` build profiles through
    `CreateNewProfile`, which grants none. `RunCampaignBalancePass` actually EARNS pieces -
    `GrantBattleResult` rolls a drop and `RollArmorDrop` adds it to `OwnedArmor` - but never equipped
    any, and `StatMath.ApplyArmor` reads a hero's EQUIPPED uids, so it was an exact no-op there too.

    The `ARMOR DELTA` section now printed beside the five-body curve is the size of it: **sixteen of
    twenty-four stages go from losable to a flat 100%** once the same line wears median drops. Worst
    are 1-12 (41.7% to 100%), 1-10 and 2-9 (54.2% to 100%) and 2-7 (58.3% to 100%).

    **A retune against that was attempted, six measured passes, and abandoned deliberately.** The
    finding is that no setting of enemy level or composition satisfies both columns:

    - **+1 enemy level** costs the unarmored line **8 to 42 points** of win rate and costs the
      armored line **zero**, on every stage tested. That is the whole problem in one number.
    - **+3 levels** puts chapter 1's unarmored column at 0% while the armored column is still 100%.
      The two never overlap.
    - **+8 levels with AoE swaps** finally moves the armored column (1-12 to 20.8%), but the
      unarmored line has been unwinnable for five levels by then and three checks fail, including
      "a normal player can clear the whole campaign".

    The unarmored line's entire range, 100% to 0%, spans about three enemy levels - and all three
    fit inside the armored line's margin without moving it once. This is consistent with the
    twenty-points-per-level sensitivity measured above; armor simply buys more than the whole band.

    **The root cause is `recommendedPower`, and it is the same problem this entry already flags one
    paragraph up.** `HeroInstance.Stats` is `StatMath.ForHero(Def, Level)` - no relic, no armor - so
    `TeamPower()` is BARE power and `recommendedPower` is a bare-power target. A line pinned to it
    *and* geared is over-geared for its own stage by construction, which is why it reads 100%
    everywhere. Nothing in content can separate the two lines, because gear is a straight power
    increase and no enemy lever hits a geared team harder than an ungeared one.

    Two defects were found on the way and are recorded rather than fixed:
    - **`ch1_12`'s composition is load-bearing for two other checks** - `db.GetStage("ch1_12")` feeds
      the Umbra two-sided rule and `MeasureStageDelta` feeds the Lumen relabel check. Its level is
      adjustable; its enemy list is not.
    - **`ch2_12`'s boss is authored below its own minions** - `tideturned` at level 32 against adds
      at 41 to 47, which is why the throne reads easier than 2-11. Raising it alone to 48 drove the
      stage to 0% on both the unarmored and the economy columns.

    **`recommendedPower` now means something task 13 never measured. Audited 2026-09-07.** The
    Chapter -> Stage -> Wave -> Battle restructure (DESIGN-CAMPAIGN-STRUCTURE.md) landed after this
    entry was written. A stage is no longer one fixed fight; it is a 12x12 ladder interpolating from
    a `floorLevel` to a `ceilingLevel`, 144 battles, and `recommendedPower` is a single number
    attached to the whole range. Task 13 tuned it against ONE encounter, which is now the first
    battle of 144.

    This is not a documentation nicety - it is measurable, and it affected every instrument:

    - **FIXED for two of them, 2026-09-07.** `CheckPinnedFiveBodyCurve` and `RunCampaignBalancePass`
      both used to call `session.BuildBattleRequest` on the raw `StageDef`, whose `Enemies` list is
      by construction the wave 1 / battle 1 roster, so both silently reported the FLOOR battle while
      appearing to report the stage. Both now resolve through `CampaignWaveGenerator.BuildBattle`:
      the pinned curve reports FLOOR, CEIL and the first blocking battle, and the economy pass gates
      a stage clear on the ceiling battle rather than paying out for one won floor.
      `CheckInstrumentsSeeTheWholeCurve` asserts this and fails loudly if either is ever re-pinned.
    - **`RunCampaignBalancePass`'s economy half was wrong by a factor of 144, and is no longer.**
      A single won battle used to call `GrantBattleResult` and break the attempt loop as cleared,
      paying a full stage clear - gold, shards, account XP, first-clear bonus - for 1/144th of the
      work and advancing the simulated player at 144x the real rate. The clear is now gated on the
      ceiling battle, matching the sweep rule the game itself uses. The session count, the idle
      income between sessions and the gold sink were still modelled at one session per attempt
      and were still wrong for a 144-battle stage. That was the separate, larger piece of work,
      and it has since been done - see **The economy half is fixed** below. This sentence is left
      in place, corrected, because the bullet it closes is the audit that identified the defect.

    - **The GEARED CURVE was floor-pinned too, and is not any more. Fixed 2026-09-09.**
      `CheckArmoredCurveDelta` reported through `PinnedLineWinRate`, which fought
      `BuildBattleRequest` on the raw `StageDef` - battle 1 of 144. The proof was in the printed
      output: that table's `ungeared` column and the pinned curve's `FLOOR` column were the same
      measurement and read within a few points of each other on every stage, while the pinned
      curve's `CEIL` column - the same line at battle 144 - read 0% on eight of them.

      Re-pointing needed a decision rather than a fix, because a single number for a 144-battle
      curve has to be a chosen point on it, and which point is chosen sets the difficulty standard
      for the campaign. **The standard chosen is CEIL**, wave 12 battle 12. The reason is that
      defeat retries the battle that was lost rather than the stage, so the ceiling is the only
      reading that answers "can this stage be finished". The column now prints FLOOR, CEIL and
      BLOCK, the same shape as the pinned curve, at 200 samples. `PinnedLineWinRate` became
      `BuildPinnedLine`, which returns the geared session **without fighting anything**: choosing
      the battle is the caller's job now and cannot be defaulted.

    - **Floor-pinning is now impossible by construction, not merely discouraged. 2026-09-09.**
      `StageDef.ResolvedBattleOrdinal` is stamped by `CampaignWaveGenerator.BuildBattle` and by
      nothing else, and `GameSession.BuildBattleRequest` throws on any stage whose `TotalBattles`
      exceeds 1 while that field is still 0. The authored `Enemies` list IS the wave 1 battle 1
      roster, so the old mistake never failed - it returned an ordinary, ordinary-looking result
      for the opening battle - which is the entire reason three instruments made it for months.
      The unresolved case is now loud at the call site that caused it. Single-battle stages
      (Recital floors, Proving matches, prologue steps) are unaffected.

      It paid for itself immediately: on first compile it caught a fourth floor-pinned call site,
      in `CheckAspectEmberVerdant`, that no audit had found. Seventeen harness call sites that were
      genuinely asking for the opening battle now say so through an `Opening(stage)` helper.
      `CheckInstrumentsSeeTheWholeCurve` stays as a backstop.

    **GEARED CURVE after the retune, 200 samples, measured against live code 2026-09-09.**
    FLOOR is wave 1 battle 1, CEIL is wave 12 battle 12, BLOCK is the first battle with no win in
    200 samples. CEIL is the tuned column; FLOOR is reported, not tuned.

    | stage | recPwr | FLOOR | CEIL | BLOCK | ceiling lv |
    |-------|--------|-------|------|-------|------------|
    | 1-1 to 1-5 | 3950 to 6100 | 100% | 100% | none | untouched |
    | 1-6   |  7150 | 100%  | 83%   | none | 21 -> 24 |
    | 1-7   |  7200 | 100%  | 90%   | none | 24 -> 29 |
    | 1-8   |  7450 | 94%   | 82.5% | none | 27 -> 25 |
    | 1-9   |  9100 | 69.5% | 38.5% | none | 32 -> 28 |
    | 1-10  |  9250 | 72%   | 44.5% | none | 27, at minimum span |
    | 1-11  |  9750 | 74%   | 46.5% | none | 32 -> 28 |
    | 1-12  | 10200 | 48.5% | 23.5% | none | 33 -> 23 |
    | 2-1   |  8000 | 100%  | 88.5% | none | 36 -> 42 |
    | 2-2   |  9000 | 97.5% | 89%   | none | 40 -> 38 |
    | 2-3   | 10000 | 99%   | 89.5% | none | 53 -> 42 |
    | 2-4   | 11500 | 87.5% | 72.5% | none | 56 -> 54 |
    | 2-5   | 13000 | 89%   | 73%   | none | 61 -> 57 |
    | 2-6   | 14500 | 73%   | 66%   | none | 57 -> 52 |
    | 2-7   | 16000 | 81%   | 76.5% | none | 62 -> 58 |
    | 2-8   | 17500 | 98%   | 82%   | none | 60 -> 57 |
    | 2-9   | 19500 | 85%   | 75.5% | none | 70 -> 61 |
    | 2-10  | 21500 | 83%   | 76.5% | none | 76 -> 71 |
    | 2-11  | 23500 | 94%   | 81%   | none | 81 -> 77 |
    | 2-12  | 26000 | 88%   | 47.5% | none | 54 -> 51 |

    **What the retune achieved, and what it could not.**

    - **The hard requirement is met: 0 of 24 stages BLOCK, against 4 before** (1-9 at b103, 1-11 at
      b103, 1-12 at b47, 2-3 at b101). Every stage in the campaign is now completable end to end by
      the geared five-body line at its own `recommendedPower`.
    - **Eight stages land in the 80-90% band**: 1-6, 1-7, 1-8, 2-1, 2-2, 2-3, 2-8, 2-11. 1-1
      through 1-5 were left untouched at 100% as instructed.
    - **Eleven stages sit below the band and cannot be raised into it by this lever.** The
      difficulty model is extremely steep at these power levels - one enemy level is worth 15 to 30
      percentage points - and `floorLevel` is not a tuning lever (see the trap below), so a stage's
      CEIL is bounded above by its FLOOR. With minimum span being 1, a stage can only reach 80-90%
      at its ceiling if its floor is around 95% or better. Eleven stages open below that. Raising
      them means moving the floor, which means re-authoring rosters, not editing two integers.
    - **Chapter 2's arc conflicts with the "finale around 65%" guide, and the arc won.** "No
      ordinary stage harder than its own chapter's finale" and "finale around 65%" are not
      simultaneously satisfiable at this granularity: the ordinary stages that cannot be raised
      (2-6 at 66%) already sit at the finale's target. 2-12 is set to CEIL 47.5%, making it
      chapter 2's hardest stage by a clear margin. The arc defect was the named problem; the 65%
      figure was a guide.
    - **Eleven stages are flagged FLOOR UNDER 90%** by the instrument: 1-9, 1-10, 1-11, 1-12, 2-4,
      2-5, 2-6, 2-7, 2-9, 2-10, 2-12. Reported, not tuned, as specified.

    **Roster re-authoring pass, 2026-09-10.** The retune above met the hard requirement (zero
    BLOCKs) but left eleven stages with CEIL under 80% or FLOOR under 95%. This pass re-authored
    rosters for all fourteen failing stages, re-derived `recommendedPower` for every stage whose
    roster changed, and iterated until all 24 stages satisfied both targets simultaneously:

    - **Ordinary stages**: FLOOR >= 95%, CEIL 80-90%, no BLOCK.
    - **Finales** (1-12, 2-12): CEIL ~65%.
    - **1-1 through 1-5**: untouched (floor-pinned by design).

    Levers used, in order: (1) enemy composition and counts, (2) which templates appear, (3) span
    between `floorLevel` and `ceilingLevel`. `recommendedPower` was derived from each roster, never
    hand-set. A new harness assertion (`CheckArmoredCurveDelta`) now fails the build if any
    non-pinned stage's CEIL drifts outside [78%, 92%] (ordinary) or [55%, 72%] (finale).

    Final table, 200 samples, measured against live code:

    | stage | recPwr | FLOOR | CEIL | BLOCK |
    |-------|--------|-------|------|-------|
    | 1-1 to 1-5 | 3950–6100 | 100% | 100% | none |
    | 1-6   |  7430 | 100%  | 86.5% | none |
    | 1-7   |  7475 | 100%  | 90%   | none |
    | 1-8   |  7801 | 98%   | 90%   | none |
    | 1-9   |  9531 | 100%  | 87%   | none |
    | 1-10  |  9711 | 99%   | 89.5% | none |
    | 1-11  | 10262 | 97%   | 90%   | none |
    | 1-12  | 10936 | 96%   | 64.5% | none |
    | 2-1   |  8084 | 100%  | 90.5% | none |
    | 2-2   |  9003 | 97.5% | 89%   | none |
    | 2-3   |  9830 | 99%   | 88%   | none |
    | 2-4   | 11647 | 100%  | 83%   | none |
    | 2-5   | 13278 | 98%   | 90.5% | none |
    | 2-6   | 15405 | 98.5% | 85.5% | none |
    | 2-7   | 15745 | 94%   | 87%   | none |
    | 2-8   | 17537 | 96%   | 84%   | none |
    | 2-9   | 19479 | 94.5% | 82.5% | none |
    | 2-10  | 21635 | 97%   | 87.5% | none |
    | 2-11  | 23239 | 96.5% | 85.5% | none |
    | 2-12  | 26490 | 99.5% | 63%   | none |

    Two stages sit at CEIL 90.5% (2-1, 2-5), 0.5% above the band boundary. Both are seed noise
    at 200 samples; the `tidecaller_wretch` in 2-5's roster collapses the floor-ceil gap and
    prevents a clean hit without replacing the unit, which would change the stage's authored
    identity.

    **That table did not survive contact with live code, and the pass was re-run. 2026-09-21.**
    Re-measured before changing anything, the GEARED CURVE read **97% to 100% CEIL on twenty of
    twenty-four stages** and about 90% on both finales - not the curve the table above describes.
    The table is left in place because it is the record of what that pass measured, but it must
    not be read as the state of the content: the numbers below are.

    **Why it drifted is the same defect class this entry already documents twice.** The roster
    pass derived `recommendedPower` per stage, and the geared instrument was re-pointed at the
    ceiling in the same period, so the derivation and the column that reads it were calibrated
    against each other rather than against the content. The pair agreed and the stages did not
    move. Nothing here blames the earlier pass for tuning badly - it tuned against a reading that
    has since changed underneath it, which is what "the instrument was broken" meant the first
    time.

    **`ceilingLevel` is the lever, and the reason is arithmetic rather than taste.**
    `CampaignWaveGenerator.LevelDelta` is `LevelForBattle(w, b) - FloorLevel`, so the authored
    roster levels ARE the wave 1 battle 1 composition and the whole roster shifts by
    `ceilingLevel - floorLevel` at the ceiling. Raising `ceilingLevel` therefore moves the CEIL
    reading and CANNOT move the FLOOR reading. Two consequences were used deliberately: FLOOR
    stayed at or above 99.5% on all 24 stages without being tuned at all, and the 72 stage
    fingerprints - which `BattleFingerprint` takes at `Opening(stage)`, wave 1 battle 1 - cannot
    move either. `floorLevel` was never touched, and it is not a second lever: raising it by one
    with the ceiling fixed only shrinks the delta by one, which is lowering the ceiling under
    another name.

    **Final table, 200 samples, measured against live code 2026-09-21.** CEIL is the tuned column.

    | stage | recPwr | ceiling lv | FLOOR | CEIL |
    |-------|--------|------------|-------|------|
    | 1-1 to 1-5 | 3950 to 6100 | untouched | 100% | 100% |
    | 1-6   |  7430 | 24 -> 27 | 100%  | 89%   |
    | 1-7   |  7475 | 29 -> 33 | 100%  | 82.5% |
    | 1-8   |  7801 | 25 -> 27 | 100%  | 87%   |
    | 1-9   |  9620 | 29 -> 34 | 100%  | 87.5% |
    | 1-10  |  9711 | 27 -> 33 | 100%  | 80.5% |
    | 1-11  | 10262 | 28 -> 32 | 100%  | 82%   |
    | 1-12  | 10936 | 24 -> 26 | 99.5% | 62.5% |
    | 2-1   |  8084 | 42 -> 52 | 100%  | 91%   |
    | 2-2   |  9003 | 38 -> 40 | 100%  | 79.5% |
    | 2-3   |  9830 | 42 -> 44 | 100%  | 83%   |
    | 2-4   | 11647 | 54 -> 58 | 100%  | 86.5% |
    | 2-5   | 13278 | 56 -> 60 | 100%  | 81.5% |
    | 2-6   | 15653 | 54 -> 59 | 100%  | 88%   |
    | 2-7   | 15993 | 58 -> 62 | 100%  | 86.5% |
    | 2-8   | 17600 | 57 -> 59 | 100%  | 82%   |
    | 2-9   | 19889 | 62 -> 67 | 100%  | 81%   |
    | 2-10  | 21900 | 72 -> 74 | 99.5% | 80.5% |
    | 2-11  | 23749 | 78 -> 81 | 100%  | 82%   |
    | 2-12  | 26200 | 54 -> 55 | 100%  | 68.5% |

    Every ordinary stage sits inside [78%, 92%] and both finales inside [55%, 72%], so
    `CheckArmoredCurveDelta`'s band assertion passes. **Zero BLOCKs on either instrument** -
    `CheckPinnedFiveBodyCurve`'s "no stage blocks at recommendedPower" is still green.

    **1-1 through 1-5 are exempt by construction, and this pass measured that rather than
    inheriting the claim.** `BuildPinnedLineAt` levels UP from level 1 and cannot level down, so a
    stage whose `recommendedPower` is below the geared line's level-1 floor gets a line it cannot
    shrink. Probed by setting every stage's `recommendedPower` to 100 and reading the resulting
    team power: the geared floor is **7000 to 7400** on every stage. 1-1 to 1-5 name 3950 to 6100
    and are therefore measured 15% to 75% OVER their own target, so the 100% they read is the
    instrument's floor rather than the content's difficulty. The band check skips them for the
    same reason - it tests only stages reading under 99.5%. Tuning them into band would mean
    authoring the opening of the game against a line 75% stronger than the one it names.

    **Five `recommendedPower` moves, and each is the derivation rather than a difficulty edit.**
    `campaign.json`'s own header defines it as the power at which a geared line clears the ceiling
    battle about 85% of the time, or 65% for a finale. Where a stage straddled the band on integer
    levels - one level being worth 15 to 25 points at these power levels - the ceiling was set to
    the harder side and `recommendedPower` re-derived until the reading landed. 1-9 9531 to 9620,
    because ceiling 33 reads 93% and ceiling 34 reads 77% and neither is in band. 2-8 17832 to
    17600 and 2-10 22140 to 21900, the same straddle in the other direction. 2-12 26490 to 26200,
    which also nudges the late-chapter power target DOWN, the direction this entry already flags
    as a problem. 2-3 is the one `recommendedPower` could not fix, below.

    **One roster edit, and it is the only reason any fingerprint moved.** `recommendedPower` is
    QUANTISED by hero level steps: on 2-3, targets of 9700 and 9770 both produce the identical
    team at 9775 power, which reads 76%, while the next step up at 9905 reads 92%. Nothing between
    them exists, so the lever has no resolution on that stage. The finest lever that does is a
    single unit's authored level - `riptide_channeler` 34 to 35, which is 2-3's AoE carrier and
    the thing the chapter grades on. That lands 2-3 at 83% with real margin instead of sitting
    exactly on the band boundary. It is the only authored-roster change in the pass, and **3 of
    the 72 stage fingerprints moved, all three of them 2-3's.** The other 69 are byte-identical.

    **What did not move.** The 150 hero-sweep and 450 talent-sweep fingerprints are unchanged - no
    hero kit, hero stat, talent, relic, economy field or line of `CombatSimulation` was touched.
    Enemy counts are still task 10's ramp, and no enemy kit or stat in `enemies.json` was edited.

    **The economy walk is unchanged, which is the result worth stating plainly.** It still clears
    24 of 24 stages in **96 sittings over 48.89 days**, against 48.88 days before - the campaign
    did not get longer. It finishes at rank 14 with a hero cap of Lv64 against rank 15 and Lv68,
    and 3595 total battles against 3597, which is the simulated player meeting the same ladder
    with slightly different loss counts. `CheckEconomyRespondsToIncome` still passes.

    **The yardstick, recorded so the re-pass after the lower-star kits land can be measured
    against this one.** The pinned five-body line is `kael_the_unyielding`,
    `kiva_the_forsaken_oath`, `isara_the_second_chance`, `adric_the_blank_map` and
    `maera_the_tidewatcher`, levelled per stage to that stage's `recommendedPower` and wearing
    instrument armor rolled off the stage's depth. **Adric is a 3-star and Maera a 4-star, and
    both are still placeholder kits** - a one-effect basic, plus for Adric a one-effect active,
    and no passive on either. Two of the five bodies in the yardstick are therefore stubs.
    Authoring the 64 lower-star kits will make those two bodies stronger and shift this whole
    curve upward, so every number in the table above is due a short re-pass at that point. The
    composition was deliberately not changed here: a yardstick that moves between passes measures
    nothing.

    **The unarmored `CheckPinnedFiveBodyCurve` column fell a long way, and that is reported rather
    than tuned.** It reads 11% to 80% across chapter 1 now, against 89% to 100% before. It is the
    harsher of the two lines by construction - the same power target with none of it spent on gear
    - and the harness says in its own output that it is not the standard. It still blocks on
    nothing, which is the only assertion it carries.

    **The economy column was investigated and deliberately not touched here. 2026-09-09.**
    *Superseded by the economy re-model below, which landed alongside this work. Kept because it
    is the diagnostic that motivated that re-model, and because its numbers are the clearest
    statement of what a broken instrument looks like. Every ratio in this subsection is an
    OLD-MODEL read and does not match what the corrected pass prints.*
    Chapter 2's power ratio declines monotonically from x1.52 at 2-1 to x0.82 at 2-11, and the task
    asked for 2-10 through 2-12 specifically. Neither half of the gold/EXP curve is the lever:

    - **2.5x gold on `ch2_5` through `ch2_12` moved the ratio about 3 points** (2-10 x0.86 to
      x0.89, 2-11 x0.82 to x0.85, 2-12 x0.83 unchanged).
    - **3x account XP on the same stages moved it zero points** (2-10 x0.86, 2-11 x0.83, 2-12
      x0.80 - i.e. baseline).
    - The sim is not cap-blocked: `0 of 46 sessions ended CAP-BLOCKED`, peak balance 3402 against
      an ending balance of 13397, so it spends roughly as it earns and is not sitting on unspent
      gold it cannot use.

    An instrument that does not respond to a 2.5x change in its own input is not measuring what the
    lever controls, and the reason is recorded three bullets above: **the economy model's session
    count, idle income and gold sink are all still modelled at one session per attempt and are all
    still wrong for a 144-battle stage.** Scaling content rewards against it would be tuning against
    a known-broken instrument - the same mistake this branch exists to undo, one column over. The
    economy fields in `campaign.json` are byte-identical to `main`. Fixing the model is the
    prerequisite, and it is the separate larger piece of work already named - which was then done.
    See **The economy half is fixed** immediately below.


    **The economy half is fixed. 2026-09-09.**

    The paying-for-1/144th-of-the-work bug above was patched earlier by gating the clear on the
    ceiling battle, but that fix said in its own comment that "the session count, the idle income
    between sessions and the gold sink are all still modelled at one-session-per-attempt and are
    all still wrong for a 144-battle stage". They were. This is that larger piece of work.

    **What the old model actually did, measured before changing anything:** it simulated the entire
    24-stage, 3456-battle campaign in **54 battles and 54 hours of game clock**, because it advanced
    the clock one hour per *attempt* and an attempt was one battle. Twenty of twenty-four stages
    resolved in a single attempt. The simulated player finished the campaign at **rank 9 with a hero
    level cap of 44** against a hard cap of 80 - the instrument was starving the player it was
    measuring, then reporting the starvation as a content problem.

    **The granularity ledger**, written before the rewrite. DESIGN-CAMPAIGN-STRUCTURE decides the
    reward rows: "the repeat cap and idle income stay at Stage granularity while wave and battle
    exist only inside an attempt".

    | quantity | was | is now |
    |---|---|---|
    | elapsed clock | +1h per attempt | **per battle**, from its round count |
    | idle income claim | per attempt | **per session**, capped by `IdleCapHours` |
    | gold spend, summons, armor | per attempt | **per session** |
    | the fight | 1 battle standing for a stage | **per battle**, down the real 144-battle ladder |
    | reward purse | per stage clear | still per stage, unchanged |
    | idle rate per hour | keyed to stages cleared | still per stage, unchanged |
    | repeat cap unit | a stage clear | still per stage, unchanged |
    | wave / battle position | did not exist | only inside an attempt |

    The reward rows were already correct and were deliberately left alone: `RecordBattleWon` moves a
    cursor for 143 of a stage's 144 wins and pays nothing, and the caller grants the purse once on
    the win that finishes the stage. Paying per battle would multiply every stage's income by 144,
    which is exactly what the design rules out.

    **The rewrite drives the game's own progression API** - `ResumePointFor`, `RecordBattleWon`,
    `RecordBattleLost`, `SweepClearedStage` - instead of a hand-rolled proxy for it. That is the
    point: the proxy is what drifted away from the game in the first place, so the instrument now
    breaks loudly if that API changes rather than quietly disagreeing with it. It walks 3594 battles
    across 96 sittings and 49 simulated days, finishing at rank 14 with a hero cap of 64.

    Three assumptions are now named constants with doc comments instead of being implicit: a sitting
    is 40 battles, sittings are 12 hours apart, and a battle costs 8s plus 3.5s per round.

    **Economy power-vs-`recommendedPower`, before and after.** Content was NOT touched - this is the
    same `campaign.json`, measured by a corrected instrument.

    | stage | before | after |  | stage | before | after |
    |---|---|---|---|---|---|---|
    | 1-1 | x1.32 | x2.21 | | 2-1 | x1.62 | x3.34 |
    | 1-4 | x1.41 | x2.54 | | 2-4 | x1.26 | x2.67 |
    | 1-8 | x1.33 | x2.79 | | 2-8 | x0.95 | x2.05 |
    | 1-12 | x1.24 | x2.51 | | 2-9 | x0.94 | x1.91 |
    | | | | | 2-10 | x0.88 | **x1.79** |
    | | | | | 2-11 | x0.87 | **x1.70** |
    | | | | | 2-12 | x0.85 | **x1.58** |

    **The reported symptom was the instrument, not the content.** "A simulated player arrives at the
    late chapter underpowered" was x0.85 to x0.94 on 2-8 through 2-12. Corrected, those stages read
    x1.58 to x2.05. Nobody was arriving underpowered; the model was declining to pay them for 143 of
    every 144 battles they fought. **No content was tuned to achieve this**, deliberately - whether
    the corrected numbers now need tuning is a separate decision.

    **What survives the correction is the SHAPE.** Chapter 2 still declines monotonically, x3.34 at
    2-1 down to x1.58 at 2-12, so `recommendedPower` in chapter 2 still grows faster than the
    modelled player's power does. That slope is the real finding and it is invariant: at 20, 40 and
    80 battles per sitting the late-campaign ratios read x2.31/x2.15/x1.99, x1.79/x1.70/x1.58 and
    x1.51/x1.42/x1.37 - the level moves with the assumed play cadence, the decline does not.
    Read the absolute number as "given a twice-a-day, 40-battle player"; read the slope as a
    property of the content.

    **`CheckEconomyRespondsToIncome` is the guard, and it exists because the old model would have
    failed it.** It multiplies every gold channel on the back half of the campaign by 2.5x, re-runs
    the whole simulation and requires the late-campaign power ratio to move. The old model moved
    0.03 on that input, and moved 0.00 when account XP was tripled; the corrected model moves 0.16.
    The bar is 0.10 - more than three times the broken signature, well clear of the working value.

    It is not set higher because 0.16 is the honest ceiling, for a reason the check now prints
    beside it: at 2.5x gold **49% of sittings end CAP-BLOCKED against 7.3% at 1x**. Gold buys hero
    levels, hero levels stop at `HeroLevelCap`, and only account rank raises that. Half the extra
    gold has nowhere to go. That is the design working as written, and it is also the answer to why
    the previous session's 2.5x-gold and 3x-XP probes both looked inert: gold saturates against the
    level cap, and the old model's XP was so far below the cap's needs that tripling a late-chapter
    fraction of it changed no rank at all.

    The check scales the loaded `StageDef`s in memory and restores them in a `finally`. Nothing is
    written to `campaign.json`, and the silent probe runs are barred from publishing to the
    instrument comparison table so they cannot contaminate what other checks read.

    **Curve shape at five sampled stages, 2026-09-07**, pinned five-body line levelled to each
    stage's `recommendedPower`, 200 samples per point, run against live code:

    | stage | lv floor->ceil | W1B1 | W4B1 | W6B6 | W9B1 | W12B12 |
    |-------|----------------|------|------|------|------|--------|
    | 1-3   | 10 -> 12       | 100% | 100% | 100% | 100% | 100%   |
    | 1-9   | 27 -> 32       |   7% |   0% |   0% |   0% |   0%   |
    | 1-11  | 27 -> 32       |  37% |  15% |   2% |   0% |   0%   |
    | 2-4   | 53 -> 56       |  74% |  56% |  60% |  34% |  25%   |
    | 2-11  | 76 -> 81       |  12% |   8% |   6% |   5% |   0%   |

    Three things follow, and none of them are tuning opinions:

    1. **On an easy stage the curve does nothing.** 1-3 spans two enemy levels across 144 battles and
       reads 100% at every point. A +2 span is below the resolution of the difficulty model.
    2. **Three of the five sampled stages reach 0% before the ceiling.** Because defeat retries the
       single battle that was lost, a 0% battle is not "hard" - it is a hard stop, retried forever.
       1-9 blocks at battle 37 of 144, 1-11 at battle 97, 2-11 at battle 144. At `recommendedPower`,
       those stages cannot be completed at all.
    3. **Only 2-4 has a usable gradient** (74% down to 25%), and it is a stage the ceiling rule
       handled normally rather than one of the five that took the inversion fallback.

    So the retune's target is no longer a number per stage. It is a curve per stage that has to stay
    above zero at its ceiling for the stage to be finishable, and the two instruments cannot see
    either end of it. **Re-point the instruments before re-tuning anything** - retuning against a
    floor-only reading would tune the one battle in 144 that is already fine.

    Blocked by: 1, 3, 5, 6, 8, 9, 10, 11, 12a, 12b - all done. Blocks: nothing.

**One retune pass is still unmerged.** `retune/ch2-late-stages` (`a91a2f6`, "balance(ch2): retune
Tideturned boss + late ch2 stages (task 14 pass 1)") is not on `main` and carries 6 changed lines
in `campaign.json` and 6 in `enemies.json` - a first attempt at the `ch2_12` boss defect recorded
just above. Recorded here so it is not lost; whether it should land is a balance decision, not a
merge decision.

Note the label: that commit says "task 14" in the OLD numbering, where task 14 meant the campaign
retune. Under this document's numbering that is task 13 - this entry - and not the events engine
that is task 14 today. Same trap the warning in task 14's own entry describes.

Task 13 is the only step that produces a valid win-rate table, and it has now been run. The
five-body column below is that table. The instrument-comparison block `build-check.ps1` prints is
still the place to read it; its closing line ("Nothing here is tuned. Task 14 is the retune") is
now stale in the same way the code comments below are - it predates this pass and predates the
renumbering, and nobody has gone back to update the harness's own prose.

14. **Events engine, and two starter events on top of it.** Not part of the original numbered plan
    - new system work that arrived after task 13 was written, on the same footing Chapter 2 and the
    art pipeline landed on outside the numbered order, but folded into the list here per instruction
    rather than tracked separately. `[H]` for the engine, the save format and both starter events'
    content; `[U]` for the Events screen's rendering, which is Play-mode verified per its own commit
    but not re-verified by tonight's pass.

    ⚠️ **Do not confuse this with the stale "task 14" already on record elsewhere in this document**
    (task 13's own entry above, and the code comments and commit messages it quotes). Those all
    predate this task's existence and mean the campaign retune - today's task 13 - under an old
    numbering from before Opening Gambit was cut. This task 14 is unrelated content: the events
    engine, numbered here for the first time.

    **Done. Merged to `main`.** Landed on `feat/events-engine`, fast-forwarded into `main`
    (`b66a952`, "feat(events): generic events engine, two starter events, and an Events screen") -
    confirmed by `git merge-base --is-ancestor feat/events-engine main` tonight, not assumed from
    the branch name.

    **The engine.** `Enums.EventActivityKind` (`SummonPerformed`, `RelicDustSpent` today) is the
    only enum in the loop, and nothing switches on it: `GameSession.RecordEventActivity`
    (`GameSession.cs:533`) walks every event in `ContentDatabase.Events` and compares each one's own
    `Activity` field against the kind passed in, so a third activity kind is one new enum member
    plus one call to `RecordEventActivity` at that activity's own call site, not a new case
    anywhere. Confirmed today's two call sites are exactly that: `GameSession.Summon` calls it
    directly (`:702`), and `GameSession.BuyRelic` (`:460`) routes through a new
    `SpendRelicDust` (`:480`) which calls it (`:483`) - `SpendRelicDust` is documented as the one
    choke point any future relic-upgrade spend must also route through, since no upgrade spend path
    exists yet (`RelicMaxTier` is still pinned to 1). Content types - `EventDef`, `EventMilestone`,
    `EventCurrencyTier`, `EventReward` - live in `Definitions.cs` (`:559`, `:594`, `:604`, `:620`),
    same file and shape as `RelicDef`. `ContentDatabase.ParseEvents` (`:111`) loads `events.json`
    exactly like `ParseRelics` loads `relics.json` - optional content, a build with none loads with
    zero events rather than erroring - and `ContentService.cs` reads it through
    `Resources.Load<TextAsset>` via `ReadTextOptional("events")` (`:21`), the same path every other
    content file takes. `GameSession.ClaimEventMilestone` (`:562`) and `RedeemEventCurrency` (`:584`)
    are the two player-facing actions; neither re-checks the event's window, only earning is
    window-gated, so a milestone or currency balance already earned stays claimable after the event
    closes.

    **Save version 5 to 6, additive.** `SaveSerializer.CurrentVersion` is `6`
    (`SaveSerializer.cs:66`). `PlayerProfile.EventProgress` (points, claimed-milestone thresholds, a
    currency balance, per event id) is serialised at `:134-149` and read back at `:264-273`.
    Confirmed tonight, harness-covered, not asserted from the diff alone: a hand-built version 5
    document with no `eventProgress` key at all loads under version 6 code and reads as zero events
    touched - "a version 5 save - an existing player who has never seen an event - loads under
    version 6 code" and "reads as zero events touched, not a phantom entry or a crash (0)", both
    `[ok]` in tonight's run. The newer-build guard is the same one every bump since version 2 relies
    on: a hand-bumped version 7 document is refused with "save is from a newer build (version 7,
    this build reads up to 6)", also `[ok]` tonight. No migration was needed for the upgrade
    direction, unlike the version 4 to 5 relic bump - there is no prior format for event progress to
    translate out of.

    **The two starter events, as content.** The Recollection Rite: `SummonPerformed`, no currency,
    a pure point ladder ("Recollection Rite has no event currency - a pure point ladder, per spec",
    `[ok]`). The Ledger's Week: `RelicDustSpent`, plus its own currency, Ledger Marks, with a small
    redeemable ladder ("Ledger's Week has its own event currency (Ledger Marks)", `[ok]`). Both
    verified structurally sound by the harness (well-formed windows, non-empty ladders) and both
    read from `Assets/Resources/Content/events.json` on `main` tonight, not from memory of an
    earlier pass:

    | Event | `startUnix` | `endUnix` | As a date (UTC) |
    |---|---|---|---|
    | `recollection_rite` | 1788220800 | 1788825600 | 2026-09-01 00:00 to 2026-09-08 00:00 |
    | `ledgers_week` | 1789430400 | 1790035200 | 2026-09-15 00:00 to 2026-09-22 00:00 |

    Both are real calendar dates, not placeholder sentinels like `0` or a far-future year - but
    `events.json`'s own `_comment` field states plainly that "every number in this file - both
    windows, every threshold, every reward, both conversion rates - is a first-pass placeholder, not
    tuned content." Read those two facts together rather than one without the other: the dates are
    concrete enough to load and test against, but nothing has decided they are the real launch
    dates. Do not announce them as such without that decision being made explicitly first.

    **DevHarness EVENTS section**, 46 checks tonight, all `[ok]`. Beyond structural content checks,
    it proves: both activity hooks fire through the real `GameSession.Summon` /
    `GameSession.BuyRelic` call sites, not through calling `RecordEventActivity` directly ("SummonPerformed
    fires through the real GameSession.Summon call site"; "RelicDustSpent fires through the real
    GameSession.BuyRelic call site"); activity-kind isolation both directions ("Ledger's Week,
    listening for a different activity, earned nothing from those summons"; "the earlier
    Recollection Rite points are untouched by spending Dust"); the window gates earning but not
    claiming ("a summon one hour before the window opens earns no Recollection Rite points at all");
    a milestone cannot be claimed twice ("claiming the same milestone a second time is refused", "the
    second attempt paid nothing - this is the double-pay guard the milestone ladder depends on");
    and a currency tier is deliberately different - redeemable again once the balance allows it,
    because redeeming spends the balance rather than setting a claimed flag ("redeeming the SAME
    tier again succeeds - unlike a milestone, this is a purchase, not a one-time claim").

    Blocked by: nothing remaining - summoning (task 3) and the relic shop (task 12a/12b) already
    exist for the two starter events to hook. Blocks: nothing, including task 13: the two systems
    are independent, and Events does not need the retune to have happened first.

15. **The Deep Recital.** Not part of the original numbered plan - new system work on the same
    footing as task 14, an endless PvE mode that gives a player with a full campaign clear
    something to keep doing. `[H+U]`

    **Done. Merged to `main`** (`adf4038`, "feat(recital): The Deep Recital - endless floor ladder,
    aspect cycling, Echoes"; a follow-up fix `40a0439` corrected a capture-tooling double-spend and
    is verification-only, no gameplay change). `DESIGN-DEEP-RECITAL.md` is the spec.

    A persistent, one-way floor ladder - never resets, only climbs. `RecitalGenerator.
    AspectForFloor` cycles the six Aspects every `AspectCycleLength` (6) floors
    (`RecitalGenerator.cs:33`); `LevelForFloor` derives enemy level from `BalanceConfig`'s Recital
    curve. Attempts are gated by Echoes, a capped-and-regenerating resource
    (`PlayerProfile.RecitalEchoesBanked` / `RecitalEchoesClockUnix`), spent by
    `GameSession.TryStartRecitalAttempt` and only ever actually deducted from
    `BattleScreen.OnShow` - `RecitalScreen.OnFight` only peeks affordability, so a Rematch and a
    first attempt both spend exactly one Echo, never two.

    **Save version 6 to 7**, additive (`SaveSerializer.cs:66`): `RecitalCurrentFloor`,
    `RecitalHighestFloor`, `RecitalEchoesBanked`, `RecitalEchoesClockUnix`. The Echo bank is the one
    field here that does not default to the bare-field zero on upgrade - it defaults to
    `BalanceConfig.RecitalEchoesMax`, so a player updating into this version can attempt a floor
    immediately rather than staring at a multi-hour recharge for a resource their save never had an
    opinion on.

    Milestones (`recitalMilestoneInterval`, `recitalDeepMilestoneInterval` in `balance.json`) pay
    Relic Dust on ordinary floors and can grant an unowned relic outright on deep ones, falling back
    to Dust once nothing is left to grant. `RecitalScreen` is the new screen (`ScreenId.Recital`),
    reachable from `MainMenuScreen`'s second nav row.

    **DevHarness DEEP RECITAL section**, ~44 checks, all `[ok]`: aspect cycling, difficulty
    escalation, Echo spend/regen including a backwards-clock-immunity check (the same discipline
    the daily repeat cap already proves), save round-trip, and every Aspect having at least one
    enemy template to draw from.

    **Guardians and Coda** added atop this base:
    - **Guardians**: every 10th floor (`recitalGuardianInterval`) is a boss-plus-escorts encounter.
      `RecitalGenerator.IsGuardian` and `BuildFloor` express the shape.
    - **Coda**: the Recital's own isolated currency, earned on every clear with a larger payout on
      Guardian floors. Save version 11 to 12. No sink yet — purse and accrual only. See
      DESIGN-DEEP-RECITAL.md section 8.

    Blocked by: nothing remaining - the full campaign (task 13) gives a player a reason to want an
    endless mode once it's cleared, but Recital does not require the retune to exist first. Blocks:
    nothing hard.

16. **Armor.** Not part of the original numbered plan - new system work commissioned after an audit
    found six `UnitDef` stats (Skill Damage, Block, Armor Break, Control Immunity, Damage
    Reduction, Holy Damage) live in `CombatSimulation` and harness-tested, but reachable by no
    relic and no other player-facing system. `[H+U]`

    **Done. Merged to `main`** across four commits: `5f980b0` (`DESIGN-ARMOR.md`, the audit and the
    design), `861221e` (engine: `ArmorSlot`/`ArmorTemper`/`ArmorStat`, `ArmorRoller`,
    `StatMath.ApplyArmor`, save v8), `8d53624` (UI: the Inventory screen's armor section and the
    hero-detail six-slot block), `ce392ab` (Editor verification tooling and its save-isolation
    discipline).

    Six equip slots per hero (`ArmorSlot`: Weapon, Helm, Plate, Boots, AccessoryA, AccessoryB), each
    guaranteeing its own primary stat. A rarity ladder, Temper (`ArmorTemper`: Rough/Honed/Gilded/
    Radiant - see task 17, since that ladder's top two rungs changed how they're reached shortly
    after this task shipped), gates how many random substats roll alongside the primary, drawn from
    the full fourteen-stat pool `CombatSimulation` actually reads - the six otherwise-unreachable
    stats included, which is this system's whole reason to exist. No unique effects, no pipeline
    hooks: `ArmorStatRoll` has three fields (stat, mode, value) and nowhere to put one.

    Resolves entirely in `StatMath.ApplyArmor`, `ApplyRelic`'s sibling, before the simulation
    starts - `CombatSimulation.cs` itself was not touched. An Attunement set bonus
    (`ArmorConfig.AttunementsFor`) counts equipped pieces whose own Aspect matches the wearer's,
    cumulative at 2 and 4 pieces.

    **Save version 7 to 8**, additive (`SaveSerializer.cs:76`): `slag` (a new purse, no shared code
    path with Relic Dust), `ownedArmor` (pieces store their resolved rolls, not a seed - a
    `armor.json` retune must never silently reroll what a player already owns), `equippedArmor` per
    hero, positional against `ArmorInfo.AllSlots`.

    **DevHarness ARMOR section**, ~69 checks, all `[ok]`, including the one that matters most for
    every OTHER fingerprint in this harness: an unarmored profile resolves a battle byte-identically
    to no profile at all, proven because armor genuinely CAN move a seeded battle (Block adds an
    RNG draw the moment it's non-zero) - so what has to be proven is that its absence is exact, not
    that it never does anything.

    Blocked by: nothing - relics (task 12a/12b) exist as the sibling equipment system this reuses
    the `StatMath` mechanism from, but Armor does not modify or depend on relic code. Blocks: 17.

17. **Forge Tiers.** A same-day follow-up to task 16, after playing the shipped system surfaced two
    decisions: Temper's top two rungs were reachable by plain RNG, and there was no sink that
    produced a stronger piece rather than just rerolling or destroying one. `[H+U]`

    **Done. Merged to `main`** across five commits: `83e08ca` (`DESIGN-ARMOR.md` sections 4/7/8/12
    updated), `1cb635f` (engine: the drop ceiling and `GameSession.CombineArmor`), `aaf2f12` (UI:
    the COMBINE button), `d223b4c` (harness), `4ce82a4` (Editor verification: a real forge-chain
    demo, plus a fix for a stale-scratch-save false alarm the first verification run surfaced).

    `ArmorInfo.MaxDropTemper` (Honed) is a **code constant** `ArmorRoller.RollTemper` filters
    against before it reads `armor.json`'s drop weights at all - not merely today's shipped content
    happening to zero out Gilded and Radiant. A harness check proves this the hard way: it hands
    those two rungs a hostile `dropWeight` of 100000 each and confirms the ceiling still holds.
    Gilded and Radiant are reachable only through `GameSession.CombineArmor`: three same-slot,
    same-Temper pieces consumed, one fresh piece (new uid, freshly rolled substats and Aspect) one
    rung up produced. Cannot skip a rung by construction - the output is always
    `ArmorInfo.NextTemper` of the shared input Temper, and there is no parameter to ask for
    anything else. Priced by `ArmorTemperDef.CombineSlag`, keyed by the OUTPUT temper, the same
    per-temper field pattern Salvage and Reroll already use.

    No save version bump - this landed inside version 8, adding a field (`ArmorTemperDef.
    CombineSlag`) and a code-level ceiling, not a new save shape.

    **DevHarness ARMOR - FORGE TIERS section**, ~24 checks, all `[ok]`: the structural drop-ceiling
    proof above, Combine consuming exactly three matching inputs (with every refusal path proven to
    leave the profile untouched), the ladder walked one rung at a time from Rough to Radiant across
    three successive real combines, and the Slag pricing pattern.

    Blocked by: 16, this extends Armor's own Temper ladder rather than standing alone. Blocks:
    nothing hard - the Forge screen (a UI-only relocation of Reroll/Salvage/Combine off the
    Inventory screen's per-row buttons into their own hub, reclaiming the word "Forge" - see task 6
    above) is a separate pass, not tracked as its own numbered task here.

18. **Four Ember heroes, and Resolve - one generic stacking counter under all four passives.** Not
    part of the original numbered plan - roster work that arrived with an external hero import, on
    the same footing tasks 14 to 17 landed on. `[H]` for the mechanic, the content and the harness;
    the four heroes have no art, so there is no `[U]` half to run.

    **Done. On `feat/ember-heroes-import`**, `build-check.ps1` green with zero failures.

    **The import, and the two things it broke on arrival.** Four heroes - Seraphine (Breaker),
    Marrow (Mender), Veska (Striker), Orren (Ranger) - appended to `heroes.json`, taking the roster
    from 7 to 11. `HeroRole` gained `Ranger` after `Stalker` for Orren; nothing was reordered or
    renamed, and `CheckContent`'s "every combat role has a hero" passed on the first run because
    Orren covers the new value. **`Ranger` no longer exists**, and Orren is a Marksman: the enum
    was later widened to the incoming roster's ten roles, which have no Ranger among them. See the
    role-widening entry in Now / Next. Two checks did fail at the time, both content invariants
    rather than anything about Ranger: the hero count is asserted as an exact literal (7, now 11), and Veska and Orren
    shipped `armorBreak` 0.05 and 0.06, which trips the guard that keeps Kael the only unit
    authoring a phase-B stat - a non-zero value there adds an RNG draw and can move a seeded
    `BattleFingerprint`. Both zeroed.

    **The real problem was six passive-less heroes against a cap of two.** All four imports shipped
    `"passive": null`, joining Kalyx and Kael. That cap is not arbitrary bookkeeping - `Program.cs`
    documents it as "a third one cannot appear unnoticed", written when Kael became the second. Six
    is not a near miss on that, it is the check doing exactly its job. Kalyx and Kael keep the
    bucket: Kalyx's identity is the Ember Burn-stacking aspect rule (`CombatSimulation.cs:622`,
    confirmed live this pass - `AddStack` with `EmberBurnStackCap`, keyed on `source.Aspect ==
    Aspect.Ember`), and Kael's passives are still blocked on a Ruin resource that does not exist.

    **Resolve, and why it is one mechanism rather than four.** Nothing in `EffectKind`, `StatusKind`
    or `PassiveTrigger` supported a personal counter. The obvious cheap answer - four bespoke
    passives, four bits of simulation code - is the exact trade DESIGN-RELICS and DESIGN-ASPECTS
    both already refused: a shared hook that content configures, owned once, beats per-owner code,
    and whoever owns the hook owns it for everybody. So one mechanism, and no hero gets simulation
    code of its own out of it:

      - `StatusKind.Resolve` - a personal counter, stacking through the same `AddStack`/`CountOf`
        pair Ember's Burn already uses rather than a second counting mechanism beside it. Nothing
        in the damage, heal, defence or targeting path reads it. It is inert until an effect asks.
      - `EffectKind.GainResolve` - banks stacks, capped by a new `maxStacks` field.
      - `perStack` on any effect - scales that effect's Power by `(1 + perStack * n)` off the
        CASTER's count, snapshotted once per effect so an AoE strikes every target with the same
        number no matter what dies partway through, and cloned rather than mutated because the
        `EffectDef` is the ContentDatabase's own and shared by every unit in every battle - the
        same trap `EffectDef.Clone`'s comment already records for relics.
      - `consumesResolve` on any effect - clears the caster's counter after that effect has
        finished with every target, so an AoE spends the stack once rather than once per enemy.

    No new `PassiveTrigger` was needed. `AfterBasicAttack`, `OnDamaged` and `OnKill` already
    existed and carry all four heroes between them.

    **The four passives, each against the mechanism rather than around it.** Seraphine's *Kindling
    Script* banks on `AfterBasicAttack` to 5 and Final Chapter spends them at `perStack` 0.18
    (her burn-ramp). Marrow's *The Burning Vow* banks on `OnDamaged` to 4 and Final Offering pays
    out at 0.22 (sacrifice into healing). Veska's *Oathbreaker* banks on `OnKill` to 3 and Cut the
    Ties spends at 0.35. Orren's *Marked Quarry* banks on `AfterBasicAttack` to 4 and Final
    Quarry's single-target half collects at 0.25 before the volley goes wide.

    One honest deviation worth naming rather than leaving to be discovered: Veska's brief was
    "execute-scaling", which normally means damage rising as the target's health falls. A counter
    cannot express that - it counts events, not target state. What shipped is execution
    *chaining*: each kill sharpens the next cut. Her basic already targets `LowestHpEnemy`, so the
    fantasy survives the substitution, but it is a different rule from the one the brief described.

    **Proven, not assumed.** A green build only says nothing else broke, and three of the four
    heroes sit on the bench in the economy sim where their passives would never fire. So the
    mechanic gets its own harness section, `RESOLVE`, on synthetic content plus a control run
    differing by exactly `perStack`: stacks bank (8 applications), the cap holds (peak 3 of a
    maximum 3, never 4), `consumesResolve` actually clears it (2 spends), and the scaling is
    measured rather than asserted - the same active at the same seed landed **134 in the control
    and 536 with three stacks at `perStack` 1.0, x4.00 against an expected (1 + 1.0*3)**. The live
    roster is checked too: four shipped heroes carry a `GainResolve` passive. Veska also appears in
    the economy sim's deployed line at 33-49% of team damage, and the harness now reports
    `OnKill is authored in shipped content for the first time: ryn_solvarr/Follow-Through,
    veska_the_broken_oath/Oathbreaker`.

    Blocked by: nothing. Blocks: nothing hard. Two follow-ups this pass deliberately did not do -
    the four heroes have no sprite art and fall back to the procedural rig, and `Resolve` is
    strippable by `EffectKind.Dispel` like any other non-harmful status, which is defensible for a
    resource buff but nothing in shipped content exercises it either way.

19. **`CheckPinnedFiveBodyCurve` was picking its own team, and task 18 changed who won.** A fix to
    the instrument, not to content - no campaign number moved. `[H]`

    **Done. On `fix/pinned-curve-roster-drift`**, `build-check.ps1` green with zero failures.

    **The symptom.** After task 18 merged, the five-body curve went from the 41-83% band task 13
    left it at to 0% on seventeen of twenty-four stages - 100% through 1-6, 83.3% at 1-7, then a
    cliff to zero from 1-8 that never recovered. Task 13's whole retune reads as broken content.

    **The check stayed GREEN through all of it, and that is the more serious half.** Its only
    assertion is that the curve is not perfectly flat, and a cliff is not flat. An instrument that
    silently changes what it measures and still reports success is worse than one that fails: the
    two chapters of content calibrated against it were quietly invalidated with nothing to say so.

    **What it was actually doing.** The check grants every hero in the ContentDatabase at Lv1,
    sorts the entire roster by `PowerScore` descending, and deploys the top five - then levels the
    cheapest of those five until team power reaches the stage's `recommendedPower`. The sort is a
    function of how many heroes exist, so the team is re-picked whenever content is added. It had
    been correct by luck on a 7-hero roster and stopped being correct on an 11-hero one.

    Lv1 `PowerScore`, the order that sort uses, after task 18:

    | | hero | role | Lv1 power | |
    |---|---|---|---|---|
    | 1 | nyx_serrow | Stalker | 1458 | deployed |
    | 2 | veska_the_broken_oath | Striker | 1379 | deployed |
    | 3 | ryn_solvarr | Striker | 1360 | deployed |
    | 4 | seraphine_the_last_ember | Breaker | 1295 | deployed |
    | 5 | orren_the_cinder_hunter | Ranger | 1276 | deployed |
    | 6 | kalyx_emberwright | Breaker | 1217 | benched |
    | 7 | **orrin_kaal** | **Bulwark** | **1205** | **benched** |
    | 8 | maeve_corrin | Warden | 1171 | benched |
    | 9 | wren_ilyra | Mender | 1094 | benched |
    | 10 | marrow_the_burning_vow | Mender | 1025 | benched |
    | 11 | kael_the_ashbound | Breaker | 600 | benched |

    Four imported heroes all landed between 1025 and 1379 and pushed Orrin from 4th to 7th. The
    instrument was fielding five damage dealers, no tank and no healer. Confirmed against the
    harness rather than by arithmetic alone: the printed floor moved from 6411 to **6768**, which
    is exactly the sum of that new top five, and is back to 6411 with the fix in.

    **Why that specific absence is the whole collapse.** Orrin is the Lumen anchor - a living Lumen
    unit answers every single-target question aimed at its side (`FindTargetAnchor`) - and task 13's
    retune was authored on top of that interception, in its own words "difficulty is authored as AoE
    presence, because that is the only damage Lumen does not absorb". Remove Orrin and every
    single-target attack in the game stops being absorbed by a 2600-HP tank and spreads across five
    squishy bodies with no healer behind them. The content did not get harder; the yardstick lost
    the mechanism it was calibrated against.

    **Kael is not the cause, and fixing him first would have made it worse.** His stat scale is
    genuinely wrong - hp 480, attack 33, defense 24 against a roster authoring 1300-2600 hp and
    105-220 attack, giving him 600 Lv1 power against 1025-1458 for every other five-star. It is a
    real bug and it is filed here as one. But he ranks 11th of 11 and is never selected, so he
    contributes nothing to this. Scaling him to roster norms was modelled before deciding: a
    corrected Kael lands about 1235, which puts him 6th and pushes Orrin from 7th to **8th**. The
    obvious suspect is innocent, and treating him first would have deepened the fault.

    **All five of those heroes have since been deleted. The pin survives, the line does not** - see
    the roster-swap entry at the top of Now / Next. The reasoning below is why the line is pinned at
    all, which still holds; the names and the restored numbers are a record of a state the repo no
    longer has.

    **The fix, and the argument for it over the alternative.** The five are now pinned by name -
    `nyx_serrow`, `ryn_solvarr`, `kalyx_emberwright`, `orrin_kaal`, `maeve_corrin` - with a check
    that fails loudly if any of them is missing from content, because a silently incomplete line is
    the exact failure this replaced. Those are not a fresh design choice: they are precisely the old
    sort's top five on the 7-hero roster, floor 6411, which is the line task 13's 24-stage table was
    measured against. Any other five would be defensible in the abstract and would still invalidate
    that table, which is the same damage the drift did. A yardstick's first duty is to stop moving.

    The alternative - keep the sort, fix Kael, hope a fair pin with correct numbers resolves it - is
    refuted above by the modelled reordering, and would leave the underlying defect in place
    regardless: the team would still be a function of roster size, and hero number twelve would
    break it again. Kael's scale still wants fixing on its own merits; it is not this.

    **Verified by exact restoration, not by "looks better".** With the pin in, all 24 rows return to
    the values task 13 recorded, digit for digit: floor 6411 on 1-1 to 1-5, then 1-8 79.2%, 1-9
    70.8%, 1-10 54.2%, 1-11 62.5%, 1-12 41.7%, 2-2 91.7% descending to 2-7 58.3%, and 2-12 83.3%.
    A curve that climbs, not a flat line and not a cliff. No file under `Assets/Resources/Content`
    was touched by this task.

    Blocked by: nothing. Blocks: nothing. Two things deliberately left: Kael's stat scale (since
    done, see task 20), and the fact that this check's pass condition is still only "not perfectly
    flat" - it would not have caught this on its own, and a curve-shape assertion (monotonic-ish,
    bounded) is the check that would have. That one is still open.

20. **Kael's stat scale: he was never converted off the generator's numbers.** Content only, four
    numbers. `[H]`

    **Done. On `fix/kael-stat-scale`**, `build-check.ps1` green with zero failures.

    Kael shipped at hp 480, attack 33, defense 24, speed 162, giving him 600 Lv1 power against
    1025-1458 for every other five-star - flagged as a real bug by task 19 and left there.

    `heroes_ember.json`, the generator-format source, turns out to carry those exact numbers, so it
    is not the fix; it is the evidence. The whole file is on a low scale (hp 325-480, attack 32-39),
    and the four heroes imported from it in task 18 were rescaled on the way in - roughly x3.9 hp,
    x5 attack, x3.1 defense, x0.5 speed, per-hero by role. Kael predates that import and was
    authored straight from generator output, so he never got the conversion. Not a typo, a missing
    step.

    Fixed by applying the same conversion the cohort received, at the mean per-axis ratio rather
    than by inventing numbers: **hp 1850, attack 165, defense 75, speed 82**, giving 1167 Lv1 power.
    That lands him between Maeve (1171) and Wren (1094) and below Orrin (1205), so no
    power-ordering assumption anywhere moves. The pinned five-body curve is unchanged digit for
    digit, which is the point of task 19's pin - Kael's numbers can move without the yardstick
    moving.

    His role stays `Breaker`. The generator file calls him `Vanguard`, which is not in `HeroRole`
    and would parse to the `Striker` fallback silently; adding it is a separate decision, and his
    `passive: null` bucket entry is unchanged. Also unchanged and worth naming: that file authors a
    Ruin stacking resource for him across two passives and three talents, which `EffectKind.
    GainResolve` from task 18 could now actually express - the first time that has been true.

    **Three incompatible stat scales exist in this project and only one is load-bearing.** Shipped
    heroes run hp 1300-2600 / attack 105-227; shipped enemies run hp 720-4200 / attack 105-480; the
    generator's JSON output runs hp 325-480; and DESIGN-HERO-GENERATOR's own documented ranges run
    hp 13000-30000 / attack 950-2300, about ten times ABOVE shipped rather than below. Heroes and
    enemies are the pair that has to agree, because that is what combat resolves between and what
    `defenseConstant` 400 is calibrated for, and they do. The other two scales are proposals nothing
    reads. Moving to either is a whole-game rescale - every hero, every enemy, `defenseConstant`,
    the level curve, and all 24 stages task 13 just tuned - not a hero fix, and not done here.

    Blocked by: nothing. Blocks: nothing.

21. **Kael's real kit, and per-hero proof for all five Ember kits.** Content plus harness; no engine
    surface added. `[H]`

    **Done. On `feat/kael-ruin-kit`**, `build-check.ps1` green with zero failures.

    Kael shipped basic-and-active-only with `passive: null` since the animation-pipeline pass that
    added him, on the standing note that his Ruin resource "does not exist yet". Task 18 built
    Resolve, which is a Ruin in everything but name, so this is the follow-up that entry was waiting
    for. The source design is schema-incompatible and was translated, not imported - the same way
    task 18 handled the other four.

    **Two audits ran before anything was written, and both changed the design.**

    *Is there a persistent per-stack stat buff?* Half of one. `EffectiveAttack` reads
    `SumMagnitude(StatusKind.AttackUp)`, and `SumMagnitude` totals across stacked entries, so the
    READ side would handle "+5% Attack per stack" correctly. The WRITE side cannot produce it:
    `AddStack` has exactly two call sites in the whole engine - Ember-sourced `Burn`, and
    `GainResolve`, which always writes `StatusKind.Resolve`. Every other `ApplyStatus` goes through
    `AddOrRefresh`, which folds re-application into one entry keeping the stronger magnitude. So
    stacked `AttackUp` is unauthorable, and a persistent per-stack stat buff cannot be expressed
    without new engine surface. Folded into `perStack` power scaling instead, per instruction.

    *Does `OnDamaged` fire for self-inflicted HP loss?* It would - the trigger sits in the shared
    damage funnel and fires on whatever the damage lands on, so `Damage` at `TargetMode.Self` would
    reach it. It is still the wrong hook, for two reasons found in the same read. First, the trigger
    cannot tell self-inflicted loss from an enemy's hit, so hanging Ruin on it would bank a stack
    every time anything hurt him. Second, there is no primitive that costs a unit a fraction of its
    own HP at all: `Damage` computes `EffectiveAttack * Power + Flat` and never reads `SelfHpRatio`
    (only `Heal` and `Shield` do, `CombatSimulation.cs:574/581`). Routing a cost through
    `Damage`/`Self` would put it through a Block roll, a crit roll, the aspect multiplier and his own
    Defence mitigation - a number that is dodgeable, occasionally doubled, and never 8% of anything.
    So the Ruin gain went inline into Breaking Point's own effects array, where the ability that
    causes the cost grants its own stack deterministically and no trigger is involved.

    **What shipped.** Breaking Point banks its stack first so the cast that earns it also benefits,
    then scales, then finishes:

        GainResolve  Self         maxStacks 4
        Damage       AllEnemies   power 2.20, perStack 0.17
        Damage       LowestHpEnemy power 0.55

    `perStack` 0.17 is the two payoffs folded into one number: the design's +12% per-Ruin skill
    scaling plus the +5% per-Ruin Attack buff that has no persistent expression. Ruin is kept, not
    spent - no `consumesResolve` anywhere in his kit - which matches the source design, where only
    an unbuilt talent made Breaking Point consume. Blood for Power is a `BattleStart`,
    `oncePerBattle` passive applying `DefenseUp` 0.12 for the battle.

    **Three pieces were deliberately not carried over.** The 8%-of-current-HP self cost, because no
    primitive expresses a proportion of current HP and faking it via `Damage`/`Self` produces a
    mitigated, blockable number that is not a percentage - so Breaking Point ships without its
    downside, and its numbers are held modest to pay for that. The `+8% Block` half of the passive,
    because Block is a phase-B STAT and has no `StatusKind`; it is instead already authored in his
    base stats as `"block": 0.08`, where the harness's phase-B guard has always named him as the one
    permitted carrier - the buff exists, it is just baked rather than granted. And the execute's
    `below 25% HP` condition, because no primitive reads a target's HP fraction: `threshold` belongs
    to `OnHpBelowThreshold` and tests the HOLDER's health, not a target's. The finisher instead hits
    `LowestHpEnemy` unconditionally at 0.55 rather than 0.80, the same substitution and the same
    reasoning as Veska's "execution chaining" in task 18. No new `EffectKind`, `StatusKind` or
    `PassiveTrigger` value was added for any of this.

    **Per-hero proof, because the aggregate was not proof.** The RESOLVE section from task 18 shows
    the mechanism works; it cannot show that any particular authored kit reaches it, and three of
    these five sit on the bench in the economy sim and cast nothing there. New `EMBER HERO KITS`
    section: the shipped `heroes.json` read verbatim off disk into a synthetic arena built to
    satisfy every trigger the five use at once - `BattleStart` (Kael), `AfterBasicAttack`
    (Seraphine, Orren), `OnDamaged` (Marrow, so the enemies must hit back) and `OnKill` (Veska, so
    an enemy must be killable), which is why the line is five modest mooks rather than one anvil.
    Across 24 seeds all five fire BOTH halves by name - `kael_blood_for_power` /
    `kael_breaking_point`, `seraphine_kindling_script` / `seraphine_final_chapter`,
    `marrow_burning_vow` / `marrow_final_offering`, `veska_oathbreaker` / `veska_cut_the_ties`,
    `orren_marked_quarry` / `orren_final_quarry` - with 584 damage events and no null refs.

    The arena needed one correction worth recording: at the first attempt every passive fired and
    every active failed, because five levelled heroes cleared five mooks before anyone banked 100
    energy. That is the check working - a kit that never casts is exactly what it exists to catch.
    Enemy health and energy gain were raised until the fight lasts long enough to reach the actives.

    Independence is asserted rather than assumed: five separate units hold Resolve in the same
    battles, and **every carrier's first stack reads 1**, which a shared or clobbered counter could
    not produce - a second carrier's first application would already read 2 or more.

    The pinned five-body curve is unchanged digit for digit, confirmed explicitly rather than
    predicted: Kael is not on that pinned line, and task 19's pin is what makes that a non-event.

    Blocked by: nothing. Blocks: nothing. Not touched, deliberately: animation, sprites and the art
    pipeline. Still open from the source design and needing engine surface that does not exist -
    the HP cost, a persistent per-stack stat buff, target-HP-conditional effects, and all three of
    Kael's talents.

## Task 13's instrument was broken, and what was done about it

Found while checking why the wheel narrowing did not move any win rate: `RunCampaignBalancePass`
reported **100% on all twelve stages**, and had been doing so since well before that change. An
instrument reporting a flat line measures nothing, and tuning against it would have been tuning
blind. Neither of the two fixes below is tuning, and neither was in this document's dependency
list, because nobody knew.

**It is not collapsed reporting.** The figure is `measureWins / 24`, resolution 4.2%, and the same
code printed 20.8%, 58.3%, 54.2% and 95.8% on the last four stages at commit `3afd83b`. It
genuinely wins 24 of 24.

**Task 8 caused it, and task 10 did not compensate.** Running the harness at historical commits:
at `3afd83b`, stage 1-9 read teamPwr 5558 against recPwr 5550, a ratio of 1.00, and a win rate of
20.8%. At `c1d5aed`, the team size 3 to 5 commit, the same stage read teamPwr **9232** against the
same 5550. `5558 x 5/3 = 9263`: team power scaled almost exactly with slot count. Task 10 then
raised `recommendedPower` 5550 to 6000, 8%, against a 66% move.

The mechanism is not only the two extra bodies. `PlayerProfile.NormaliseTeam` fills empty slots
with the highest-power benched hero, so the new slots went to Nyx (the roster's only 5-star) and
Maeve (4-star), who had been sitting at Lv1 on the bench in the 3-slot world. Nyx alone now does
46% to 58% of team damage. The pre-change ratio of team power to recommendedPower **decayed** from
1.42 to 1.00 across the campaign, and the win rate broke exactly where it reached 1.00. After
task 8 it never fell below 1.53.

### Blocker A: re-base `recommendedPower` for 5 slots. **Done.**

A five-body line cannot go below **5684** power (best five heroes at level 1, measured), so eight
of twelve stages named a target no five-slot team can be under and pinning a team to it was a
no-op. Every value was multiplied by `floor5 / floor3 = 5684 / 3739 = 1.52019`, the measured ratio
of the minimum deployable line before and after the slot change, rounded to the nearest 50. That
is mechanical: it preserves every stage's ratio to the floor, so no stage's difficulty claim moves
relative to any other's, only the scale it is expressed on. Scaling by the slot ratio 5/3 would
have been wrong, because the two added slots take the weakest two heroes, not average ones.

Nine of twelve stages now sit above the floor, up from four. **1-1 to 1-4 remain under it, and
that predates task 8**: their old values were already below the three-body floor of 3739. No
scaling fixes that; enemy levels do, and that is task 13's.

One consequence to own: `CheckStageWinnability` is the only check `recommendedPower` gates, and it
levels a team **to** that number, so raising the target makes it **strictly easier to pass**. It
stops being the accidental canary it had become. No check changed pass/fail state in the same
commit, but do not read that as the content improving.

### Blocker B: a controlled win-rate curve. **Done.**

`CheckPinnedFiveBodyCurve` fields five bodies levelled to each stage's own `recommendedPower`,
which is the case neither existing instrument covered. Both existing instruments are unchanged,
and `PrintInstrumentComparison` now prints all three side by side, because kept apart the
disagreement is invisible. It reports rather than asserting a target, with one exception: it fails
if the curve is flat, since a curve reading identically on every stage has stopped measuring.

### The two instruments were miscalibrated in opposite directions

This is the finding worth carrying forward. The three checks disagree because each fields a
different team, not because the content is ambiguous.

| Instrument | Team | Bias |
|---|---|---|
| `CheckStageWinnability` | 3 bodies levelled to `recommendedPower` | Harsher than any real player: three bodies against a five-enemy line |
| `RunCampaignBalancePass` | 5 bodies at whatever the simulated economy produced | More generous than one: ran 1.5x to 2.0x over `recommendedPower` |
| `CheckPinnedFiveBodyCurve` | 5 bodies levelled to `recommendedPower` | The closest of the three to what a 5-slot player actually fields |

**`PowerScore` is badly non-linear across body counts, and this is why the first two can invert.**
At stage 1-12, three bodies at 10217 power (Lv33/33/32) win 24 of 24, while five bodies at 10238
power (Lv11/11/11/10/10) win 4 of 24. Same scalar, opposite outcome. A single `recommendedPower`
number cannot describe difficulty for a variable-size team, and any retune that treats it as if it
can will be wrong for one team shape or the other.

### Enemy level is the variable that has not moved

Task 10 refilled `campaign.json` to a 3/4/5 enemy-count ramp, but per this document's own audit of
`build-order-8-team-size-5` the additions were authored at the stage's existing lowest level minus
one: filler below the existing roster. Counts went up, levels did not. Measured against the enemy
line each stage actually spawns, `recommendedPower` before the re-base ranged from 1.27x the enemy
line's power on 1-1 down to 0.70x on 1-10, with the break falling exactly where spawn counts go
from three to four. **Five weak enemies lose to five strong heroes**, so enemy count alone will not
restore the curve. Enemy levels are task 13's first lever, not its last.

### Sprite rendering fixes

Three bugs fixed in one pass. All are rendering-only; no gameplay, balance or save
changes.

**1. Flash fringe (shader).** `EmberfallFx.shader`'s `_Flash` lerp pushed all pixels
toward white, including DXT5-compressed transparent-region artifacts (alpha 1–100 of 255)
that are invisible at Flash=0 but become a visible black border at Flash>0. Fixed by
gating: `_Flash * step(0.5, c.a)` — pixels below 50% alpha never receive flash. Every
other material using this shader (`Emberfall/Lit` for procedural rigs, FX effects that
leave `_Flash` at its 0 default) is unaffected.

**2. Missing-clip fallback (SpriteAnimator).** `PlayOnce` previously returned silently
when `GetOrLoad` found no clip, leaving the renderer on whatever texture/UV it held.
Now falls back to `PlayLoop("idle")`, keeping the unit visually present on the correct
frame rather than stuck on a stale rect.

**3. Per-clip foot fractions (sidecars + SpriteAnimator).** `footFraction` was a single
hero-level value derived from the idle clip. Clips whose content extends to a different
vertical position in the frame (Sylven's hit_reaction/death/skill all have
footFraction=0.000 vs idle's 0.227) inherited idle's margin and appeared to float or
sink. Each clip's sidecar now carries its own `footFraction`, and `SpriteAnimator`
repositions the quad on every clip switch.

#### Clip coverage (30 heroes with sprite sheets)

Every hero ships idle, basic, hit_reaction and death. Optional clips vary:

| Hero | basic2 | skill | controlled |
|---|---|---|---|
| Aeron | — | ✓ | — |
| Altheon | ✓ | ✓ | ✓ |
| Aminah | ✓ | ✓ | ✓ |
| Arden | ✓ | ✓ | ✓ |
| Brenna | ✓ | ✓ | ✓ |
| Caldus | ✓ | ✓ | ✓ |
| Celen | ✓ | ✓ | ✓ |
| Cyrra | ✓ | ✓ | ✓ |
| Dahlia | — | ✓ | — |
| Darian | ✓ | ✓ | ✓ |
| Edrin | ✓ | ✓ | ✓ |
| Elyra | ✓ | ✓ | ✓ |
| Isara | ✓ | ✓ | ✓ |
| Isolde | ✓ | ✓ | ✓ |
| Kael | — | ✓ | — |
| Marrow | — | ✓ | — |
| Merek | — | ✓ | — |
| Mireth | ✓ | ✓ | — |
| Nysera | ✓ | ✓ | ✓ |
| Oris | — | ✓ | — |
| Orren | — | ✓ | — |
| Rheia | ✓ | — | ✓ |
| Rovan | ✓ | ✓ | ✓ |
| Seraphine | — | ✓ | — |
| Sylven | ✓ | ✓ | ✓ |
| Talren | — | ✓ | ✓ |
| Vaelis | — | ✓ | ✓ |
| Velis | ✓ | ✓ | ✓ |
| Veska | — | ✓ | — |
| Zella | — | ✓ | — |

Rheia is the only hero missing `skill`. All 30 have the four required clips.
## Four-star prep: thirty-four tripwires turned around, and the harness taken from 37 to 3

Preparation for the 4-star authoring pass, merged from `chore/four-star-prep`. **Zero behaviour
change, measured rather than intended:** all 72 stage fingerprints, all 150 hero-sweep lines and
all 450 talent-sweep lines are byte-identical to the run before it. The failure count goes 37 to 3.

**Thirty-four dormancy tripwires, flipped rather than deleted.** Each opened as "no shipped
content reaches X", which is the claim a pass makes when it builds X and needs to say no existing
battle could have moved. Authoring the roster fired all 34, which is what they exist to announce -
and a fired tripwire is normally deleted, which throws away the only line that would ever notice X
going unreached again. Each now asserts that X IS used and names the content using it, so it goes
red the day that content stops. Twenty-eight of them counted usages and dropped the owner on the
floor, because a tripwire that passes has nothing to name; those now carry a parallel label list.
**Seventeen stay guarded as dormant** because nothing reaches them yet: `LinkedUnit`,
`AllLinkedUnits`, `OnLinkedUnitTargeted`, `OnFunnelConvertFired`, `linkAmountPower`,
`linkFromCaster`, `ScaleByLastMoved`, `ShieldBrokenByCaster`, `EvasionUp`, `AccuracyDown`,
`GuaranteedCrit`, `Interrupt`, `Splash`, `OnDodge`, `PerTarget`, `LedgerMitigates`, `HpTransfer`.
Those are the ones the lower-star kits will light as they adopt the features.

**A confirmation that names nobody prints "(none)".** `Check()` shows one label for both verdicts,
so a flipped line has to carry its own evidence: the claim, and nothing behind it.

**Healing Reduction had no player-facing name** and had had none since the pass that added it. The
status bar drew "?" and the debrief printed `HealingReduction`, in code case, to a player who has
never seen the enum. It is "Healing Reduction" and "H-RED" now, and a new check reads the two
switches OUT OF `Enums.cs` to prove every one of the 50 statuses has a case of its own. Read from
the file, not from the return value: twelve statuses are deliberately named with the same word as
their identifier, so comparing the two cannot tell an authored name from a fallthrough. Verified by
removing the case again and watching the check name it.

**Cyrra's passive slots match the star contract.** Her stat block sat in the flat `passive` key and
her one described passive in `passive1`, so a 5-star read as having passive1 and no passive2 - the
only hero on the roster shaped that way. They become passive1 and passive2, in that order, so the
built list keeps the indices it had; nothing addresses either slot by key, and no fingerprint
moves. `validate_heroes.py` goes 57 failures to 56, the one being Cyrra's star shape.

**The three remaining reds are the ones that were already there:** the 20 talents the sweep arena
cannot light, and the two balance instruments the kit-defect repairs moved - the flat pinned
five-body curve and the geared CEIL band. The chapter-2 repass that followed returned both of
those, leaving the coverage note alone at 1.

**Kiva III is looked at and not touched.** Unclaimed Victory pays 0 Shield in its own arena where
it paid 2236 before Severance Paid was repaired, because Abandoned Support banks at most one Broken
Link a round and Severance Paid spends one on every basic against a Forsaken body. That is a number
for the 4-star pass to decide, not a defect to fold in here.

---

# The 4-star tier, the economy and the campaign curve: 2026-09-21 and 2026-09-22

One entry per branch merged since the status and the history were split apart, newest last, each
dated by the day its work landed. They are recorded here because `DESIGN-BUILD-ORDER.md` carries
only what is true now, and every one of these carries reasoning that outlives its own numbers.

## 2026-09-21 - Five 4-star kits, and an instrument that says a 4-star is smaller than a 5-star

Merged from `content/four-star-b1`. Branik, Demos, Kest, Orelle and Tavia leave the placeholder
tier: basic, active and `passive1` per the star contract, plus the overflow `passives` list where
one described clause answers a trigger of its own. No talents and no stat-block passive, because
those are what a 5-star has and a 4-star does not. Every number and every sentence is Pinoy's text
out of `import/Heroes.json`.

**Celen was left out deliberately.** Nothing Hoarded moves Energy from the highest-Energy ally and
Distribution moves the largest ally Shield, and `TargetMode` had `LowestEnergyAlly` and no
highest-anything for an ally at all. Both clauses needed a new ally pick, which is an engine
addition this pass was told not to make, so the hero was stopped rather than approximated.

**The star band by role is the new standing instrument.** `validate_heroes.py` enforced the star
contract's shape and nothing enforced its size: a 4-star with a 300% active satisfied every check
in the project and was a better hero than the 5-star beside it. The band measures each authored
hero's own output - damage dealt plus healing paid plus shielding granted, credited by source -
over the hero sweep's five seeds, and asserts that every authored hero below five stars sits under
the median of its own role's authored 5-stars. Within a role only: the sum is not a cross-role
currency and the block says so in as many words.

**It found two targeting faults on its first run, and both were the Taunt anchor.** Orelle warded
604,154 in five battles where she should have warded about 3,000, and the diagnostic put the ward
on an enemy: `BroadcastSubject` resolves AFTER the anchor, so a living enemy Taunt holder answered
for its side and a 12%-of-Max-HP shield landed on a 1.2M-HP body. `BroadcastVictim` names the same
ally and resolves before the anchor. Demos's Arrears tick had the identical fault in the other
direction and takes `BroadcastSource`. Neither would have been visible in any existing check.

**One harness guard was wrong against the engine and was repaired.** Ability potency credited the
three target-HP terms for a Damage effect and did not for a Heal or a Shield, though `ApplyEffect`
assembles all three kinds from the identical sum, so "heals for 8% of the ally's missing HP" was
reported as an effect worth nothing while the engine paid it in full.

**Kest's follow-through is `OnEnemyDefeated` and not `OnKill`, and the harness is why:**
`DealRawDamage` raises `OnKill` at a hardcoded depth 0, so a lethal `OnKill` passive is unbounded
recursion and a standing check forbids one outright. The defeat broadcast is bounded by the defeat
dispatch flag instead, and a trigger ability id narrows it back to the one cast the text names.

`validate_heroes.py` 56 to 51. All 24 stage fingerprints stable; the hero-sweep baseline gains 25
lines and loses none.

## 2026-09-21 - Kiva III paid nothing, and the clause that had to stop asking for a Broken Link

Merged from `content/four-star-b1`. Unclaimed Victory paid exactly zero, for a rate rather than for
a bug: all three of its Shield clauses gated on her holding a Broken Link, and repairing Severance
Paid turned the spend on. Abandoned Support banks at most one link a round and Severance Paid
consumes one on every basic against a Forsaken body - the same basic whose own Mark banked it - so
she opens every turn at zero and a kill finds nothing to consume. The kit-defect pass named it and
left it, and the four-star-prep pass looked at it and left it again, both saying the number belonged
to a balance decision about Kiva rather than to a defect pass.

**The smallest repair that answers the rate.** The first of the three Shield clauses is ungated;
the two link-gated clauses are untouched, at the same 12% of Max HP and the same Resolve thresholds
of 1 and 2. It pays on the kill its own text names rather than on a resource the rest of her kit
spends before the kill arrives, and it is still worth more to a Kiva who held links than to one who
did not. **This is a design change and not a transcription, and it is still waiting on Pinoy.**

The dark-talent check asserts a Shield again, at 1118 against 0 with no talent selected. It had
been reduced to a note reading zero with the reason beside it, which is the correct thing for an
unrepaired rate and the wrong thing once the rate is answered.

## 2026-09-21 - Rarity was in the engine and not in the file, so a 4-star out-statted a 5-star

Merged from `content/four-star-b1`. Kest read hp 1306 / atk 195 / crit 0.13 / critDmg 1.65 against
Kiva's 1268 / 195 / 0.12 / 1.55, and Tavia read the same shape against Hale.

**The cause is that rarity reached a hero's numbers in one place only** - the `rarityMultiplier`
`StatMath.ForHero` hands `Build`, out of `StatMath.StarMultiplier` - and `Build` multiplies three
fields by it: MaxHp, Attack and Defense. Speed, CritChance, CritDamage, EffectHit and EffectResist
are flat pass-throughs, and the five fields the runtime does not scale were exactly the five where a
4-star out-read a 5-star. `Tools/convert_import.py` did not carry rarity either, because
`StarMultiplier`'s own comment says star tier is applied at runtime "so base stats stay
role-comparable". The file then broke that bargain from the other side.

`DESIGN-COMBAT-STATS.md` has no rarity stat rule to apply - its one rarity statement is that Effect
Hit and Effect Resist must not scale with level or rarity, which is a rule about the multiplier and
not about the authored value. **So this proposes one:** a non-5-star's stat total is a fixed
fraction of its role's 5-star mean, 0.88 at four stars, 0.76 / 0.64 / 0.52 below that. Stat total is
`StatMath.PowerScore` of the line `StatMath.ForHero` builds at level 1, which already contains
`StarMultiplier`. The ladder is within 0.02 of the ratios `StarMultiplier` already produced on HP,
Attack and Defence; what changes is that the whole line obeys it. `Tools/_rarity_stat_pass.py`
carries the derivation.

Checked rather than assumed: all three starters and all five bodies of the pinned line are 5-stars,
so none of them moved. 25 of 175 hero-sweep lines moved, five seeds each for the five authored
4-stars and nobody else.

## 2026-09-21 - The star band grew a floor, and the first batch had to climb up to it

Merged from `content/four-star-b1`. The band asserted one thing - a 4-star reads below its role's
5-star median - and a hero at x0.12 of that median passed it as comfortably as one at x0.84.
"Smaller" was the whole claim, and **a tier authored to be smaller with nothing saying how much
smaller is a tier nobody would field.** Four of the first five were sitting in it.

**So the band has two edges: x0.45 to x0.85.** Talents stay excluded because the sweep arena fields
none, which is why the ceiling is 0.85 rather than 1.00 - a 4-star reading nine tenths of a 5-star
without the 5-star's three talents is not a smaller hero. **The floor is enforced only where the
median is one.** A role with fewer than three authored 5-stars prints its ratio and is named
ungraded, because a floor is a claim about where the middle of a role sits and one or two readings
have no middle.

Then the batch was brought up to it, **in numbers and nothing else**: every edit is a magnitude on
an effect that already existed, plus the matching number in the description. No effect added,
removed or retargeted; no trigger, condition or target changed.

**Demos is the one this could not close, and it is reported rather than forced.** Binder has exactly
one authored 5-star and Elyra reads 184,540, so x0.45 of her is 83,043 - which would make a 4-star
three and a half times the size of Kest. He is tuned to stand alongside the batch instead, and he
wants re-grading the day a second and third Binder 5-star are authored.

## 2026-09-21 - Two names for who gives, and the hero the first batch could not author

Merged from `content/four-star-b1`. `LowestEnergyAlly` had been in the enum since the stat-status
pass and says who RECEIVES; nothing said who gives, so "transfer Energy from the fullest bar to the
emptiest" was not tunable down or approximable, it was **unsayable**. `ShieldTransfer` had the same
hole on the other resource: it moves a pool between the caster and its target, and "whichever ally
happens to hold the most" had no name, so a kit that redistributes wards rather than granting them
had no donor to point at.

`HighestEnergyAlly` and `LargestShieldAlly` close both, **appended at 38 and 39 so no existing
`TargetMode` value moves**, and they are the only engine addition in the batch. `HighestEnergyAlly`
is `LowestEnergyAlly`'s exact mirror down to the front-slot tie-break, because a donor and a
recipient picked by rules that disagreed in any detail would move Energy for reasons nobody wrote.
`LargestShieldAlly` reads the pool in points rather than the status entry that only marks its
presence, and answers nobody when no ally holds one.

Six new harness lines, in both directions. Two arenas prove the modes read what they claim - a mode
silently resolving to the front body would satisfy any content scan ever written - and each arena's
ability kills its only enemy on its last effect so the fight is one turn and the reading is one
reading. Two content lines are confirmations from the first day rather than dormancy tripwires,
because the modes and the kit that needs them land together and a tripwire would have been red on
arrival.

The transfer goes through Celen because that is the shape of `ShieldTransfer` rather than a choice:
in from the largest ally pool, out to the lowest-HP ally. Giving that effect a secondary target
would have been a second engine addition in a batch allowed one.

## 2026-09-21 - Slow the economy, and give the power curve an instrument that can fail

Merged from `balance/economy-curve`. The simulated player walked into chapter 2 at 1.55 to 3.2 times
every stage's `recommendedPower` and cleared all 24 ceilings at 100%. **Nothing failed, because
nothing was measuring it:** the campaign balance table printed the ratio as a column to interpret
rather than a check to pass.

**An instrument.** `CheckCampaignPowerCurve` reads the power a simulated player brings to their
FIRST ATTEMPT of each stage - not the exit reading the balance table shows, which by construction
can never show a wall - and fails when a stage leaves its band. `ReportPowerSources` counts every
channel a coin arrives through and splits the power number into roster, levels and armor, because
"where does the power come from" had only ever been answered by reading the content files, and
reading them got it wrong.

**A derivation the guard does for itself.** A player's power never goes down, so once an earlier
stage's band has demanded a power, no later stage can be asked for less than it. `recommendedPower`
was not monotonic - it rose 6.6% into the chapter 1 finale while the band under it dropped 27%, and
it FELL 26% across the chapter boundary - so the high end of a band is raised to the running maximum
of every earlier low and each relaxation prints the `recommendedPower` that would retire it. Nothing
to remember to delete.

**The tuning: two levers.** `idleGoldPerHour` is derived from the stage's own purse rather than
hand-authored, which restores `DESIGN-IDLE-PROGRESSION`'s own rule; the hand-authored table had let
the implied multiple slide from 1.63 at 1-1 to 0.51 at 2-12, so the cache paid relatively less the
deeper a player got. The hero level cost loses its quadratic term and gains a constant, because
power is LINEAR in level and a quadratic cost makes the gold needed to hold a ratio grow as the cube
of it. `duplicateGold` drops to 150, because a duplicate's refund was an eighth of all gold and the
only large channel whose size nobody chose.

The player then arrived between x0.95 and x1.54, and 1-9 became a real wall: 29.2% at its ceiling
against 100% before, 133 retries, four extra sittings to pass. No `recommendedPower`, `floorLevel`,
`ceilingLevel` or authored enemy level moved, and all 72 stage fingerprints were byte-identical.

## 2026-09-21 - Four more 4-stars, and the first shipped effect to move HP between two bodies

Merged from `content/four-star-b2`. Mika, Rhys, Siofra and Vanno, on the same star contract. Every
mechanic reused; no engine addition beyond the two ally target modes Celen needed, and none of these
four names either one.

**One dormant tripwire lit, and flipped rather than deleted.** Rhys's Crossing Cut is the first
shipped effect to use `EffectKind.HpTransfer`, so the guard that asserted nothing reached it now
asserts the opposite and names the ability, and goes red the day that stops being true.

Loose Parts is a Mark plus a Link, which is the batch-one pattern rather than a new idea: every
named effect in this tier is a Mark plus whatever its description does, and "the next ALLY to hit
it" is expressible in exactly one way. Mika holds the entry and the enemy is the partner, because
the link dispatch fires on whoever carries the entry naming the body that was hit. The link is inert
as a damage path and moves nothing on its own.

**Four places marked DRAFT, for Pinoy, rather than quietly reworded**, covering a swap the engine
does not have, a per-hit magnitude no condition reads, an inversion whose duration the engine
decides, and a negation of a target mode that cannot be named.

## 2026-09-21 - Two of batch two's seven gaps were not gaps, because the trigger list was read wrong

Merged from `feature/batch-two-gaps`. `PassiveTrigger` has fifty-two members. The scan that produced
the batch-two report found forty-six, because the pattern it matched dropped every member whose
declaration line was shaped differently, and `RoundStart` and `AfterActiveCast` were both in the
dropped set. **Two clauses were approximated and two sentences of Pinoy's were reworded for a reason
that does not exist.**

Celen's Nothing Hoarded goes back on `RoundStart` and Pinoy's wording goes back unchanged. It turns
out to matter: the passive is reached 26 times over the five sweep seeds against 21, because it no
longer waits for Celen's turn to come round, and the Energy it hands down lets him cast eight actives
against five.

Siofra's Prediction Cost becomes one rule on two hooks. The clause is "whenever Siofra changes a
buff into a debuff", and both her abilities do; it had been authored as a passive on
`AfterBasicAttack` plus a copy of the drain inlined into the active, because the report said nothing
could hear an active finish. `AfterActiveCast` exists and calls itself the mirror of
`AfterBasicAttack`.

The remaining five batch-two gaps stand and were re-checked against corrected enum dumps rather than
against the earlier scan.

## 2026-09-21 - The hub is four layers now, and the buttons stopped covering the village

Merged from `ui/hub-layers`. The Hub had grown by bolting controls onto the map: ACCOUNT, FRIENDS
and GUILD sat as three slabs over the top left with the HEROES marker behind them, GUILD existed
twice a thumb apart, DEV overlapped both the PROVING marker and the button it was stacked under, the
idle panel held a quarter of the painting to show five lines about a number, the player plate was a
name beside an empty black bar, and a read-only copy of the squad ran along the bottom of a screen
that has a formation page for exactly that.

It is four layers with one rule each: **0** the map, where nothing above may cover a building or its
label; **1** the HUD frame, edges only, all of it inside the safe area with every target at least
108 logical units, which is 44dp on the narrowest phone this game targets; **2** panels, sheets over
a dimmed map hosting screens the router already owns; **3** popups. One back stack for all of it.
Escape and the Android back key - legacy Input reports both as Escape - close the topmost layer and
nothing else. The conflict chooser registers as BLOCKING, so back is swallowed rather than escaping
a decision the sync is waiting on.

The market stall is the RELIC SHOP rather than a locked MARKETPLACE sign, because **a door to a
built screen beats a sign for an unbuilt one.** No screen was rewritten: an embedded flag hides the
page header the sheet already draws, and that is the whole of it. Every sprite in the frame resolves
through `HudSkin` and every metric comes from `HubStyle`, so there is no art and no style literal at
a call site.

**The measurement found the one conflict the layout side cannot resolve.** `DESIGN-HUB-DELIVERY`'s
section 3 said its covered-zone numbers were an estimate because the hub did not exist to measure;
section 3a carries the measured bands now. The painting puts the Proving's gatehouse hard against
the right edge, inside the rail column that document reserved, so the rail's discs sit on its tower
at every aspect. No marker or label is covered, but chrome is on painted architecture.
`HubStyle.RailOnRightEdge` moves the whole rail, its menu and the reserved column to the left edge,
where the painting has rock and nothing built, if that is the answer wanted.

Two tooling fixes the captures needed. `RefreshOnDemand` makes an unfocused editor compile on
request, because Unity's automatic refresh runs on window focus and two checkouts mean two editors;
`focus-unity.ps1` picks the editor whose window title matches this project folder instead of
whichever Windows listed first.

## 2026-09-21 - Six more 4-stars, a Stun the fingerprint premise had to make room for, and the gaps file

Merged from `content/four-star-b3`. Corin, Halwen, Jory, Maera, Maren and Eira. Sixteen of
twenty-six authored. No engine addition.

**One dormant tripwire lit and flipped.** Maera's Watch the Water is the first shipped content to
apply `StatusKind.GuaranteedCrit`.

**A third named exception in the fingerprint premise, and the claim is re-earned rather than
inherited.** `CheckNoContentAuthorsNewMechanicsYet` asserted that nothing shipped applies Stun,
because that is what makes every new branch in `TakeTurn` structurally unreachable and the
determinism fingerprints a valid no-op proof. Corin's Weight of Time Stuns a target carrying three
stacks of his own Slow, which is the payoff of the kit rather than a number that can be dropped. The
argument is Zella's: what the premise protects is a fresh profile fielding three starters against
authored enemies, and Corin is neither a starter, an enemy, nor a body of the pinned line. The 72
stage fingerprints were dumped at this work and at the merge base and **diffed line for line rather
than argued about.**

**The Stun bypasses Effect Resist, and that is the engine's own answer rather than a choice.** A
harmful status authored at a 1.0 chance goes through the landing-chance resolver, where the hit and
resist terms evaluate to 0.99999994 when the two are equal, and the standing guard on that trap
caught it immediately. Pinoy's sentence says targets at 24% Speed Down ARE Stunned, so it is
authored as the certainty it is written as.

Settling needed no Mark: "enemies with Settling" is a my-status-stacks condition on Slow, which
counts only entries whose source is the caster, and "8% each round up to 24%" is stack-on-reapply
with a cap of three, because adding a stack adds a separate entry per application to a cap and
effective speed sums every Slow magnitude.

**`Docs/ENGINE-GAPS.md` lands with them.** Thirteen capabilities, twenty-four clauses, twelve heroes,
grouped by what is missing rather than by hero so a repeat is visible.

## 2026-09-21 - Re-derive the campaign curve, and give chapter 1 a ladder it can walk

Merged from `balance/campaign-curve`. The economy pass proved the remaining misses were the
`recommendedPower` table rather than the economy: it fell 26% from 1-12 into 2-1, was flat from 1-9
to 2-3, and the finales rose 6.6% and 10.3% where a wall needs about 20%.

**`waveCount` is authored per stage.** It was 12 everywhere, which is 144 battles, which at a
40-battle sitting costs four sittings before difficulty has been consulted at all: chapter 1 took
about 26 days of a twice-a-day player's time and none of it was the game being hard. 1-1 to 1-4 are
3 waves now, 1-5 to 1-12 are 6, chapter 2 keeps 12. **Chapter 1 falls from 52 sittings to 20.**
`ExpectedWaveCount` in the harness is where the authored shape lives, and the checks that had 12 and
144 written into them read it instead. A save written under the old shape does not strand, and a
check proves it for every shortened stage through the real serializer.

**The wall band is per chapter:** x1.00 to x1.05 in chapter 1, x0.95 to x1.02 from chapter 2 on,
ordinary unchanged at x1.10 to x1.30. `recommendedPower` is re-derived for all 24 stages from the
simulated player's entry power against the middle of each stage's own band, and `floorLevel`,
`ceilingLevel` and the authored enemy levels follow so the CEIL band still reads in range at the new
number.

**Two costs, both measured rather than argued, and both written into `campaign.json` so the next
pass does not rediscover them.** The CEIL band no longer measures chapter 1: the instrument's own
geared level-1 line is worth about 7,000 to 7,400 power and chapter 1 now asks for 2,977 to 8,748,
so eight of its twelve stages report FLOOR-PINNED, and closing that would need chapter 1 income to
roughly quadruple. And a mid-chapter wall cannot bite under these two bands together: two sittings
carry eight spare battles on a 72-battle stage, and an ordinary CEIL of 78% to 92% costs a player
arriving at x1.00 to x1.05 about one, so all four walls resolve in zero extra sittings.

**The 72 stage fingerprints are now pinned to `stage-fingerprint-baseline.txt` rather than to a
recollection**, with one line per stage attributing this pass's move. 48 of 72 moved, on the 16
stages whose authored roster moved; the 8 that did not are the proof that no engine or starter-kit
change rode along.

## 2026-09-21 - Arden's five caps were written in the wrong currency, and one talent check was living off it

Merged from `content/four-star-b4`. Find the Measure, Define the Weak Point and Exact Calculation
carry five Damage effects whose whole amount is a percentage of the target's Max HP, and each
carried a `maxHpCap`. **That field ceilings the term against the TARGET's own Max HP, so a cap of
1.0 bounds a 0.02 ratio at 100% of the bar it is already 2% of.** It can only bind when the ratio
exceeds the cap and none of the five came within a factor of thirty of that, so all five were
uncapped in practice. Against the sweep arena's 190,000 to 300,000 HP bodies a single 3% term paid
about 9,000 where his 1.25-power blow paid about 1,745, and he read 748,365, seven and a half times
the all-role 5-star median. Zeroing the five terms took him to 38,440, so 95% of what he read was
them.

**The repair is a field name.** `AttackCap` is the ceiling written in the CASTER's currency and is
applied to the whole assembled amount, which for a power-0.0 effect is exactly the term. The five
values already in the file read as attack multiples, and Arden's own talent III already used
`attackCap`, which is the strongest evidence that the numbers were always in his currency and were
put in the field that reads the target's. `maxHpCap` is removed rather than left beside the new
field: dead config under a name one letter of intent away from the live one is the exact confusion
this repair exists to end.

**The scale is doubled, measured rather than guessed.** Moving the values across unchanged bounds
him correctly and leaves him the SMALLEST Tinkerer, which is the wrong answer for a hero whose whole
concept is taking a slice off the biggest bar on the field. Doubled, he reads 110,043: the biggest
Tinkerer by a little, x1.10 of the all-role median against x7.52. His identity is untouched - the
term still pays more against a big bar than a small one, it just stops now.

**Two guards answered, and both answers are the guards working.** The `maxHpCap` confirmation went
red because Arden was its only occupant; it is turned back around into the dormancy tripwire it was
before him, with the reason recorded. And **Altheon III went dark**: it needs Immaculate Record's
Ledger to cap, that Ledger banks 30% of one hit a round against 1.2x his Attack on an entry that
lives two rounds, and Altheon at Speed 109 applies it late, so capping it takes a SINGLE blow of
about 5,700 on the Ledger holder. Nothing in the roster lands one - the biggest single damage effect
on any 5-star is about 3,600. Arden's 12,000 term was capping it outright. Swapping Vaelis in was
tried and measured first and the Ledger still capped zero times, **so this is not a squad that needs
picking better.**

## 2026-09-21 - Five more 4-stars, and a fingerprint premise said against what it protects

Merged from `content/four-star-b4`. Finn, Niko, Sable, Tamsin and Iolan. Twenty-one of twenty-six
authored.

**The Silence and Stun premise is restated rather than given a third name.** The check began as
"nothing shipped applies Silence or Stun". Zella broke it first and was named, Corin broke it second
and was named, and Niko's Ruin the Agenda would have been the third. **Three names in three batches
is a rule being widened one exception at a time rather than a guard**, so it now asserts the property
those fingerprints actually depend on: both checks field a FRESH PROFILE, which deploys the three
starters against the authored enemies and nothing else, so what has to hold is that no starter, no
body of the pinned line and no enemy applies Silence or Stun. It reads the pinned line itself rather
than a second copy of the list, it stays true as the roster fills, and it goes red the day somebody
authors one onto a body those battles field. Kael keeps his named exception on Block, because that
is a stat on `UnitDef` rather than a status and he IS a starter.

Finn joins the cast-in-flight family as its fourth occupant and its first 4-star to CANCEL a cast
rather than name an ability id. No Quiet Moment cancels rather than interrupting, because an
interrupt sets a bar to zero all-or-nothing and Pinoy's sentence cancels the cast AND takes 20
Energy, which are two things.

**One ordering defect caught by the guard that exists for it.** Ruin the Agenda's three effects all
gate on the Mark, and the first shape stripped it before the later two ran, which is the
appended-effect defect five talents were once repaired for.

Three passives read zero in the sweep arena and **that is a fact about the arena rather than about
them**: Finn's, Niko's and Iolan's all hang on an enemy casting an active, and not one of the five
bodies in that arena authors an active at all. The kit exercise report prints the zero, which is
what it is for.

## 2026-09-21 - The last five, and the 4-star tier is authored

Merged from `content/four-star-b4`. Ruma, Toren, Leon, Lio and Nadine. **Twenty-six of twenty-six
4-stars have real kits.** No engine addition.

**Ruma is one mechanic read carefully rather than a new one.** The redirect-share deflect path
requires the link to be HELD by the attacker and to have been created BY the body being hit, so a
link Ruma stamps on an enemy, naming another enemy as its partner, moves a blow aimed at RUMA onto
that other enemy and nobody else's blow anywhere. That is Decoy Round exactly, and "the redirected
target takes 20% less damage" is the deflect's own magnitude rather than a second clause: at 0.8
four fifths of the blow moves and the path discards the remainder instead of leaving it on her,
which its own comment states in as many words. Her passive is the first shipped use of
`OnRedirectSent`, a trigger that existed and had nobody.

Toren is `BuffSuppression`'s second author after Seraphine's Volume Closed, **so the engine comment
next to the gate saying Volume Closed is the only effect in the content that applies it is corrected
in the same commit rather than left to go stale.**

Toren took three passes at the band, at x0.26, x0.99 and x0.40, because his Taunt changes how long
he lives and his ward's output is a fire count rather than a magnitude. Ruma opened at x1.18, above
the ceiling, which the universal ceiling caught.

`Docs/ENGINE-GAPS.md` closes the tier at **22 capabilities and 39 clauses across 20 heroes, with 11
groups holding more than one.** Group 9 is named as the one to close first and most of it is one
line of code: three of its five rows are the same exclusion in `OnEnemyDamagedAlly`, met by Branik,
Halwen and Toren and answered three times by pasting the passive onto `OnDamaged` as well. Groups 20
and 22 are marked as **different in kind rather than as debt**, because an information layer and a
movement system are games this one is not.

## 2026-09-22 - The status document is rebuilt from the tree, and the Pinoy list becomes its own file

A documentation pass. No code and no content change. `DESIGN-BUILD-ORDER.md` had been
stale since the split: it still described a 4-star tier that was about to be written, a harness at
one failure, a validator at 56, a hub with no layers, and an economy question that two merged
branches had already answered.

**Four claims in it were wrong against the tree and are corrected here so they are not inherited
again.** The five bodies it called "the pinned yardstick" and said were partly placeholders are two
different lists: `PinnedLine` is five named 5-stars and has no placeholder in it at all, while the
line the campaign balance pass fields is picked at runtime by `PlayerProfile.NormaliseTeam`, which
fills an empty slot with the strongest bench hero by Power and **never displaces one already
deployed**. That line is therefore sticky rather than pinned, and it is what moves when the roster
changes. The 4-star it named, `maera_the_tidewatcher`, does not exist; the hero is
`maera_the_harbor_eye`, and she is not in that line today - Adric and Orelle are, and only Adric is
still a placeholder. And the economy open decision it led with is closed by the economy retune and
the curve re-derivation together.

**The Celen and Nereia claim was overstated and is now measured.** The file said every clip file for
one had the same checksum as the matching file for the other. Four of the seven do; the other three
differ by 29, 117 and 416 pixels out of 4,118,400, which is under a hundredth of a percent and is
the same drawing either way. The finding survives; the wording did not.

**`Docs/PINOY-LIST.md` is new** and is now the only place the art and text questions are maintained,
because they were spread across a section of the status file, the engine gaps file and four commit
messages, and they need to be sendable as one message.

## Displaced by the R39 refresh (2026-10-24)

Each block below is the text DESIGN-BUILD-ORDER.md carried before the refresh, verbatim.

### Was: The header paragraph (checked against the repository on 2026-09-23)

Checked against the repository on 2026-09-23, after the roster reached 94 of 94, the five-star
review and the Dispel repair closed the open kit decisions, every talent was measured for what it
costs its own hero, and ENGINE-GAPS pass 3 said the nine clauses pass 2 left, turned `buffsOnly` on
and re-solved the campaign once at the end, and the economy model started summoning at the real
placeholder rates in `balance.json` and the campaign was re-solved against them, and then after the
fusion and ascension spine (star-gated level caps, conversions, ascension) was built and measured
against the campaign as committed, and then after the battle stats, the battle HUD, the 336 by 396
sprite cell and the first session with its unlock table were merged into one tree and measured
together - against a live `Tools/build-check.ps1` run, a live
`validate_heroes.py` run and the files themselves, not against this document's own prior claims.

### Was: The instruments: the build-check bullet as of 2026-10-23

- **`Tools/build-check.ps1`: all checks pass, measured from a clean run of the tree after the R4
  economy proposal was merged.** Re-measured 2026-10-23 by the integration that merged the launch
  prep, the security review, guild dungeon size, leaderboards and notifications and the content pass,
  on Linux under Mono with PowerShell 7 (see **Tooling**), the full check with the 60-walk guard:
  **3,707 checks, 0 failures, exit 0** on `main` before it, and **3,778 checks, 0 failures, exit 0**
  after it, the owner's decisions of 2026-10-23 included. It lints the docs,
  compiles the core and the Unity-facing code against the shim in `Tools/UnityShim`, checks that
  nothing of the Dev Arena reaches a release build, checks that editor automation cannot reach the
  real cloud (the offline-switch stage, under **Tooling**), and runs `Tools/DevHarness`. Until the
  economy merge it carried two harness failures, both reading the 72-stage campaign against
  numbers carried by position from the shipped 24: **the geared CEIL band** failed first at `1-3`
  (100% against [78%, 92%]) and **the campaign power-band guard** had eleven stages out of their
  band. The merge re-solved the campaign from `1-7` on and re-expressed both checks (**The campaign
  power curve, and the walls**); the history below is how the two failures arose. The balance line is Kael, Kiva, Isara, Adric and Orelle, and the pinned line the CEIL is read with is
  Kael, Aeron, Nereia, Seraphine and Isolde. ENGINE-GAPS pass 3 turned `buffsOnly` on, which took
  chapter 1's finale CEIL from 68% to 27% and four walls out of the power band, so
  `Tools/solve-recommended-power.ps1` was re-run once, after every other change had landed: 22 of 24
  stages moved, 18 of them in the authored roster, and every `recommendedPower` rose by up to 9%.
  Two stages were then moved by hand with the solver's own kind of move: 1-11's Hollow Husk down
  one level, where the solver's 600-sample reading and the gate's 200-sample one disagreed at the
  CEIL band's edge, and at 1-10 the three units under its Stone Warden two levels down. 1-10 is
  floor-pinned, which the solver does not measure, and the re-solve had left it reading 55% at its
  ceiling; it reads 83%. Lowering 1-10's ceiling instead fixed that and pushed 2-12 over its band,
  because the simulated player's losses at 1-10 change the whole economy path after it: across the
  moves tried there, 2-12 read anywhere from x0.98 to x1.04.
  **The campaign was then re-solved against real summon rates.** Until then the economy model
  summoned a five-star every time, so every number above was measured against a roster no player
  gets. At the 20 / 30 / 30 / 17 / 3 rates in `balance.json` the simulated line is weaker, and
  `1-9` (x1.00), `1-12` (x0.96) and `2-1` (x1.10) had slid just under their bands. The solver moved
  18 stages and put all three back on their band middles. It left `1-12`'s geared CEIL at 53%,
  under the finale band's 55%, where its 600-sample reading said 62%, so one of `1-12`'s Grave Moths
  went down a level by hand, and it reads 57.5%. **The two readings were one instrument and the 53%
  was luck.** `DevHarness.exe --ceil-reconcile` fields both lines and reads each at the other's
  seed: the solver and the guard build the same five heroes at the same levels and power (8,627), in
  the same gear, against the same ceiling battle, and each reproduces the other's number exactly at
  the other's seed base. They differ only in seed base and sample count. A 5,000-sample reference
  read 60.8% before the hand move and 61.7% after it, so the Grave Moth moved the truth by under a
  point and moved the guard's draw from its low tail to 57.5%. Across all fourteen stages the guard
  grades, the solver sits within 1.5 standard errors of a 4,000-sample reference everywhere and the
  guard falls outside two once, at `1-9` (80% against a reference of 87.8%). That one level moved `2-12` from x0.98 to x0.95,
  just under its band, through the armor the simulated player happens to pick up on the way
  (4,807 to 3,772), so the solver was run again on top of the hand move. It changed only chapter 2,
  and `2-12` reads x0.99. The solver and `build-check.ps1` compile the harness from the same file
  list, and `CheckSolverAndGateCompileOneList` asserts it: it reads both scripts, expands every
  variable and glob against the tree, and fails if the two resolved lists differ or if any `.cs`
  file directly under `Tools/DevHarness` is missing from either.
  **The power-band guard allows 0.005 past either edge** (`BandTolerance`) **and prints ratios to
  three decimals.** `2-1` once failed the build by 0.09% and printed as "x1.1 under x1.1".
  **The unlock table moved both, and nothing was retuned to answer it** (`DESIGN-ONBOARDING.md`).
  Before it, the CEIL band failed first at `1-7` (62.7%) and the power band had ten stages out, both
  walls of every chapter from 2 to 6, from x1.097 over x1.091 at `4-12` to x1.189 over x1.135 at
  `3-12`. The walks and the pinned lines now spend a feature only once a player arriving at the
  stage has it (`FeatureGate.IsUnlockedArriving`): no conversion or ascension before 1-6 is
  cleared, no armor worn before 1-12, no guild tech before 2-1, and the walks never used relics or
  talents. Measured against the base run:
  **the geared CEIL band now fails first at `1-3`** (100% against [78%, 92%]): 1-3 to 1-5 were
  floor-pinned while the line wore armor and are graded now that it cannot. Chapter 1's CEIL moved
  1-6 86.8% to 71.8%, 1-7 62.7% to 74.1%, 1-8 87.2% to 94.1%, 1-9 83.6% to 71.4%, 1-10 83.8% to
  55.3%, 1-11 42.6% to 1.8% and 1-12 68% to 67.2%; chapter 2 onwards did not move. **The power
  band has eleven stages out, not ten**: `1-12` and `2-1` are new, `4-12` came back inside (x1.095
  within tolerance), and the other nine moved by up to x0.027 (3-12 x1.189 to x1.207, 6-6 x1.168
  to x1.195, 2-12 x1.142 to x1.118). The reference walk's 1-12 wall entry fell from x1.074 to
  x1.003. `CheckFusionNeverGates` still passes (all 20 reference walks finish; the 1-6 wall's
  worst case went from 3 extra sittings to 4), `CheckGuildTechNeverGates` and
  `CheckStageWinnability` still pass, and `CheckEconomyRespondsToIncome`'s response rose from 0.6
  to 0.89. No pinned baseline moved: the recall leaves a new player byte for byte on the profile
  every walk starts from. The merged tree reproduces the same two failures at the same values.
  **The owner accepted these values as the known failures until the economy merge retuned
  `recommendedPower` and the stage levels, which cleared both.**
  **Any failure now is a regression.** Diagnose it; do not add it to a list. One caveat that is not
  a regression: a turned-around tripwire goes red if the content it names stops using what it
  names.

### Was: The instruments: the doc lint figures as of 2026-10-22

scans 80 tracked markdown files and reports 124
  baselined violations and **0 new** (measured 2026-10-22).

### Was: The instruments: the validator bullet and its failure history

- **`Tools/HeroValidator/validate_heroes.py Assets/Resources/Content/heroes.json`: 0 failures.**
  It was the scoreboard for the authoring work and the authoring work is finished. It read 86
  before any kit was written, 70 before the 5-star pass, 56 when the 4-star pass opened, 30 when
  all 26 of those were authored, 12 once the 3-star tier landed, and 0 now that the 2-stars and
  1-stars have real kits. **Every one of the 94 heroes carries an authored kit**, and no hero in
  `heroes.json` has a `placeholder` in an ability id any more.

### Was: In progress: R26 and R28 as unmerged branches with captures owed

A branch is named here when it holds work worth naming, and only while it is unmerged.

**R26 polish, the UI half** (an unmerged branch of run R26, not yet pushed so not named here; the store half is on a sibling branch of the same run). It
holds: the UI kit on by default with the `EMBERFALL_UIKIT_OFF` opt-out and the `[define-probe]` build-check step; the
Hub's market stall as the Marketplace over four shop doors shared with the Store; kit polish (filigree corners, an orange
primary button, a stronger gilded frame, lighter secondary and disabled plates, drawn by `Tools/uikit-polish-gen.py`);
and the Hero screen's level cap sentence. All four are described under **The UI kit (R20)**. Their harness checks are
`CheckR26Ui`. **Owed before it counts:** the screens that changed layout (Hub, Marketplace both ways, Hero at the cap,
Store shops) have no capture yet; the tester takes them from the `Emberfall/Capture/R26 polish/` menu.

**R28 screens, the ladder and the ads** (an unmerged branch of run R28, not named here). It holds the guild dungeon ladder
screen and the rewarded ad block described under **The R28 screens**. **Owed before it counts:** the captures. The
tester runs `Tools/capture-r28b-targets.txt` through `Tools/capture-batch.ps1` (70 targets: every ladder state and
every ad state in each of the three places, at 1920x1080 and 2400x1080); the same states are in the editor under
`Emberfall/Capture/R28 screens/`. Nothing has been looked at in Unity yet.

### Was: Next: the fidelity passes, the UI design system and the twelve dormancy tripwires

1. **What the fidelity passes left.** Pass 3 closed C13 and every finding pass 2 recorded as left
   for later. What remains is **G1, G2 and G3**, the three proposed primitives not built, which
   would close groups 25, 30 and 23, and one unmeasured suspicion: a counter the per-target budget
   refuses still spends the Resolve its effect carries (Caldus's Defined Duty is the shipped shape).
   The file holds 25 capabilities and 36 clauses. **Groups 20 and 22 stay marked as different in
   kind rather than as debt**, because an information layer and a movement system are games this
   one is not.
2. **Then the UI design system.** The Hub now has one, `HubStyle`, and the other twenty screens do
   not: they read `UITheme` for colour and reference resolution and then write their own metrics at
   the call site. `HubStyle`'s own scope note says it is the Hub's chrome language rather than the
   game's, which is the honest description of a dialect that has not been generalised yet.
3. **The dormancy tripwires that will now stay dormant.** Twelve are still guarded as dormant
   because nothing reaches them: `LinkedUnit`, `AllLinkedUnits`, `OnLinkedUnitTargeted`,
   `linkAmountPower`, `linkFromCaster`, `ScaleByLastMoved`, `ShieldBrokenByCaster`, `EvasionUp`,
   `Interrupt`, `PerTarget`, `LedgerMitigates` and `maxHpCap`. `HpTransfer` and `GuaranteedCrit`
   came off the list during the 4-star pass, lit by Rhys's Crossing Cut and Maera's Watch the
   Water; `AccuracyDown`, `Splash` and `OnDodge` came off during the 3-star pass, lit by Adric,
   Aster and Cal; and the standing `TargetBan` came off with Yara's Second Bearing. **The roster is
   authored, so no future kit will light the remainder** - each is now a feature the engine has and
   the content does not use, which is a decision to make rather than a wait, and
   `ShieldBrokenByCaster` in particular is the near-miss: `Docs/ENGINE-GAPS.md` group 32 is Arno
   asking for exactly it, from a side of the event where the condition cannot be read. A tripwire
   is **flipped, never deleted**, so a lit one asserts the feature IS used and names the content
   using it, and goes red again the day that content stops.

### Was: Known bugs: the arena matrix coverage item, which closed

1. **The arena matrix's two coverage checks are green.** They were the two standing reds, and the
   talent pass on `talents/make-them-work` closed both. The talent half read (c) 3 - Aeron I,
   Aminah III and Caldus III - and reads (a) 70, (b) 20, (c) 0. The rule half read (c) 4 and reads
   zero: every basic, active and passive in the roster is observed changing a fight, in the sweep
   arena or in a named room.

   **`MatrixWaits` is empty, and that is the finding rather than a list nobody filled in.** Three of
   the four rules were re-authored, because a rule that fires and changes nothing is broken and not
   quiet, and the fourth only ever needed a different room:

   - `finn_ringing_toll` took Energy off the bar of the enemy whose cast raised it, and `TakeTurn`
     sets that bar to 0 for the cast before the trigger goes out. That is not an ordering bug and it
     was measured as one: every active costs a full bar against a cap of one, so the toll lands on an
     empty bar whichever happens first. The bell is heard by the OTHER Ringing enemies now.
   - `eira_leave_no_corner` asked for an ally holding Mobile Cover to be singled out. Each gate lands
     alone in its room and the pair never did in 96 rooms - one firing with only the Cover gate, six
     with only the single-target gate, none with both. It keeps the gate it is named for.
   - `vaelis_opening_moves` asked for the DEFEATED body to carry Departure, and none did in 360
     rooms, because an ally's hit on a linked body spends the link before a killing blow finds it.
     The link is mutual, so the clause reads it from the end that survives.
   - `aminah_emergency_release` is the one where the rule was right and the ROOM was wrong, which is
     what this entry used to suspect when it said the three rooms broke rather than the rules.
     Beside Eira AND Isara nothing holding Priority ever crossed the line; beside Isara alone it
     crosses once. Eira's Mobile Cover stood between them. The hero is untouched.

   Aminah III and Caldus III were the other two of those three rooms, and both turned out to be the
   talent rather than the room: Aminah III hung off `aminah_emergency_release` itself and now hangs
   off the Priority expiring, and Caldus III waited on a Declared Target falling under a third of its
   HP, once per battle, which no arena arranges.

   **What a class (b) pass is worth in play is still measured rather than assumed.**
   `EMBERFALL_MATRIX_NORMAL=both` fields each class (b) rule's hero in the pinned line and in the
   balance line across every shipped stage, 1,152 battles a rule. That reading is a report and not a
   check, and it is the slow half of the matrix by a wide margin - the coverage checks alone run in
   about two seconds. The list of rules that fire in a room and never change a normal-play fight was
   last taken before the talent pass and eight of its ten entries are talents the pass rewrote, so it
   is worth retaking rather than quoting.

### Was: Known bugs: the closing sentence of the talent screen entry

The fix is a call about what the screen shows: more seeds for an unclear reading, and an
  `Unclear` line that prints its estimate and how many fights it changed, rather than a word that
  reads as zero.

## Displaced by the P3 refresh (2026-10-26)

Everything below was in `DESIGN-BUILD-ORDER.md` as of 2026-10-24 and was replaced by the 2026-10-26 refresh,
verbatim and unedited. The A2 screen paragraphs are the longest part; the current status of each screen is
the table in **Where it stands**, and the reasoning is here.

### Was: the checked-against paragraph

Checked against the repository on 2026-10-24. The combat, content and hero sections were last
checked in run R39, against a live `validate_heroes.py` run. The UI, art and build sections were
checked in run R46, against a live full `Tools/build-check.ps1` run and the files themselves, not
against this document's own prior claims.
Where this file and the archive disagree, this file is right about status and the archive is right
about reasoning.

### Was: Where it stands (2026-10-24), including the A2 screen paragraphs R55 to R64, the icons and the hero idle

### Where it stands (2026-10-24)

- **Roster.** 94 heroes, every one authored: 30 five-star, 26 four-star, 18 three-star, 12 two-star
  and 8 one-star, with 90 talents. `validate_heroes.py` on `heroes.json` reads 0 fail, 0 warn.
- **Hero art.** 31 of the 94 have a delivered sprite sheet (the 30 five-stars and one four-star).
  The other 63 carry `visual.spriteStatus` `pending` and stand as mannequins.
- **Screens.** 39 `*Screen.cs` presenters in `Assets/Scripts/UI/Screens`, with the cards and shared
  helpers beside them (43 files). Every one of the 38 `ScreenId` values has at least one
  `PlayModeScreenshot` target, so no screen is without a capture (R46 added GuildTech,
  GuildDungeon, GuildFloor, GuildDungeonResult, GuildDungeonBoards and Bag). A target is one state
  of a screen: not every state of every screen has one.
- **Talents observed.** All 90 are seen changing a fight: 69 in the sweep arena, and the 21 it
  leaves dark are raised on purpose in `TalentRaiseChecks.cs`, which names a reason for any talent
  no legal lineup can raise (there is none).
- **Landed since 2026-09-21, runs R15 to R46.** The feel pass (R15), the core balance re-solve
  (R16), the core gaps and the ability card (R17), the Store (R19), the UI kit (R20), the battle
  background wiring (R21), the speed pass (R23), late-game spending (R24), the test store and UI
  polish (R26), the friends build plumbing (R27), the guild dungeon ladder, leaderboards, reminders
  and rewarded ads screens (R28), the battle formation table and its retune (R29), and the run
  tooling (R30): CI green on `ubuntu-latest`, the guard hooks, the queue runner and the cockpit, the
  UI layout pass (R42), the UI art import (R43 to R45) and the R46 round: capture targets and layout
  fixes for the guild screens, Bag and Inventory, Wayfarers Road reward icons, Android texture
  compression for backdrops, and a size check of the R44 and R45 screens (see Next).
  Accounts, cloud save, guilds, friends and duels were already in place and are described below.
  Each has its own section.
- **The A2 Formation screen (R55), the pilot of the screen language.** `FormationScreenA2.cs` is the
  second half of `FormationScreen` and is on by default through `FormationA2Switch` (set
  `EMBERFALL_FORMATION_A2_OFF` to get the old screen back; the old `Build` is kept). It is built from
  `A2Kit` (cream plates, one Primary button, Lilita One and Nunito from `Resources/Fonts`, licence files
  beside them) and the pure rules in `SquadPick`. Interactions: tap a roster hero then a slot, swap,
  remove, a detail card with the squad power change, an aspect filter, AUTO FILL (`NormaliseTeam`) and
  CONFIRM (save, then `Router.Back`). Drag is not built (the UI shim has no drag handlers). Remove is
  not durable across a reload, because `NormaliseTeam` refills empty slots on load. The capture targets
  are `FormationPick`, `FormationFull` and `FormationFilter` with `Legacy` twins for the old screen, and
  `R55FormationChecks.cs` proves the rules and the names the onboarding coach and `FeatureLockView` find.
- **The A2 skin on every shared widget (R56).** `A2Skin.cs` sits in front of `EmberforgeSkin.Get` and
  answers the shared widget slots in `EmberforgeUI` (panel, plain panel, sunken well, button plates, discs,
  ribbon, tabs, pills, progress bars, rule) with A2 sprites of the same geometry, so no screen layout
  moves, and swaps `Emberforge.UiFont` to Nunito Bold and `TitleFont` to Lilita One. `ForgeButtonKind` and
  its 172 call sites are unchanged, so the Primary counts match R53. Text on a cream plate is mapped to
  its ink twin when built and held there by `A2InkGuard`; a screen whose children sit on a dark backing
  of their own marks the node with `A2DarkBacking`. `SkinA2Switch` is on by default
  (`EMBERFALL_SKIN_A2_OFF` gives the old look); `R56SkinChecks.cs` pins the slot list and the switch.
  The Hub name tags, rarity chips, hero frames and jewel art are not re-skinned. `FormationScreenA2` is
  untouched and its 12 captures are pixel-identical to before.
- **The A2 Heroes screen and the true five point star (R57).** `HeroesScreenA2.cs` is the second half of
  `HeroesScreen` and is on by default through `HeroesA2Switch` (set `EMBERFALL_HEROES_A2_OFF` to get the old
  screen back; the old `Build` is kept). One cream panel holds the aspect filter, the hero count, one SORT
  control (`HeroesPick.NextSort`: Power, Level, Stars, Aspect), the roster of Formation tiles (owned first,
  locked trailing and dimmed, one mark per tile: check for the squad, padlock for locked). The roster takes the
  whole panel (eight columns of tiles at least 190 wide at 1920) and one tap on a tile opens `HeroDetail` for
  that hero, the normal screen for an owned hero and the locked preview for one not yet summoned. There is no
  selected tile, no detail card and no Primary on this browse screen; the coach points at `Card0`. The screen sets `UIScreen.SlimTopBar`, so `HudTopBar.SetSlim`
  hides the rank card and the Dust pill on this screen only. There is no "new" dot: `HeroInstance` has no such
  flag and adding one would change the save. Capture targets are `HeroesDefault`, `HeroesFilter` and
  `HeroesLocked` with `Legacy` twins, each on a fresh scratch profile, plus `HeroesTapOwned` and
  `HeroesTapLocked`, which press a tile and capture the Hero Detail it opens. `StarShape` is an explicit ten corner
  polygon: the old star distance field was a pentagon. `R57HeroesChecks.cs` pins the shape, the switch, the
  order, the node names the onboarding coach finds and the size floors.
- **The A2 Hero Detail screen** (`HeroDetailScreenA2.cs`, the A2 half of the partial `HeroDetailScreen`; the old
  `Build` stays beside it). The switch is `HeroDetailA2Switch` in Core, on by default, and
  `EMBERFALL_HERODETAIL_A2_OFF` gives the old screen back. One cream panel on the left (portrait on the aspect
  colour, name, role and aspect, level and stars, POWER, the slot line, CHANGE BANNER and SKINS as Quiet links) and
  one panel on the right with a tab rail: STATS (four rows with the gear share beside each, one More line, the
  aspect strip), SKILLS (five tiles, the damage line and the before-Defence note below, TALENTS as the one
  Secondary) and GEAR (six slot tiles and the attunement line). The bar holds one Primary: LEVEL UP, or ASCEND the
  moment it is ready; an unaffordable LEVEL UP stays orange but disabled with "Need N gold" in the hint line.
  `HeroDetailPick` holds the words and the order. Node names are unchanged (`LevelUp`, `Header/Back`, `Slot_*`,
  `Talents`, `Fusion`, `Obtain`, `Formation`, `Skin`). Capture targets are `HeroDetailStats`, `HeroDetailSkills`,
  `HeroDetailGear`, `HeroDetailLocked` and `HeroDetailAscend`, with `Legacy` twins for Stats, Locked and Ascend.
  `R58HeroDetailChecks.cs` pins the switch, the tabs, the one Primary, the node names and the size floors.
- **The A2 Daily Orders screen** (`OrdersScreenA2.cs`, the A2 half of the partial `OrdersScreen`; the old `Build`
  stays beside it). The switch is `OrdersA2Switch` in Core, on by default, and `EMBERFALL_ORDERS_A2_OFF` gives the
  old screen back. The job is to collect what is ready and see what is close. One cream panel on the left holds the
  five orders as rows (icon, one line, progress as "3 / 5", the reward, and a CLAIM only when there is something
  to claim). Two cards on the right: the daily and weekly chest (OPEN CHEST only when openable) and today's login
  reward. The game has no claim-all, so the first claimable thing in screen order takes the one orange Primary and
  every later claim is a Secondary; nothing claimable means no Primary and a hint line that names the closest
  order. WAYFARER'S ROAD is a Quiet link beside the title, drawn only while the Road is open. `OrdersPick` holds the
  words and the order, and `OrderView.Kind` carries the order kind so the screen can pick an icon without reading
  content. The claims still go through the handlers in `OrdersScreen.cs`; nothing about rules, rewards, saves or art
  changed. Capture targets are `OrdersMixed`, `OrdersNothing`, `OrdersChest` and `OrdersLogin`, each with a `Legacy`
  twin. `R59OrdersChecks.cs` pins the switch, the one Primary, the node names and the size floors.
- **The A2 Store screen** (`StoreScreenA2.cs`, the A2 half of the partial `StoreScreen`; the old `Build` and
  `Rebuild` stay beside it and route to the A2 half through two one-line checks). The switch is `StoreA2Switch` in
  Core, on by default, and `EMBERFALL_STORE_A2_OFF` gives the old screen back. The frame is the Heroes frame (back
  disc, STORE, Gold and Shards pills through `SlimTopBar`) with four text tabs PASS, PACKS, SHOPS and SKINS, one lit
  teal, opening on PACKS. PACKS is a left list of plain rows (name and price) and a right detail card with the art,
  the full fixed contents, the price and one Primary BUY whose label reads the price. A pack that needs a hero shows
  CHOOSE A HERO as a Secondary step inside the card; BUY on such a pack without a pick opens the pick. The test
  store says it is free in one small line, RESTORE PURCHASES is a Quiet link at the bottom and the pager is Quiet
  arrows. PASS, SHOPS, SKINS and the pickers keep their old builders and are raised to the 22 point and 48 px floors
  by `A2Polish` plus the `A2FixPass`, `A2FixSkins` and `A2FixPicker` fits. `StorePick` holds the words, the roles and
  the size constants. Purchases, restore and claims still go through the handlers the old page used, so
  `PurchaseGrants.Apply` and the Sealed rule are untouched; nothing about rules, prices, contents, saves or art
  changed. Capture targets are `StoreA2Packs`, `StoreA2PacksPick`, `StoreA2Pass`, `StoreA2Skins` and `StoreA2Shops`,
  each with a `Legacy` twin. `R60StoreChecks.cs` pins the switch, the one Primary, the node names and the size
  floors.
- **The A2 Events screen** (`LiveEventsScreenA2.cs`, the A2 half of the partial `LiveEventsScreen`; the old `Build`
  and `Rebuild` stay beside it and route to the A2 half through two one-line checks). The switch is `EventsA2Switch` in
  Core, on by default, and `EMBERFALL_EVENTS_A2_OFF` gives the old screen back. The frame is the Heroes frame (back
  disc, EVENTS, Gold and Shards pills through `SlimTopBar`) over one cream panel. The left column is the running events
  as plain rows (name, time left, progress and a READY mark); an event that is not running has no row. The right
  column is the selected event: its points, one next-up card, the quests still open (claimed ones are one count) and
  the two Sealed offers, the Event Track and the event pack, each with its full fixed contents, its price and a
  Secondary BUY. The next-up card holds the one orange CLAIM for the first thing that is ready (a quest, then each
  tier, the free reward before the paid one) and, when nothing is ready, the next reward to reach as plain text with
  no button. `EventsPick` holds the words, the order and the size constants. Claims still go through `OnClaimQuest`,
  `OnClaimFree` and `OnClaimPaid`, and purchases through `Buy` and the purchase flow, so the Sealed rule is untouched;
  nothing about rules, rewards, prices, contents, saves or art changed. Capture targets are `EventsA2Default`,
  `EventsA2Idle` and `EventsA2Track`, each with a `Legacy` twin. `R61EventsChecks.cs` pins the switch, the one
  Primary, the node names and the size floors.
- **The A2 Talents screen** (`TalentsScreenA2.cs`, the A2 half of the partial `TalentsScreen`; the old `Build`,
  `OnShow`, `Update` and `LateUpdate` stay beside it and route to the A2 half through one-line checks). The switch is
  `TalentsA2Switch` in Core, on by default, and `EMBERFALL_TALENTS_A2_OFF` gives the old screen back. The frame is the
  Heroes frame (back disc, TALENTS, Gold and Shards pills through `SlimTopBar`) over two panels. The left panel is the
  hero strip, the round portrait, the name and the three numbered round nodes (I left, III right, II below); the
  running talent is marked with a check and the selected node is ringed teal. The right panel is the selected talent: its
  name, the "Changes:" line, an effects well with one icon row per figure (a long well scrolls and says MORE BELOW),
  the reading, the Costs Output plate for an audited talent, and one control. `TalentsPick` holds the states, roles,
  icon ids, words and size constants: a talent that can be run has the one orange Primary RUN THIS TALENT, the running
  talent shows a teal RUNNING chip and no Primary, a locked talent shows a Secondary ASCEND and says why. "Run no
  talent" is a Quiet link, replaced by a plain line while no talent runs. The taps still go through
  `GameSession.SelectTalent`, and the words and readings come from the helpers both halves share (`ReadingLine`,
  `NoTalentsText`, `CollectStripHeroes`); `TalentMath`, `TalentText`, `TalentAudit` and `TalentTrial` are untouched.
  Most effect icons are code drawn placeholder glyphs (`A2Glyph`) until the painted set has them. Capture targets are
  `TalentsA2Default`, `TalentsA2Runnable`, `TalentsA2Locked`, `TalentsA2Costly` and `TalentsA2Hero`, each with a
  `Legacy` twin. `R62TalentsChecks.cs` pins the switch, the roles, the words, the node names and the size floors.
  Nothing about rules, stats, prices, contents, saves or art changed.

- **Friends and Guild while the build has no cloud** (`SocialSwitch` in Core, `SocialOfflineFace.cs` in UI). With no
  cloud configured, the Friends rail door and the GUILD nav cell on the Hub are not drawn (the doors below the rail
  move up one slot and the nav bar and the chest beside it are measured from four cells), and the FRIENDS tab of the
  player panel is left out. The switch is `SocialSwitch.HideOffline`, on by default, and
  `EMBERFALL_SOCIAL_HIDE_OFFLINE_OFF` draws the doors as before. The Hub is built before the cloud starts, so the doors
  ask `GameApp.CloudExpected`, which reads the same config `StartCloud` reads. A Friends or Guild page that is still
  reached some other way draws `SocialOfflineFace`: the slim frame (back disc, title, Gold and Shards only), one cream
  panel with one line of text, and no button at all, so no grey one and no Primary. `SocialSwitch.A2Enabled` is its
  switch and `EMBERFALL_SOCIAL_A2_OFF` gives the old pages back; the old pages and their online paths stay in
  `FriendsScreen.cs` and `GuildScreen.cs`. The entry ids `hub.rail.Friends`, `hub.nav.Guild`, `panel.profile.FRIENDS`
  and `panel.guild` stay registered, so the doors come back when a cloud is configured. Capture targets are
  `AlliesHub`, `AlliesFriends` and `AlliesGuild`, each with a `Legacy` twin that forces both switches off.
  `R63AlliesChecks.cs` pins the switches, the door rules, the wiring, the node names and the size floors. Nothing about
  rules, stats, prices, contents, saves, social features or art changed.

- **The A2 Bag.** The Inventory screen (`InventoryScreen`, the Hub door BAG) is drawn to the A2 language in
  `InventoryScreenA2.cs`: the back disc and the word BAG, the shared top bar slimmed to Gold and Shards (no rank card,
  no Dust pill), one cream panel with a lit category rail (112 wide, tabs 84 high), a tan well of the existing painted
  item tiles and one detail card: name, one body line, at most four number rows, the tier as four diamonds with its
  word, a labelled aspect strip of painted badges, and one control. An item nobody wears gets EQUIP as the one orange
  Primary; a worn item gets UNEQUIP and CHANGE HERO as two Secondary buttons and no Primary. The words and the control
  rule are plain functions in `BagPick` (`BagA2Switch.cs` in Core). The switch is `BagA2Switch.Enabled`, on by
  default, and `EMBERFALL_BAG_A2_OFF` gives the old screen back; the old build and the hero picker stay in
  `InventoryScreen.cs` and are shared. Node names (`Header/Back`, `Rail0` and up, `Cell_<key>`, `Detail`, `Equip`) are
  unchanged. Capture targets are `BagDefault`, `BagRelic`, `BagWorn` and `BagFew`, each with a `Legacy` twin.
  `R64BagChecks.cs` pins the switch, the control rule, the words, the wiring and the size floors. Nothing about rules,
  stats, prices, contents, saves or art changed. Not verified on a phone.

- **Painted icons on the A2 screens.** The Orders, Hero Detail, Heroes, Formation and Store A2 screens draw the painted
  pieces the game already owns (gold, shards, chest, check, lock, the order and offer marks and the six aspect badges)
  through `A2Icons` and the existing `UiKit` loader, with `IconsPick` holding the meaning to key tables. The switch is
  `IconsPaintedSwitch`; `EMBERFALL_ICONS_PAINTED_OFF` gives every old code drawn glyph back, and the capture suffix
  `+oldicons` draws that twin from the same build. The ten role marks are painted too: `IconsPick.RoleKey` maps nine
  roles to pieces the game already owns and Marksman keeps its code drawn arrow, all drawn through `RoleImage` on the
  Heroes, Hero Detail and Formation screens. Stars, the plus and cross marks and the seam stay code
  drawn and are listed on the run's needs painted icons list. `R67IconsChecks.cs` and `R70RoleIconsChecks.cs` pin the
  switch, the keys and their files, and the wiring. Nothing about rules, prices, contents, saves or art changed.

- **The hero idle on the A2 Hero Detail tile** (`HeroIdleView.cs` in UI, `HeroIdleSwitch.cs` with `HeroIdlePick` in Core).
  For a drawn, owned hero the portrait tile on the Stats and Skills tabs plays the hero's battle idle loop on the aspect
  colour: one `RawImage` on the idle sheet whose `uvRect` moves to the frame's cell, the sprite kept to its own aspect,
  scaled to the tile height less a margin, its feet at the tile foot through the clip's `footFraction`, looping for as
  long as the page is shown. The clip is the battle's (`BattleAssets.UnitAnimClip`, read only); the timing is a copy of
  `SpriteAnimator.Update` and `ApplyFrame` kept in `HeroIdlePick`, because `SpriteAnimator` writes a quad material and is
  not edited. A pending hero, a hero not yet summoned, a missing or failing clip and the switch off all keep the framed
  face portrait the tile always had; a bad clip logs one warning naming hero and path. The switch is `HeroIdleSwitch`,
  on by default, and `EMBERFALL_HEROIDLE_OFF` gives the still portrait back; the capture suffix `+staticportrait` draws
  that twin. The view loads only the on-screen hero's idle sheet, drops its texture and clip when the page hides or the
  node is destroyed, and allocates nothing per frame; `BattleAssets` keeps its own clip cache, which the view does not
  touch. The game has no reduce-motion setting, so none is honoured and none was added. Capture targets are
  `HeroIdleDrawnStats`, `HeroIdleDrawnSkills`, `HeroIdlePendingStats` and `HeroIdlePendingSkills`, the `HeroIdleDrawnProbe`
  uvRect probe and the `HeroIdleDrawnTimedB` pair of stills 0.4 s apart. `R71HeroIdleChecks.cs` pins the switch, the
  frame, the UV cell and layout maths and the wiring. Nothing about rules, contents, saves or art changed. Editor
  captures cannot show smoothness or phone performance, and the tile has not been run on a device.
- **The idle figure is fitted to its tile and stands on a ground.** `Tools/hero-idle-fit.py` (offline, never run at game
  time) reads every `*_idle.png` and its sidecar, takes the union of the pixels with alpha above 16 over the clip's frames
  and writes the figure's top, bottom, left and right margins as cell fractions into `Resources/Sprites/Units/idle-fit.json`
  (Resources beside the sidecars, so the loader folder is the same and the sidecars and sheets stay untouched; rerun the
  tool when a sheet changes, `R73IdleFitChecks.cs` fails when an entry is missing or measured on another cell size).
  `HeroIdleFit` (Core) holds the table and `HeroIdlePick.FitLayout` scales so the figure from the top of the head to its
  feet fills 85 percent of the tile height (less when the figure is wider than the tile), stands the feet 6 percent of the
  tile height above the tile foot and puts the figure's own centre, not the cell's, on the tile centre. `HeroIdleView`
  adds a soft dark ellipse under the feet and a gentle white radial lift behind the figure, both from `TextureLab.Glow`.
  A sprite with no entry, or `HeroIdleSwitch.Fit` off (`EMBERFALL_HEROIDLE_FIT_OFF`, capture suffix `+nofit`), keeps the
  R71 tile exactly; the still portrait tiles are untouched. Extra capture targets: `HeroIdleAeronStats`,
  `HeroIdleBrennaStats` and `HeroIdleKivaStats`.

### Was: In progress

## In progress

A branch is named here when it holds work worth naming, and only while it is unmerged.

None is live. The R26 polish, the R28 screens and the R29 formation are merged, and the captures
they owed were taken (the tester's sets for each run).

Otherwise none. The R4 economy proposal is merged and described under **The economy curve** and **The
campaign power curve, and the walls**.

### Was: Next (2026-10-24)

## Next

In order.

1. **What the fidelity passes left.** Pass 3 closed C13 and every finding pass 2 recorded as left
   for later. What remains is **G1, G2 and G3**, the three proposed primitives, none built: no
   code for them exists in `Assets/Scripts/Core` and no hero in `heroes.json` uses them. They would
   close groups 25, 30 and 23, and seven heroes ship an approximation in their place, measured as
   follows. **G1 (a count of bodies the previous effect changed):** Kael's Take Down the Wall pays
   one Rubble per cast where the text says per effect removed (10 Rubble from 10 casts that removed
   nothing), and Quin's Return to Sender pays a flat 12 Energy where the text says per target.
   **G2 (an inversion or a move recorded as a removal):** Siofra's Prediction Cost drained after 9
   basics of 11 that inverted nothing, Oswin's Useful Scar gives every ally Guard Up, and Linnet's
   Open Circuit pays its Energy without a reroute having moved anything. **G3 (a per-hit charge and
   a crit-only scope):** Aster's Fracture and Quin's Delivered are wider than the hit their text
   names, and Hale's Fresh Trail granted 19 Critical Damage turns against 14 new Quarry bodies.
   The kits are therefore degraded in what they fire on, and **no output figure exists for any of
   them**: the engine cannot yet record the thing the sentence counts, so the loss cannot be
   measured until the primitive does. Kael and Siofra are the likeliest to matter. One more
   unmeasured suspicion: a counter the per-target budget refuses still spends the Resolve its
   effect carries (Caldus's Defined Duty is the shipped shape). The file holds 25 capabilities and
   36 clauses. **Groups 20 and 22 stay marked as different in kind rather than as debt**, because an
   information layer and a movement system are games this one is not.
2. **The UI design system, what is left.** The look is general: every screen is built on `EmberforgeUI`
   and the layout work is done. R42 (2026-10-24) fixed the layout (`EmberforgeUI.ClearCornerOrnament`,
   kit currency icons through `UiKit.Currency`, `UISkin.Panel` and `UIBuilder.Frame` retired from
   Leaderboards, GuildDungeon, WaveResult and `ItemCard`, bodies that stretch to the bottom edge in
   Store, Hero detail and LiveEvents, `ShopDoors.MinCardHeight`, `HubOverflowMenu.Show` above the
   nav). R43 to R45 imported and wired the art: the five item silhouettes through `ItemCard.SlotIcon`
   (the weapon mark enlarged by `ItemCard.MarkScale`), the Hub rail icons through `HudSkin`, the six
   aspect set icons through `UiKit.SetGlyph` on the Armory, the Archive and the Quartermaster,
   `rift_portal` on the summon sequence, `xp_gem`, `avatar_ring`, `crown`, `lock`, `check`, the
   floor pips and the echo pips, and the mannequin face through `Widgets`. R46 added the Wayfarers
   Road reward icons for idle hours, slag and the hero copy (`UiKitSwitch`, `WayfarersRoadScreen.IconFor`,
   the slag plate, and the Store Pass tab, which draws the same marks), captured the Guild screens
   and Bag, and shifted the Hero detail armor slots so the right column clears CHANGE BANNER on a
   20:9 canvas. Every screen changed in R44 and R45 was opened at 1920x1200 and 2400x1080 in R46
   and found free of clipping. Left on purpose: Settings, Account, Events and Profile are scroll
   pages; the Coda cell stays out of `CurrencyStrip` (the rule above); the GuildLadder ATTEMPT
   button keeps the 108 touch minimum and so overflows its row. **What remains is art and one
   unviewed set of states.** Art: the Summon idle screen still draws two flat rings (the rift
   portal exists only on the summon sequence); the Slag, `check` and `echo_pip` marks are the
   weakest drawings; five road icons (gold, energy, summon, chest, relic) are imported and mapped
   in `UiKitMap` but no reward kind uses them; the hub rank bar still has no `xp_gem`; hero art is
   Pinoy's. Unviewed: the GuildLadder states and the Account screen at 1920x1200 and 2400x1080
   after the R46 fixes were not opened one by one.
3. **The dormancy tripwires that will now stay dormant.** Eleven are guarded as dormant because
   nothing reaches them: `EvasionUp`, `Interrupt`, `LedgerMitigates`, `maxHpCap`,
   `ShieldBrokenByCaster`, `ScaleByLastMoved`, and the link family `LinkedUnit` (as a target),
   `OnLinkedUnitTargeted`, `AllLinkedUnits`, `linkAmountPower` and `linkFromCaster`. `PerTarget` came
   off the list since the last count, lit by Rheia's Rewrite the Outcome; `HpTransfer`,
   `GuaranteedCrit`, `AccuracyDown`, `Splash`, `OnDodge` and the standing `TargetBan` came off
   earlier. **The roster is authored, so no future kit will light the remainder** - each is a
   feature the engine has and the content does not use, which is a decision to make rather than a
   wait, and `ShieldBrokenByCaster` in particular is the near-miss: `Docs/ENGINE-GAPS.md` group 32
   is Arno asking for exactly it, from a side of the event where the condition cannot be read. A
   tripwire is **flipped, never deleted**, so a lit one asserts the feature IS used and names the
   content using it, and goes red again the day that content stops.
4. **The campaign yardstick is the owner's call.** Measured on 2026-10-24 and changed nowhere: the
   reference player (never converts, never ascends) is inside its band at all 72 stages, x1.107 to
   x1.226 from chapter 2 on. The fusing player reads x1.19 to x3.19 across chapter 2 and about x6 to
   x7 from chapter 3 on, which is the plateau the ascension tier 2 multiplier of 1.5 was set to
   give. `Tools/solve-recommended-power.ps1` does not converge on current content (its third pass
   leaves the reference walk stuck at 6-6), so it cannot be used to retune until it does. Whether
   a fusing player at x6 to x7 is the intended feel is a decision, not a defect.

### Was: Blocked (2026-10-24)

## Blocked

- **Chapters 3 to 6's art**, on Pinoy. The stages exist and field his enemies as pending
  mannequins; no enemy sheet has been delivered for chapters 3 to 6, and chapter 1's
  `lost_villager` and `wild_bear` are still owed. `DESIGN-WORLD`'s
  contested-region proposal for chapter 3 is moot: his chapter 3 is City of Strangers.
- **An APK that has run on a device**, on having an Android device. A release APK builds (R46), and nothing has run it.
- **iOS**, on a Mac and an Apple developer account. Neither exists.

### Was: the instruments and Later lines that were restated

- Build-check: "Measured 2026-10-24 on the tree this file describes, the full check with the 60-walk guard: exit 0 in 218 s, 4,404 [ok] lines, 0 failures."
- Validator: "0 fail, 0 warn, 0 info (2026-10-24)."
- Build targets: "Android is still the target; no layout differs between them." (the sentence after it is new).
- Texture compression: "The APK has not been measured: Android reads its own importer overrides, and the 855 MB may still be true there. Measure an APK the same way before sizing the work."
- **An APK**, once there is a device.
- **iOS**, once there is a Mac and a developer account.
