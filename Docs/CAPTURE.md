# Capturing screens in Play Mode

A run captures its targets in batches in one editor session, never one launch per target. A single launch is only for retrying a target.

Why: entering Play right after a fresh editor launch is where the editor sometimes goes quiet (the log ends after the game's Awake and Unity's load of the backup scene, then nothing, and the folder `Temp\__Backupscenes` is left behind). Every launch is another roll of that dice. One session of 68 targets ran in 19 minutes without a hang. Three of eight single launches hung in another run.

This page is current for the tooling it names. The tools are `Tools/capture-batch.ps1`, `ScratchCaptures` and `PlayModeScreenshot` (with its decision class `CaptureWatchdog`) under `Assets/Editor`.

## How to run a batch

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/capture-batch.ps1 `
    -Targets "Screen:MainMenu;Screen:Summon;Screen:Battle" -LogDir D:\Emberfall\handoff\<RUN>\logs -Tag batch1
```

- `-Targets` is a `;` list. `-TargetsFile` takes a file with one target per line (lines starting with `#` are skipped). A target can carry a size, `Screen:Summon@2400x1080`, or a stage, `Screen:Battle=ch2_6` (a stage id from `campaign.json`).
- `-LogDir` and `-Tag` are required. The editor log is `capture-batch-<tag>-launch1.log` there, and the script's own record is `capture-batch-<tag>.txt` and `capture-batch-<tag>-result.txt`.
- `-CeilMin` (default 90) is the wall-clock ceiling for the whole session.
- Run it in the foreground. It starts ONE editor, raises its window every few seconds (a backgrounded Game view photographs stale frames), and ends when the editor exits. It never starts a second editor except for the one relaunch described below.
- It refuses to start, with exit code 2 and the command to run, when a Unity.exe already has the project open or when `Temp\__Backupscenes` exists. That folder is only ever left by a killed editor. Move it away (never delete it): `Move-Item -LiteralPath <path> -Destination D:\Emberfall\tmp\backupscenes-<tag>`.
- It hashes the real save before and after and puts the result on the SUMMARY line. A changed real save is a failure whatever else happened.

The capture runs on a scratch identity with the cloud held off (`ScratchCaptures` and `EditorCaptureGuard`). Nothing here reads `supabase.json`.

## Photographing a moment of a fight

`Screen:BattleMoment=<stage>.<kind>[.<aspect>][.off][.v1|.v2]` plays a campaign stage's first fight and freezes a few frames after a named moment, so a hit's flash, a crit's number pop or a skill's dim and ring are in the shot.

- `kind` is `hit` (a basic attack that does not crit), `crit` (a basic attack that crits), `skill` (the damage of a cast), `heal`, `buff` (a beneficial status landing, never a ward), `debuff` (a harmful status landing), `shield` (a ward gained) or `death`. These eight are the event classes the feel pass gives one look and one sound each.
- `aspect` is optional: `ember`, `tide`, `verdant`, `gale`, `umbra` or `lumen`. It is the aspect of the unit that makes the moment (the caster of a skill, the healer, the unit that falls), on either side.
- `.off` plays the fight with the pre-R12 hit feedback (`Juice.ForceForCapture`), for a side by side. Without it the profile is whatever `vfx.json` says (`juice.enabled`).
- `.v1` and `.v2` force the R15 feel preset (`Feel.ForceForCapture`) whatever `feelPreset` in `vfx.json` says, so one batch can shoot both looks of the same moment. `.v1` is the R12 look, `.v2` the feel pass. `.off` wins over both: with the R12 pass off the feel pass is off too. `EMBERFALL_FEEL=v1` or `v2` does the same for a whole editor launch.
- The shot is taken a fixed number of game frames after the moment arrives, and in v2 that number is per kind because the effects are short: hit 1, crit 1, skill 8, heal 8, buff 12, debuff 12, shield 5 (v1 and R12 use 3, 4, 6 and 14 for hit and crit, skill, heal and death). The v2 hit flash is a 0.06 s tint, so a later shot would miss it. The flash is held while the game is paused for the shot.
- The separator is a dot because the text after the `=` becomes part of the PNG's name and a colon cannot be in a Windows file name. Stage ids have no dot.
- The game rolls its own seed for a fight, so a moment the harness finds in a stage is a likelihood, not a promise. `DevHarness.exe --moment-survey` lists, per kind and aspect, the stages that hold it most often over eight seeds. When the live fight does not hold the moment the log says `PlayModeScreenshot: MOMENT-ABSENT <target>: no <kind> ... pick another stage`, no PNG is written, and the batch reports the target `FAILED: no PNG was requested in the log` within seconds. Retry just that target on another stage.
- The log line `BattleMoment: line aspects players ... enemies ...` names the aspects in the fight, so the shot can be filed against the right fight.
- The target has no menu item and no literal `Begin` call, like `Screen:AudioFight`, so the nightly sweep does not run it. `Screen:Settings` is the layout proof for the screen shake card.

## Photographing the battle formation (R29)

`Screen:Battle=<stage>+five@<W>x<H>` is the whole battle screen with the first round underway, and the size is just the suffix: `@1920x1080` is 16:9, `@2400x1080` is 20:9, with no other setting. `+five` after the stage (`.five` on a `BattleMoment`) gives the scratch profile the five `WaveLine` heroes and deploys them, so B1 and B2 on the left are seen; it refuses to run off the scratch identity and never touches the real save. Without it the scratch squad is three heroes. Two target files hold what the formation needs, both run with `-TargetsFile`:

- `Tools/capture-formation-targets.txt`, 12 shots: `ch1_9` (chapter 1, five a side), `ch2_5` (chapter 2 crossing, five a side), `ch1_12` and `ch2_12` (the two bosses, slot 0), `ch1_1` (three enemies) and `ch1_5` (four enemies), each at both sizes. Tag it `formation`.
- `Tools/capture-formation-tune.txt`, 8 shots (the R29B retune: straight rows): `ch1_9`, `ch2_12`, `ch1_12` and `ch1_5` (four enemies), each at both sizes. Tag it `formation-tune`.
- `Tools/capture-formation-moments.txt`, 8 shots: `Screen:BattleMoment=ch1_9.<kind>.five@<W>x<H>` for a hit, a skill, a heal and a death, at both sizes. Tag it `formation-fx`.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/capture-batch.ps1 `
    -TargetsFile Tools/capture-formation-targets.txt -LogDir D:\Emberfall\handoff\<RUN>\logs -Tag formation
```

- `Tools/capture-grounding-targets.txt`, 18 shots, one battle on every distinct battle backdrop (GROUNDING-MAPS): the campaign stages that show the 13 painted backdrops, the prologue, and `ch2_5+env_proving`, `+env_deep`, `+env_tidal` and `+env_coast` for the four generated ones. `+env_<id>` after the stage (and after `+five` if present) draws that backdrop id in place of the stage's own, for a capture only. Tag it `grounding`.

The files are not menu items and have no literal `Begin` call, so the nightly sweep does not run them. The PNGs are `screen_Battle=<stage>+five@<W>x<H>.png`. What to look at: both teams in the bottom half in the five cells of `FormationLayout`, the bars just over each head and none above 0.38 of the height from the top, the centre open, attack steps and effects landing on the right unit, and the three-enemy and four-enemy lines leaving their cells empty rather than moving.
## Photographing a whole side (the roster sheet)

`Screen:RosterSheet=<side>[.<a|b|c|d>][.<clip>][.v1|.v2]` lines up the units of one side in one clip, one unit to a cell, so a unit that faces the wrong way shows at a glance. A sheet holds twelve units (six across, two deep) and no body or name overlaps another; `allies` has three sheets (`allies`, `allies.b`, `allies.c`) and `enemies` four (up to `enemies.d`).

- `side` is `allies` (every hero with a finished sheet, then three mannequins) or `enemies` (every drawn enemy, the mapped placeholders, the retired 3D rigs, the static paintings, then three mannequins).
- `clip` is `idle` (the default), `basic`, `skill`, `hit` or `death`. An attack clip is frozen on its own strike frame, death on its last frame, a unit with no sheet simply stands.
- `.v1` or `.v2` forces the feel preset for the shot, the same suffixes as `BattleMoment`; without one the shot uses `feelPreset` in `vfx.json`. A before and after per side is `allies.v1` and `allies.v2`.
- Each unit is built through `UnitActor.Setup`, so the stand-ins, facing and scale of v2 are what a fight draws, and under each unit are its name and three arrows: `>>>` for an ally (who must face right), `<<<` for an enemy (who must face left). A body that points against its arrows faces the wrong way in that clip. The log has one `RosterSheet: unit` line per unit with its mirror, the stand-in it was drawn as and the flip of every clip, so the facing is in the log as well as in the picture.
- No UI is drawn. The target has no menu item and no literal `Begin` call, so the nightly sweep does not run it.

## Reading the RESULT lines

One line per target, in the order given:

| line | meaning |
|---|---|
| `RESULT <target> captured` | the log asked for the PNG and a fresh file of that name exists. `(after 1 watchdog recovery)` means the first play entry was lost and the second worked |
| `RESULT <target> FAILED: <why>` | the watchdog gave up on it (two lost play entries), or the editor hung at it and the relaunch could not finish it, or no PNG was requested, or the PNG is missing or old, or the PNG was written but the log has `[FAIL]` lines (the first one is quoted) |
| `RESULT <target> not reached` | the editor never started it (it exited, was stopped, or the ceiling hit first) |

Then `NOTE` lines (a launch the script stopped and why, `[FAIL]` lines from `ScratchCaptures`, whether `ProjectSettings.asset` is unchanged) and one summary:

```
SUMMARY wall=1140s targets=68 captured=66 FAILED=2 not_reached=0 play_entries=69 heartbeats=68
        watchdog_recoveries=1 outer_relaunches=0 launches=1 real_save=unchanged
```

`play_entries` counts the "play entry requested" lines (one per entry, a re-entry counts), `heartbeats` the "play heartbeat" lines. Entries minus heartbeats is the number of lost entries. Exit code 0 means every target was captured and the save is unchanged; 1 means something FAILED, was not reached, or the save changed.

To retry a FAILED target, run the same script with just that target. That is the one case where a single launch is right.

## The watchdog

A play entry is **lost** when the editor never reaches the first Pump tick that finds it playing. The tick prints `PlayModeScreenshot: play heartbeat, target ...`. That is the heartbeat.

The in-editor watchdog (`CaptureWatchdog` decides, `PlayModeScreenshot.WatchdogTick` acts, checked from `EditorApplication.update`):

1. No heartbeat 90 s after the entry was requested: log one `watchdog RECOVER` line with the state (`isPlaying`, `isPlayingOrWillChangePlaymode`, frame, whether `repaint call start` and `returned` were printed, whether `GameApp` exists), then `EditorApplication.ExitPlaymode()`. Unity removes `Temp\__Backupscenes` itself when Play ends normally. The tools never touch those files.
2. After the editor has been out of Play for 5 s: `watchdog re-entering`, and the same target is begun again as attempt 2.
3. The second entry gets 60 s (shorter, so a target that misses twice is settled inside three minutes: 90 s, a few seconds to leave Play, 5 s, 60 s). No heartbeat by then: `PlayModeScreenshot: FAILED <target> after a missed heartbeat on two play entries`. The target is dropped and `ScratchCaptures` carries on with the next one.
4. A heartbeat at any time means healthy; the watchdog does nothing more for that entry.

The outer watchdog, in `capture-batch.ps1`, is for an editor whose update loop is dead, so the in-editor one cannot run. If the log shows a play entry requested, no heartbeat after it, and no watchdog line after it for 150 s, the script kills the editor by the PID it started and relaunches ONCE with the targets not yet captured, the stuck one first, counted as its second attempt (`EMBERFALL_CAPTURE_FIRST_ATTEMPT=2`). Before the relaunch it MOVES `Temp\__Backupscenes` to `D:\Emberfall\tmp\backupscenes-r11-<tag>-<n>\` (never deletes it; otherwise the new editor stops on a "Recovering Scene Backups" dialog), puts back a `ProjectSettings.asset` that a killed editor left on the scratch identity (from the copy taken before launch 1), and restores the first-run EditorPref. If the relaunched editor hangs again, it is killed too, the stuck target is FAILED, the rest are not reached, and the folder is moved aside again so the next batch can start. Two other nets stay on: no capture progress for 10 minutes, and the ceiling.

### An editor that quits by itself

Once, a single launch quit cleanly (exit code 0) about 13 s after `entered play mode`, with no heartbeat and none of our own exit lines. If `capture-batch.ps1` sees the editor exit by itself, with any code, before `ScratchCaptures` logged `identity restored`, it prints `editor exited by itself with N targets left: relaunching once`, runs the same cleanup as after a kill, waits 10 s, and relaunches once with the targets not yet captured (the unfinished one first, as its second attempt). This shares the one relaunch with the outer watchdog. While a capture run is active, `PlayModeScreenshot` also logs `PlayModeScreenshot: editor QUIT (wantsToQuit)` and `(quitting)` with the managed stack, `isPlaying`, the `Active` and `Waiting` flags and the current target; it never blocks the quit. A stack that names `ScratchCaptures.Tick` or another `EditorApplication.Exit` caller means our code asked to quit. A stack of engine frames only means something outside asked (a window close, a signal, the licensing client). If neither line appears, the editor went down without an orderly quit.

### Switching it off

Set `EMBERFALL_CAPTURE_WATCHDOG=0` in the environment of the shell that launches the batch. `PlayModeScreenshot` reads it when a run begins and logs `watchdog mode ON` or `watchdog mode OFF`. Off switches off both watchdogs (a lost play entry then waits for the 10 minute stall net). Unset, or any other value, is ON. Never combine `EMBERFALL_CAPTURE_WATCHDOG=0` with `EMBERFALL_CAPTURE_FORCE_MISS`: the target then hangs on purpose with no recovery.

### Showing the recovery on demand

Set `EMBERFALL_CAPTURE_FORCE_MISS=<target name>` (for example `Screen:Summon`). That target's first play entry sends no heartbeat and does no work (`FORCE-MISS hook` lines say so in the log). The watchdog must then print `watchdog RECOVER`, exit Play, print `watchdog re-entering`, and the second entry runs normally. Expected log, in order, for a three-target batch with the hook on the second:

```
PlayModeScreenshot: FORCE-MISS hook active for Screen:Summon (EMBERFALL_CAPTURE_FORCE_MISS): ...
PlayModeScreenshot: play entry requested, target Screen:Summon, attempt 1, watchdog on
PlayModeScreenshot: FORCE-MISS hook, Pump returns without a heartbeat for this play entry
PlayModeScreenshot: watchdog RECOVER Screen:Summon attempt 1: no play heartbeat 90.x s after the entry request. State: ...
PlayModeScreenshot: watchdog re-entering Screen:Summon as attempt 2 after 5.x s in edit mode
PlayModeScreenshot: play entry requested, target Screen:Summon, attempt 2, watchdog on
PlayModeScreenshot: play heartbeat, target Screen:Summon, attempt 2, ...
```

and `RESULT Screen:Summon captured (after 1 watchdog recovery)`. The hook never fires on attempt 2, so it cannot make a target FAILED.

### Skipping the domain reload (an A/B, off by default, EXPERIMENTAL)

Measured once: play entries were about 11 times faster (median 0.6 s against 7.0 s), but the whole batch was not faster (263 s against 229 s and 340 s for the reloading batches), and it broke captures: three `MissingReferenceException` lines from cached textures and a sprite that Unity had destroyed, and a summon screen drawn as flat squares. Do not use it for proof captures. It is kept as an opt-in so the measurement can be repeated.

Set `EMBERFALL_CAPTURE_SKIP_RELOAD=1` in the environment of the launching shell and `ScratchCaptures.Run` enters Play without a domain reload for that session only (scene reload stays on). It remembers the project's Enter Play Mode options in `SessionState`, sets `DisableDomainReload`, and logs it; when the queue finishes it puts the exact previous values back and logs `Enter Play Mode options restored`, then checks that `ProjectSettings/EditorSettings.asset` is byte for byte what it was when the session began (the API's "enabled" flag does not match the file's `m_EnterPlayModeOptionsEnabled` in Unity 6, so the check compares bytes, not a parsed value). `capture-batch.ps1` also keeps its own copy of that file and restores it if it changed, after the run and after any kill or crash cleanup, and prints a `NOTE EditorSettings.asset` line either way. Unset, or any other value, changes nothing.

If `ScratchCaptures.Run` is run directly (not through `capture-batch.ps1`) with `EMBERFALL_CAPTURE_SKIP_RELOAD=1` and the editor is killed, nothing restores the setting: run `git checkout -- ProjectSettings/EditorSettings.asset`. And because `capture-batch.ps1` restores `EditorSettings.asset` whenever it changed during a batch, do not edit project settings while a batch runs: the edit would be undone.

The catch: with no reload, static state in the game and in the capture tools is not reset between play entries. The ones worth knowing: `GameApp.Instance`, `GameApp.BootStage`, `BootCompleted` and `BootFailed`; the `Instance` statics of `TelemetryService`, `OnboardingCoach` and `TelemetryConsentPrompt`; `AudioPrefs` (its cached values and its `Changed` event, whose handlers stay subscribed); `AudioCueLog` (its byte cap and path); `SupabaseConfig` (the cached config and `ClientsConstructed`); `SummonAudio.Hook`; the static overrides of the guild services; `FirstRun`'s squad; the capture statics of `WaveResultScreen`; the cached fonts, sprites and textures in `Emberforge`, `UITheme`, `TextureLab`, `BattleAssets` and `VfxDirector`; and in `PlayModeScreenshot` the per-domain heartbeat and repaint flags and the audio summon counters. None of this was fixed; an A/B that shows odd captures should look here first.

## The play-entry stall, and its cause (R23)

From R19 to R22 about half of all capture launches stalled right after `entered play mode`: no heartbeat, no licensing line, the editor responding with flat CPU. Native stacks of two stalled editors (taken by walking the threads of the live process; no debugger is installed) showed the main thread blocked in a cross-thread `SendMessage` under Unity's own window procedure (`uxtheme`), with every other thread idle. The editor has two top-level windows, the main one and a floating Game view, and `capture-batch.ps1` raised "the" window every three seconds by comparing `MainWindowHandle` with the foreground window. When the other Unity window was in front the comparison failed, so it pressed Alt and called `SwitchToThisWindow` while Unity already held the foreground, during Unity's own activation at Play entry.

Measured on 2026-10-20, one target per fresh editor: 3 of 5 launches stalled on the old script; 7 of 9 still stalled with the AI Assistant bridge held off (so the bridge was not the cause; R22 had already seen stalls with the package removed); 0 of 6 stalled with `-NoFocus`; 0 of 20 stalled with the fix, focus on, the PNGs showing their target screens.

The fix, in `CaptureFocus.Raise` (`capture-batch.ps1`) and `NightlyFocus.Raise` (`nightly.ps1`): any window of the editor's own process in front counts as raised, and no raise at all happens between a `play entry requested` line and the next heartbeat (bounded by the outer watchdog's window, so a stuck entry with the watchdog off still gets raises again). The editor is still raised when another application is in front, because a backgrounded Game view photographs stale frames.

Capture sessions also hold the Unity AI Assistant MCP bridge off (`Tools/mcp-bridge-pref.ps1`). It is not the stall cause, but it is not needed in a capture editor either. The package honours no launch argument or environment variable outside batch mode, so the script flips `bridgeEnabled` in the EditorPrefs value `Unity.AI.MCP.ProjectSettings.v2` before launch and puts the owner's setting back in a `finally`. A session killed hard leaves a backup that the next capture session restores first. It leaves the bridge alone when another Unity editor is running (the setting is machine-wide) or with `EMBERFALL_CAPTURE_KEEP_MCP=1`. `EMBERFALL_CAPTURE_EXTRA_ARGS` appends to the editor command line, for tests such as `-force-d3d12`.

## Reading a hung log

Look at the last lines of the editor log and match them to a row. The lines are all printed by `PlayModeScreenshot` unless noted.

| what the log shows | meaning |
|---|---|
| ends at `play entry requested`, nothing from a new domain (`loaded, build marker`), no `entered play mode` | the editor was stuck leaving edit mode or reloading the domain. If the update loop is dead nothing in the editor can act: the outer watchdog kills it at 150 s |
| `entered play mode`, then `heartbeat, run active ... playing False` and no `play heartbeat` | stuck entering Play (`isPlaying` never became true). The in-editor watchdog recovers it at 90 s |
| no `heartbeat, run active` line at all after the entry | the editor update loop is dead |
| `play heartbeat`, then `repaint call start` with no `repaint call returned` | `ForceGameViewRepaint` blocked (the Game view was mid-recreation). Fix is to call it once or on a delay, not every tick |
| `play heartbeat`, `repaint call returned`, but no `[ok]` line | Pump is returning early (check the run's `ActiveKey` and target) |
| `play stats loop is ticking` (from `TelemetryService`) absent while Pump is fine | the player loop never ran a frame |
| `play stats loop is ticking` present, no `play heartbeat` | editor loop dead, player loop alive |
| `watchdog RECOVER`, then nothing for 120 s | `ExitPlaymode` did not get the editor out of Play; the outer watchdog kills it |
| `watchdog RECOVER`, `re-entering`, a second `play entry requested`, then `FAILED <target> after a missed heartbeat on two play entries` | the target is genuinely stuck, not a one-off. Retry it alone, and keep the log |
| `FORCE-MISS hook` lines | the test hook was on. A lost entry is expected and not a finding |

The `watchdog RECOVER` line carries the state, so the first four rows can be read from it directly.

## Not in scope

The nightly (`Tools/nightly.ps1`) already runs every target in one session. It gets the in-editor watchdog for free because that lives in the editor code; its own stall and ceiling nets are unchanged.
