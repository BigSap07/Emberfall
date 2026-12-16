#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Emberfall.Battle;
using Emberfall.Game;
using Emberfall.Game.Telemetry;
using Emberfall.UI;
using Emberfall.UI.Screens;
using Emberfall.UI.Summon;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Session;
using Emberfall.Core.Progression;
using Emberfall.Core.Cloud;
using Emberfall.Core.Screens;
using Emberfall.Game.Ads;
using Emberfall.Game.Cloud;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// Drives a real Play mode session to a specific screen and captures a screenshot - for a
    /// verification pass that wants more than a compile check and a DevHarness run, run
    /// unattended rather than requiring someone to click through by hand.
    ///
    /// Two ways to trigger it, because it has been run both ways: from the command line against a
    /// closed editor (-executeMethod Emberfall.EditorTools.PlayModeScreenshot.CaptureEvents), and
    /// via its keyboard shortcut against an already-open, already-loaded live session (Ctrl+Shift+E
    /// for Events, Ctrl+Shift+R for Recital) - the second exists specifically because entering Play
    /// Mode requires the target window to actually be focused for input to reach it, and an
    /// external process cannot focus a window it did not create; something that CAN already reach
    /// the focused window (an OS-level key send) still can.
    ///
    /// Writes to Tools/Screenshots/*.png and logs its own progress to the console, then exits Play
    /// mode on its own.
    ///
    /// State lives in SessionState rather than an ordinary static field, and deliberately so:
    /// entering Play Mode triggers a domain reload by default (Edit > Project Settings > Editor >
    /// Enter Play Mode Options), which wipes every plain static field AND unsubscribes any
    /// EditorApplication.update delegate registered before the reload - exactly the subscription
    /// this automation depends on to keep running once Play actually begins. First version of this
    /// tool learned that the hard way: it hung forever in Play Mode with nothing driving it further,
    /// because CaptureEvents subscribed Pump and then the very next thing it did - entering Play
    /// Mode - erased that subscription. [InitializeOnLoad] re-subscribes on every domain load,
    /// including the one Play Mode itself triggers; SessionState is what lets the frame counter,
    /// which target is running, and "have I populated yet" survive that reload instead of silently
    /// resetting.
    /// </summary>
    [InitializeOnLoad]
    public static partial class PlayModeScreenshot
    {
        private const string ActiveKey = "PlayModeScreenshot.Active";
        private const string TargetKey = "PlayModeScreenshot.Target";
        private const string FrameKey = "PlayModeScreenshot.Frame";
        private const string StageKey = "PlayModeScreenshot.Stage";
        private const string LastShotKey = "PlayModeScreenshot.LastShot";
        private const string BattleArmKey = "PlayModeScreenshot.BattleArm";
        private const string WidthKey = "PlayModeScreenshot.Width";
        private const string HeightKey = "PlayModeScreenshot.Height";
        private const string SuffixKey = "PlayModeScreenshot.Suffix";
        private const string VerifiedKey = "PlayModeScreenshot.Verified";
        /// <summary>The campaign stage a Battle target fights instead of Session.NextStage, or
        /// empty for NextStage. StageKey is the schedule's slot index, not this.</summary>
        private const string BattleStageKey = "PlayModeScreenshot.BattleStage";
        /// <summary>Screen:BattleMoment only: the text after the stage id, "kind[.aspect][.off]".</summary>
        private const string MomentKey = "PlayModeScreenshot.Moment";
        private const string FiveLineKey = "PlayModeScreenshot.FiveLine";
        /// <summary>Screen:BattleMoment only: 0 waits for the round, 1 for the moment, 2 settles.</summary>
        private const string MomentStageKey = "PlayModeScreenshot.MomentStage";
        /// <summary>Screen:BattleMoment only: the GAME frame (Time.frameCount) the moment arrived on,
        /// then the one the clock was frozen on. The editor's update runs more often than the game's
        /// frames when the editor is not in front, so the settle is counted in game frames.</summary>
        private const string MomentFrameKey = "PlayModeScreenshot.MomentFrame";
        /// <summary>Screen:BattleMoment only: how many game frames this moment settles for.</summary>
        private const string MomentSettleKey = "PlayModeScreenshot.MomentSettle";
        /// <summary>Set once an onboarding target that waits on a screen (a battle's first round, a
        /// wave result's paint) has seen it ready, so the shot is timed from then.</summary>
        private const string OnboardReadyKey = "PlayModeScreenshot.OnboardReady";

        /// <summary>
        /// The daily loop's switch for this run: 0 leaves it as the build has it, 1 forces it ON for
        /// the daily orders and the hub-with-entry targets, 2 forces it OFF for the hub-without-entry
        /// target. It survives the domain reload that entering Play mode triggers, which resets the
        /// switch to the build's default, so the static constructor below re-applies it before the
        /// game boots and the router decides whether to build the Orders page. LoopWasKey is what
        /// the switch was before the run, put back by Stop.
        /// </summary>
        private const string LoopForceKey = "PlayModeScreenshot.DailyLoopForce";
        private const string LoopWasKey = "PlayModeScreenshot.DailyLoopWas";

        /// <summary>The sinks' switch for this run, the daily loop's pair over again: 1 forces
        /// SinksSwitch ON for the sink targets, 0 leaves it as the build has it. SinksWasKey is what
        /// it was before the run, put back by Stop.</summary>
        private const string SinksForceKey = "PlayModeScreenshot.SinksForce";
        private const string SinksWasKey = "PlayModeScreenshot.SinksWas";

        /// <summary>The UI kit's switch for this run (R20): a target named with +kit forces UiKitSwitch ON
        /// for the capture only, +plain forces it OFF (the before shot and the rollback proof), 0 leaves
        /// it as the build has it (ON unless EMBERFALL_UIKIT_OFF, R26). The switch is a static, so the domain reload Play mode triggers resets
        /// it and the static constructor re-applies it before the game boots; KitWasKey is what it was
        /// before the run, put back by Stop.</summary>
        private const string FormationForceKey = "PlayModeScreenshot.FormationForce";
        private const string HeroesForceKey = "PlayModeScreenshot.HeroesForce";
        private const string HeroDetailForceKey = "PlayModeScreenshot.HeroDetailForce";
        private const string OrdersForceKey = "PlayModeScreenshot.OrdersForce";
        private const string StoreA2ForceKey = "PlayModeScreenshot.StoreA2Force";
        private const string EventsA2ForceKey = "PlayModeScreenshot.EventsA2Force";
        private const string TalentsA2ForceKey = "PlayModeScreenshot.TalentsA2Force";
        private const string SocialForceKey = "PlayModeScreenshot.SocialForce";
        private const string BagA2ForceKey = "PlayModeScreenshot.BagA2Force";
        private const string SummonA2ForceKey = "PlayModeScreenshot.SummonA2Force";
        private const string CampaignA2ForceKey = "PlayModeScreenshot.CampaignA2Force";
        private const string FusionCeremonyForceKey = "PlayModeScreenshot.FusionCeremonyForce";
        private const string AscensionCeremonyForceKey = "PlayModeScreenshot.AscensionCeremonyForce";
        private const string F2SubjectKey = "PlayModeScreenshot.F2Subject";
        private const string IconsForceKey = "PlayModeScreenshot.IconsForce";
        private const string HeroIdleForceKey = "PlayModeScreenshot.HeroIdleForce";
        private const string R82ForceKey = "PlayModeScreenshot.R82Force";
        private const string FirstRunForceKey = "PlayModeScreenshot.FirstRunForce";
        private const string MemoryForceKey = "PlayModeScreenshot.MemoryForce";
        private const string LabyrinthForceKey = "PlayModeScreenshot.LabyrinthForce";
        private const string PassPageKey = "PlayModeScreenshot.PassPage";
        private const string KitForceKey ="PlayModeScreenshot.UiKitForce";
        private const string KitWasKey = "PlayModeScreenshot.UiKitWas";

        /// <summary>
        /// Every run of this tool is on a scratch identity with the cloud held off, unconditionally:
        /// Begin swaps to it (unless a tool above, ScratchCaptures, already did) and enters Play
        /// mode through EditorCaptureGuard, which arms the forced-offline switch. The real save is
        /// not written and the real account is not signed in to, whatever files the worktree holds.
        /// </summary>
        private const string ScratchProduct = "Emberfall Screenshots";

        /// <summary>
        /// Poll target for an external, file-based trigger: an already-open Editor session cannot
        /// be reached by -executeMethod (that only works launching a fresh process), and this
        /// project's keyboard-shortcut binding did not fire reliably when sent via SendKeys against
        /// the live window. A file is the one signal that reaches already-running code with no UI
        /// interaction needed at all - Pump is already subscribed and already ticking, so it only
        /// has to notice the file exists. Delete-after-reading so one drop triggers exactly one run.
        /// </summary>
        private const string TriggerPath = "Tools/Screenshots/.trigger";

        /// <summary>
        /// Bump this string on every real edit to this file and log it unconditionally on load
        /// (below) - the only reliable way found to confirm a fix actually finished compiling and
        /// domain-reloading into an already-open live session BEFORE trusting a trigger file drop
        /// to use it. A trigger file sitting on disk while a background compile is still running
        /// gets consumed by the OLD assembly, which keeps ticking Pump/PollTriggerFile for the
        /// entire multi-second compile window - Unity does not pause the Update loop just because
        /// a recompile is in flight, it swaps assemblies only once the domain reload after it
        /// completes. Placing a trigger without first confirming this marker is exactly what
        /// produced two more wasted runs against stale code on this feature's own verification pass.
        /// </summary>
        private const string BuildMarker = "FIXV25-uikit-targets";

        // THE WATCHDOG's state (CaptureWatchdog decides, this class acts). All of it lives in
        // SessionState because the domain reload that entering or leaving Play triggers wipes statics.
        // A "stamp" is EditorApplication.timeSinceStartup, which keeps counting across a reload.
        private const string RequestedKey = "PlayModeScreenshot.Requested";
        private const string WdEnabledKey = "PlayModeScreenshot.WdEnabled";
        private const string WdAttemptKey = "PlayModeScreenshot.WdAttempt";
        private const string WdEntryAtKey = "PlayModeScreenshot.WdEntryAt";
        private const string WdBeatKey = "PlayModeScreenshot.WdBeat";
        private const string WdForceKey = "PlayModeScreenshot.WdForce";
        private const string WdRecoveringKey = "PlayModeScreenshot.WdRecovering";
        private const string WdEditSinceKey = "PlayModeScreenshot.WdEditSince";

        /// <summary>The attempt number the next Begin starts at (1 when unset). ScratchCaptures sets
        /// it to 2 for the first target of a relaunched batch; Begin reads it and puts it back.</summary>
        public const string NextAttemptKey = "PlayModeScreenshot.NextAttempt";

        /// <summary>Set to the target when the watchdog marks it FAILED, so ScratchCaptures can say
        /// it is moving on. ScratchCaptures clears it.</summary>
        public const string FailedKey = "PlayModeScreenshot.FailedTarget";

        static PlayModeScreenshot()
        {
            Debug.Log("PlayModeScreenshot: loaded, build marker " + BuildMarker);
            ApplyLoopForce();
            ApplySinksForce();
            ApplyKitForce();
            ApplyFormationForce();
            ApplyHeroesForce();
            ApplyHeroDetailForce();
            ApplyOrdersForce();
            ApplyFusionCeremonyForce();
            ApplyAscensionCeremonyForce();
            ApplyStoreA2Force();
            ApplyEventsA2Force();
            ApplyTalentsA2Force();
            ApplySocialForce();
            ApplyBagA2Force();
            ApplySummonA2Force();
            ApplyCampaignA2Force();
            ApplyIconsForce();
            ApplyHeroIdleForce();
            ApplyR82Force();
            ApplyFirstRunForce();
            ApplyMemoryForce();
            ApplyLabyrinthForce();
            EditorApplication.update += Pump;
            EditorApplication.update += PollTriggerFile;
            EditorApplication.update += WatchdogTick;
            // Log-only quit instrumentation (see LogQuit): never blocks a quit.
            EditorApplication.wantsToQuit += delegate { LogQuit("wantsToQuit"); return true; };
            EditorApplication.quitting += delegate { LogQuit("quitting"); };
            // An interrupted capture must not leave the consent prompt switched on for a manual
            // editor Play: the key is cleared whenever Play mode ends, whoever ended it.
            EditorApplication.playModeStateChanged += delegate (PlayModeStateChange change)
            {
                if (change == PlayModeStateChange.ExitingPlayMode || change == PlayModeStateChange.EnteredEditMode)
                    SessionState.SetBool(TelemetryService.PromptInEditorKey, false);
                if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
                    Debug.Log("PlayModeScreenshot: entered play mode, " + SecondsSinceEntry().ToString("F1")
                              + " s after the entry request");
            };
        }

        /// <summary>Applies the run's daily-loop switch. Called on every domain load and again from
        /// Begin, because with domain reload off the static constructor does not run again.</summary>
        private static void ApplyLoopForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(LoopForceKey, 0);
            if (force == 1) DailyLoopSwitch.Enabled = true;
            else if (force == 2) DailyLoopSwitch.Enabled = false;
        }

        /// <summary>Applies the run's UI kit switch, the way ApplyLoopForce applies the daily loop's.
        /// Forgets the kit's cached sprites so a flip inside one editor session is read by the next build.</summary>
        private static void ApplyKitForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(KitForceKey, 0);
            if (force == 0) return;
            UiKitSwitch.Enabled = force == 1;
            UiKit.Forget();
        }

        /// <summary>R55: applies the Formation A2 switch for the run (1 on, 2 off), as ApplyKitForce does the kit's.
        /// Only the six Formation state targets set it; every other target leaves the switch alone.</summary>
        private static void ApplyFormationForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(FormationForceKey, 0);
            if (force != 0) FormationA2Switch.Enabled = force == 1;
        }

        /// <summary>R57: the same for the Heroes A2 switch (1 on, 2 off), set only by the six Heroes state targets.</summary>
        private static void ApplyHeroesForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(HeroesForceKey, 0);
            if (force != 0) HeroesA2Switch.Enabled = force == 1;
        }

        /// <summary>R58: the same for the Hero Detail A2 switch (1 on, 2 off), set only by the R58 state targets.</summary>
        private static void ApplyHeroDetailForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(HeroDetailForceKey, 0);
            if (force != 0) HeroDetailA2Switch.Enabled = force == 1;
        }

        /// <summary>R59: the same for the Orders A2 switch (1 on, 2 off), set only by the R59 state targets.</summary>
        private static void ApplyOrdersForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(OrdersForceKey, 0);
            if (force != 0) OrdersA2Switch.Enabled = force == 1;
        }

        /// <summary>F1: the same for the fusion ceremony switch (1 on, 2 off), set only by the F1 ceremony targets.</summary>
        private static void ApplyFusionCeremonyForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(FusionCeremonyForceKey, 0);
            if (force != 0) FusionCeremonySwitch.Enabled = force == 1;
        }

        /// <summary>F2: the same for the ascension ceremony switch (1 on, 2 off), set only by the F2 ceremony targets.</summary>
        private static void ApplyAscensionCeremonyForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(AscensionCeremonyForceKey, 0);
            if (force != 0) AscensionCeremonySwitch.Enabled = force == 1;
        }

        /// <summary>R61: the same for the Events A2 switch (1 on, 2 off), set only by the R61 state targets.</summary>
        private static void ApplyEventsA2Force()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(EventsA2ForceKey, 0);
            if (force != 0) EventsA2Switch.Enabled = force == 1;
        }

        /// <summary>R62: the same for the Talents A2 switch (1 on, 2 off), set only by the R62 state targets.</summary>
        private static void ApplyTalentsA2Force()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(TalentsA2ForceKey, 0);
            if (force != 0) TalentsA2Switch.Enabled = force == 1;
        }

        /// <summary>R63: the same for the Friends and Guild switches (1 the shipped state, 2 both off), set only by the R63 state targets.
        /// Both are read when the Hub is built, so the force is applied before play starts.</summary>
        private static void ApplySocialForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(SocialForceKey, 0);
            if (force == 0) return;
            SocialSwitch.HideOffline = force == 1 && SocialSwitch.HideOfflineShippedDefault;
            SocialSwitch.A2Enabled = force == 1 && SocialSwitch.A2ShippedDefault;
        }

        /// <summary>R64: the same for the Bag A2 switch (1 on, 2 off), set only by the R64 state targets. Read when the Bag is built.</summary>
        private static void ApplyBagA2Force()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(BagA2ForceKey, 0);
            if (force != 0) BagA2Switch.Enabled = force == 1;
        }

        /// <summary>N1: the same for the Summon A2 switch (1 on, 2 off), set only by the N1 Summon targets. Read when the Rift is built.</summary>
        private static void ApplySummonA2Force()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(SummonA2ForceKey, 0);
            if (force != 0) SummonA2Switch.Enabled = force == 1;
        }

        /// <summary>N1: the same for the Campaign A2 switch (1 on, 2 off), set only by the N1 Campaign targets. Read when the Campaign is built.</summary>
        private static void ApplyCampaignA2Force()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(CampaignA2ForceKey, 0);
            if (force != 0) CampaignA2Switch.Enabled = force == 1;
        }

        /// <summary>R60: the same for the Store A2 switch (1 on, 2 off), set only by the R60 state targets.</summary>
        private static void ApplyStoreA2Force()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(StoreA2ForceKey, 0);
            if (force != 0) StoreA2Switch.Enabled = force == 1;
        }

        /// <summary>R67: the painted icons switch for the run (2 off). Set only by a target named with +oldicons, which is the
        /// BEFORE shot of the icon pass and the rollback proof (the A2 screen with its old code drawn glyphs).</summary>
        private static void ApplyIconsForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(IconsForceKey, 0);
            if (force != 0) IconsPaintedSwitch.Enabled = force == 1;
        }

        /// <summary>R71: the hero idle switch for the run (2 off). Set only by a target named with +staticportrait, which is the
        /// rollback proof (the Hero Detail tile with the still portrait it had before R71).</summary>
        private static void ApplyHeroIdleForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(HeroIdleForceKey, 0);
            if (force == 1 || force == 2) HeroIdleSwitch.Enabled = force == 1;
            if (force == 3) HeroIdleSwitch.Fit = false; // R73: +nofit, the R71 tile (cell sized from the foot line, no ground)
            if (force == 4) HeroIdleSwitch.Backdrop = false; // R76: +nobg, the R73 tile on the flat aspect colour
            if (force == 5) IconsPaintedSwitch.NewMarks = false; // R76: +nomarks, the code drawn seat plus, skin and starter glyphs and Marksman arrow
        }

        /// <summary>R82: the text switch for the run (2 off). Set only by a target named with +r82off, the Legacy twin of the R82
        /// text pass: the same screen on the same tree with R82TextSwitch forced off.</summary>
        private static void ApplyR82Force()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(R82ForceKey, 0);
            if (force != 0) R82TextSwitch.Enabled = force == 1;
        }

        /// <summary>R83: the first run polish switch for the run (2 off). Set only by a target named with +froff, the Legacy
        /// twin of the first run pass: the same screen on the same tree with FirstRunPolishSwitch forced off.</summary>
        private static void ApplyFirstRunForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(FirstRunForceKey, 0);
            if (force != 0) FirstRunPolishSwitch.Enabled = force == 1;
        }

        /// <summary>R84: the memory trim switch for the run (2 off). Set only by a target named with +memoff, the Legacy twin of
        /// the memory pass: the same screen on the same tree with MemoryTrimSwitch forced off.</summary>
        private static void ApplyMemoryForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(MemoryForceKey, 0);
            if (force != 0) MemoryTrimSwitch.Enabled = force == 1;
        }

        // PG4: the Labyrinth's two states. Both targets force LabyrinthSwitch ON for their run.
        private static bool IsLabyrinthTarget(string target)
        {
            return target == "Screen:RecitalBand" || target == "Screen:RecitalSecondLine";
        }

        private static void ApplyLabyrinthForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (SessionState.GetInt(LabyrinthForceKey, 0) != 0) LabyrinthSwitch.Enabled = true;
        }

        /// <summary>
        /// Ten heroes on the scratch identity. RecitalBand stands on depth 14 (a band with its drawn condition);
        /// RecitalSecondLine stands on the depth 40 Guardian with the fielded five recorded as having fought the
        /// band, so the page shows who is barred and why the line is refused.
        /// </summary>
        private static void SeedLabyrinth(GameApp app, string name)
        {
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: refusing to seed the Labyrinth on a real identity.");
                return;
            }
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            string[] second = { "celen_the_open_hand", "vanno_the_detour_king", "rhys_the_fence_walker",
                                "mika_the_salvage_pilot", "halwen_the_reserve_keeper" };
            string[] first = { "branik_the_siege_mason", "demos_the_debt_collector", "kest_the_bridgebreaker",
                               "tavia_the_signal_huntress", "aster_the_glassblower" };
            FieldLine(session, second);
            FieldLine(session, first);

            bool guardian = name == "RecitalSecondLine";
            int floor = guardian ? 40 : 14;
            profile.RecitalHighestFloor = floor - 1;
            profile.RecitalCurrentFloor = floor;
            profile.RecitalEchoesBanked = session.Content.Balance.RecitalEchoesMax;
            profile.RecitalEchoesClockUnix = TimeUtil.NowUnix();
            profile.LabyrinthBand = 0;
            profile.LabyrinthConditionId = "";
            profile.LabyrinthFought.Clear();
            if (guardian)
            {
                FloorConditionDef drawn = session.LabyrinthConditionFor(floor);
                profile.LabyrinthBand = 3;
                profile.LabyrinthConditionId = drawn == null ? "" : drawn.Id;
                profile.LabyrinthFought.AddRange(first);
            }
            app.RefreshHud();
        }

        private static void PollTriggerFile()
        {
            if (SessionState.GetBool(ActiveKey, false)) return; // a run is already in progress
            string path = Path.Combine(Application.dataPath, "../" + TriggerPath);
            if (!File.Exists(path)) return;
            string requestedTarget = File.ReadAllText(path).Trim();
            File.Delete(path);
            Debug.Log("PlayModeScreenshot: trigger file found (build marker FIXV2), starting target '" + requestedTarget + "'.");
            Begin(string.IsNullOrEmpty(requestedTarget) ? "Events" : requestedTarget);
        }

        [MenuItem("Emberfall/Debug/Capture Events Screenshot %#e")]
        public static void CaptureEvents()
        {
            Begin("Events");
        }

        [MenuItem("Emberfall/Debug/Capture Recital Screenshot %#r")]
        public static void CaptureRecital()
        {
            Begin("Recital");
        }

        [MenuItem("Emberfall/Debug/Capture Proving Screenshot %#p")]
        public static void CaptureProving()
        {
            Begin("Proving");
        }
        // ------------------------------------------------------------------ generic screen targets
        // Thirteen screens, one code path. Most of these are a plain "show this screen and
        // photograph it" capture, which is all they need - unlike Events and Recital above, which
        // have to seed state first, and unlike Battle and Hero detail, which have to be handed a
        // stage and a hero respectively before either will build anything.
        //
        // Added as menu items rather than only as trigger-file targets because the trigger route
        // depends on this process winning OS focus for Unity, which it has repeatedly failed to do
        // from a non-interactive shell. A menu item needs no focus fight: a human clicks it.

        // ------------------------------------------------------------------ onboarding targets
        // DESIGN-ONBOARDING.md's verification: six frames of the first session, each on a NEW
        // player - the scratch save is deleted and the first run is NOT suppressed for these, so
        // the game boots exactly as an install does. Every other target keeps the suppression and
        // the gate bypass (FeatureGates.CaptureBypass), so they photograph their screens as before.

        [MenuItem("Emberfall/Capture/Onboarding/Wake", false, 90)]
        public static void CaptureOnboardWake() { Begin("Screen:OnboardWake"); }

        [MenuItem("Emberfall/Capture/Onboarding/Cinder recall", false, 91)]
        public static void CaptureOnboardRecall() { Begin("Screen:OnboardRecall"); }

        [MenuItem("Emberfall/Capture/Onboarding/Recall result", false, 92)]
        public static void CaptureOnboardRecallResult() { Begin("Screen:OnboardRecallResult"); }

        [MenuItem("Emberfall/Capture/Onboarding/Forced-arrow step", false, 93)]
        public static void CaptureOnboardArrow() { Begin("Screen:OnboardArrow"); }

        [MenuItem("Emberfall/Capture/Onboarding/Hub with locked features", false, 94)]
        public static void CaptureOnboardLocks() { Begin("Screen:OnboardLocks"); }

        [MenuItem("Emberfall/Capture/Onboarding/First-time tip", false, 95)]
        public static void CaptureOnboardTip() { Begin("Screen:OnboardTip"); }

        // The first session in order, one target per moment, for DESIGN-ONBOARDING.md's walk-through:
        // wake and recall above, then the prologue, the six guided steps and the locked Hub. Each
        // sets its player up through Onboarding's own calls and the game's own stage resolution, and
        // each refuses a profile that is not a new one.

        [MenuItem("Emberfall/Capture/Onboarding/Prologue battle", false, 96)]
        public static void CaptureOnboardPrologue() { Begin("Screen:OnboardPrologue"); }

        [MenuItem("Emberfall/Capture/Onboarding/Step 1 team (formation)", false, 97)]
        public static void CaptureOnboardTeam() { Begin("Screen:OnboardTeam"); }

        [MenuItem("Emberfall/Capture/Onboarding/Step 2 campaign (enter battle)", false, 98)]
        public static void CaptureOnboardCampaign() { Begin("Screen:OnboardCampaign"); }

        [MenuItem("Emberfall/Capture/Onboarding/Step 2 stage 1-1 (battle)", false, 99)]
        public static void CaptureOnboardStage1() { Begin("Screen:OnboardStage1"); }

        [MenuItem("Emberfall/Capture/Onboarding/Step 3 wave result", false, 100)]
        public static void CaptureOnboardWaveResult() { Begin("Screen:OnboardWaveResult"); }

        [MenuItem("Emberfall/Capture/Onboarding/Step 4 stage 1-2 (battle)", false, 101)]
        public static void CaptureOnboardStage2() { Begin("Screen:OnboardStage2"); }

        [MenuItem("Emberfall/Capture/Onboarding/Step 5 level up", false, 102)]
        public static void CaptureOnboardLevelUp() { Begin("Screen:OnboardLevelUp"); }

        [MenuItem("Emberfall/Capture/Onboarding/Step 6 idle rewards", false, 103)]
        public static void CaptureOnboardIdle() { Begin("Screen:OnboardIdle"); }

        // The play stats (Docs/DESIGN-TELEMETRY.md). The consent prompt is held off in the editor so
        // every target above shows exactly what it always showed; only the first two let it up. All
        // four run on a scratch identity with no answer on file, and refuse with [FAIL] if they do
        // not start there.

        [MenuItem("Emberfall/Capture/Telemetry/Consent prompt (over the Recall boundary)", false, 104)]
        public static void CaptureOnboardConsent() { Begin("Screen:OnboardConsent"); }

        [MenuItem("Emberfall/Capture/Telemetry/Consent answered No (then the Recall card)", false, 105)]
        public static void CaptureOnboardConsentAnswered() { Begin("Screen:OnboardConsentAnswered"); }

        [MenuItem("Emberfall/Capture/Telemetry/Settings, stats on", false, 106)]
        public static void CaptureSettingsStatsOn() { Begin("Screen:SettingsStatsOn"); }

        [MenuItem("Emberfall/Capture/Telemetry/Settings, stats off", false, 107)]
        public static void CaptureSettingsStatsOff() { Begin("Screen:SettingsStatsOff"); }

        [MenuItem("Emberfall/Capture/Hub (MainMenu)", false, 60)]
        public static void CaptureHubScreen() { Begin("Screen:MainMenu"); }

        // THE DAILY LOOP (DESIGN-DAILY-LOOP.md). Each of these forces DailyLoopSwitch ON for its run,
        // seeds the state through DailyLoop's own calls, and photographs the Orders page or the Hub.
        // HubLoopOff forces it OFF and photographs the Hub the way a build without the loop draws it.
        [MenuItem("Emberfall/Capture/Daily loop/Orders, fresh", false, 90)]
        public static void CaptureOrders() { Begin("Screen:Orders"); }

        [MenuItem("Emberfall/Capture/Daily loop/Orders, half done", false, 91)]
        public static void CaptureOrdersHalf() { Begin("Screen:OrdersHalf"); }

        [MenuItem("Emberfall/Capture/Daily loop/Orders, all claimed with the chest", false, 92)]
        public static void CaptureOrdersClaimed() { Begin("Screen:OrdersClaimed"); }

        [MenuItem("Emberfall/Capture/Daily loop/Calendar, day 1", false, 93)]
        public static void CaptureOrdersCalendar1() { Begin("Screen:OrdersCalendar1"); }

        [MenuItem("Emberfall/Capture/Daily loop/Calendar, day 4", false, 94)]
        public static void CaptureOrdersCalendar4() { Begin("Screen:OrdersCalendar4"); }

        [MenuItem("Emberfall/Capture/Daily loop/Hub with the entry", false, 95)]
        public static void CaptureHubLoopOn() { Begin("Screen:HubLoopOn"); }

        [MenuItem("Emberfall/Capture/Daily loop/Hub with the loop off", false, 96)]
        public static void CaptureHubLoopOff() { Begin("Screen:HubLoopOff"); }

        // THE SINKS (DESIGN-SINKS.md). Each forces SinksSwitch ON for its run and seeds the scratch
        // profile through SinkShop.Buy. Screen:Proving and Screen:Recital at the default switch are the
        // rollback shots: the same two pages with no door.
        [MenuItem("Emberfall/Capture/Sinks/Armory", false, 100)]
        public static void CaptureArmory() { Begin("Screen:Armory"); }

        [MenuItem("Emberfall/Capture/Sinks/Armory, after buying", false, 101)]
        public static void CaptureArmoryBought() { Begin("Screen:ArmoryBought"); }

        [MenuItem("Emberfall/Capture/Sinks/Armory, sold out", false, 102)]
        public static void CaptureArmorySoldOut() { Begin("Screen:ArmorySoldOut"); }

        [MenuItem("Emberfall/Capture/Sinks/Armory, hero picker", false, 103)]
        public static void CaptureArmoryPicker() { Begin("Screen:ArmoryPicker"); }

        [MenuItem("Emberfall/Capture/Sinks/Archive", false, 104)]
        public static void CaptureArchive() { Begin("Screen:Archive"); }

        [MenuItem("Emberfall/Capture/Sinks/Archive, after buying", false, 105)]
        public static void CaptureArchiveBought() { Begin("Screen:ArchiveBought"); }

        [MenuItem("Emberfall/Capture/Sinks/Archive, sold out", false, 106)]
        public static void CaptureArchiveSoldOut() { Begin("Screen:ArchiveSoldOut"); }

        [MenuItem("Emberfall/Capture/Sinks/Archive, hero picker", false, 107)]
        public static void CaptureArchivePicker() { Begin("Screen:ArchivePicker"); }

        [MenuItem("Emberfall/Capture/Sinks/Proving with the Armory door", false, 108)]
        public static void CaptureProvingSinksOn() { Begin("Screen:ProvingSinksOn"); }

        [MenuItem("Emberfall/Capture/Sinks/Recital with the Archive door", false, 109)]
        public static void CaptureRecitalSinksOn() { Begin("Screen:RecitalSinksOn"); }

        [MenuItem("Emberfall/Capture/Sinks/Proving with the sinks off", false, 110)]
        public static void CaptureProvingSinksOff() { Begin("Screen:ProvingSinksOff"); }

        [MenuItem("Emberfall/Capture/Sinks/Recital with the sinks off", false, 111)]
        public static void CaptureRecitalSinksOff() { Begin("Screen:RecitalSinksOff"); }

        // THE R17 GOLD AND DUST SINKS (Docs/DESIGN-QUARTERMASTER.md, Docs/DESIGN-RELIC-ENDGAME.md). Both are
        // on by default, so no switch is forced; each target seeds the scratch profile through the rules.
        [MenuItem("Emberfall/Capture/R17 sinks/Quartermaster", false, 120)]
        public static void CaptureQuartermaster() { Begin("Screen:Quartermaster"); }

        [MenuItem("Emberfall/Capture/R17 sinks/Quartermaster, after two buys", false, 121)]
        public static void CaptureQuartermasterBought() { Begin("Screen:QuartermasterBought"); }

        [MenuItem("Emberfall/Capture/R17 sinks/Relic Shop with upgrades", false, 122)]
        public static void CaptureRelicShopUpgrade() { Begin("Screen:RelicShopUpgrade"); }

        [MenuItem("Emberfall/Capture/R17 sinks/Wayfarer's Road", false, 123)]
        public static void CaptureWayfarersRoad() { Begin("Screen:WayfarersRoad"); }

        [MenuItem("Emberfall/Capture/R17 sinks/Wayfarer's Road with the locked paid row", false, 124)]
        public static void CaptureWayfarersRoadPaid() { Begin("Screen:WayfarersRoadPaid"); }

        [MenuItem("Emberfall/Capture/R17 sinks/Wayfarer's Road, selector picker", false, 125)]
        public static void CaptureWayfarersRoadPicker() { Begin("Screen:WayfarersRoadPicker"); }

        [MenuItem("Emberfall/Capture/R17 sinks/Wayfarer's Road, second page", false, 126)]
        public static void CaptureWayfarersRoadPage2() { Begin("Screen:WayfarersRoadPage2"); }

        [MenuItem("Emberfall/Capture/R17 sinks/Wayfarer's Road, second page claimed", false, 127)]
        public static void CaptureWayfarersRoadPage2Claimed() { Begin("Screen:WayfarersRoadPage2Claimed"); }

        // R24 LIVE EVENTS (Docs/DESIGN-STORE.md, the events section): the Events page and the Hub's door.
        [MenuItem("Emberfall/Capture/R24 events/Events, weekly tab", false, 160)]
        public static void CaptureLiveEventsWeekly() { Begin("Screen:LiveEventsWeekly"); }

        [MenuItem("Emberfall/Capture/R24 events/Events, monthly tab", false, 161)]
        public static void CaptureLiveEventsMonthly() { Begin("Screen:LiveEventsMonthly"); }

        [MenuItem("Emberfall/Capture/R24 events/Events, Event Track bought and tiers claimed", false, 162)]
        public static void CaptureLiveEventsTrack() { Begin("Screen:LiveEventsTrack"); }

        [MenuItem("Emberfall/Capture/R24 events/Hub with the Events dot", false, 163)]
        public static void CaptureHubEvents() { Begin("Screen:HubEvents"); }

        // R19 STORE (Docs/DESIGN-STORE.md). Builder A's block: the Store's three tabs, a pick, a purchase in the
        // debug store, the coming-soon look and the Hub's door. Each seeds the scratch identity through the rules.
        [MenuItem("Emberfall/Capture/R19 store/Pass, premium locked", false, 130)]
        public static void CaptureStorePass() { Begin("Screen:StorePass"); }

        [MenuItem("Emberfall/Capture/R19 store/Pass, premium bought", false, 131)]
        public static void CaptureStorePassPremium() { Begin("Screen:StorePassPremium"); }

        [MenuItem("Emberfall/Capture/R19 store/Packs", false, 132)]
        public static void CaptureStorePacks() { Begin("Screen:StorePacks"); }

        [MenuItem("Emberfall/Capture/R19 store/Packs, Starter Pact picker", false, 133)]
        public static void CaptureStorePacksPicker() { Begin("Screen:StorePacksPicker"); }

        [MenuItem("Emberfall/Capture/R19 store/Packs, Ember Ledger running", false, 134)]
        public static void CaptureStorePacksLedger() { Begin("Screen:StorePacksLedger"); }

        [MenuItem("Emberfall/Capture/R19 store/Packs, Growth Fund bought", false, 135)]
        public static void CaptureStorePacksGrowth() { Begin("Screen:StorePacksGrowth"); }

        // R24 RELIC PACKS AND SKINS (Docs/DESIGN-STORE.md). Each target seeds the scratch identity through the rules.
        [MenuItem("Emberfall/Capture/R24 packs and skins/Store, Packs with the relic packs", false, 170)]
        public static void CaptureStoreRelicPacks() { Begin("Screen:StoreRelicPacks"); }

        [MenuItem("Emberfall/Capture/R24 packs and skins/Store, Relic of Choice picker", false, 171)]
        public static void CaptureStoreRelicPicker() { Begin("Screen:StoreRelicPicker"); }

        [MenuItem("Emberfall/Capture/R24 packs and skins/Store, Skins tab", false, 172)]
        public static void CaptureStoreSkins() { Begin("Screen:StoreSkins"); }

        [MenuItem("Emberfall/Capture/R24 packs and skins/Hero screen, Azure Kael equipped", false, 173)]
        public static void CaptureHeroSkin() { Begin("Screen:HeroSkin"); }

        [MenuItem("Emberfall/Capture/R24 packs and skins/Battle, Azure Kael in the line", false, 174)]
        public static void CaptureBattleSkin() { Begin("Screen:BattleSkin=ch1_1"); }

        [MenuItem("Emberfall/Capture/R19 store/Packs, after a purchase in the debug store", false, 136)]
        public static void CaptureStorePurchase() { Begin("Screen:StorePurchase"); }

        [MenuItem("Emberfall/Capture/R19 store/Packs, coming soon (release look)", false, 137)]
        public static void CaptureStoreComingSoon() { Begin("Screen:StoreComingSoon"); }

        [MenuItem("Emberfall/Capture/R19 store/Shops", false, 138)]
        public static void CaptureStoreShops() { Begin("Screen:StoreShops"); }

        [MenuItem("Emberfall/Capture/R19 store/Hub with the Store door", false, 139)]
        public static void CaptureHubStore() { Begin("Screen:HubStore"); }

        // R19 B: the purchase path's own target. A paid Starter Pact the debug store delivered with no pick: nothing is granted,
        // the Packs tab offers the pick, and the picker asks for the hero.
        [MenuItem("Emberfall/Capture/R19 store/Packs, a paid purchase waiting for its pick", false, 140)]
        public static void CaptureStorePickWaiting() { Begin("Screen:StorePickWaiting"); }

        // THE UI KIT (R20, behind UiKitSwitch, committed OFF). Every target below is an ordinary screen target
        // with the switch forced for the capture only: +kit ON, +plain OFF. The pair is the before and the
        // after, and the +plain shot is also the rollback proof (it must equal the target with no suffix).
        // The scratch identity and the offline guard are Begin's, as for every other target.
        // R26 POLISH (the kit is ON by default now; +plain is the rollback shot).
        [MenuItem("Emberfall/Capture/R26 polish/Hub (kit default)", false, 180)]
        public static void CaptureR26Hub() { Begin("Screen:MainMenu"); }

        [MenuItem("Emberfall/Capture/R26 polish/Hub, rollback (+plain)", false, 181)]
        public static void CaptureR26HubPlain() { Begin("Screen:MainMenu+plain"); }

        [MenuItem("Emberfall/Capture/R26 polish/Marketplace, all four open", false, 182)]
        public static void CaptureR26Marketplace() { Begin("Screen:Marketplace"); }

        [MenuItem("Emberfall/Capture/R26 polish/Marketplace, fresh profile with locks", false, 183)]
        public static void CaptureR26MarketplaceLocked() { Begin("Screen:MarketplaceLocked"); }

        [MenuItem("Emberfall/Capture/R26 polish/Hero at the level cap", false, 184)]
        public static void CaptureR26HeroCap() { Begin("Screen:HeroDetailCap"); }

        [MenuItem("Emberfall/Capture/PG3 Recollection/Hero past the level cap (RECOLLECT)", false, 184)]
        public static void CapturePG3Recollect() { Begin("Screen:HeroDetailRecollect"); }

        [MenuItem("Emberfall/Capture/R26 polish/Store packs (kit polish)", false, 185)]
        public static void CaptureR26StorePacks() { Begin("Screen:StorePacks"); }

        [MenuItem("Emberfall/Capture/R26 polish/Hero detail (kit polish)", false, 186)]
        public static void CaptureR26Hero() { Begin("Screen:HeroDetail"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hub, kit on", false, 150)]
        public static void CaptureKitMainMenuOn() { Begin("Screen:MainMenu+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hub, kit off", false, 151)]
        public static void CaptureKitMainMenuOff() { Begin("Screen:MainMenu+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hub with the Store door, kit on", false, 152)]
        public static void CaptureKitHubStoreOn() { Begin("Screen:HubStore+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hub with the Store door, kit off", false, 153)]
        public static void CaptureKitHubStoreOff() { Begin("Screen:HubStore+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Battle, kit on", false, 154)]
        public static void CaptureKitBattleOn() { Begin("Screen:Battle+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Battle, kit off", false, 155)]
        public static void CaptureKitBattleOff() { Begin("Screen:Battle+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Battle unit card, kit on", false, 156)]
        public static void CaptureKitBattleCardOn() { Begin("Screen:BattleCard+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Battle unit card, kit off", false, 157)]
        public static void CaptureKitBattleCardOff() { Begin("Screen:BattleCard+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hero detail, kit on", false, 158)]
        public static void CaptureKitHeroDetailOn() { Begin("Screen:HeroDetail+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hero detail, kit off", false, 159)]
        public static void CaptureKitHeroDetailOff() { Begin("Screen:HeroDetail+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hero ability card, kit on", false, 160)]
        public static void CaptureKitAbilityCardOn() { Begin("Screen:AbilityCard+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Hero ability card, kit off", false, 161)]
        public static void CaptureKitAbilityCardOff() { Begin("Screen:AbilityCard+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Store pass tab, kit on", false, 162)]
        public static void CaptureKitStorePassOn() { Begin("Screen:StorePass+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Store pass tab, kit off", false, 163)]
        public static void CaptureKitStorePassOff() { Begin("Screen:StorePass+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Store packs, kit on", false, 164)]
        public static void CaptureKitStorePacksOn() { Begin("Screen:StorePacks+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Store packs, kit off", false, 165)]
        public static void CaptureKitStorePacksOff() { Begin("Screen:StorePacks+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Victory (stage cleared), kit on", false, 166)]
        public static void CaptureKitWaveResultClearedOn() { Begin("Screen:WaveResultCleared+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Victory (stage cleared), kit off", false, 167)]
        public static void CaptureKitWaveResultClearedOff() { Begin("Screen:WaveResultCleared+plain"); }

        // R21: the boot splash over the Hub. +kit only means anything: with the kit off there is no splash art.
        [MenuItem("Emberfall/Capture/R21 splash, kit on", false, 172)]
        public static void CaptureKitSplashOn() { Begin("Screen:Splash+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Battle result, kit on", false, 168)]
        public static void CaptureKitResultOn() { Begin("Screen:Result+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Battle result, kit off", false, 169)]
        public static void CaptureKitResultOff() { Begin("Screen:Result+plain"); }

        [MenuItem("Emberfall/Capture/R20 kit/Summon, kit on", false, 170)]
        public static void CaptureKitSummonOn() { Begin("Screen:Summon+kit"); }

        [MenuItem("Emberfall/Capture/R20 kit/Summon, kit off", false, 171)]
        public static void CaptureKitSummonOff() { Begin("Screen:Summon+plain"); }

        [MenuItem("Emberfall/Capture/Heroes", false, 61)]
        public static void CaptureHeroes() { Begin("Screen:Heroes"); }

        [MenuItem("Emberfall/Capture/Summon", false, 62)]
        public static void CaptureSummon() { Begin("Screen:Summon"); }

        [MenuItem("Emberfall/Capture/Inventory", false, 63)]
        public static void CaptureInventory() { Begin("Screen:Inventory"); }

        [MenuItem("Emberfall/Capture/Item tile, one per tier", false, 64)]
        public static void CaptureItemTiers() { Begin("Screen:ItemTiers"); }

        [MenuItem("Emberfall/Capture/Relic Shop", false, 64)]
        public static void CaptureRelicShop() { Begin("Screen:RelicShop"); }

        [MenuItem("Emberfall/Capture/Events screen", false, 65)]
        public static void CaptureEventsScreen() { Begin("Screen:Events"); }

        [MenuItem("Emberfall/Capture/Recital screen", false, 66)]
        public static void CaptureRecitalScreen() { Begin("Screen:Recital"); }

        [MenuItem("Emberfall/Capture/Labyrinth/A band with its condition", false, 66)]
        public static void CaptureRecitalBand() { Begin("Screen:RecitalBand"); }

        [MenuItem("Emberfall/Capture/Labyrinth/A second line Guardian", false, 66)]
        public static void CaptureRecitalSecondLine() { Begin("Screen:RecitalSecondLine"); }

        [MenuItem("Emberfall/Capture/Battle (live combat)", false, 67)]
        public static void CaptureBattleScreen() { Begin("Screen:Battle"); }

        [MenuItem("Emberfall/Capture/Battle result", false, 73)]
        public static void CaptureBattleResult() { Begin("Screen:Result"); }

        // The wave result screen, one target per outcome it can show. Each seeds the scratch
        // profile through GameSession, then starts the wave through CampaignFlow.Launch, the same
        // door a tap uses. They refuse to run off a scratch identity: see SeedWaveResult.
        [MenuItem("Emberfall/Capture/Wave result (wave cleared)", false, 82)]
        public static void CaptureWaveResult() { Begin("Screen:WaveResult"); }

        // The same won wave with the player's AUTO setting on, so the countdown digit is in shot.
        [MenuItem("Emberfall/Capture/Wave result (wave cleared, AUTO on)", false, 82)]
        public static void CaptureWaveResultAuto() { Begin("Screen:WaveResultAuto"); }

        [MenuItem("Emberfall/Capture/Wave result (stage cleared)", false, 83)]
        public static void CaptureWaveResultCleared() { Begin("Screen:WaveResultCleared"); }

        [MenuItem("Emberfall/Capture/Wave result (lost)", false, 84)]
        public static void CaptureWaveResultLost() { Begin("Screen:WaveResultLost"); }

        // The Battle stats panel over the lost wave (opens on the lost battle) and over the stage
        // clear (opens on the whole wave).
        [MenuItem("Emberfall/Capture/Battle stats (lost wave)", false, 85)]
        public static void CaptureWaveStatsLost() { Begin("Screen:WaveStatsLost"); }

        [MenuItem("Emberfall/Capture/Battle stats (stage cleared)", false, 85)]
        public static void CaptureWaveStatsCleared() { Begin("Screen:WaveStatsCleared"); }

        // The same won wave as the first of the three, then WATCH pressed: one frame of the replay
        // on the battle screen, frozen while a hit effect is alive. See PumpWaveReplay.
        [MenuItem("Emberfall/Capture/Wave replay (mid-heal)", false, 86)]
        public static void CaptureWaveReplayHeal() { Begin("Screen:WaveReplayHeal"); }

        [MenuItem("Emberfall/Capture/Wave replay (mid-fight)", false, 85)]
        public static void CaptureWaveReplay() { Begin("Screen:WaveReplay"); }

        // Formation and Hero detail are the two portrait-dense screens that had no target here,
        // which is how a portrait delivery could have been called verified without either being
        // photographed. Both need a little more than Show(): the formation screen is the roster
        // laid out against the deployed line and reads correctly from a fresh profile, while the
        // detail screen is ABOUT one hero and renders nothing until it is handed one, so the
        // driver picks the first owned hero rather than leaving it on whatever the last caller
        // set. Neither fakes state - both show what a real profile at this point actually holds.
        [MenuItem("Emberfall/Capture/Formation", false, 71)]
        public static void CaptureFormationScreen() { Begin("Screen:Formation"); }

        [MenuItem("Emberfall/Capture/Hero detail", false, 72)]
        public static void CaptureHeroDetailScreen() { Begin("Screen:HeroDetail"); }

        [MenuItem("Emberfall/Capture/Talents", false, 74)]
        public static void CaptureTalentsScreen() { Begin("Screen:Talents"); }

        // Two entries for one screen, because the fusion page's two tabs are two layouts that
        // share only their header and their action bar.
        [MenuItem("Emberfall/Capture/Fusion (ascend)", false, 75)]
        public static void CaptureFusionScreen() { Begin("Screen:Fusion"); }

        [MenuItem("Emberfall/Capture/Fusion (convert)", false, 76)]
        public static void CaptureFusionConvertScreen() { Begin("Screen:FusionConvert"); }

        // The three account screens, through the same generic path. What this captures is each
        // one's OFFLINE state - the router builds them whether or not a cloud exists, and with no
        // network they render "no account service" or "offline" rather than a blank. That state is
        // worth photographing in its own right, because it is what every build with no
        // supabase.json shows and it is the one this project's offline promise is about.
        //
        // The SIGNED-IN states are not reachable from here and deliberately are not faked: they
        // need a live account, a second live account, and a friendship between them, which is
        // AccountsVerification's job and which no synthetic seeding could stand in for without
        // photographing something no server ever returned.
        [MenuItem("Emberfall/Capture/Account", false, 68)]
        public static void CaptureAccountScreen() { Begin("Screen:Account"); }

        [MenuItem("Emberfall/Capture/Friends", false, 69)]
        public static void CaptureFriendsScreen() { Begin("Screen:Friends"); }

        [MenuItem("Emberfall/Capture/Friend's team", false, 70)]
        public static void CaptureFriendTeamScreen() { Begin("Screen:FriendTeam"); }

        [MenuItem("Emberfall/Capture/ALL of the above, in sequence", false, 80)]
        public static void CaptureAllScreens() { Begin("Screen:ALL"); }

        /// <summary>
        /// What a capture from this tool is framed at by default. Pinned rather than inherited,
        /// because the logical canvas is a function of ASPECT (see GameViewSize) - an unpinned
        /// capture only proves the layout works at whatever size the Game view was last dragged
        /// to, which is the caveat Tools/capture-hub.sh already states for the Hub and which
        /// applied silently to every screen this tool photographed. 1920x1080 is ProjectSettings'
        /// own Android resolution and the reference UITheme lays out against.
        /// </summary>
        private const int CaptureWidth = 1920;
        private const int CaptureHeight = 1080;

        /// <summary>
        /// The OTHER aspect every screen has to be photographed at, and the reason this tool
        /// takes a size at all now.
        ///
        /// 16:9 is the editor's shape and 20:9 is the phone's, and the canvas scaler blends the
        /// two - so a 20:9 device gets a logical canvas about 2147x966, which is 114 units
        /// SHORTER than the 1920x1080 an editor capture proves. DESIGN-EMBERFORGE records three
        /// sections of the component gallery that overflowed their panels at 20:9 and nowhere
        /// else. A screen photographed at one aspect is a screen that has been half checked.
        /// </summary>
        private const int WideWidth = 2400;
        private const int WideHeight = 1080;

        [MenuItem("Emberfall/Capture/ALL of the above, at 20:9", false, 81)]
        public static void CaptureAllScreensWide() { Begin("Screen:ALL@" + WideWidth + "x" + WideHeight); }

        /// <summary>
        /// Starts a run. The target may carry its own frame size and its own file suffix:
        ///
        ///     Screen:Summon                  1920x1080, writes screen_Summon.png
        ///     Screen:Summon@2400x1080        2400x1080, writes screen_Summon@2400x1080.png
        ///     Screen:Battle=ch2_6            fights stage ch2_6, writes screen_Battle=ch2_6.png
        ///
        /// The stage exists because Battle otherwise fights Session.NextStage, which is wherever
        /// the scratch profile happens to stand, so a capture of the art on a chosen enemy line
        /// (chapter 2's elites, a boss) had no way to ask for it. It rides in the file name for
        /// the size's reason: a shot that does not say what it fought can be filed as another.
        ///
        /// The size rides on the target rather than sitting in a second trigger file because the
        /// trigger is one file with one line in it, and an aspect that had to be set separately
        /// is an aspect that can be forgotten between the two writes - which photographs one
        /// shape and files it as the other.
        /// </summary>
        private static void Begin(string target)
        {
            Begin(target, 0);
        }

        /// <summary>attemptOverride is 0 for "read NextAttemptKey" (1 when unset); the watchdog
        /// passes 2 for its one re-entry.</summary>
        private static void Begin(string target, int attemptOverride)
        {
            string requested = target;
            int width = CaptureWidth;
            int height = CaptureHeight;
            string suffix = "";

            int at = target.LastIndexOf('@');
            if (at > 0)
            {
                string size = target.Substring(at + 1);
                target = target.Substring(0, at);
                string[] parts = size.Split('x');
                int w, h;
                if (parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h)
                    && w > 0 && h > 0)
                {
                    width = w;
                    height = h;
                    suffix = "@" + w + "x" + h;
                }
                else
                {
                    Debug.LogWarning("PlayModeScreenshot: '" + size + "' is not a WxH size, so this"
                                     + " run uses the default " + CaptureWidth + "x" + CaptureHeight
                                     + ". A capture at an unintended aspect proves nothing about"
                                     + " the one that was asked for.");
                }
            }

            string battleStage = "";
            int eq = target.IndexOf('=');
            if (eq > 0)
            {
                battleStage = target.Substring(eq + 1);
                target = target.Substring(0, eq);
                suffix = "=" + battleStage + suffix;
                // Screen:Battle=<stage>+five fights with a full five hero line on the left (the scratch
                // identity only; see the Battle block). The suffix stays in the file name so the shot says so.
                if (battleStage.EndsWith("+five")) battleStage = battleStage.Substring(0, battleStage.Length - 5);
            }
            SessionState.SetInt(FiveLineKey, requested.IndexOf("+five", StringComparison.Ordinal) >= 0 ? 1 : 0);

            // Screen:<Name>+kit forces the UI kit ON for this capture, +plain forces it OFF. It rides on
            // the target name so every existing target can be shot both ways without a new code path, and
            // it goes into the file name so the two shots sit side by side.
            // Screen:<Name>+oldicons (R67) forces the painted icons switch OFF: the A2 screen with its old code drawn glyphs.
            // Screen:<Name>+r82off (R82) forces the R82 text switch OFF: the Legacy twin of the text pass.
            // Screen:<Name>+memoff (R84) forces the memory trim switch OFF: the Legacy twin of the memory pass.
            int memoryForce = 0;
            if (target.EndsWith("+memoff")) { memoryForce = 2; target = target.Substring(0, target.Length - 7); suffix = "+memoff" + suffix; }
            int r82Force = 0;
            if (target.EndsWith("+r82off")) { r82Force = 2; target = target.Substring(0, target.Length - 7); suffix = "+r82off" + suffix; }
            // Screen:<Name>+froff (R83) forces the first run polish switch OFF: the Legacy twin of the first run pass.
            int firstRunForce = 0;
            if (target.EndsWith("+froff")) { firstRunForce = 2; target = target.Substring(0, target.Length - 6); suffix = "+froff" + suffix; }
            int iconsForce = 0;
            if (target.EndsWith("+oldicons")) { iconsForce = 2; target = target.Substring(0, target.Length - 9); suffix = "+oldicons" + suffix; }
            // Screen:<Name>+staticportrait (R71) forces the hero idle switch OFF: the Hero Detail tile with its still portrait.
            // Screen:StorePass+page3 (R72) opens the Store Pass on that page (1 to 6): the page is data for OpenStoreView, nothing else changes.
            int passPage = 0;
            for (int pg = 2; pg <= 6; pg++)
            {
                string pgSuffix = "+page" + pg;
                if (target.EndsWith(pgSuffix)) { passPage = pg; target = target.Substring(0, target.Length - pgSuffix.Length); suffix = pgSuffix + suffix; }
            }
            int heroIdleForce = 0;
            if (target.EndsWith("+staticportrait")) { heroIdleForce = 2; target = target.Substring(0, target.Length - 15); suffix = "+staticportrait" + suffix; }
            if (target.EndsWith("+nofit")) { heroIdleForce = 3; target = target.Substring(0, target.Length - 6); suffix = "+nofit" + suffix; }
            // R76: +nobg is the BEFORE shot of the idle tile backdrop, +nomarks the BEFORE shot of the four new marks.
            if (target.EndsWith("+nobg")) { heroIdleForce = 4; target = target.Substring(0, target.Length - 5); suffix = "+nobg" + suffix; }
            if (target.EndsWith("+nomarks")) { heroIdleForce = 5; target = target.Substring(0, target.Length - 8); suffix = "+nomarks" + suffix; }
            int kitForce = 0;
            if (target.EndsWith("+kit")) { kitForce = 1; target = target.Substring(0, target.Length - 4); suffix = "+kit" + suffix; }
            else if (target.EndsWith("+plain")) { kitForce = 2; target = target.Substring(0, target.Length - 6); suffix = "+plain" + suffix; }

            // Screen:BattleMoment=<stage>.<kind>[.<aspect>][.off]: a dot and not a colon, because the
            // text after the = is copied into the PNG's name and a colon cannot be in a Windows file
            // name. A stage id has no dot. The stage rides in battleStage as for Battle.
            string moment = "";
            if (target == "Screen:BattleMoment")
            {
                int dot = battleStage.IndexOf('.');
                if (dot > 0)
                {
                    moment = battleStage.Substring(dot + 1);
                    battleStage = battleStage.Substring(0, dot);
                }
            }
            SessionState.SetString(MomentKey, moment);
            SessionState.SetInt(MomentStageKey, 0);
            Juice.ForceForCapture(null);
            Feel.ForceForCapture(null);
            Time.captureFramerate = 0;

            if (!EditorScratchIdentity.Enter(ScratchProduct))
            {
                Debug.LogError("PlayModeScreenshot: could not switch to the scratch identity. "
                               + "Refusing to enter Play mode on the real one.");
                return;
            }

            // An onboarding target is a NEW player: no save on the scratch identity, no PlayerPrefs
            // mirror of one, and the first run left on. Every other target is the opposite, set
            // here too because a reused scratch identity keeps whatever the last run left.
            if (target.StartsWith(OnboardPrefix))
            {
                if (EditorScratchIdentity.IsScratch)
                {
                    string save = Path.Combine(Application.persistentDataPath, SaveService.FileName);
                    if (File.Exists(save)) File.Delete(save);
                    PlayerPrefs.DeleteAll();
                }
                EditorPrefs.SetBool(GameApp.SuppressFirstRunKey, false);
            }
            else EditorPrefs.SetBool(GameApp.SuppressFirstRunKey, true);

            // EVERY target starts with no play-stats answer on file, so the scratch device file is
            // removed (scratch only: the real one is never touched) and Screen:Settings and
            // Screen:ALL are the same picture every night. The consent prompt is allowed up for the
            // two targets that photograph it and for no other.
            bool consentTarget = target == "Screen:OnboardConsent" || target == "Screen:OnboardConsentAnswered";
            if (EditorScratchIdentity.IsScratch)
            {
                string telemetryFile = Path.Combine(Application.persistentDataPath, TelemetryService.FileName);
                if (File.Exists(telemetryFile)) File.Delete(telemetryFile);
            }
            SessionState.SetBool(TelemetryService.PromptInEditorKey, consentTarget);

            if (!GameViewSize.Apply(width, height))
            {
                Debug.LogWarning("PlayModeScreenshot: could not pin the Game view to "
                                 + width + "x" + height + "; the capture will use"
                                 + " whatever size it is currently at and its layout is unproven.");
            }
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(LoopForceKey, LoopForceFor(target));
            SessionState.SetBool(LoopWasKey, DailyLoopSwitch.Enabled);
            ApplyLoopForce();
            SessionState.SetInt(SinksForceKey, SinksForceFor(target));
            SessionState.SetBool(SinksWasKey, SinksSwitch.Enabled);
            ApplySinksForce();
            SessionState.SetInt(KitForceKey, kitForce);
            SessionState.SetBool(KitWasKey, UiKitSwitch.Enabled);
            ApplyKitForce();
            SessionState.SetInt(FormationForceKey, R55Force(target));
            ApplyFormationForce();
            SessionState.SetInt(HeroesForceKey, R57Force(target));
            ApplyHeroesForce();
            SessionState.SetInt(HeroDetailForceKey, R58Force(target));
            ApplyHeroDetailForce();
            SessionState.SetInt(OrdersForceKey, R59Force(target));
            ApplyOrdersForce();
            SessionState.SetInt(FusionCeremonyForceKey, F1Force(target));
            ApplyFusionCeremonyForce();
            SessionState.SetInt(AscensionCeremonyForceKey, F2Force(target));
            ApplyAscensionCeremonyForce();
            SessionState.SetInt(StoreA2ForceKey, R60Force(target));
            ApplyStoreA2Force();
            SessionState.SetInt(EventsA2ForceKey, R61Force(target));
            ApplyEventsA2Force();
            SessionState.SetInt(TalentsA2ForceKey, R62Force(target));
            ApplyTalentsA2Force();
            SessionState.SetInt(SocialForceKey, R63Force(target));
            ApplySocialForce();
            SessionState.SetInt(BagA2ForceKey, R64Force(target));
            ApplyBagA2Force();
            SessionState.SetInt(SummonA2ForceKey, N1SummonForce(target));
            ApplySummonA2Force();
            SessionState.SetInt(CampaignA2ForceKey, N1CampaignForce(target));
            ApplyCampaignA2Force();
            SessionState.SetInt(IconsForceKey, iconsForce);
            ApplyIconsForce();
            SessionState.SetInt(HeroIdleForceKey, heroIdleForce);
            ApplyHeroIdleForce();
            SessionState.SetInt(R82ForceKey, r82Force);
            ApplyR82Force();
            SessionState.SetInt(FirstRunForceKey, firstRunForce);
            ApplyFirstRunForce();
            SessionState.SetInt(MemoryForceKey, memoryForce);
            SessionState.SetInt(LabyrinthForceKey, IsLabyrinthTarget(target) ? 1 : 0);
            ApplyLabyrinthForce();
            ApplyMemoryForce();
            SessionState.SetInt(PassPageKey, passPage);
            SessionState.SetBool(VerifiedKey, false);
            SessionState.SetString(TargetKey, target);
            SessionState.SetInt(WidthKey, width);
            SessionState.SetInt(HeightKey, height);
            SessionState.SetString(SuffixKey, suffix);
            SessionState.SetString(BattleStageKey, battleStage);
            SessionState.SetBool(OnboardReadyKey, false);
            SessionState.SetInt(FrameKey, 0);
            SessionState.SetInt(StageKey, 0);
            // Both of these survive a domain reload, so a second run in the same editor session
            // would inherit the first run's arming frame and shoot immediately if they were left.
            SessionState.SetInt(LastShotKey, 0);
            SessionState.SetInt(BattleArmKey, 0);
            StartEntry(requested, target, attemptOverride);
            EditorCaptureGuard.EnterPlayMode();
        }

        /// <summary>Records one play entry for the watchdog and logs it. The line "play entry
        /// requested" is printed in the edit-mode domain before Play starts, so a log that ends right
        /// after it (and after Unity's backup-scene load) is a lost entry, and capture-batch.ps1 reads
        /// it as such.</summary>
        private static void StartEntry(string requested, string target, int attemptOverride)
        {
            int attempt = attemptOverride > 0 ? attemptOverride : SessionState.GetInt(NextAttemptKey, 1);
            SessionState.SetInt(NextAttemptKey, 1);
            bool enabled = CaptureWatchdog.SwitchOn(Environment.GetEnvironmentVariable(CaptureWatchdog.SwitchVariable));
            bool forced = CaptureWatchdog.ForcesMiss(
                Environment.GetEnvironmentVariable(CaptureWatchdog.ForceMissVariable), requested, target, attempt);

            SessionState.SetString(RequestedKey, requested);
            SessionState.SetBool(WdEnabledKey, enabled);
            SessionState.SetInt(WdAttemptKey, attempt);
            SessionState.SetString(WdEntryAtKey, Stamp(EditorApplication.timeSinceStartup));
            SessionState.SetBool(WdBeatKey, false);
            SessionState.SetBool(WdForceKey, forced);
            SessionState.SetBool(WdRecoveringKey, false);
            SessionState.SetString(WdEditSinceKey, "");

            if (enabled)
                Debug.Log("PlayModeScreenshot: watchdog mode ON (no heartbeat after " + CaptureWatchdog.FirstEntryLimitSeconds
                          + " s recovers; " + CaptureWatchdog.SwitchVariable + "=0 switches it off)");
            else
                Debug.LogWarning("PlayModeScreenshot: watchdog mode OFF (" + CaptureWatchdog.SwitchVariable + "=0); a lost play entry will not be recovered");
            if (forced)
                Debug.LogWarning("PlayModeScreenshot: FORCE-MISS hook active for " + requested + " (" + CaptureWatchdog.ForceMissVariable
                                 + "): this first play entry will send no heartbeat and do no work");
            Debug.Log("PlayModeScreenshot: play entry requested, target " + requested + ", attempt " + attempt
                      + ", watchdog " + (enabled ? "on" : "off"));
        }

        /// <summary>
        /// Focuses and repaints the GameView pane via EditorWindow's own API - an in-process,
        /// pure-C# operation that does not need OS-level window focus at all, unlike everything
        /// this tool tried externally (SetForegroundWindow, the Alt-key bypass, AttachThreadInput,
        /// WScript.Shell.AppActivate - all unreliable from a non-interactive shell). Found to
        /// matter after three straight runs all produced screenExists=False/battleExists=False:
        /// ScreenCapture.CaptureScreenshot captures whatever the Game view last actually rendered,
        /// and a Game view pane that never repaints (because nothing is asking it to, with the OS
        /// window unfocused) has nothing to hand back. GameView is an internal UnityEditor type,
        /// hence reflection rather than a direct reference.
        /// </summary>
        private static void ForceGameViewRepaint()
        {
            Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameViewType == null) return;
            EditorWindow window = EditorWindow.GetWindow(gameViewType, false, null, false);
            if (window == null) return;
            window.Focus();
            window.Repaint();
        }

        /// <summary>The daily-loop targets: the Orders page in its five states and the Hub with the
        /// loop on. Their names are matched whole so no other target can pick the switch up.</summary>
        private static bool IsLoopScreen(string name)
        {
            switch (name)
            {
                case "Orders":
                case "OrdersHalf":
                case "OrdersClaimed":
                case "OrdersCalendar1":
                case "OrdersCalendar4":
                case "HubLoopOn":
                    return true;
            }
            return false;
        }

        private static int LoopForceFor(string target)
        {
            if (!target.StartsWith("Screen:")) return 0;
            string name = target.Substring(7);
            if (IsLoopScreen(name) || IsStorePassScreen(name) || IsR59Target(name) || IsR60Target(name)) return 1;
            return name == "HubLoopOff" ? 2 : 0;
        }

        // A HEARTBEAT, because a run that goes quiet after Play mode starts cannot tell "the editor
        // stopped ticking" from "ticking but not playing" from "ticking, playing, and the pump
        // returning early". One line the first time the pump sees an active run in this domain, then
        // one every 600 ticks while the run is active.
        private static bool _beatSeen;
        private static int _beatTicks;

        // The first ForceGameViewRepaint of a domain is bracketed by two lines. A log with "repaint call
        // start" and no "repaint call returned" means the call blocked. Both static flags reset with the
        // domain, so each domain prints its own pair.
        private static bool _repaintLogged;
        private static bool _repaintReturned;
        private static bool _forceMissLogged;

        private static string Stamp(double seconds)
        {
            return seconds.ToString("R", CultureInfo.InvariantCulture);
        }

        private static double ReadStamp(string key, double fallback)
        {
            double value;
            if (double.TryParse(SessionState.GetString(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return value;
            return fallback;
        }

        private static double SecondsSinceEntry()
        {
            double now = EditorApplication.timeSinceStartup;
            return now - ReadStamp(WdEntryAtKey, now);
        }

        /// <summary>
        /// Says that the editor is quitting while a capture run is active, with the managed stack
        /// and the run's state. A single launch of Screen:Events once exited cleanly (code 0) right
        /// after "entered play mode", with no Pump tick and none of our own exit lines; the next time
        /// this tells the two kinds of quit apart. A quit that our code asked for (EditorApplication.Exit)
        /// shows the caller in the stack; one asked for from outside (a window close, a signal)
        /// shows engine frames only. Silent when no capture run is active, so ordinary editor use
        /// is not noisy, and it never blocks the quit.
        /// </summary>
        private static void LogQuit(string which)
        {
            bool capture = SessionState.GetBool(ActiveKey, false) || SessionState.GetBool("ScratchCaptures.Active", false);
            if (!capture) return;
            Debug.LogWarning("PlayModeScreenshot: editor QUIT (" + which + ") while a capture run is active. isPlaying " + EditorApplication.isPlaying
                             + ", PlayModeScreenshot.Active " + SessionState.GetBool(ActiveKey, false)
                             + ", ScratchCaptures.Active " + SessionState.GetBool("ScratchCaptures.Active", false)
                             + ", ScratchCaptures.Waiting " + SessionState.GetBool("ScratchCaptures.Waiting", false)
                             + ", ScratchCaptures.ExitAt " + SessionState.GetInt("ScratchCaptures.ExitAt", 0)
                             + ", target " + SessionState.GetString(RequestedKey, SessionState.GetString(TargetKey, ""))
                             + ", heartbeat seen " + SessionState.GetBool(WdBeatKey, false)
                             + ". Stack: " + Environment.StackTrace);
        }

        private static string StateLine()
        {
            return "isPlaying " + EditorApplication.isPlaying
                   + ", isPlayingOrWillChangePlaymode " + EditorApplication.isPlayingOrWillChangePlaymode
                   + ", frame " + SessionState.GetInt(FrameKey, 0)
                   + ", repaint call start printed " + _repaintLogged
                   + ", repaint call returned printed " + _repaintReturned
                   + ", GameApp present " + (GameApp.Instance != null);
        }

        /// <summary>
        /// Runs on every editor tick while a run is active. Asks CaptureWatchdog what to do and does
        /// it: Recover logs the state and exits Play (Unity removes its own backup-scene folder when
        /// Play ends normally; this never touches those files), ReEnter begins the same target again,
        /// MarkFailed gives up on the target so ScratchCaptures moves to the next one.
        /// If the editor's update loop itself is dead this never runs, which is what the batch
        /// launcher's outer watchdog is for.
        /// </summary>
        private static void WatchdogTick()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (!SessionState.GetBool(WdEnabledKey, false)) return;
            bool beat = SessionState.GetBool(WdBeatKey, false);
            if (beat) return;

            double now = EditorApplication.timeSinceStartup;
            bool recovering = SessionState.GetBool(WdRecoveringKey, false);
            double sinceEntry = now - ReadStamp(WdEntryAtKey, now);
            double inEditMode = -1.0;
            if (recovering)
            {
                // Time is counted only while the editor is out of Play, so Unity's own exit is not
                // part of the 5 s.
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.SetString(WdEditSinceKey, "");
                }
                else
                {
                    if (SessionState.GetString(WdEditSinceKey, "").Length == 0)
                        SessionState.SetString(WdEditSinceKey, Stamp(now));
                    inEditMode = now - ReadStamp(WdEditSinceKey, now);
                }
            }

            int attempt = SessionState.GetInt(WdAttemptKey, 1);
            string requested = SessionState.GetString(RequestedKey, SessionState.GetString(TargetKey, ""));
            switch (CaptureWatchdog.Decide(true, beat, attempt, recovering, sinceEntry, inEditMode))
            {
                case WatchdogAction.Recover:
                    Debug.LogWarning("PlayModeScreenshot: watchdog RECOVER " + requested + " attempt " + attempt
                                     + ": no play heartbeat " + sinceEntry.ToString("F1") + " s after the entry request. State: "
                                     + StateLine() + ". Exiting Play mode.");
                    SessionState.SetBool(WdRecoveringKey, true);
                    SessionState.SetString(WdEditSinceKey, "");
                    EditorApplication.ExitPlaymode();
                    break;

                case WatchdogAction.ReEnter:
                    Debug.Log("PlayModeScreenshot: watchdog re-entering " + requested + " as attempt " + (attempt + 1)
                              + " after " + inEditMode.ToString("F1") + " s in edit mode");
                    SessionState.SetBool(WdRecoveringKey, false);
                    Begin(requested, attempt + 1);
                    // Begin returns without starting when it cannot reach the scratch identity.
                    if (SessionState.GetInt(WdAttemptKey, 1) <= attempt) FailTarget(requested, "the re-entry could not start");
                    break;

                case WatchdogAction.MarkFailed:
                    Debug.LogWarning("PlayModeScreenshot: watchdog gives up on " + requested + " attempt " + attempt
                                     + ": no play heartbeat " + sinceEntry.ToString("F1") + " s after the entry request. State: " + StateLine());
                    FailTarget(requested, "a missed heartbeat on two play entries");
                    break;
            }
        }

        private static void FailTarget(string requested, string why)
        {
            Debug.LogError("PlayModeScreenshot: FAILED " + requested + " after " + why);
            SessionState.SetString(FailedKey, requested);
            SessionState.SetBool(WdRecoveringKey, false);
            Stop();
        }

        private static void Pump()
        {
            bool runActive = SessionState.GetBool(ActiveKey, false);
            if (runActive && (!_beatSeen || ++_beatTicks % 600 == 0))
            {
                _beatSeen = true;
                Debug.Log("PlayModeScreenshot: heartbeat, run active, playing " + EditorApplication.isPlaying
                          + ", playing or about to " + EditorApplication.isPlayingOrWillChangePlaymode
                          + ", frame " + SessionState.GetInt(FrameKey, 0) + ", GameApp " + (GameApp.Instance != null));
            }
            if (!runActive) return;
            if (!EditorApplication.isPlaying) return; // still transitioning in, or already stopped

            // A Recover is under way: the watchdog has asked Play to end. A slow entry that reaches
            // isPlaying now must record no heartbeat and do no work, or the run would stay Active
            // with no Play left to finish it.
            if (SessionState.GetBool(WdRecoveringKey, false)) return;

            // The test hook: this play entry sends no heartbeat and does no work, so the watchdog has
            // a lost entry to recover. The second entry for the target is not forced.
            if (SessionState.GetBool(WdForceKey, false))
            {
                if (!_forceMissLogged)
                {
                    _forceMissLogged = true;
                    Debug.LogWarning("PlayModeScreenshot: FORCE-MISS hook, Pump returns without a heartbeat for this play entry");
                }
                return;
            }

            // The heartbeat the watchdog waits for: the first tick of this play entry that finds the
            // editor really playing. WatchdogTick stops counting once it is set.
            if (!SessionState.GetBool(WdBeatKey, false))
            {
                SessionState.SetBool(WdBeatKey, true);
                Debug.Log("PlayModeScreenshot: play heartbeat, target " + SessionState.GetString(RequestedKey, SessionState.GetString(TargetKey, ""))
                          + ", attempt " + SessionState.GetInt(WdAttemptKey, 1) + ", " + SecondsSinceEntry().ToString("F1")
                          + " s after the entry request");
            }

            if (!_repaintLogged)
            {
                _repaintLogged = true;
                double startedAt = EditorApplication.timeSinceStartup;
                Debug.Log("PlayModeScreenshot: repaint call start, editor time " + startedAt.ToString("F3") + " s");
                ForceGameViewRepaint();
                Debug.Log("PlayModeScreenshot: repaint call returned, editor time "
                          + EditorApplication.timeSinceStartup.ToString("F3") + " s, took "
                          + ((EditorApplication.timeSinceStartup - startedAt) * 1000.0).ToString("F1") + " ms");
                _repaintReturned = true;
            }
            else
            {
                ForceGameViewRepaint();
            }

            int frame = SessionState.GetInt(FrameKey, 0) + 1;
            SessionState.SetInt(FrameKey, frame);
            string target = SessionState.GetString(TargetKey, "Events");

            // Once per run, as soon as the game is up: refuse to photograph a session that could
            // reach the real account or write the real save.
            if (!SessionState.GetBool(VerifiedKey, false) && (GameApp.Instance != null || frame >= 9))
            {
                SessionState.SetBool(VerifiedKey, true);
                if (!EditorCaptureGuard.Verify("PlayModeScreenshot", true))
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] the run is not offline on a scratch identity. Stopping without a capture.");
                    Stop();
                    return;
                }
            }

            // Every target but the onboarding ones photographs a feature's screen on a fresh
            // profile that has cleared nothing, so they walk past the unlock table.
            FeatureGates.CaptureBypass = !target.StartsWith(OnboardPrefix);
            // R26: the one non-onboarding target that keeps the gate live (MarketplaceLocked).
            FeatureGates.CaptureForceLocks = target.Contains("MarketplaceLocked");

            // The onboarding targets leave a brand-new player on the scratch identity, and the coach sends such a
            // player back to the Hub every frame: every later capture was that Hub, under the Recall card. So every
            // other target starts past the tutorial (SKIP's own call, which also recalls the first hero) and with
            // every one-time tip seen, so no tip popup lies over the screen being photographed.
            GameApp booted = GameApp.Instance;
            if (!target.StartsWith(OnboardPrefix) && EditorScratchIdentity.IsScratch && booted != null && booted.Session != null
                && !PlayerProfile.HasSeen(booted.Session.Profile, Onboarding.AllTipsSeen))
            {
                if (!Onboarding.IsComplete(booted.Session.Profile)) Onboarding.Skip(booted.Session, TimeUtil.NowUnix());
                Onboarding.MarkComplete(booted.Session.Profile);
                booted.SaveNow();
                booted.RefreshHud();
                Debug.Log("PlayModeScreenshot: put the scratch save past the tutorial and its tips.");
            }

            if (target == "Recital") PumpRecital(frame);
            else if (target == "Proving") PumpProving(frame);
            else if (target == "Screen:MemoryWalk") PumpMemoryWalk(frame);
            else if (target.StartsWith(OnboardPrefix)) PumpOnboard(frame, target.Substring(7));
            else if (target.StartsWith("Screen:SettingsStats")) PumpSettingsStats(frame, target.Substring(7));
            else if (target.StartsWith("Screen:")) PumpScreen(frame, target.Substring(7));
            else PumpEvents(frame);
        }

        private const string OnboardPrefix = "Screen:Onboard";

        /// <summary>
        /// One frame of the first session. The game boots as a new player at the wake; this drives
        /// Onboarding's own calls - the same ones the coach's buttons make - to the frame asked for,
        /// lets the coach draw it, and shoots. It refuses a session that did not boot as a new
        /// player, since a capture of the wrong player is a capture of the wrong screen.
        /// </summary>
        private static void PumpOnboard(int frame, string name)
        {
            GameApp app = GameApp.Instance;
            if (app == null)
            {
                if (frame > 300) { Debug.LogError("PlayModeScreenshot: [FAIL] " + name + ": GameApp.Instance never appeared."); Stop(); }
                return;
            }
            int stage = SessionState.GetInt(StageKey, 0);
            if (stage == 0 && frame >= 30)
            {
                // Every refusal below ends the Play session on the spot and says [FAIL], so a queue
                // (ScratchCaptures, the nightly) moves on to its next target and the log names the
                // one that did not shoot, instead of sitting in Play mode until a watchdog fires.
                // Nothing here may write a save, so a profile that is not the scratch one is
                // refused before any of the set-up runs.
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] " + name + " is not running on the scratch identity. Not shooting.");
                    Stop();
                    return;
                }
                if (Array.IndexOf(OnboardTargets, name) < 0)
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] '" + name + "' is not an onboarding target. Not shooting.");
                    Stop();
                    return;
                }
                PlayerProfile profile = app.Session.Profile;
                if (profile.TutorialStep != Onboarding.StepWake || profile.ClearedStageIds.Count > 0)
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] " + name + " needs a NEW player and this one is at step "
                                   + profile.TutorialStep + " with " + profile.ClearedStageIds.Count + " stages cleared. Not shooting.");
                    Stop();
                    return;
                }
                if (name.StartsWith("OnboardConsent"))
                {
                    TelemetryService stats = TelemetryService.Instance;
                    if (stats == null || !stats.Pending || !SessionState.GetBool(TelemetryService.PromptInEditorKey, false))
                    {
                        Debug.LogError("PlayModeScreenshot: [FAIL] " + name + " needs the play stats installed, with no answer on file and"
                                       + " the editor prompt switch on. Not shooting.");
                        Stop();
                        return;
                    }
                }
                SetUpOnboarding(app, name);
                SessionState.SetInt(StageKey, 1);
                SessionState.SetInt(BattleArmKey, frame);
                return;
            }
            if (stage == 1)
            {
                int armed = SessionState.GetInt(BattleArmKey, 0);

                // A fight and a wave result cannot be timed by a frame count: the shot waits for the
                // battle's first round, or for the wave result to paint, as the plain Battle and
                // WaveResult targets do, and is taken the same BattlePaintDelay after.
                if (OnboardWaitsOnScreen(name))
                {
                    const int ceiling = 2400, paintDelay = 20;
                    if (!SessionState.GetBool(OnboardReadyKey, false))
                    {
                        bool ready = name == "OnboardWaveResult" || name == "OnboardWall"
                            ? app.Router.WaveResult != null && app.Router.WaveResult.Painted
                            : app.Router.Current != null && app.Router.Current.Id == ScreenId.Battle && app.Router.Battle.RoundUnderway;
                        if (ready || frame > armed + ceiling)
                        {
                            SessionState.SetBool(OnboardReadyKey, true);
                            SessionState.SetInt(BattleArmKey, frame);
                            if (!ready) Debug.LogWarning("PlayModeScreenshot: " + name + " was not ready within " + ceiling + " frames. Shooting anyway.");
                        }
                        return;
                    }
                    armed = SessionState.GetInt(BattleArmKey, 0);
                    if (frame == armed + paintDelay - 5) Canvas.ForceUpdateCanvases();
                    if (frame == armed + paintDelay)
                    {
                        PlayerProfile w = app.Session.Profile;
                        OnboardingCoach wc = OnboardingCoach.Instance;
                        Debug.Log("PlayModeScreenshot: " + name + " at step " + w.TutorialStep + " on "
                                  + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "none")
                                  + ", cleared " + w.ClearedStageIds.Count + ", gold " + w.Gold);
                        if (wc != null) Debug.Log("PlayModeScreenshot: coach " + wc.DescribeForCapture());
                        Shoot(name, frame, 1);
                    }
                    return;
                }

                if (name == "OnboardTip" && frame == armed + 20) app.Router.Show(ScreenId.Summon);
                ScreenId freePlay;
                if (frame == armed + 20 && FreePlayScreenOf(name, out freePlay)) app.Router.Show(freePlay);
                if (name.StartsWith("OnboardConsent") && !PumpConsentStep(app, name, frame, armed)) return;
                if (frame == armed + 115) Canvas.ForceUpdateCanvases();
                if (frame == armed + 120)
                {
                    PlayerProfile p = app.Session.Profile;
                    OnboardingCoach coach = OnboardingCoach.Instance;
                    Debug.Log("PlayModeScreenshot: " + name + " at step " + p.TutorialStep + " on "
                              + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "none")
                              + ", Kael owned " + p.Owns("kael_the_unyielding") + ", tip showing "
                              + (coach != null && coach.TipShowing) + ", summons " + p.TotalSummons);
                    if (coach != null) Debug.Log("PlayModeScreenshot: coach " + coach.DescribeForCapture());
                    Shoot(name, frame, 1);
                }
                return;
            }
            if (stage >= 2 && frame > SessionState.GetInt(LastShotKey, 0) + 60)
            {
                Debug.Log("PlayModeScreenshot: onboarding capture done.");
                Stop();
            }
        }

        /// <summary>
        /// The consent targets' own steps. At 40 frames the answered target presses NO through the
        /// button's click, the path a finger takes; at 119 both check the state the picture is meant
        /// to show, so a prompt that never came up, or an answer that did not land, ends the run with
        /// [FAIL] instead of a picture of the wrong thing. False means the run was stopped.
        /// </summary>
        private static bool PumpConsentStep(GameApp app, string name, int frame, int armed)
        {
            TelemetryService stats = TelemetryService.Instance;
            TelemetryConsentPrompt prompt = TelemetryConsentPrompt.Instance;
            PlayerProfile profile = app.Session.Profile;
            if (frame == armed + 40 && name == "OnboardConsentAnswered")
            {
                if (prompt == null || !TelemetryConsentPrompt.Showing)
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] " + name + ": the prompt was not up to answer. Not shooting.");
                    Stop();
                    return false;
                }
                prompt.ClickForCapture(false);
            }
            if (frame == armed + 119)
            {
                bool shown = TelemetryConsentPrompt.Showing;
                string coachState = OnboardingCoach.Instance != null ? OnboardingCoach.Instance.DescribeForCapture() : "";
                bool ok = stats != null && profile.TutorialStep == Onboarding.StepRecall
                          && (name == "OnboardConsent"
                              ? shown && stats.Pending
                              : !shown && !stats.Pending && !stats.IsOn && coachState.Contains("mode Recall"));
                Debug.Log("PlayModeScreenshot: " + name + " prompt showing " + shown + ", pending " + (stats != null && stats.Pending)
                          + ", stats on " + (stats != null && stats.IsOn) + ", step " + profile.TutorialStep);
                if (!ok)
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] " + name + ": the state to photograph is not there. Not shooting.");
                    Stop();
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// The Settings page with the PLAY STATS card in one state. The answer is given through
        /// TelemetryService.Answer, the very call the card's button makes, then the page is shown
        /// and the card must be on it. Refuses a device that already has an answer.
        /// </summary>
        private static void PumpSettingsStats(int frame, string name)
        {
            GameApp app = GameApp.Instance;
            if (app == null)
            {
                if (frame > 300) { Debug.LogError("PlayModeScreenshot: [FAIL] " + name + ": GameApp.Instance never appeared."); Stop(); }
                return;
            }
            bool wantOn = name == "SettingsStatsOn";
            int stage = SessionState.GetInt(StageKey, 0);
            TelemetryService stats = TelemetryService.Instance;
            if (stage == 0 && frame >= 30)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] " + name + " is not running on the scratch identity. Not shooting.");
                    Stop();
                    return;
                }
                if (stats == null || !stats.Pending || stats.IsOn)
                {
                    Debug.LogError("PlayModeScreenshot: [FAIL] " + name + " needs the play stats installed with no answer on file. Not shooting.");
                    Stop();
                    return;
                }
                stats.Answer(wantOn);
                app.Router.Show(ScreenId.Settings, false);
                SessionState.SetInt(StageKey, 1);
                SessionState.SetInt(BattleArmKey, frame);
                return;
            }
            if (stage == 1)
            {
                int armed = SessionState.GetInt(BattleArmKey, 0);
                // The card sits below the fold: scroll it to the middle, or the shot does not show it.
                if (frame == armed + 60 && app.Router.Current != null) ScrollToChild(app.Router.Current.Root, "PlayStats");
                if (frame == armed + 85) Canvas.ForceUpdateCanvases();
                if (frame == armed + 90)
                {
                    bool onSettings = app.Router.Current != null && app.Router.Current.Id == ScreenId.Settings;
                    bool cardThere = onSettings && OnboardingCoach.FindDeep(app.Router.Current.Root, "PlayStats") != null;
                    Debug.Log("PlayModeScreenshot: " + name + " on settings " + onSettings + ", card present " + cardThere + ", stats on " + (stats != null && stats.IsOn)
                              + ", screen " + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "none")
                              + ", tutorial step " + app.Session.Profile.TutorialStep);
                    if (stats == null || stats.IsOn != wantOn || !cardThere)
                    {
                        Debug.LogError("PlayModeScreenshot: [FAIL] " + name + ": the card is not on the page in the state asked for. Not shooting.");
                        Stop();
                        return;
                    }
                    Shoot(name, frame, 1);
                }
                return;
            }
            if (stage >= 2 && frame > SessionState.GetInt(LastShotKey, 0) + 60)
            {
                Debug.Log("PlayModeScreenshot: settings stats capture done.");
                Stop();
            }
        }

        /// <summary>Scrolls the screen's list so the named child is in the middle of the viewport.</summary>
        private static void ScrollToChild(Transform root, string childName)
        {
            RectTransform child = OnboardingCoach.FindDeep(root, childName);
            if (child == null) return;
            UnityEngine.UI.ScrollRect list = child.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            if (list == null || list.content == null) return;
            Canvas.ForceUpdateCanvases();
            RectTransform view = list.viewport != null ? list.viewport : (RectTransform)list.transform;
            float hidden = list.content.rect.height - view.rect.height;
            if (hidden <= 0f) return;
            Vector2 middle = child.rect.center;
            float depth = list.content.rect.yMax - list.content.InverseTransformPoint(child.TransformPoint(new Vector3(middle.x, middle.y, 0f))).y;
            list.verticalNormalizedPosition = 1f - Mathf.Clamp01((depth - view.rect.height * 0.5f) / hidden);
        }

        /// <summary>Every onboarding target, by the name that follows "Screen:" and is also the
        /// name of the file it writes (screen_{name}.png), which is what Tools/nightly.ps1 expects.</summary>
        private static readonly string[] OnboardTargets =
        {
            "OnboardWake", "OnboardRecall", "OnboardRecallResult", "OnboardArrow", "OnboardLocks", "OnboardTip",
            "OnboardPrologue", "OnboardTeam", "OnboardCampaign", "OnboardStage1", "OnboardWaveResult",
            "OnboardStage2", "OnboardLevelUp", "OnboardIdle", "OnboardConsent", "OnboardConsentAnswered",
            // R83: the first minutes after the guided flow, on a player who went through it (no SKIP).
            "OnboardDone", "OnboardCampaignFirst", "OnboardSummonFirst", "OnboardHeroesFirst", "OnboardFusionOpen", "OnboardFusionFirst", "OnboardWall"
        };

        /// <summary>R83: the screen a free-play onboarding target opens 20 frames after the Hub, the way a player's first tap
        /// would, so the screen's first-time tip comes up through the coach's own rule. None for the Hub targets.</summary>
        private static bool FreePlayScreenOf(string name, out ScreenId id)
        {
            id = ScreenId.MainMenu;
            switch (name)
            {
                case "OnboardCampaignFirst": id = ScreenId.Campaign; return true;
                case "OnboardSummonFirst": id = ScreenId.Summon; return true;
                case "OnboardHeroesFirst": id = ScreenId.Heroes; return true;
                case "OnboardFusionFirst": id = ScreenId.Fusion; return true;
            }
            return false;
        }

        private static bool OnboardWaitsOnScreen(string name)
        {
            return name == "OnboardPrologue" || name == "OnboardStage1" || name == "OnboardStage2" || name == "OnboardWaveResult"
                || name == "OnboardWall";
        }

        /// <summary>
        /// Walks a new profile up to the guided step asked for with the calls the coach and the
        /// campaign make, never by setting the counter: the wake, the recall, the prologue, the team
        /// confirmed, then the real stage resolution (GameSession.ResolveWave, the same call the wave
        /// result screen makes) for each stage a step needs cleared and a real level bought for the
        /// level up. Returns at the step; a step past StepCampaign needs 1-1 cleared first, which is
        /// what the coach's own poll would have completed.
        /// </summary>
        private static void WalkOnboardingTo(GameApp app, int step)
        {
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            Onboarding.CompleteStep(profile, Onboarding.StepWake);
            if (step <= Onboarding.StepRecall) return;
            Onboarding.Recall(session, now);
            if (step <= Onboarding.StepPrologue) return;
            Onboarding.CompleteStep(profile, Onboarding.StepPrologue);
            if (step <= Onboarding.StepTeam) return;
            Onboarding.EnsureRecallHeroDeployed(session);
            Onboarding.CompleteStep(profile, Onboarding.StepTeam);
            if (step <= Onboarding.StepCampaign) return;

            StageDef first = Onboarding.StageFor(session.Content, Onboarding.StepWaveResult);
            StageDef second = Onboarding.StageFor(session.Content, Onboarding.StepSecondStage);
            int n = 0;
            while (first != null && !profile.HasClearedStage(first.Id) && n < 12)
            {
                session.ResolveWave(first, 7100 + n * 101, now + n);
                n++;
            }
            Onboarding.CompleteStep(profile, Onboarding.StepCampaign);
            Onboarding.CompleteStep(profile, Onboarding.StepWaveResult);
            if (step <= Onboarding.StepSecondStage) return;

            n = 0;
            while (second != null && !profile.HasClearedStage(second.Id) && n < 12)
            {
                session.ResolveWave(second, 7900 + n * 101, now + 100 + n);
                n++;
            }
            Onboarding.CompleteStep(profile, Onboarding.StepSecondStage);
            if (step <= Onboarding.StepLevelUp) return;

            HeroDef recall = Onboarding.RecallHero(session.Content);
            HeroInstance hero = recall != null ? profile.FindHeroByDefId(recall.Id) : null;
            if (hero != null) session.LevelUpHero(hero, 1);
            Onboarding.CompleteStep(profile, Onboarding.StepLevelUp);
        }

        private static void SetUpOnboarding(GameApp app, string name)
        {
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            switch (name)
            {
                case "OnboardWake":
                    break;
                case "OnboardRecall":
                    Onboarding.CompleteStep(profile, Onboarding.StepWake);
                    break;
                case "OnboardConsent":
                case "OnboardConsentAnswered":
                    // The Wake done: the profile stands on the boundary the prompt belongs to, and
                    // the prompt is drawn by the game's own rule, not placed here.
                    Onboarding.CompleteStep(profile, Onboarding.StepWake);
                    break;
                case "OnboardRecallResult":
                    Onboarding.CompleteStep(profile, Onboarding.StepWake);
                    if (OnboardingCoach.Instance != null) OnboardingCoach.Instance.ShowRecallResultForCapture();
                    break;
                case "OnboardPrologue":
                    // The coach starts the prologue battle itself the frame it sees this step.
                    WalkOnboardingTo(app, Onboarding.StepPrologue);
                    break;
                case "OnboardTeam":
                    WalkOnboardingTo(app, Onboarding.StepTeam);
                    app.Router.Show(ScreenId.Formation, false);
                    break;
                case "OnboardCampaign":
                    WalkOnboardingTo(app, Onboarding.StepCampaign);
                    app.Router.Show(ScreenId.Campaign, false);
                    break;
                case "OnboardStage1":
                    WalkOnboardingTo(app, Onboarding.StepCampaign);
                    app.Router.Battle.SetStage(Onboarding.StageFor(session.Content, Onboarding.StepWaveResult));
                    app.Router.Show(ScreenId.Battle, false);
                    break;
                case "OnboardWaveResult":
                    // The first wave of 1-1 resolved by the wave result screen itself, launched the
                    // way the campaign's ENTER BATTLE launches it; showing it is what moves the
                    // coach on from the campaign step to this one.
                    WalkOnboardingTo(app, Onboarding.StepCampaign);
                    CampaignFlow.Launch(app, Onboarding.StageFor(session.Content, Onboarding.StepWaveResult));
                    break;
                case "OnboardStage2":
                    WalkOnboardingTo(app, Onboarding.StepSecondStage);
                    app.Router.Battle.SetStage(Onboarding.StageFor(session.Content, Onboarding.StepSecondStage));
                    app.Router.Show(ScreenId.Battle, false);
                    break;
                case "OnboardLevelUp":
                {
                    WalkOnboardingTo(app, Onboarding.StepLevelUp);
                    HeroDef levelHero = Onboarding.RecallHero(session.Content);
                    HeroInstance levelInstance = levelHero != null ? profile.FindHeroByDefId(levelHero.Id) : null;
                    if (levelInstance != null) app.Router.HeroDetail.SetHero(levelInstance);
                    app.Router.Show(ScreenId.HeroDetail, false);
                    break;
                }
                case "OnboardIdle":
                    WalkOnboardingTo(app, Onboarding.StepIdle);
                    app.Router.GoHome();
                    break;
                case "OnboardArrow":
                    // Guided step 1 of 6 on the Hub: the arrow on HEROES, the line beside it.
                    Onboarding.CompleteStep(profile, Onboarding.StepWake);
                    Onboarding.Recall(session, now);
                    Onboarding.CompleteStep(profile, Onboarding.StepPrologue);
                    break;
                case "OnboardDone":
                case "OnboardCampaignFirst":
                case "OnboardSummonFirst":
                case "OnboardHeroesFirst":
                case "OnboardFusionOpen":
                case "OnboardFusionFirst":
                    // R83: the guided flow walked to its end with the game's own calls and the idle chest claimed, the way
                    // the last step ends. The Fusion targets then stand on 1-6 cleared, the stage that opens it, so the
                    // Hub shows the feature just opened with its one-time dot.
                    WalkOnboardingTo(app, Onboarding.StepIdle);
                    session.ClaimIdle(now);
                    Onboarding.CompleteStep(profile, Onboarding.StepIdle);
                    if (name == "OnboardFusionOpen" || name == "OnboardFusionFirst")
                    {
                        StageDef opens = FeatureGate.UnlockStage(session.Content, Feature.Fusion);
                        for (int i = 0; i < session.Content.AllStages.Count; i++)
                        {
                            if (!profile.HasClearedStage(session.Content.AllStages[i].Id)) profile.ClearedStageIds.Add(session.Content.AllStages[i].Id);
                            if (opens == null || session.Content.AllStages[i].Id == opens.Id) break;
                        }
                    }
                    profile.StagesCleared = CampaignProgress.CountCleared(profile, session.Content);
                    app.Router.GoHome();
                    break;
                case "OnboardWall":
                {
                    // R83: the first wall the headless walk meets (CheckR83FirstRunWalk): the guided flow done, the stages
                    // before the one that opens Fusion cleared, and that stage launched the way CONTINUE launches it, so
                    // the shot is the wave result a stranger sees there on the line the guided flow left them.
                    WalkOnboardingTo(app, Onboarding.StepIdle);
                    session.ClaimIdle(now);
                    Onboarding.CompleteStep(profile, Onboarding.StepIdle);
                    StageDef wall = FeatureGate.UnlockStage(session.Content, Feature.Fusion);
                    for (int i = 0; i < session.Content.AllStages.Count; i++)
                    {
                        if (wall == null || session.Content.AllStages[i].Id == wall.Id) break;
                        if (!profile.HasClearedStage(session.Content.AllStages[i].Id)) profile.ClearedStageIds.Add(session.Content.AllStages[i].Id);
                    }
                    profile.StagesCleared = CampaignProgress.CountCleared(profile, session.Content);
                    CampaignFlow.Launch(app, wall ?? session.NextStage);
                    break;
                }
                case "OnboardLocks":
                case "OnboardTip":
                    // Free play. The locks capture clears the first four stages so the Hub shows
                    // Friends just unlocked, with its one-time dot, beside everything still locked.
                    Onboarding.Skip(session, now);
                    if (name == "OnboardLocks")
                        for (int i = 0; i < 4 && i < session.Content.AllStages.Count; i++)
                            profile.ClearedStageIds.Add(session.Content.AllStages[i].Id);
                    profile.StagesCleared = CampaignProgress.CountCleared(profile, session.Content);
                    app.Router.GoHome();
                    break;
            }
            app.SaveNow();
            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: set up " + name);
        }

        private static void Stop()
        {
            Time.timeScale = 1f;
            // Put the daily loop's switch back as the run found it, so a forced run cannot leave it
            // forced for the next one in the same editor.
            if (SessionState.GetInt(LoopForceKey, 0) != 0)
            {
                DailyLoopSwitch.Enabled = SessionState.GetBool(LoopWasKey, false);
                SessionState.SetInt(LoopForceKey, 0);
            }
            // And the sinks' switch, for the same reason.
            if (SessionState.GetInt(SinksForceKey, 0) != 0)
            {
                SinksSwitch.Enabled = SessionState.GetBool(SinksWasKey, false);
                SessionState.SetInt(SinksForceKey, 0);
            }
            // And the UI kit's, so a +kit run cannot leave the switch on for the next one in this editor.
            if (SessionState.GetInt(KitForceKey, 0) != 0)
            {
                UiKitSwitch.Enabled = SessionState.GetBool(KitWasKey, UiKitSwitch.ShippedDefault);
                SessionState.SetInt(KitForceKey, 0);
                UiKit.Forget();
            }
            if (SessionState.GetInt(FormationForceKey, 0) != 0)
            {
                FormationA2Switch.Enabled = FormationA2Switch.ShippedDefault;
                SessionState.SetInt(FormationForceKey, 0);
            }
            if (SessionState.GetInt(HeroesForceKey, 0) != 0)
            {
                HeroesA2Switch.Enabled = HeroesA2Switch.ShippedDefault;
                SessionState.SetInt(HeroesForceKey, 0);
            }
            if (SessionState.GetInt(HeroDetailForceKey, 0) != 0)
            {
                HeroDetailA2Switch.Enabled = HeroDetailA2Switch.ShippedDefault;
                SessionState.SetInt(HeroDetailForceKey, 0);
            }
            if (SessionState.GetInt(OrdersForceKey, 0) != 0)
            {
                OrdersA2Switch.Enabled = OrdersA2Switch.ShippedDefault;
                SessionState.SetInt(OrdersForceKey, 0);
            }
            if (SessionState.GetInt(FusionCeremonyForceKey, 0) != 0)
            {
                FusionCeremonySwitch.Enabled = FusionCeremonySwitch.ShippedDefault;
                SessionState.SetInt(FusionCeremonyForceKey, 0);
            }
            if (SessionState.GetInt(AscensionCeremonyForceKey, 0) != 0)
            {
                AscensionCeremonySwitch.Enabled = AscensionCeremonySwitch.ShippedDefault;
                SessionState.SetInt(AscensionCeremonyForceKey, 0);
            }
            if (SessionState.GetInt(StoreA2ForceKey, 0) != 0)
            {
                StoreA2Switch.Enabled = StoreA2Switch.ShippedDefault;
                SessionState.SetInt(StoreA2ForceKey, 0);
            }
            if (SessionState.GetInt(EventsA2ForceKey, 0) != 0)
            {
                EventsA2Switch.Enabled = EventsA2Switch.ShippedDefault;
                SessionState.SetInt(EventsA2ForceKey, 0);
            }
            if (SessionState.GetInt(TalentsA2ForceKey, 0) != 0)
            {
                TalentsA2Switch.Enabled = TalentsA2Switch.ShippedDefault;
                SessionState.SetInt(TalentsA2ForceKey, 0);
            }
            if (SessionState.GetInt(SocialForceKey, 0) != 0)
            {
                SocialSwitch.HideOffline = SocialSwitch.HideOfflineShippedDefault;
                SocialSwitch.A2Enabled = SocialSwitch.A2ShippedDefault;
                SessionState.SetInt(SocialForceKey, 0);
            }
            if (SessionState.GetInt(BagA2ForceKey, 0) != 0)
            {
                BagA2Switch.Enabled = BagA2Switch.ShippedDefault;
                SessionState.SetInt(BagA2ForceKey, 0);
            }
            if (SessionState.GetInt(SummonA2ForceKey, 0) != 0)
            {
                SummonA2Switch.Enabled = SummonA2Switch.ShippedDefault;
                SessionState.SetInt(SummonA2ForceKey, 0);
            }
            if (SessionState.GetInt(CampaignA2ForceKey, 0) != 0)
            {
                CampaignA2Switch.Enabled = CampaignA2Switch.ShippedDefault;
                SessionState.SetInt(CampaignA2ForceKey, 0);
            }
            if (SessionState.GetInt(IconsForceKey, 0) != 0)
            {
                IconsPaintedSwitch.Enabled = IconsPaintedSwitch.ShippedDefault;
                SessionState.SetInt(IconsForceKey, 0);
            }
            if (SessionState.GetInt(HeroIdleForceKey, 0) != 0)
            {
                HeroIdleSwitch.Enabled = HeroIdleSwitch.ShippedDefault;
                HeroIdleSwitch.Fit = HeroIdleSwitch.FitShippedDefault;
                HeroIdleSwitch.Backdrop = HeroIdleSwitch.BackdropShippedDefault;
                IconsPaintedSwitch.NewMarks = IconsPaintedSwitch.NewMarksShippedDefault;
                SessionState.SetInt(HeroIdleForceKey, 0);
            }
            if (SessionState.GetInt(R82ForceKey, 0) != 0)
            {
                R82TextSwitch.Enabled = R82TextSwitch.ShippedDefault;
                SessionState.SetInt(R82ForceKey, 0);
            }
            if (SessionState.GetInt(FirstRunForceKey, 0) != 0)
            {
                FirstRunPolishSwitch.Enabled = FirstRunPolishSwitch.ShippedDefault;
                SessionState.SetInt(FirstRunForceKey, 0);
            }
            if (SessionState.GetInt(MemoryForceKey, 0) != 0)
            {
                MemoryTrimSwitch.Enabled = MemoryTrimSwitch.ShippedDefault;
                SessionState.SetInt(MemoryForceKey, 0);
            }
            if (SessionState.GetInt(LabyrinthForceKey, 0) != 0)
            {
                LabyrinthSwitch.Enabled = LabyrinthSwitch.ShippedDefault;
                SessionState.SetInt(LabyrinthForceKey, 0);
            }
            SessionState.SetInt(PassPageKey, 0);
            R46Restore();
            R28bRestore();
            SessionState.SetInt(ReplayStageKey, 0);
            SessionState.SetInt(MomentStageKey, 0);
            Juice.ForceForCapture(null);
            Feel.ForceForCapture(null);
            Time.captureFramerate = 0;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(TelemetryService.PromptInEditorKey, false);
            EditorApplication.isPlaying = false;
            EditorScratchIdentity.LeaveWhenIdle();
        }

        // ================================================================== R28 screens (builder b): guild dungeon ladder, rewarded ads
        //
        // THE R28-SCREENS CAPTURE TARGETS FOR THE GUILD DUNGEON LADDER AND THE REWARDED ADS (Docs/ui-specs/R28-SCREENS.md).
        // One contiguous block, kept apart from the rest of the file on purpose; the stand-ins it uses are in
        // R28AdsLadderShots.cs. Everything is reachable offline:
        //
        //   Screen:GuildLadder=<state>   GuildDungeonBackends.Override puts an in-memory guild in front of the REAL
        //                                controller; the states without a loaded ladder (offline, no guild) and the
        //                                banner states are laid over it through GuildDungeonScreen.ApplyForCapture.
        //   Screen:AdClaim=<state>       A1: the Hub, the idle claim popup opened and CLAIM pressed, the block under it.
        //   Screen:AdProving=<state>     A2: the Proving, with two Brands missing.
        //   Screen:AdStage=<state>       A3: the stage cleared view. The game sweeps a repeat clear (CampaignFlow.Sweep)
        //                                and never draws it on this view, so the capture hands the screen a repeat clear
        //                                that paid the floor (WaveResultScreen.PrepareClearedForCapture), with no fight,
        //                                no squad and nothing to wait for.
        //   Screen:StoneSweep=hidden     PG2: the stage cleared view after a real repeat sweep of 1-1 (its tiles and rows as
        //                                the clear paid them), with the toast of a second real sweep over it.
        //
        // THE SCRATCH PROFILE OUTLIVES A TARGET, and an ad grant is written into it (RequestSave), once a reward day. A
        // run of targets in one editor therefore saw every placement already used after the first granted one, and drew
        // nothing. Every ad target starts by emptying the profile's ads block (and the claim, the Brands and the stage's
        // repeats it reads), so its picture does not depend on the targets before it.
        //
        // The ad states are hidden (AdsSwitch off), ready, playing, granted, notfinished, failed, refused. AdsSwitch is
        // flipped ON here and nowhere else, and put back by Stop. Ad targets rewrite the scratch profile, so they only
        // run on the scratch identity.

        private const string R28bArmKey = "PlayModeScreenshot.R28bArm";
        private static bool _r28bAdsWas;
        private static bool _r28bAdsForced;
        private static Action<GuildDungeonLadderPresenter> _r28bOverlay;
        /// <summary>When CLAIM was pressed, in real seconds: the toast it raises is gone before the shot.</summary>
        private static float _r28bClaimedAt;

        private static readonly string[] R28bAdStates = { "hidden", "ready", "playing", "granted", "notfinished", "failed", "refused" };

        private static bool IsR28bTarget(string name)
        {
            return name == "GuildLadder" || name == "AdClaim" || name == "AdProving" || name == "AdStage" || name == "StoneSweep";
        }

        /// <summary>Puts every switch and override the R28b targets set back as the run found it.</summary>
        private static void R28bRestore()
        {
            if (_r28bAdsForced) { AdsSwitch.Enabled = _r28bAdsWas; _r28bAdsForced = false; }
            AdBackends.Override = null;
            GuildDungeonBackends.Override = null;
            _r28bOverlay = null;
            SessionState.SetInt(R28bArmKey, 0);
        }

        // ================================================================== R46: the guild screens and the Bag
        //
        // Screens that had no capture target until R46. All of them run on the scratch identity only, with the in-memory
        // guild of GuildDungeonShots in front of the real controllers (GuildDungeonBackends, GuildPathBackends and
        // GuildTechBackends Override), and nothing is written to a profile that is not the scratch one.
        //
        //   Screen:GuildDungeon          the ladder, with the player's clears on floors 1 and 2 (lit pips, the Mine tick)
        //   Screen:GuildFloor            floor 3 of that guild
        //   Screen:GuildDungeonResult    the player's own floor 2 attempt
        //   Screen:GuildDungeonBoards    the boards of floor 2
        //   Screen:GuildTech             the guild tech tree, partway up
        //   Screen:Bag                   the Bag panel, with every purse holding something

        // "GuildDungeon=bottom" is the ladder scrolled to its last row, so a capture shows the last floor is reachable.
        // Begin splits the "=bottom" off the target and keeps it in BattleStageKey, as it does for every state target.
        private static bool IsR46Target(string name)
        {
            return name == "GuildDungeon" || name == "GuildFloor" || name == "GuildDungeonResult"
                   || name == "GuildDungeonBoards" || name == "GuildTech" || name == "Bag";
        }

        // The Bag target fills the purses of the scratch profile; the values it found are put back after the shot so the
        // targets that follow in the same batch do not photograph a rich player.
        private static PlayerProfile _r46BagProfile;
        private static long[] _r46BagSaved;

        private static void R46Restore()
        {
            GuildDungeonShots.ClearCaptureOverrides();
            if (_r46BagProfile != null && _r46BagSaved != null)
            {
                PlayerProfile p = _r46BagProfile;
                p.Gold = _r46BagSaved[0];
                p.Shards = _r46BagSaved[1];
                p.RelicDust = _r46BagSaved[2];
                p.Slag = _r46BagSaved[3];
                p.Coda = _r46BagSaved[4];
                p.Valor = _r46BagSaved[5];
                p.Waymarks = _r46BagSaved[6];
            }
            _r46BagProfile = null;
            _r46BagSaved = null;
        }

        private static void PumpR46(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int FollowAt = ShowAt + 50;
            const int ShotAt = ShowAt + 140;
            if (frame < ShowAt) return;
            bool bottom = name == "GuildDungeon" && SessionState.GetString(BattleStageKey, "") == "bottom";

            if (frame == ShowAt)
            {
                R46Restore();
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                if (name == "Bag")
                {
                    PlayerProfile bagProfile = app.Session.Profile;
                    _r46BagProfile = bagProfile;
                    _r46BagSaved = new long[] { bagProfile.Gold, bagProfile.Shards, bagProfile.RelicDust, bagProfile.Slag,
                                                bagProfile.Coda, bagProfile.Valor, bagProfile.Waymarks };
                    bagProfile.Gold = 1840250;
                    bagProfile.Shards = 612;
                    bagProfile.RelicDust = 3480;
                    bagProfile.Slag = 905;
                    bagProfile.Coda = 140;
                    bagProfile.Valor = 260;
                    bagProfile.Waymarks = 75;
                    app.Bag.Open();
                    Debug.Log("PlayModeScreenshot: showing the Bag");
                    return;
                }
                GuildDungeonShots.SeedForCapture(app);
                GuildDungeonState fresh = app.Router.GuildDungeon.State;
                fresh.Loaded = false;
                fresh.Status = null;
                fresh.Attempts.Clear();
                fresh.LastAttempt = null;
                app.Router.Show(name == "GuildTech" ? ScreenId.GuildTech : ScreenId.GuildDungeon);
                Debug.Log("PlayModeScreenshot: showing " + name);
                return;
            }

            if (frame == FollowAt && name != "Bag" && name != "GuildTech" && name != "GuildDungeon")
            {
                GuildDungeonState st = app.Router.GuildDungeon.State;
                string self = GuildDungeonBackends.For(app).SelfUserId;
                if (name == "GuildFloor")
                {
                    st.Floor = 3;
                    app.Router.GuildFloor.ResetOnNextShow();
                    app.Router.Show(ScreenId.GuildFloor);
                }
                else if (name == "GuildDungeonResult")
                {
                    st.LastAttempt = st.Attempts.Find(a => a.UserId == self && a.Floor == 2);
                    app.Router.Show(ScreenId.GuildDungeonResult);
                }
                else
                {
                    app.Router.GuildDungeonBoards.SetFloor(2);
                    app.Router.Show(ScreenId.GuildDungeonBoards);
                }
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (bottom && frame == ShotAt - 10)
            {
                UnityEngine.UI.ScrollRect list = app.Router.GuildDungeon.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
                if (list != null) list.verticalNormalizedPosition = 0f;
            }
            if (frame == ShotAt)
            {
                Debug.Log("PlayModeScreenshot: R46 shot of " + name + (bottom ? " scrolled to the bottom" : "") + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
                R46Restore();
            }
        }

        // ================================================================== R55: the Formation screen
        //
        // Three states of the A2 Formation screen, each with a Legacy twin that forces FormationA2Switch off and shows the
        // screen as it was before R55 on the same seeded roster:
        //
        //   Screen:FormationPick     two empty slots lit, the strongest unplaced hero selected, its power change on the card
        //   Screen:FormationFull     a full squad, an unplaced hero selected (the swap reading on the card)
        //   Screen:FormationFilter   the aspect filter on Tide, nothing selected
        //
        // All of them seed the scratch identity only (heroes through GrantHeroDirect, the squad through AssignToTeam and
        // ClearTeamSlot) and nothing is saved. Each A2 shot logs the font of every Text on the screen, which is the proof that
        // the screen draws in Lilita One and Nunito and not the Barlow fallback.

        private static bool IsR55Target(string name)
        {
            return name == "FormationPick" || name == "FormationFull" || name == "FormationFilter"
                   || name == "FormationPickLegacy" || name == "FormationFullLegacy" || name == "FormationFilterLegacy";
        }

        /// <summary>1 forces the switch on, 2 off, 0 leaves it (every target but the six above).</summary>
        private static int R55Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR55Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        private static void PumpR55(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int SelectAt = ShowAt + 70;
            const int ShotAt = ShowAt + 150;
            if (frame < ShowAt) return;
            bool legacy = name.EndsWith("Legacy");
            string state = name.Replace("Legacy", "").Replace("Formation", "");

            if (frame == ShowAt)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                R55Seed(app, state);
                app.Router.Show(ScreenId.Formation);
                Debug.Log("PlayModeScreenshot: showing " + name + ", FormationA2Switch.Enabled=" + FormationA2Switch.Enabled);
                return;
            }

            if (frame == SelectAt && !legacy)
            {
                PlayerProfile profile = app.Session.Profile;
                string pick = "";
                if (state != "Filter")
                {
                    int best = -1;
                    for (int i = 0; i < profile.Heroes.Count; i++)
                    {
                        HeroInstance h = profile.Heroes[i];
                        if (h.Def == null || profile.IsDeployed(h.Uid)) continue;
                        if (h.Power > best) { best = h.Power; pick = h.Uid; }
                    }
                }
                app.Router.Formation.ApplyCaptureState(state == "Filter" ? (int)Aspect.Tide : -1, pick);
                Debug.Log("PlayModeScreenshot: " + name + " selected '" + pick + "', filter " + (state == "Filter" ? "Tide" : "all"));
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (frame == ShotAt)
            {
                if (!legacy)
                {
                    Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
                    UnityEngine.UI.Text[] texts = app.Router.Formation.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                    Dictionary<string, int> byFont = new Dictionary<string, int>();
                    for (int i = 0; i < texts.Length; i++)
                    {
                        string fontName = texts[i].font != null ? texts[i].font.name : "none";
                        int n;
                        byFont.TryGetValue(fontName, out n);
                        byFont[fontName] = n + 1;
                        if (!fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                            Debug.Log("PlayModeScreenshot: FORMATION FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/"
                                      + texts[i].name + " text '" + texts[i].text + "' active=" + texts[i].gameObject.activeInHierarchy);
                    }
                    string summary = "";
                    foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
                    Debug.Log("PlayModeScreenshot: FORMATION FONTS on screen (" + texts.Length + " Text components): " + summary.Trim());
                }
                Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        /// <summary>
        /// A roster worth looking at: up to two heroes of each aspect that the scratch profile does not own yet, levelled apart so
        /// the power differs. Idempotent, so every target in a batch sees the same roster. The squad is then set for the state:
        /// Pick leaves two empty slots, the other two fill all five with the strongest.
        /// </summary>
        internal static void R55Seed(GameApp app, string state)
        {
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            int[] perAspect = new int[6];
            List<HeroDef> defs = session.Content.Heroes;
            for (int i = 0; i < defs.Count; i++)
            {
                HeroDef d = defs[i];
                int a = (int)d.Aspect;
                if (a < 0 || a >= perAspect.Length || perAspect[a] >= 2 || profile.Owns(d.Id)) continue;
                HeroInstance granted = session.GrantHeroDirect(d, now);
                if (granted == null) continue;
                granted.Level = 8 + ((i * 7) % 23);
                perAspect[a]++;
            }

            for (int s = 0; s < PlayerProfile.TeamSize; s++) profile.ClearTeamSlot(s);
            List<HeroInstance> byPower = new List<HeroInstance>(profile.Heroes);
            byPower.Sort(delegate (HeroInstance x, HeroInstance y) { return x.Power.CompareTo(y.Power); });
            // The three weakest take slots 0 to 2; Full adds two more. The strongest stay on the bench so the card reads a gain.
            int fill = state == "Pick" ? 3 : (state == "Full" ? 5 : 4);
            for (int s = 0; s < fill && s < byPower.Count; s++) profile.AssignToTeam(s, byPower[s].Uid);
        }

        // ================================================================== R57: the Heroes screen
        //
        // Three states of the A2 Heroes screen, each with a Legacy twin that forces HeroesA2Switch off and shows the screen
        // as it was before R57 on the same seeded roster:
        //
        //   Screen:HeroesDefault   all heroes, the strongest owned hero selected
        //   Screen:HeroesFilter    the aspect filter on Tide (the old screen has no filter, so its twin is the top of the list)
        //   Screen:HeroesLocked    a hero not yet summoned scrolled into view (R58B: nothing is selected; the twin scrolls to the locked cards)
        //   Screen:HeroesTapOwned  R58B: the first owned tile is pressed through its Button, the shot is the Hero Detail it opens
        //   Screen:HeroesTapLocked R58B: the first hero not yet summoned is pressed, the shot is the locked preview it opens
        //
        // They seed the scratch identity only, with the R55 roster, and nothing is saved. Each A2 shot logs the font of every
        // Text on the screen: the proof that it draws in Lilita One and Nunito.

        private static bool IsR57Target(string name)
        {
            return name == "HeroesDefault" || name == "HeroesFilter" || name == "HeroesLocked"
                   || name == "HeroesDefaultLegacy" || name == "HeroesFilterLegacy" || name == "HeroesLockedLegacy"
                   || name == "HeroesTapOwned" || name == "HeroesTapLocked";
        }

        /// <summary>1 forces the switch on, 2 off, 0 leaves it (every target but the six above).</summary>
        private static int R57Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR57Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        private static void PumpR57(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int SelectAt = ShowAt + 70;
            const int TapAt = ShowAt + 100;
            const int ShotAt = ShowAt + 150;
            if (frame < ShowAt) return;
            bool legacy = name.EndsWith("Legacy");
            string state = name.Replace("Legacy", "").Replace("Heroes", "");
            bool tap = state.StartsWith("Tap");

            if (frame == ShowAt)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                // A CLEAN SCRATCH PROFILE for every Heroes target, as the Store does: the scratch save keeps the last target's
                // granted heroes, so without this the roster grows from shot to shot and the three states are not comparable.
                PlayerProfile fresh = GameSession.CreateNewProfile(app.Session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                R55Seed(app, "Pick");
                app.Router.Show(ScreenId.Heroes);
                Debug.Log("PlayModeScreenshot: showing " + name + ", HeroesA2Switch.Enabled=" + HeroesA2Switch.Enabled);
                return;
            }

            if (frame == SelectAt)
            {
                Canvas.ForceUpdateCanvases();
                if (!legacy)
                {
                    app.Router.Heroes.ApplyCaptureState(state == "Filter" ? (int)Aspect.Tide : -1, state == "Locked" ? "locked" : "");
                    Debug.Log("PlayModeScreenshot: " + name + " state '" + state + "', IsA2=" + app.Router.Heroes.IsA2);
                }
                else if (state == "Locked")
                {
                    app.Router.Heroes.ScrollForCapture(0f);
                }
                return;
            }

            if (tap && frame == TapAt)
            {
                // R58B: the real click on the first tile of the wanted kind. HEROES TAP says whether it found one and where the router went.
                bool pressed = app.Router.Heroes.TapFirstForCapture(state == "TapLocked");
                Debug.Log("PlayModeScreenshot: HEROES TAP " + name + " pressed=" + pressed + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (frame == ShotAt && tap)
            {
                UnityEngine.UI.Graphic[] detailGraphics = app.Router.HeroDetail.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
                int detailLive = 0;
                for (int i = 0; i < detailGraphics.Length; i++) if (detailGraphics[i].gameObject.activeInHierarchy && detailGraphics[i].color.a > 0.01f) detailLive++;
                Debug.Log("PlayModeScreenshot: HEROES TAP " + name + " Hero Detail graphics " + detailLive + ", shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
                return;
            }
            if (frame == ShotAt)
            {
                if (!legacy)
                {
                    Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
                    UnityEngine.UI.Text[] texts = app.Router.Heroes.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                    Dictionary<string, int> byFont = new Dictionary<string, int>();
                    for (int i = 0; i < texts.Length; i++)
                    {
                        string fontName = texts[i].font != null ? texts[i].font.name : "none";
                        int n;
                        byFont.TryGetValue(fontName, out n);
                        byFont[fontName] = n + 1;
                        if (!fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                            Debug.Log("PlayModeScreenshot: HEROES FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/"
                                      + texts[i].name + " text '" + texts[i].text + "' active=" + texts[i].gameObject.activeInHierarchy);
                    }
                    string summary = "";
                    foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
                    int smallestText = int.MaxValue;
                    for (int i = 0; i < texts.Length; i++)
                    {
                        if (!texts[i].gameObject.activeInHierarchy || texts[i].text.Length == 0) continue;
                        int size = texts[i].resizeTextForBestFit ? texts[i].resizeTextMinSize : texts[i].fontSize;
                        if (size < smallestText) smallestText = size;
                    }
                    Debug.Log("PlayModeScreenshot: HEROES FONTS on screen (" + texts.Length + " Text components): " + summary.Trim() + ", smallest active size " + smallestText);
                }
                // R58B: a measurement of what is on screen, in total and outside the tile grid (the chrome), for both halves.
                UnityEngine.UI.Graphic[] heroGraphics = app.Router.Heroes.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
                int heroLive = 0, heroChrome = 0;
                for (int i = 0; i < heroGraphics.Length; i++)
                {
                    if (!heroGraphics[i].gameObject.activeInHierarchy || heroGraphics[i].color.a <= 0.01f) continue;
                    heroLive++;
                    bool inGrid = false;
                    for (Transform up = heroGraphics[i].transform; up != null && up != app.Router.Heroes.transform; up = up.parent)
                        if (up.name == "Grid") { inGrid = true; break; }
                    if (!inGrid) heroChrome++;
                }
                UnityEngine.UI.Button[] heroButtons = app.Router.Heroes.GetComponentsInChildren<UnityEngine.UI.Button>(false);
                int heroLiveButtons = 0;
                for (int i = 0; i < heroButtons.Length; i++) if (heroButtons[i].gameObject.activeInHierarchy && heroButtons[i].interactable) heroLiveButtons++;
                Debug.Log("PlayModeScreenshot: HEROES GRAPHICS " + name + " active visible " + heroLive + ", outside the grid " + heroChrome + ", live buttons " + heroLiveButtons);
                Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        // ================================================================== R58: the Hero Detail screen
        //
        // Five states of the A2 Hero Detail screen, each with a Legacy twin that forces HeroDetailA2Switch off and shows the
        // page as it was before R58 on the same seeded profile:
        //
        //   Screen:HeroDetailStats    an owned hero, STATS, with gold to level up and armour worn
        //   Screen:HeroDetailSkills   the same hero, SKILLS, the second ability selected
        //   Screen:HeroDetailGear     the same hero, GEAR
        //   Screen:HeroDetailLocked   a hero not yet summoned (the PREVIEW door)
        //   Screen:HeroDetailAscend   a five star hero holding the copies for its next ascension
        //
        // The old page is one long page, so its twins of Stats, Skills and Gear are the same picture. They seed the scratch
        // identity only and nothing is saved. Each A2 shot logs the font of every Text on the screen.

        private static bool IsR58Target(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            return core == "HeroDetailStats" || core == "HeroDetailSkills" || core == "HeroDetailGear"
                   || core == "HeroDetailLocked" || core == "HeroDetailAscend";
        }

        private static int R58Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR58Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        private static void PumpR58(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int SelectAt = ShowAt + 70;
            const int ShotAt = ShowAt + 150;
            if (frame < ShowAt) return;
            bool legacy = name.EndsWith("Legacy");
            string state = name.Replace("Legacy", "").Replace("HeroDetail", "");

            if (frame == ShowAt)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                GameSession session = app.Session;
                PlayerProfile fresh = GameSession.CreateNewProfile(session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                R55Seed(app, "Pick");
                session = app.Session;   // AdoptSaveFromDisk can swap the session: every grant and equip below must go through the live one
                PlayerProfile profile = session.Profile;
                profile.Gold = 100000;
                profile.Slag = 5000;

                // The subject: the strongest owned hero below five stars; for Ascend a five star with the copies in hand.
                long nowUnix = TimeUtil.NowUnix();
                HeroInstance subject = null;
                if (state == "Ascend")
                {
                    HeroDef five = null;
                    for (int i = 0; i < session.Content.Heroes.Count && five == null; i++)
                        if (session.Content.Heroes[i].Stars >= 5 && !profile.Owns(session.Content.Heroes[i].Id)) five = session.Content.Heroes[i];
                    if (five != null) subject = session.GrantHeroDirect(five, nowUnix);
                    if (subject == null)
                    {
                        for (int i = 0; i < profile.Heroes.Count; i++)
                            if (profile.Heroes[i].Def != null && profile.Heroes[i].Def.Stars >= 5) { subject = profile.Heroes[i]; break; }
                    }
                    if (subject != null)
                    {
                        subject.Level = session.HeroLevelCapOf(subject);
                        int need = StatMath.AscensionCopiesFor(session.Balance, subject.Ascension);
                        if (need > 0) subject.Copies = need + 1;
                        Debug.Log("PlayModeScreenshot: HERODETAIL ascend subject " + subject.Def.Name + " stars " + subject.Def.Stars
                                  + " copies " + subject.Copies + " blocker '" + session.AscensionBlocker(subject) + "'");
                    }
                    else Debug.LogWarning("PlayModeScreenshot: HERODETAIL no five star hero to seed for Ascend.");
                }
                else if (state != "Locked")
                {
                    // A four star hero the seed did not grant (it grants the strongest of each aspect, which are five stars),
                    // so the bar shows CONVERT and the level cap is the four star cap; else the strongest hero owned.
                    HeroDef four = null;
                    for (int i = 0; i < session.Content.Heroes.Count && four == null; i++)
                        if (session.Content.Heroes[i].Stars == 4 && !profile.Owns(session.Content.Heroes[i].Id)) four = session.Content.Heroes[i];
                    if (four != null)
                    {
                        subject = session.GrantHeroDirect(four, nowUnix);
                        if (subject != null) subject.Level = Math.Max(1, Math.Min(20, session.HeroLevelCapOf(subject) - 1));
                    }
                    if (subject == null)
                    {
                        int best = -1;
                        for (int i = 0; i < profile.Heroes.Count; i++)
                        {
                            HeroInstance h = profile.Heroes[i];
                            if (h.Def != null && h.Power > best) { best = h.Power; subject = h; }
                        }
                    }
                    if (subject != null) Debug.Log("PlayModeScreenshot: HERODETAIL subject " + subject.Def.Name + " stars " + subject.Def.Stars + " level " + subject.Level);
                }

                if (subject != null)
                {
                    // Armour worn: one rolled piece per slot in the hero's own aspect (the drop roll is a chance gate,
                    // so the roller is called directly, as the item screens' seed does), put on through EquipArmor.
                    ArmorConfig armorConfig = session.Content.Armor;
                    if (armorConfig != null && armorConfig.IsUsable)
                    {
                        int armorSeed = 580000;
                        for (int s = 0; s < ArmorInfo.AllSlots.Length; s++)
                        {
                            ArmorPiece piece = ArmorRoller.Roll(armorConfig, ArmorInfo.AllSlots[s], (ArmorTemper)(s % 4), subject.Def.Aspect, armorSeed++);
                            if (piece == null) continue;
                            piece.Uid = profile.AllocateArmorUid();
                            profile.OwnedArmor.Add(piece);
                            session.EquipArmor(subject, piece.Uid);
                        }
                    }
                    Debug.Log("PlayModeScreenshot: HERODETAIL armor worn " + profile.EquippedArmorOf(subject).Count
                              + " owned " + profile.OwnedArmor.Count + " config " + (armorConfig != null && armorConfig.IsUsable) + " aspect " + subject.Def.Aspect);
                }

                if (state == "Locked")
                {
                    HeroDef locked = null;
                    for (int i = 0; i < session.Content.Heroes.Count && locked == null; i++)
                    {
                        HeroDef d = session.Content.Heroes[i];
                        if (!profile.Owns(d.Id) && d.Stars == 4) locked = d;
                    }
                    for (int i = 0; i < session.Content.Heroes.Count && locked == null; i++)
                        if (!profile.Owns(session.Content.Heroes[i].Id)) locked = session.Content.Heroes[i];
                    if (locked == null)
                    {
                        Debug.LogError("PlayModeScreenshot: HERODETAIL no unowned hero for Locked. Skipping.");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    app.Router.HeroDetail.SetLockedHero(locked);
                }
                else if (subject != null) app.Router.HeroDetail.SetHero(subject);
                else
                {
                    Debug.LogError("PlayModeScreenshot: HERODETAIL no subject for " + name + ". Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                app.Router.Show(ScreenId.HeroDetail);
                Debug.Log("PlayModeScreenshot: showing " + name + ", HeroDetailA2Switch.Enabled=" + HeroDetailA2Switch.Enabled);
                return;
            }

            if (frame == SelectAt)
            {
                Canvas.ForceUpdateCanvases();
                if (!legacy)
                {
                    int tab = state == "Skills" || state == "Locked" ? HeroDetailPick.TabSkills
                            : state == "Gear" ? HeroDetailPick.TabGear : HeroDetailPick.TabStats;
                    app.Router.HeroDetail.ApplyCaptureStateA2(tab, state == "Skills" || state == "Locked" ? 1 : 0);
                    Debug.Log("PlayModeScreenshot: " + name + " tab " + HeroDetailPick.TabLabel(tab) + ", IsA2=" + app.Router.HeroDetail.IsA2);
                }
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (frame == ShotAt)
            {
                if (!legacy)
                {
                    Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
                    UnityEngine.UI.Text[] texts = app.Router.HeroDetail.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                    Dictionary<string, int> byFont = new Dictionary<string, int>();
                    int smallest = int.MaxValue;
                    for (int i = 0; i < texts.Length; i++)
                    {
                        string fontName = texts[i].font != null ? texts[i].font.name : "none";
                        int n;
                        byFont.TryGetValue(fontName, out n);
                        byFont[fontName] = n + 1;
                        if (!fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                            Debug.Log("PlayModeScreenshot: HERODETAIL FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/"
                                      + texts[i].name + " text '" + texts[i].text + "' active=" + texts[i].gameObject.activeInHierarchy);
                        if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                        {
                            int size = texts[i].resizeTextForBestFit ? texts[i].resizeTextMinSize : texts[i].fontSize;
                            if (size < smallest) smallest = size;
                            if (size < 22)
                                Debug.Log("PlayModeScreenshot: HERODETAIL SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/"
                                          + texts[i].name + " '" + texts[i].text + "'");
                        }
                    }
                    string summary = "";
                    foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
                    Debug.Log("PlayModeScreenshot: HERODETAIL FONTS on screen (" + texts.Length + " Text components): " + summary.Trim()
                              + ", smallest active size " + smallest);
                }
                UnityEngine.UI.Graphic[] graphics = app.Router.HeroDetail.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
                int live = 0;
                for (int i = 0; i < graphics.Length; i++) if (graphics[i].gameObject.activeInHierarchy && graphics[i].color.a > 0.01f) live++;
                Debug.Log("PlayModeScreenshot: HERODETAIL GRAPHICS " + name + " active visible " + live);
                Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        // ================================================================== R71: the hero idle loop on Hero Detail
        //
        // Four states of the A2 Hero Detail left card, one drawn hero and one pending hero, each on STATS and SKILLS:
        //
        //   Screen:HeroIdleDrawnStats / HeroIdleDrawnSkills     a hero with drawn art (Kael)
        //   Screen:HeroIdlePendingStats / HeroIdlePendingSkills a hero whose art is pending (the first unowned pending 4 star)
        //
        //   Screen:HeroIdleDrawnProbe     Kael on STATS: logs the uvRect the idle tile shows at 0, 0.4, 0.8 and 1.2 s and
        //                                 that the frame wraps at the clip length; no PNG unless it passes
        //   Screen:HeroIdleDrawnTimedB    Kael on STATS: shoots the tile when the loop has run 1.0 s (file ...TimedA) and again
        //                                 0.4 s later (file ...TimedB), so the two stills differ by 12 frames of the loop
        //
        // They seed the scratch identity only and nothing is saved. A still cannot show motion, hence the probe and the twins.
        // Time.captureFramerate is 30 for these, so the clock of the view is the frame count and the 0.4 s gap is exact.

        private const string R71DrawnHeroId = "kael_the_unyielding";

        // R73: more drawn heroes on STATS, picked by how different their measured fill is (Tools/hero-idle-fit.py): Aeron (least
        // headroom), Brenna (the one 360 x 360 cell) and Kiva (the most headroom of the drawn heroes shot). Each rides in the target name.
        private static string R73HeroId(string name)
        {
            if (name == "HeroIdleAeronStats") return "aeron_the_unbroken_stride";
            if (name == "HeroIdleBrennaStats") return "brenna_the_remaining_wall";
            if (name == "HeroIdleKivaStats") return "kiva_the_forsaken_oath";
            // R76: one drawn hero for each aspect the R73 four do not cover (Ember is Kael, Gale Aeron, Verdant Brenna): Tide, Umbra, Lumen.
            if (name == "HeroIdleTideStats") return "talren_the_wayfinder";
            if (name == "HeroIdleUmbraStats") return "darian_the_hidden_bulwark";
            if (name == "HeroIdleLumenStats") return "caldus_the_appointed_guard";
            return null;
        }

        private static bool IsR71Target(string name)
        {
            return R73HeroId(name) != null || name == "HeroIdleDrawnStats" || name == "HeroIdleDrawnSkills"
                   || name == "HeroIdlePendingStats" || name == "HeroIdlePendingSkills"
                   || name == "HeroIdleDrawnProbe" || name == "HeroIdleDrawnTimedB";
        }

        private static void PumpR71(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int SelectAt = ShowAt + 70;
            const int ShotAt = ShowAt + 150;
            if (frame < ShowAt) return;
            string r73Id = R73HeroId(name);
            bool drawn = r73Id != null || name.StartsWith("HeroIdleDrawn", StringComparison.Ordinal);
            string drawnId = r73Id != null ? r73Id : R71DrawnHeroId;
            bool skills = name.EndsWith("Skills", StringComparison.Ordinal);

            if (frame == ShowAt)
            {
                Time.captureFramerate = 30;
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                GameSession session = app.Session;
                PlayerProfile fresh = GameSession.CreateNewProfile(session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                R55Seed(app, "Pick");
                session = app.Session;
                PlayerProfile profile = session.Profile;
                profile.Gold = 100000;
                long nowUnix = TimeUtil.NowUnix();

                HeroDef def = null;
                for (int i = 0; i < session.Content.Heroes.Count && def == null; i++)
                {
                    HeroDef d = session.Content.Heroes[i];
                    if (drawn ? d.Id == drawnId
                              : d.Stars == 4 && d.Visual != null && d.Visual.SpritePending && !profile.Owns(d.Id)) def = d;
                }
                HeroInstance subject = null;
                if (def != null)
                {
                    for (int i = 0; i < profile.Heroes.Count && subject == null; i++)
                        if (profile.Heroes[i].DefId == def.Id) subject = profile.Heroes[i];
                    if (subject == null) subject = session.GrantHeroDirect(def, nowUnix);
                }
                if (subject == null)
                {
                    Debug.LogError("PlayModeScreenshot: HEROIDLE no subject for " + name + ". Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                subject.Level = Math.Max(1, Math.Min(20, session.HeroLevelCapOf(subject) - 1));
                Debug.Log("PlayModeScreenshot: HEROIDLE subject " + subject.Def.Name + " id " + subject.Def.Id + " stars " + subject.Def.Stars
                          + " spritePending " + subject.Def.Visual.SpritePending + " sprite '" + subject.Def.Visual.Sprite + "'");
                app.Router.HeroDetail.SetHero(subject);
                app.Router.Show(ScreenId.HeroDetail);
                return;
            }

            if (frame == SelectAt)
            {
                Canvas.ForceUpdateCanvases();
                int tab = skills ? HeroDetailPick.TabSkills : HeroDetailPick.TabStats;
                app.Router.HeroDetail.ApplyCaptureStateA2(tab, 0);
                Debug.Log("PlayModeScreenshot: " + name + " tab " + HeroDetailPick.TabLabel(tab) + ", IsA2=" + app.Router.HeroDetail.IsA2);
                return;
            }

            if (name == "HeroIdleDrawnProbe" || name == "HeroIdleDrawnTimedB")
            {
                if (frame < SelectAt + 2) return;
                HeroIdleView view = app.Router.HeroDetail.IdleViewForCapture;
                if (view == null)
                {
                    if (frame > ShotAt) { Debug.LogError("PlayModeScreenshot: HEROIDLE no idle view on the tile for " + name + ". FAILED."); SessionState.SetInt(StageKey, slot + 1); }
                    return;
                }
                if (name == "HeroIdleDrawnProbe") { R71Probe(view, name, frame, slot); return; }
                R71Timed(view, name, frame, slot);
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (frame == ShotAt)
            {
                HeroIdleView still = app.Router.HeroDetail.IdleViewForCapture;
                Debug.Log("PlayModeScreenshot: HEROIDLE tile " + (still != null ? "plays the idle loop, frame " + still.LocalFrame + " of " + still.FrameCount
                          + ", uvRect " + R71Uv(still.UvRect) : "shows the still portrait"));
                Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        private static string R71Uv(Rect r)
        {
            return "(" + r.x.ToString("0.0000", CultureInfo.InvariantCulture) + ", " + r.y.ToString("0.0000", CultureInfo.InvariantCulture)
                   + ", " + r.width.ToString("0.0000", CultureInfo.InvariantCulture) + ", " + r.height.ToString("0.0000", CultureInfo.InvariantCulture) + ")";
        }

        private static bool R71SameUv(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) < 1e-5f && Mathf.Abs(a.y - b.y) < 1e-5f && Mathf.Abs(a.width - b.width) < 1e-5f && Mathf.Abs(a.height - b.height) < 1e-5f;
        }

        /// <summary>The uvRect probe: the view is stopped (so the live Update does not add time), restarted, and driven by hand to
        /// 0, 0.4, 0.8 and 1.2 s. It passes only when at least three of the four cells differ and the frame wraps at the clip length.</summary>
        private static void R71Probe(HeroIdleView view, string name, int frame, int slot)
        {
            view.enabled = false;
            view.Restart();
            float[] times = { 0f, 0.4f, 0.8f, 1.2f };
            Rect[] seen = new Rect[times.Length];
            int[] frames = new int[times.Length];
            float at = 0f;
            for (int i = 0; i < times.Length; i++)
            {
                if (i > 0) { view.Tick(times[i] - at); at = times[i]; }
                seen[i] = view.UvRect;
                frames[i] = view.LocalFrame;
                Debug.Log("PlayModeScreenshot: HEROIDLE PROBE t=" + times[i].ToString("0.0", CultureInfo.InvariantCulture) + "s frame " + frames[i] + " of " + view.FrameCount
                          + " uvRect " + R71Uv(seen[i]));
            }
            int distinct = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                bool dup = false;
                for (int k = 0; k < i; k++) if (R71SameUv(seen[i], seen[k])) dup = true;
                if (!dup) distinct++;
            }
            // The wrap: half a frame short of the end is the last frame, one frame later it is the first frame of the next pass.
            float fps = view.FrameCount / view.Duration;
            view.Restart();
            view.Tick(view.Duration - 0.5f / fps);
            int lastFrame = view.LocalFrame;
            int wrapsBefore = view.Wraps;
            view.Tick(1f / fps);
            bool wrapped = lastFrame == view.FrameCount - 1 && wrapsBefore == 0 && view.Wraps == 1 && view.LocalFrame == 0;
            Debug.Log("PlayModeScreenshot: HEROIDLE PROBE wrap: last frame " + lastFrame + ", then frame " + view.LocalFrame + ", wraps " + view.Wraps
                      + ", clip " + view.FrameCount + " frames, " + view.Duration.ToString("0.000", CultureInfo.InvariantCulture) + " s per pass");
            bool ok = distinct >= 3 && wrapped;
            Debug.Log("PlayModeScreenshot: HEROIDLE PROBE distinct " + distinct + " of 4, wrap " + (wrapped ? "ok" : "BAD") + " -> " + (ok ? "PASS" : "FAILED"));
            if (!ok) { SessionState.SetInt(StageKey, slot + 1); return; }
            view.Restart();
            Shoot(name, frame, slot);
        }

        /// <summary>The timed twins: one still when the loop of the tile has run 1.0 s, a second 0.4 s later. The clock of the view is
        /// the frame count (captureFramerate 30), so the two stills are twelve frames of the loop apart.</summary>
        private static void R71Timed(HeroIdleView view, string name, int frame, int slot)
        {
            const string KeyA = "PlayModeScreenshot.R71TimedA";
            const string KeyAFrame = "PlayModeScreenshot.R71TimedAFrame";
            if (view.Age < 0.5f) SessionState.SetInt(KeyA, 0);
            if (SessionState.GetInt(KeyA, 0) == 0)
            {
                if (view.Age < 1.0f) { KeepGameViewFresh(frame); return; }
                string fileA = "screen_HeroIdleDrawnTimedA" + SessionState.GetString(SuffixKey, "") + ".png";
                ButtonHierarchyCheck.Report(fileA);
                ScreenCapture.CaptureScreenshot(OutputPath(fileA), 1);
                SessionState.SetInt(KeyA, 1);
                SessionState.SetInt(KeyAFrame, view.LocalFrame);
                Debug.Log("PlayModeScreenshot: HEROIDLE TIMED A requested " + fileA + " at loop age " + view.Age.ToString("0.000", CultureInfo.InvariantCulture)
                          + " s, frame " + view.LocalFrame + " of " + view.FrameCount + ", uvRect " + R71Uv(view.UvRect));
                return;
            }
            if (view.Age < 1.4f) { KeepGameViewFresh(frame); return; }
            Debug.Log("PlayModeScreenshot: HEROIDLE TIMED B at loop age " + view.Age.ToString("0.000", CultureInfo.InvariantCulture)
                      + " s, frame " + view.LocalFrame + " of " + view.FrameCount + " (A was frame " + SessionState.GetInt(KeyAFrame, -1) + "), uvRect " + R71Uv(view.UvRect));
            Shoot(name, frame, slot);
        }

        // ================================================================== F1: the fusion ceremony
        //
        // A filmstrip of the ceremony that plays a conversion on the Fusion page, on a fresh profile on the scratch identity
        // with the convert tab's fodder granted (FusionConvertSubject) and a recipe offered the way a player taps it:
        //
        //   Screen:CeremonyLegacy   FusionCeremonySwitch forced off: the old one tap CONVERT, shot with its toast
        //   Screen:CeremonyHold     the ring part way round the CONVERT Primary (the Commit phase, drawn without a finger)
        //   Screen:CeremonyNNN      a real conversion, then the ceremony held at NNN hundredths of a second on its own clock
        //
        // Every conversion here is GameSession.Convert through the page's own path; the result is whatever the roll gives,
        // so the hero differs between shots. Each commit logs whether the save on disk already holds the result.

        // R85 closes F1's unverified paths with three more families, each frozen at NNN hundredths:
        //   Screen:CeremonyDupNNN    the profile first owns every five-star of the target aspect, so the roll is a DUPLICATE
        //   Screen:CeremonyMannNNN   a real conversion, then the reveal replayed for a stand-in hero with no drawn art
        //                            (no fusable five-star lacks art today, so no roll reaches the mannequin)
        //   Screen:CeremonySkipNNN   a real conversion, frozen at NNN, then one Skip: before 0.80 s it must not move
        // Every ceremony commit also copies the save on disk to Tools/Screenshots/kill/<name>.json in the commit frame: that
        // file is what a kill mid-ceremony leaves, and DevHarness --reload-save reloads it headless.

        private static bool IsF1Target(string name)
        {
            if (name == "CeremonyLegacy" || name == "CeremonyHold") return true;
            if (!name.StartsWith("Ceremony")) return false;
            string rest = name.Substring(8);
            if (rest.StartsWith("Dup")) rest = rest.Substring(3);
            else if (rest.StartsWith("Mann") || rest.StartsWith("Skip")) rest = rest.Substring(4);
            return IsThreeDigits(rest);
        }

        private static bool IsThreeDigits(string s)
        {
            return s.Length == 3 && char.IsDigit(s[0]) && char.IsDigit(s[1]) && char.IsDigit(s[2]);
        }

        /// <summary>The ceremony clock time a filmstrip target freezes at: its last three digits, in hundredths.</summary>
        private static float CeremonyFreezeAt(string name)
        {
            return int.Parse(name.Substring(name.Length - 3), CultureInfo.InvariantCulture) / 100f;
        }

        /// <summary>R85: the save on disk, copied in the frame the ceremony starts. Nothing writes the save again before
        /// CONTINUE, so this file is exactly what a kill mid-ceremony leaves behind. Logs the in-memory figures it must match.</summary>
        private static void CeremonyKillSnapshot(GameApp app, string name, string subjectUid)
        {
            string dir = Path.Combine(Application.dataPath, "../Tools/Screenshots/kill");
            Directory.CreateDirectory(dir);
            string to = Path.GetFullPath(Path.Combine(dir, name + ".json"));
            File.Copy(SaveService.FilePath, to, true);
            PlayerProfile p = app.Session.Profile;
            int copies = 0;
            string subject = "";
            for (int i = 0; i < p.Heroes.Count; i++)
            {
                copies += p.Heroes[i].Copies;
                if (p.Heroes[i].Uid == subjectUid)
                    subject = ", subject " + p.Heroes[i].DefId + " tier " + p.Heroes[i].Ascension + " copies " + p.Heroes[i].Copies
                              + " talent slots " + p.Heroes[i].TalentSlotsUnlocked;
            }
            Debug.Log("PlayModeScreenshot: KILL SNAPSHOT " + name + " -> " + to + ", in memory: heroes " + p.Heroes.Count
                      + ", copies " + copies + subject);
        }

        /// <summary>R85: a hero with no drawn art and no portrait, the highest stars first, to stand in for a five-star whose
        /// art has not landed. Null when every hero has art.</summary>
        /// <summary>R85: the stand-in for CeremonyMannNNN. The reveal's no-art path is the branch with no idle loop, taken
        /// for a hero whose body sprite is pending: it draws PortraitFrame, which is the tinted mannequin only when the hero
        /// has no portrait either. A hero with neither is preferred; every hero has a portrait today, so the fallback is the
        /// highest-star hero with a pending body, and the log says which of the two the shot shows.</summary>
        private static HeroDef CeremonyStandIn(GameApp app)
        {
            HeroDef best = null;
            bool bestBare = false;
            List<HeroDef> heroes = app.Session.Content.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroDef def = heroes[i];
                bool pending = def.Visual == null || def.Visual.SpritePending;
                if (!pending) continue;
                bool bare = !Widgets.HasPortraitArt(def);
                if (best == null || (bare && !bestBare) || (bare == bestBare && def.Stars > best.Stars)) { best = def; bestBare = bare; }
            }
            return best;
        }

        private static int F1Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            int at = name.IndexOf('@');
            if (at >= 0) name = name.Substring(0, at);
            if (!IsF1Target(name)) return 0;
            return name == "CeremonyLegacy" ? 2 : 1;
        }

        private static void PumpF1(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int OfferAt = ShowAt + 30;
            const int CommitAt = ShowAt + 70;
            const int ShotAt = ShowAt + 140;
            if (frame < ShowAt) return;

            if (frame == ShowAt)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " converts heroes, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                GameSession session = app.Session;
                PlayerProfile fresh = GameSession.CreateNewProfile(session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                HeroInstance subject = FusionConvertSubject(app);
                if (subject == null)
                {
                    Debug.LogError("PlayModeScreenshot: no convert subject for " + name + ". Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                if (name.StartsWith("CeremonyDup"))
                {
                    // Every five-star the roll can land on is owned first, so whatever it rolls is a DUPLICATE.
                    List<HeroDef> pool = app.Session.ConversionPool(subject.Def.Aspect);
                    for (int i = 0; i < pool.Count; i++)
                        if (!app.Session.Profile.Owns(pool[i].Id)) app.Session.GrantHeroDirect(pool[i], 0);
                    Debug.Log("PlayModeScreenshot: CEREMONY " + name + " owns all " + pool.Count + " five-stars of " + subject.Def.Aspect
                              + ", so the roll can only be a DUPLICATE");
                }
                app.Router.Fusion.ShowHero(subject);
                app.Router.Show(ScreenId.Fusion);
                Debug.Log("PlayModeScreenshot: showing " + name + ", FusionCeremonySwitch.Enabled=" + FusionCeremonySwitch.Enabled
                          + ", target " + subject.Def.Aspect);
                return;
            }

            if (frame == OfferAt)
            {
                int bodies = app.Router.Fusion.CaptureOfferRecipe();
                Debug.Log("PlayModeScreenshot: CEREMONY " + name + " offered " + bodies + " bodies");
                return;
            }

            if (frame == CommitAt)
            {
                Canvas.ForceUpdateCanvases();
                if (name == "CeremonyHold")
                {
                    bool shown = app.Router.Fusion.CaptureHold(0.6f);
                    Debug.Log("PlayModeScreenshot: CEREMONY " + name + " hold ring at 60 percent, shown=" + shown);
                    return;
                }
                int memoryBefore = app.Session.Profile.Heroes.Count;
                PlayerProfile diskBefore = SaveService.Load(app.Session.Content);
                int diskBeforeCount = diskBefore != null ? diskBefore.Heroes.Count : -1;
                float at = name == "CeremonyLegacy" ? 0f : CeremonyFreezeAt(name);
                Emberfall.UI.Ceremony.CeremonyPlayer ceremony = app.Router.Fusion.CaptureCommit(at);
                // The kill test without the kill: the save on disk is read back in the same frame the conversion ran.
                PlayerProfile disk = SaveService.Load(app.Session.Content);
                int diskCount = disk != null ? disk.Heroes.Count : -1;
                int memoryAfter = app.Session.Profile.Heroes.Count;
                Debug.Log("PlayModeScreenshot: CEREMONY " + name + " committed, playing=" + (ceremony != null)
                          + (ceremony != null ? ", frozen at " + at.ToString("0.00") + " s, phase " + ceremony.Phase
                             + ", inputs " + ceremony.InputCount + ", idle loop " + ceremony.HasIdleLoop : "")
                          + ", heroes in memory " + memoryBefore + " -> " + memoryAfter + ", heroes in the save on disk " + diskBeforeCount + " -> " + diskCount
                          + (ceremony != null ? (diskCount == memoryAfter ? " (SAVED BEFORE THE CEREMONY)" : " (NOT YET SAVED)") : " (legacy: queued save)")
                          + (ceremony != null ? ", tag " + ceremony.Tag : ""));
                if (ceremony == null) return;
                CeremonyKillSnapshot(app, name, "");
                if (name.StartsWith("CeremonySkip")) CeremonySkipProbe(name, ceremony);
                if (name.StartsWith("CeremonyMann"))
                {
                    HeroDef standIn = CeremonyStandIn(app);
                    Emberfall.UI.Ceremony.CeremonyPlayer replay = standIn != null ? app.Router.Fusion.CaptureStandInReveal(standIn, at) : null;
                    bool mannequin = false;
                    if (replay != null)
                        foreach (UnityEngine.UI.Image image in replay.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                            if (image.name == "Mannequin" && image.gameObject.activeInHierarchy) mannequin = true;
                    Debug.Log("PlayModeScreenshot: CEREMONY " + name + " stand-in reveal "
                              + (standIn != null ? standIn.Name + " (" + standIn.Stars + " stars, body sprite pending, "
                                 + (Widgets.HasPortraitArt(standIn) ? "has a portrait" : "no portrait") + ")" : "none, every hero has a body sprite")
                              + (replay != null ? ", frozen at " + replay.Time.ToString("0.00") + " s, phase " + replay.Phase
                                 + ", idle loop " + replay.HasIdleLoop + ", mannequin drawn " + mannequin : ""));
                }
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (frame == ShotAt)
            {
                Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        // ================================================================== F2: the ascension ceremony
        //
        // A filmstrip of the ceremony that plays an ascension on the Fusion page's ASCEND tab, on a fresh profile on the
        // scratch identity with a tier 0 five-star at its cap and the copies its next tier costs (FusionAscendSubject):
        //
        //   Screen:AscendCeremonyLegacy   AscensionCeremonySwitch forced off: the old one tap ASCEND, shot with its toast
        //   Screen:AscendCeremonyHold     the ring part way round the ASCEND Primary (the Commit phase, drawn without a finger)
        //   Screen:AscendNNN              a real ascension, then the ceremony held at NNN hundredths of a second on its own clock
        //
        // Every ascension here is GameSession.Ascend through the page's own path. Each commit logs the hero's tier in memory
        // and in the save on disk, read back in the same frame, so the log says whether the step was saved before the ceremony.

        // R85 closes F2's unverified paths with two more families, each frozen at NNN hundredths:
        //   Screen:AscendTopNNN    a tier 1 five-star at its cap holding the copies its next step costs: the tier 1 to 2
        //                          step, the top tier, several copies rising side by side, and talent III opening
        //   Screen:AscendSkipNNN   the tier 0 to 1 ascension frozen at NNN, then one Skip: before 0.80 s it must not move

        private static bool IsF2Target(string name)
        {
            if (name == "AscendCeremonyLegacy" || name == "AscendCeremonyHold") return true;
            if (!name.StartsWith("Ascend")) return false;
            string rest = name.Substring(6);
            if (rest.StartsWith("Top")) rest = rest.Substring(3);
            else if (rest.StartsWith("Skip")) rest = rest.Substring(4);
            return IsThreeDigits(rest);
        }

        /// <summary>R85: one tap on a ceremony frozen at a clock time. Before CeremonyTiming.SkipAfter it must not move; from it
        /// on, it lands on the aftermath. Logs the clock before and after so the rule is read off the run, not the source.</summary>
        private static void CeremonySkipProbe(string name, Emberfall.UI.Ceremony.CeremonyPlayer ceremony)
        {
            float before = ceremony.Time;
            ceremony.Skip();
            float after = ceremony.Time;
            bool moved = after != before;
            Debug.Log("PlayModeScreenshot: SKIP " + name + " tap at " + before.ToString("0.00") + " s -> " + after.ToString("0.00")
                      + " s, phase " + ceremony.Phase + ", " + (moved ? "skipped" : "did not skip")
                      + (moved == CeremonyTiming.CanSkip(before) ? " (AS THE 0.8 S RULE SAYS)" : " (AGAINST THE 0.8 S RULE)"));
        }

        /// <summary>R85: the subject for AscendTopNNN. The tier 0 subject takes its first step through GameSession.Ascend, is
        /// levelled to its tier 1 cap through LevelUpHero (gold seeded per level, as FusionAscendSubject does), and is granted
        /// the copies the next step costs through GrantHeroDirect. Nothing is set on the hero directly.</summary>
        private static HeroInstance AscendTopSubject(GameApp app, HeroInstance subject)
        {
            if (subject.Ascension == 0)
            {
                AscensionResult first = app.Session.Ascend(subject);
                if (!first.Success) Debug.LogWarning("PlayModeScreenshot: the first ascension was refused - " + first.Message);
            }
            for (int guard = 0; guard < 100 && subject.Level < app.Session.HeroLevelCapOf(subject); guard++)
            {
                app.Session.Profile.Gold += app.Session.LevelUpCost(subject);
                app.Session.LevelUpHero(subject, 1);
            }
            for (int guard = 0; guard < 12 && app.Session.AscensionBlocker(subject) != null; guard++)
                app.Session.GrantHeroDirect(subject.Def, 0);
            Debug.Log("PlayModeScreenshot: ASCEND top subject " + subject.Def.Name + " tier " + subject.Ascension + " Level " + subject.Level
                      + " (cap " + app.Session.HeroLevelCapOf(subject) + "), copies " + subject.Copies + ", the step costs "
                      + app.Session.PreviewAscension(subject).CopiesNeeded + ", blocker " + (app.Session.AscensionBlocker(subject) ?? "none"));
            return subject;
        }

        private static int F2Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            int at = name.IndexOf('@');
            if (at >= 0) name = name.Substring(0, at);
            if (!IsF2Target(name)) return 0;
            return name == "AscendCeremonyLegacy" ? 2 : 1;
        }

        private static int F2DiskTier(GameApp app, string uid)
        {
            PlayerProfile disk = SaveService.Load(app.Session.Content);
            if (disk == null) return -1;
            for (int i = 0; i < disk.Heroes.Count; i++)
                if (disk.Heroes[i].Uid == uid) return disk.Heroes[i].Ascension;
            return -1;
        }

        private static void PumpF2(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int CommitAt = ShowAt + 60;
            const int ShotAt = ShowAt + 130;
            if (frame < ShowAt) return;

            if (frame == ShowAt)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " ascends a hero, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                GameSession session = app.Session;
                PlayerProfile fresh = GameSession.CreateNewProfile(session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                HeroInstance subject = FusionAscendSubject(app);
                if (subject == null)
                {
                    Debug.LogError("PlayModeScreenshot: no ascend subject for " + name + ". Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                if (name.StartsWith("AscendTop")) subject = AscendTopSubject(app, subject);
                // The copies were granted after the last save, so the disk is brought level with memory first, the way any
                // earlier action's queued save would have; the commit below then shows what the ascension itself wrote.
                app.SaveNow();
                SessionState.SetString(F2SubjectKey, subject.Uid);
                app.Router.Fusion.ShowHero(subject);
                app.Router.Show(ScreenId.Fusion);
                Debug.Log("PlayModeScreenshot: showing " + name + ", AscensionCeremonySwitch.Enabled=" + AscensionCeremonySwitch.Enabled
                          + ", subject " + subject.Def.Name + " tier " + subject.Ascension + " Level " + subject.Level
                          + ", blocker " + (app.Session.AscensionBlocker(subject) ?? "none"));
                return;
            }

            if (frame == CommitAt)
            {
                Canvas.ForceUpdateCanvases();
                if (name == "AscendCeremonyHold")
                {
                    bool shown = app.Router.Fusion.CaptureAscendHold(0.6f);
                    Debug.Log("PlayModeScreenshot: ASCEND " + name + " hold ring at 60 percent, shown=" + shown);
                    return;
                }
                string uid = SessionState.GetString(F2SubjectKey, "");
                HeroInstance hero = null;
                for (int i = 0; i < app.Session.Profile.Heroes.Count; i++)
                    if (app.Session.Profile.Heroes[i].Uid == uid) hero = app.Session.Profile.Heroes[i];
                int memoryBefore = hero != null ? hero.Ascension : -1;
                int diskBefore = F2DiskTier(app, uid);
                float at = name == "AscendCeremonyLegacy" ? 0f : CeremonyFreezeAt(name);
                Emberfall.UI.Ceremony.CeremonyPlayer ceremony = app.Router.Fusion.CaptureAscendCommit(at);
                // The kill test without the kill: the save on disk is read back in the same frame the ascension ran.
                int diskAfter = F2DiskTier(app, uid);
                int memoryAfter = hero != null ? hero.Ascension : -1;
                Debug.Log("PlayModeScreenshot: ASCEND " + name + " committed, playing=" + (ceremony != null)
                          + (ceremony != null ? ", frozen at " + at.ToString("0.00") + " s, phase " + ceremony.Phase
                             + ", inputs " + ceremony.InputCount + ", idle loop " + ceremony.HasIdleLoop + ", ascension " + ceremony.IsAscension : "")
                          + ", tier in memory " + memoryBefore + " -> " + memoryAfter + ", tier in the save on disk " + diskBefore + " -> " + diskAfter
                          + (ceremony != null ? (diskAfter == memoryAfter && memoryAfter > memoryBefore ? " (SAVED BEFORE THE CEREMONY)" : " (NOT YET SAVED)") : " (legacy: queued save)")
                          + (ceremony != null ? ", tag " + ceremony.Tag + ", talent slots " + (hero != null ? hero.TalentSlotsUnlocked : -1) : ""));
                if (ceremony == null) return;
                CeremonyKillSnapshot(app, name, uid);
                if (name.StartsWith("AscendSkip")) CeremonySkipProbe(name, ceremony);
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (frame == ShotAt)
            {
                Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        // ================================================================== R59: the Daily Orders screen
        //
        // Four states of the A2 Daily Orders screen, each with a Legacy twin that forces OrdersA2Switch off and shows the page
        // as it was before R59 on the same seeded profile (DailyLoopSwitch is forced on for all of them):
        //
        //   Screen:OrdersMixed     one order claimed, one finished and waiting, one part way, the login day waiting
        //   Screen:OrdersNothing   nothing claimable: orders part way, the login already taken
        //   Screen:OrdersChest     all five orders claimed, so the daily chest can be opened; the login taken
        //   Screen:OrdersLogin     orders part way, three login days taken, so day 4 is waiting
        //
        // The seed goes through DailyLoop calls on the clock the page reads and runs on the scratch identity only.
        // Each shot logs the fonts, the smallest size, the visible graphics and the buttons.

        private static bool IsR59Target(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            return core == "OrdersMixed" || core == "OrdersNothing" || core == "OrdersChest" || core == "OrdersLogin";
        }

        private static int R59Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR59Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        private static void SeedR59(GameApp app, string state)
        {
            GameSession session = app.Session;
            long now = TimeUtil.NowUnix();
            List<StageDef> stages = session.Content.AllStages;
            for (int i = 0; i < stages.Count && i < 16; i++) session.GrantBattleResult(stages[i], true, now);
            session.Profile.DailyLoop = new DailyLoopState();
            session.Profile.Gold += 5000;
            DailyLoop.Roll(session, now);

            switch (state)
            {
                case "Mixed":
                    FinishOrder(session, 0, now, 1f, true);
                    FinishOrder(session, 1, now, 1f, false);
                    FinishOrder(session, 2, now, 0.5f, false);
                    break;
                case "Nothing":
                    FinishOrder(session, 0, now, 0.67f, false);
                    FinishOrder(session, 2, now, 0.3f, false);
                    DailyLoop.ClaimCalendar(session, now);
                    break;
                case "Chest":
                    for (int i = 0; i < 5; i++) FinishOrder(session, i, now, 1f, true);
                    DailyLoop.ClaimCalendar(session, now);
                    break;
                case "Login":
                    for (int d = 3; d >= 1; d--) DailyLoop.ClaimCalendar(session, now - d * 86400L);
                    FinishOrder(session, 0, now, 0.4f, false);
                    FinishOrder(session, 2, now, 0.6f, false);
                    break;
            }
            app.RefreshHud();
            LoopBoard board = DailyLoop.Board(session, now);
            int ready = 0;
            for (int i = 0; i < board.Orders.Count; i++) if (board.Orders[i].CanClaim) ready++;
            Debug.Log("PlayModeScreenshot: ORDERS seeded " + state + ": orders ready " + ready + ", daily chest " + board.ChestCanClaim
                      + ", weekly chest " + board.WeeklyCanClaim + ", login " + board.CalendarCanClaim);
        }

        private static void PumpR59(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            const int ShotAt = ShowAt + 120;
            if (frame < ShowAt) return;
            bool legacy = name.EndsWith("Legacy");
            string state = name.Replace("Legacy", "").Replace("Orders", "");

            if (frame == ShowAt)
            {
                if (!EditorScratchIdentity.IsScratch)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                if (app.Router.Orders == null)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " needs the Orders page, and the daily loop is off. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                GameSession session = app.Session;
                PlayerProfile fresh = GameSession.CreateNewProfile(session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                SeedR59(app, state);
                app.Router.Show(ScreenId.Orders);
                Debug.Log("PlayModeScreenshot: showing " + name + ", OrdersA2Switch.Enabled=" + OrdersA2Switch.Enabled
                          + ", IsA2=" + app.Router.Orders.IsA2);
                return;
            }

            if (frame == ShotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame < ShotAt) KeepGameViewFresh(frame);
            if (frame == ShotAt)
            {
                UnityEngine.UI.Text[] texts = app.Router.Orders.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                Dictionary<string, int> byFont = new Dictionary<string, int>();
                int smallest = int.MaxValue;
                int shown = 0;
                for (int i = 0; i < texts.Length; i++)
                {
                    string fontName = texts[i].font != null ? texts[i].font.name : "none";
                    int n;
                    byFont.TryGetValue(fontName, out n);
                    byFont[fontName] = n + 1;
                    if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                        Debug.Log("PlayModeScreenshot: ORDERS FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/"
                                  + texts[i].name + " text '" + texts[i].text + "' active=" + texts[i].gameObject.activeInHierarchy);
                    if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                    {
                        shown++;
                        int size = texts[i].resizeTextForBestFit ? texts[i].resizeTextMinSize : texts[i].fontSize;
                        if (size < smallest) smallest = size;
                        if (!legacy && size < 22)
                            Debug.Log("PlayModeScreenshot: ORDERS SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/"
                                      + texts[i].name + " '" + texts[i].text + "'");
                    }
                }
                string summary = "";
                foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
                Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
                Debug.Log("PlayModeScreenshot: ORDERS FONTS " + name + " on screen (" + texts.Length + " Text components, " + shown + " with text): "
                          + summary.Trim() + ", smallest active size " + smallest);
                UnityEngine.UI.Graphic[] graphics = app.Router.Orders.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
                int live = 0;
                for (int i = 0; i < graphics.Length; i++) if (graphics[i].gameObject.activeInHierarchy && graphics[i].color.a > 0.01f) live++;
                UnityEngine.UI.Button[] buttons = app.Router.Orders.GetComponentsInChildren<UnityEngine.UI.Button>(false);
                int liveButtons = 0;
                for (int i = 0; i < buttons.Length; i++) if (buttons[i].gameObject.activeInHierarchy && buttons[i].interactable) liveButtons++;
                Debug.Log("PlayModeScreenshot: ORDERS GRAPHICS " + name + " active visible " + live + ", text with words " + shown + ", live buttons " + liveButtons);
                Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                          + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        private static void PumpR28b(GameApp app, string name, int frame, int slot)
        {
            const int ShowAt = 10;
            string state = SessionState.GetString(BattleStageKey, "");
            if (frame < ShowAt) return;

            if (name == "GuildLadder")
            {
                if (frame == ShowAt)
                {
                    R28bRestore();
                    Action<GuildDungeonLadderPresenter> overlay;
                    GuildDungeonBackends.Override = R28LadderStates.For(state, app.Session.Content, TimeUtil.NowUnix(), out overlay);
                    _r28bOverlay = overlay;
                    app.Router.Show(ScreenId.GuildDungeon);
                    Debug.Log("PlayModeScreenshot: showing the guild dungeon ladder, state " + state);
                }
                if (frame == ShowAt + 45 && _r28bOverlay != null) app.Router.GuildDungeon.ApplyForCapture(_r28bOverlay);
                if (frame == ShowAt + 70) Canvas.ForceUpdateCanvases();
                if (frame == ShowAt + 90) { Shoot(name, frame, slot); R28bRestore(); }
                return;
            }

            // The ad targets: the screen, the state, then the tap that reaches it.
            if (frame == ShowAt)
            {
                R28bRestore();
                if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " rewrites the profile, so it only runs on the scratch identity. Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                if (Array.IndexOf(R28bAdStates, state) < 0)
                {
                    Debug.LogError("PlayModeScreenshot: '" + state + "' is not an ad state (" + string.Join(", ", R28bAdStates) + "). Skipping.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                _r28bAdsWas = AdsSwitch.Enabled;
                _r28bAdsForced = true;
                AdsSwitch.Enabled = state != "hidden";
                SimulatedAdBackend sim = new SimulatedAdBackend();
                if (state == "notfinished") sim.FinishNext = false;
                if (state == "failed") sim.FailNext = true;
                AdBackends.Override = state == "playing" ? (IAdBackend)new R28HoldingAdBackend()
                                    : state == "refused" ? (IAdBackend)new R28RefusedAdBackend(app.Session) : sim;

                GameSession session = app.Session;
                long now = TimeUtil.NowUnix();
                // Nothing from an earlier target: no ad used today, no impression remembered.
                session.Profile.Ads.Placements.Clear();
                session.Profile.Ads.Impressions.Clear();
                session.Profile.Ads.ClockDay = 0;
                List<StageDef> stages = session.Content.AllStages;
                for (int i = 0; i < stages.Count && i < 16; i++) session.GrantBattleResult(stages[i], true, now);
                if (name == "StoneSweep")
                {
                    if (!ShowStoneSweep(app, session, now)) { SessionState.SetInt(StageKey, slot + 1); return; }
                }
                else if (name == "AdStage")
                {
                    // A repeat clear that paid the floor: the stage's paid repeats are used up today, and the screen is
                    // handed the clear itself.
                    StageDef stage = session.Content.GetStage("ch1_6");
                    if (stage == null) { Debug.LogError("PlayModeScreenshot: no stage ch1_6 for AdStage. Skipping."); SessionState.SetInt(StageKey, slot + 1); return; }
                    session.Profile.StageClearsToday[stage.Id] = session.RepeatFullClearsPerDay;
                    session.Profile.DailyResetUnix = session.DayStartUnix(now);
                    BattleRewards rewards = new BattleRewards();
                    rewards.Victory = true;
                    rewards.StageId = stage.Id;
                    rewards.FirstClear = false;
                    rewards.RepeatCapped = true;
                    app.Router.WaveResult.PrepareClearedForCapture(stage, rewards);
                    app.Router.Show(ScreenId.WaveResult, false);
                    app.RefreshHud();
                }
                else
                {
                    if (name == "AdClaim")
                    {
                        session.Profile.LastIdleClaimUnix = now - 5L * 3600L;
                        app.Router.Show(ScreenId.MainMenu);
                    }
                    else
                    {
                        ProvingBrandsStatus brands = session.PeekProvingBrands(now);
                        session.Profile.ProvingBrandsBanked = Math.Max(0, brands.Max - 2);
                        session.Profile.ProvingBrandsClockUnix = now;
                        app.Router.Show(ScreenId.Proving);
                    }
                    app.RefreshHud();
                }
                Debug.Log("PlayModeScreenshot: showing " + name + ", ad state " + state + " (AdsSwitch " + AdsSwitch.Enabled + ")");
                return;
            }

            RewardedAdBlock block = null;
            int t = frame;      // frames since the screen was ready, offset so that ShowAt is the moment it was shown
            if (name == "AdClaim")
            {
                if (frame < ShowAt + 6 && app.Router.Current != app.Router.MainMenu) app.Router.Show(ScreenId.MainMenu);
                if (frame == ShowAt + 6) app.Router.MainMenu.OpenLayerForCapture("claim");
                if (frame == ShowAt + 16) { app.Router.MainMenu.ClaimPopup.ClaimForCapture(); _r28bClaimedAt = Time.realtimeSinceStartup; }
                if (app.Router.MainMenu.ClaimPopup != null) block = app.Router.MainMenu.ClaimPopup.AdBlock;
            }
            else if (name == "AdProving")
            {
                if (frame < ShowAt + 20 && app.Router.Current != app.Router.Proving) app.Router.Show(ScreenId.Proving);
                block = app.Router.Proving.AdBlock;
            }
            else
            {
                block = app.Router.WaveResult.AdBlock;
            }

            int at = ShowAt + (name == "AdClaim" ? 30 : 20);      // the frame the screen is ready for the tap
            if (t == at && block != null && state != "ready" && state != "hidden") block.Watch();
            if (name == "StoneSweep" && t == at + 30) RaiseStoneSweepToast(app);
            if (t == at + 40) Canvas.ForceUpdateCanvases();
            // The claim's toast ("Collected ... gold") fades 2 seconds after it appears; the shot waits for that.
            bool toastGone = name != "AdClaim" || Time.realtimeSinceStartup - _r28bClaimedAt > 3.5f;
            if (t >= at + 60 && toastGone) { Shoot(name, frame, slot); R28bRestore(); }
        }

        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Offline, no cloud", false, 300)]
        public static void CaptureLadderOfflineNoCloud() { Begin("Screen:GuildLadder=offline-nocloud"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Offline, signed out (TRY AGAIN)", false, 301)]
        public static void CaptureLadderOfflineSignedOut() { Begin("Screen:GuildLadder=offline-signedout"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Unavailable, not in a guild", false, 302)]
        public static void CaptureLadderUnavailable() { Begin("Screen:GuildLadder=unavailable"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Loading", false, 303)]
        public static void CaptureLadderLoading() { Begin("Screen:GuildLadder=loading"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Error", false, 304)]
        public static void CaptureLadderError() { Begin("Screen:GuildLadder=error"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Guild of 4, cycle open", false, 305)]
        public static void CaptureLadderG4() { Begin("Screen:GuildLadder=g4-open"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Guild of 30, at the cycle cap", false, 306)]
        public static void CaptureLadderG30() { Begin("Screen:GuildLadder=g30-cap"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Guild of 12, cycle opened at 9", false, 307)]
        public static void CaptureLadderG12() { Begin("Screen:GuildLadder=g12-grew"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Changed guild after 15 attempts", false, 308)]
        public static void CaptureLadderChangedGuild() { Begin("Screen:GuildLadder=changed-guild"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/After floor 8", false, 309)]
        public static void CaptureLadderAfterFloor8() { Begin("Screen:GuildLadder=after-floor8"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Banner, refresh failed", false, 310)]
        public static void CaptureLadderBannerRefresh() { Begin("Screen:GuildLadder=banner-refresh"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Banner, offline", false, 311)]
        public static void CaptureLadderBannerOffline() { Begin("Screen:GuildLadder=banner-offline"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Banner, attempt refused", false, 312)]
        public static void CaptureLadderBannerRefused() { Begin("Screen:GuildLadder=banner-refused"); }
        [MenuItem("Emberfall/Capture/R28 screens/Guild dungeon ladder/Banner, cycle over", false, 313)]
        public static void CaptureLadderBannerCycleOver() { Begin("Screen:GuildLadder=banner-cycleover"); }

        [MenuItem("Emberfall/Capture/R46 screens/Guild dungeon ladder (seeded guild)", false, 400)]
        public static void CaptureGuildDungeon() { Begin("Screen:GuildDungeon"); }
        [MenuItem("Emberfall/Capture/R46 screens/Guild dungeon floor", false, 401)]
        public static void CaptureGuildFloor() { Begin("Screen:GuildFloor"); }
        [MenuItem("Emberfall/Capture/R46 screens/Guild dungeon result", false, 402)]
        public static void CaptureGuildDungeonResult() { Begin("Screen:GuildDungeonResult"); }
        [MenuItem("Emberfall/Capture/R46 screens/Guild dungeon boards", false, 403)]
        public static void CaptureGuildDungeonBoards() { Begin("Screen:GuildDungeonBoards"); }
        [MenuItem("Emberfall/Capture/R46 screens/Guild tech", false, 404)]
        public static void CaptureGuildTech() { Begin("Screen:GuildTech"); }
        [MenuItem("Emberfall/Capture/R46 screens/Bag", false, 405)]
        public static void CaptureBag() { Begin("Screen:Bag"); }

        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A1 idle claim/Hidden (ads off)", false, 320)]
        public static void CaptureAdClaimHidden() { Begin("Screen:AdClaim=hidden"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A1 idle claim/Ready", false, 321)]
        public static void CaptureAdClaimReady() { Begin("Screen:AdClaim=ready"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A1 idle claim/Playing", false, 322)]
        public static void CaptureAdClaimPlaying() { Begin("Screen:AdClaim=playing"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A1 idle claim/Granted", false, 323)]
        public static void CaptureAdClaimGranted() { Begin("Screen:AdClaim=granted"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A1 idle claim/Not finished", false, 324)]
        public static void CaptureAdClaimNotFinished() { Begin("Screen:AdClaim=notfinished"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A1 idle claim/Failed", false, 325)]
        public static void CaptureAdClaimFailed() { Begin("Screen:AdClaim=failed"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A1 idle claim/Refused", false, 326)]
        public static void CaptureAdClaimRefused() { Begin("Screen:AdClaim=refused"); }

        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A2 Proving/Hidden (ads off)", false, 330)]
        public static void CaptureAdProvingHidden() { Begin("Screen:AdProving=hidden"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A2 Proving/Ready", false, 331)]
        public static void CaptureAdProvingReady() { Begin("Screen:AdProving=ready"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A2 Proving/Playing", false, 332)]
        public static void CaptureAdProvingPlaying() { Begin("Screen:AdProving=playing"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A2 Proving/Granted", false, 333)]
        public static void CaptureAdProvingGranted() { Begin("Screen:AdProving=granted"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A2 Proving/Not finished", false, 334)]
        public static void CaptureAdProvingNotFinished() { Begin("Screen:AdProving=notfinished"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A2 Proving/Failed", false, 335)]
        public static void CaptureAdProvingFailed() { Begin("Screen:AdProving=failed"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A2 Proving/Refused", false, 336)]
        public static void CaptureAdProvingRefused() { Begin("Screen:AdProving=refused"); }

        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A3 stage cleared/Hidden (ads off)", false, 340)]
        public static void CaptureAdStageHidden() { Begin("Screen:AdStage=hidden"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A3 stage cleared/Ready", false, 341)]
        public static void CaptureAdStageReady() { Begin("Screen:AdStage=ready"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A3 stage cleared/Playing", false, 342)]
        public static void CaptureAdStagePlaying() { Begin("Screen:AdStage=playing"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A3 stage cleared/Granted", false, 343)]
        public static void CaptureAdStageGranted() { Begin("Screen:AdStage=granted"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A3 stage cleared/Not finished", false, 344)]
        public static void CaptureAdStageNotFinished() { Begin("Screen:AdStage=notfinished"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A3 stage cleared/Failed", false, 345)]
        public static void CaptureAdStageFailed() { Begin("Screen:AdStage=failed"); }
        [MenuItem("Emberfall/Capture/R28 screens/Rewarded ads/A3 stage cleared/Refused", false, 346)]
        public static void CaptureAdStageRefused() { Begin("Screen:AdStage=refused"); }

        // ================================================================== end of R28 screens (builder b)

        // PG2's capture (Screen:StoneSweep=hidden) rides the R28b pump but lives outside that block: it sweeps for real,
        // which the ad targets must never do.
        private static bool ShowStoneSweep(GameApp app, GameSession session, long now)
        {
            StageDef stage = session.Content.GetStage("ch1_1");
            if (stage == null) { Debug.LogError("PlayModeScreenshot: no stage ch1_1 for StoneSweep. Skipping."); return false; }
            session.Profile.StageClearsToday.Remove(stage.Id);
            BattleRewards rewards = session.SweepClearedStage(stage, 1, now);
            Debug.Log("PlayModeScreenshot: StoneSweep paid " + rewards.Stones + " Stones, " + rewards.Shards + " Lilies, victory " + rewards.Victory);
            app.Router.WaveResult.PrepareClearedForCapture(stage, rewards);
            app.Router.Show(ScreenId.WaveResult, false);
            app.RefreshHud();
            return true;
        }

        /// <summary>The toast is the sweep's own, from a second real sweep, raised late enough to still be up in the shot.</summary>
        private static void RaiseStoneSweepToast(GameApp app)
        {
            CampaignFlow.Sweep(app, app.Session.Content.GetStage("ch1_1"));
        }

        /// <summary>Where a capture lands, touching nothing. For a pump that looks for the file on later frames.</summary>
        private static string ShotPath(string fileName)
        {
            return Path.Combine(Application.dataPath, "../Tools/Screenshots/" + fileName);
        }

        /// <summary>
        /// The path to write a capture to. It DELETES an old file of that name, so call it only in the frame
        /// that requests the shot: PumpProving and PumpRecital once called it every frame and lost all four PNGs.
        /// </summary>
        private static string OutputPath(string fileName)
        {
            string path = ShotPath(fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path)) File.Delete(path);
            return path;
        }

        // ------------------------------------------------------------------ R84 memory walk

        /// <summary>
        /// R84: Screen:MemoryWalk is a session in one Play Mode run, logging a MEMORY PROBE line (MemoryProbe.Line) at each
        /// step so the trim can be read off the log: the Hub, a five hero battle (ch1_3) painted and late, the Hub after it, a
        /// second battle (ch2_4), the Hub, the Heroes grid, Hero Detail paged through up to eight heroes, the Hub. With
        /// +memoff the same walk runs on the old caches. The five hero line is the scratch identity's only (FieldLine).
        /// Each probe also shoots the frame, so the walk shows the screens it measured.
        /// </summary>
        private static void PumpMemoryWalk(int frame)
        {
            GameApp app = GameApp.Instance;
            if (frame < 20) return;
            if (app == null) { Debug.LogError("PlayModeScreenshot: GameApp.Instance never appeared."); Stop(); return; }
            int stage = SessionState.GetInt(StageKey, 0);
            if (stage == 0)
            {
                if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Debug.LogError("PlayModeScreenshot: MemoryWalk fields a line, so it only runs on the scratch identity. Stopping.");
                    Stop();
                    return;
                }
                app.Router.Show(ScreenId.MainMenu);
                SessionState.SetInt(StageKey, 1);
                return;
            }
            string tag = MemoryTrimSwitch.Enabled ? "memwalk" : "memwalk+memoff";
            List<HeroInstance> owned = app.Session.Profile.Heroes;
            switch (frame)
            {
                case 80: MemoryShot(tag, "01_hub_start"); break;
                case 100:
                    FieldLine(app.Session, WaveLine);
                    app.Router.Battle.SetStage(app.Session.Content.GetStage("ch1_3"));
                    app.Router.Show(ScreenId.Battle);
                    break;
                case 300: MemoryShot(tag, "02_battle1_painted"); break;
                case 700: MemoryShot(tag, "03_battle1_late"); break;
                case 720: app.Router.Show(ScreenId.MainMenu); break;
                case 820: MemoryShot(tag, "04_hub_after_battle1"); break;
                case 840:
                    app.Router.Battle.SetStage(app.Session.Content.GetStage("ch2_4"));
                    app.Router.Show(ScreenId.Battle);
                    break;
                case 1040: MemoryShot(tag, "05_battle2_painted"); break;
                case 1060: app.Router.Show(ScreenId.MainMenu); break;
                case 1160: MemoryShot(tag, "06_hub_after_battle2"); break;
                case 1180: app.Router.Show(ScreenId.Heroes); break;
                case 1240: MemoryShot(tag, "07_heroes"); break;
                case 1580: MemoryShot(tag, "08_hero_detail_paged"); break;
                case 1600: app.Router.Show(ScreenId.MainMenu); break;
                case 1700:
                    MemoryShot(tag, "09_hub_end");
                    Debug.Log("PlayModeScreenshot: MemoryWalk done, trims that unloaded " + MemoryTrim.Unloads + ".");
                    break;
                case 1760: Stop(); break;
            }
            // Hero Detail, one hero every 40 frames from 1260: SetHero then Show on the same screen, the paging path
            // (ScreenRouter.Show calls OnShow again, never OnHide), so only leaving the view lets its sheets go.
            if (frame >= 1260 && frame < 1580 && (frame - 1260) % 40 == 0 && owned != null && owned.Count > 0)
            {
                int index = (frame - 1260) / 40;
                if (index < owned.Count)
                {
                    app.Router.HeroDetail.SetHero(owned[index]);
                    app.Router.Show(ScreenId.HeroDetail);
                }
            }
        }

        private static void MemoryShot(string tag, string step)
        {
            Debug.Log(MemoryProbe.Line(tag + " " + step));
            string file = tag + "_" + step + ".png";
            ScreenCapture.CaptureScreenshot(OutputPath(file), 1);
            Debug.Log("PlayModeScreenshot: requested " + file);
        }

        // ------------------------------------------------------------------ Events target

        private static void PumpEvents(int frame)
        {
            int stage = SessionState.GetInt(StageKey, 0);

            if (stage == 0 && frame >= 10)
            {
                if (GameApp.Instance == null) { Debug.LogError("PlayModeScreenshot: GameApp.Instance never appeared."); Stop(); return; }
                PopulateEvents();
                SessionState.SetInt(StageKey, 1);
                stage = 1;
            }

            if (stage == 1 && frame == 40) Canvas.ForceUpdateCanvases();

            if (stage == 1 && frame == 45)
            {
                ScreenCapture.CaptureScreenshot(OutputPath("events_screen.png"), 1);
                Debug.Log("PlayModeScreenshot: captured events_screen.png");
                SessionState.SetInt(StageKey, 2);
            }

            if (stage == 2 && frame == 60) { Debug.Log("PlayModeScreenshot: done."); Stop(); }
        }

        /// <summary>
        /// Drives real GameSession activity - the same Summon/BuyRelic call sites a player's taps
        /// reach - rather than poking EventProgressEntry directly, so the screenshot is evidence
        /// the whole pipeline works, not just that the screen can render arbitrary numbers.
        /// </summary>
        private static void PopulateEvents()
        {
            GameApp app = GameApp.Instance;
            GameSession session = app.Session;
            ContentDatabase content = session.Content;
            long now = TimeUtil.NowUnix();

            session.Profile.Shards = 100000;
            session.Profile.RelicDust = 100000;

            EventDef rite = content.GetEvent("recollection_rite");
            if (rite != null)
                for (int i = 0; i < 6; i++) session.Summon(90000 + i, now);

            EventDef ledger = content.GetEvent("ledgers_week");
            if (ledger != null)
            {
                session.BuyRelic("warband_standard", now);
                session.BuyRelic("bastion_core", now);
            }

            if (rite != null && rite.Milestones.Count > 0)
                session.ClaimEventMilestone(rite.Id, rite.Milestones[0].Id);

            if (ledger != null && ledger.CurrencyRewards.Count > 0)
                session.RedeemEventCurrency(ledger.Id, ledger.CurrencyRewards[0].Cost);

            app.RefreshHud();
            app.Router.Show(ScreenId.Events);

            Debug.Log("PlayModeScreenshot: populated event progress and opened the Events screen.");
        }

        // ------------------------------------------------------------------ Recital target

        /// <summary>
        /// Two screenshots, not one: the Recital screen itself (floor, highest floor, Echoes,
        /// the cycle preview), then a real floor attempt caught mid-playback so the Aspect-band
        /// enemies actually on screen are visible, not just implied by the cycle strip. The battle
        /// is launched through the exact GameSession calls RecitalScreen.OnFight and
        /// BattleScreen.OnShow use (TryStartRecitalAttempt, SetRecitalFloor, Show(Battle)), so this
        /// is the real pipeline, not a shortcut around it.
        /// </summary>
        /// <summary>
        /// The Proving: its own screen, then a real match against the generated opponent.
        ///
        /// Mirrors PumpRecital deliberately, including the one thing that method's comment says it
        /// got wrong first: this PEEKS Brands and never spends them. BattleScreen.OnShow is the
        /// single spend point, and calling TryStartProvingAttempt here would spend one before
        /// OnShow spent a second for the same attempt - the double-spend that made the Recital
        /// capture bounce straight back to its own screen instead of ever fighting.
        ///
        /// Brands are topped up directly for exactly the reason PopulateRecitalLadder tops up
        /// Echoes and refuses to touch Gold: Proving fields did not exist on any save before this
        /// feature, so there is no prior real value here to protect. Standing, Valor and the
        /// pending opponent are left alone.
        /// </summary>
        private static void PumpProving(int frame)
        {
            int stage = SessionState.GetInt(StageKey, 0);
            GameApp app = GameApp.Instance;

            if (stage == 0 && frame >= 10)
            {
                if (app == null) { Debug.LogError("PlayModeScreenshot: GameApp.Instance never appeared."); Stop(); return; }
                int max = app.Session.Balance.ProvingBrandsMax;
                if (app.Session.Profile.ProvingBrandsBanked < max)
                {
                    app.Session.Profile.ProvingBrandsBanked = max;
                    app.Session.Profile.ProvingBrandsClockUnix = TimeUtil.NowUnix();
                }
                app.Router.Show(ScreenId.Proving);
                Debug.Log("PlayModeScreenshot: opened the Proving screen with " + max + " Brands.");
                SessionState.SetInt(StageKey, 1);
                stage = 1;
            }

            if (stage == 1 && frame == 60) Canvas.ForceUpdateCanvases();

            string screenPath = ShotPath("proving_screen.png");
            if (stage == 1 && frame == 70)
            {
                ScreenCapture.CaptureScreenshot(OutputPath("proving_screen.png"), 1);
                Debug.Log("PlayModeScreenshot: requested proving_screen.png");
                SessionState.SetInt(StageKey, 2);
            }

            if (stage == 2 && frame == 90)
            {
                long now = TimeUtil.NowUnix();
                if (app.Session.PeekProvingBrands(now).Banked > 0)
                {
                    BattleLoadout opponent = app.Session.CurrentProvingOpponent(now);
                    if (opponent != null && opponent.Units.Count > 0)
                    {
                        app.Router.Battle.SetProvingOpponent(opponent);
                        app.Router.Show(ScreenId.Battle);
                        Debug.Log("PlayModeScreenshot: launched a real Proving match against '"
                                + opponent.Label + "' (power " + opponent.PowerScore
                                + ", ghost=" + opponent.IsGhost + ").");
                    }
                    else Debug.LogWarning("PlayModeScreenshot: no opponent could be assembled.");
                }
                else Debug.LogWarning("PlayModeScreenshot: out of Brands, could not launch a match.");
                SessionState.SetInt(StageKey, 3);
            }

            // Frame 200, the same late landing PumpRecital had to move to: BuildWorld and
            // RunSimulation do not finish painting a freshly built 3D scene in the frame
            // Show(Battle) is called on, and an earlier capture catches solid black.
            string battlePath = ShotPath("proving_battle.png");
            if (stage == 3 && frame == 200)
            {
                ScreenCapture.CaptureScreenshot(OutputPath("proving_battle.png"), 1);
                Debug.Log("PlayModeScreenshot: requested proving_battle.png");
                SessionState.SetInt(StageKey, 4);
            }

            if (stage == 4)
            {
                bool bothExist = File.Exists(screenPath) && File.Exists(battlePath);
                if (bothExist || frame >= 400)
                {
                    Debug.Log("PlayModeScreenshot: done. screenExists=" + File.Exists(screenPath)
                            + " battleExists=" + File.Exists(battlePath));
                    Stop();
                }
            }
        }

        /// <summary>
        /// Every screen this project has, captured through one path: show it, let the canvas settle,
        /// photograph it, move on. "ALL" walks the whole list in one Play Mode session, which is the
        /// only way to get a comparable before/after set - eight separate sessions means eight
        /// separate domain reloads and eight chances for something to differ between shots.
        ///
        /// Battle is the one screen that needs more than Show(): BattleScreen.OnShow builds a 3D
        /// world and runs a simulation, so it is handed the player's next stage first and given the
        /// same long settle PumpRecital documents - BuildWorld and RunSimulation do not finish
        /// painting in the frame Show is called on, and an early capture catches solid black.
        ///
        /// Writes Tools/Screenshots/screen_{name}.png, one per screen.
        /// </summary>
        private static void PumpScreen(int frame, string which)
        {
            GameApp app = GameApp.Instance;
            if (app == null)
            {
                if (frame > 300) { Debug.LogError("PlayModeScreenshot: GameApp.Instance never appeared."); Stop(); }
                return;
            }

            // Every page the router owns, so "ALL" means all of them rather than the thirteen
            // that happened to have a target when this list was last written. The eight added
            // here - Campaign, Forge, Settings, Profile, Guild and its two sub-pages, Proving -
            // are pages a player reaches by tapping, and a page with no capture target is a page
            // whose layout nothing in this repository has ever looked at.
            string[] all = { "MainMenu", "Campaign", "Heroes", "HeroDetail", "Talents", "Formation", "Summon",
                             "Forge", "Inventory", "RelicShop", "Marketplace", "Events", "Recital", "Proving",
                             "Profile", "Account", "Friends", "FriendTeam", "Settings",
                             "Fusion", "FusionConvert",
                             "Guild", "GuildRequests", "GuildChat", "Battle", "Result",
                             "Claim", "Sheet", "Menu", "Gallery", "Dialog", "Toast", "ToastLong" };
            string[] list = which == "ALL" ? all : new string[] { which };

            // Per screen: show at (index * Step), capture at (index * Step + its settle).
            const int Step = 130;
            const int Settle = 90;

            // BATTLE IS THE ONE SCREEN A FRAME COUNT CANNOT TIME, and the comment above this
            // method has claimed for a while that it gets a longer settle than the rest. It did
            // not - every screen shared one constant - and the capture that caught it is why this
            // is a condition now rather than a number. At 90 frames the battle screen has painted,
            // the battle-start passives are mid-banner and the round label still reads PREPARING,
            // so THE TURN STRIP HAS NOT BEEN BUILT YET: the strip is rebuilt on RoundStart, and a
            // capture taken before the first round photographs a battlefield with no strip on it
            // and files that as the battle HUD.
            //
            // Raising the number did not fix it and could not. How long the opening runs is a
            // property of WHICH FIVE HEROES ARE DEPLOYED, because every BattleStart passive they
            // carry banners before the first round; 330 frames, five and a half seconds, was still
            // inside the preamble for the starting five. So Battle waits on
            // BattleScreen.RoundUnderway instead, which is the screen answering for itself.
            //
            // A floor and a ceiling are both still needed. The floor is Settle, because a freshly
            // built 3D scene does not paint in the frame Show is called on and an early shot
            // catches solid black. The ceiling stops a hang waiting forever: if no round ever
            // starts it shoots anyway, and that screenshot is itself the evidence.
            const int BattleWaitCeiling = 2400;
            const int BattlePaintDelay = 20;

            int slot = SessionState.GetInt(StageKey, 0);
            if (slot >= list.Length)
            {
                // Gated on the frame the LAST capture was requested on rather than on a frame
                // computed from the schedule - the schedule no longer has a fixed end, and
                // computing it is what stopped the previous run ten frames before its final write.
                if (frame > SessionState.GetInt(LastShotKey, 0) + 60)
                {
                    Debug.Log("PlayModeScreenshot: screen captures done.");
                    Stop();
                }
                return;
            }

            string name = list[slot];
            if (IsR28bTarget(name)) { PumpR28b(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsR46Target(name)) { PumpR46(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsR55Target(name)) { PumpR55(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsR57Target(name)) { PumpR57(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsR58Target(name)) { PumpR58(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsR71Target(name)) { PumpR71(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsR59Target(name)) { PumpR59(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsF1Target(name)) { PumpF1(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsF2Target(name)) { PumpF2(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (TapTests.IsTarget(name)) { TapTests.Pump(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            if (IsCinematicTarget(name)) { PumpCinematic(app, name, frame, Math.Min(slot, list.Length - 1)); return; }
            // R24: BattleSkin is Battle with Azure Kael, an owned test skin, worn by the line's first hero.
            bool skinBattle = name == "BattleSkin";
            if (skinBattle) name = "Battle";
            // R17: ChestResult is Result with a line that wins the stage, so the first clear of a wall
            // stage can be photographed with its chest on the result. Same pump, same name below.
            bool chestResult = name == "ChestResult";
            if (chestResult) name = "Result";
            // R47: ResultArmorDrop is Result with the armor drop row put on the spoils list, so the tile on the debrief can be seen.
            bool dropResult = name == "ResultArmorDrop";
            if (dropResult) name = "Result";
            int showAt = 10 + slot * Step;
            int shotAt = showAt + Settle;

            if (frame == showAt)
            {
                ScreenId id = ScreenId.MainMenu;
                switch (name)
                {
                    case "Campaign":
                    case "CampaignLegacy":
                    case "CampaignMid":
                    case "CampaignMidLegacy":
                    case "CampaignLate":
                    case "CampaignLateLegacy": id = ScreenId.Campaign; break;
                    case "Heroes": id = ScreenId.Heroes; break;
                    case "HeroDetail": id = ScreenId.HeroDetail; break;
                    case "Talents":
                    case "TalentsA2Default":
                    case "TalentsA2Runnable":
                    case "TalentsA2Locked":
                    case "TalentsA2Costly":
                    case "TalentsA2Hero":
                    case "TalentsA2DefaultLegacy":
                    case "TalentsA2RunnableLegacy":
                    case "TalentsA2LockedLegacy":
                    case "TalentsA2CostlyLegacy":
                    case "TalentsA2HeroLegacy": id = ScreenId.Talents; break;
                    case "Fusion": id = ScreenId.Fusion; break;
                    case "FusionConvert": id = ScreenId.Fusion; break;
                    case "Formation": id = ScreenId.Formation; break;
                    case "Summon":
                    case "SummonLegacy":
                    case "SummonRich":
                    case "SummonRichLegacy": id = ScreenId.Summon; break;
                    case "Forge":
                    case "ForgeCombined": id = ScreenId.Forge; break;
                    case "Inventory":
                    case "BagDefault":
                    case "BagRelic":
                    case "BagWorn":
                    case "BagFew":
                    case "BagDefaultLegacy":
                    case "BagRelicLegacy":
                    case "BagWornLegacy":
                    case "BagFewLegacy": id = ScreenId.Inventory; break;
                    // R47: the Inventory page with the one-tile-per-tier sheet drawn over it.
                    case "ItemTiers": id = ScreenId.Inventory; break;
                    case "RelicShop": id = ScreenId.RelicShop; break;
                    case "Events": id = ScreenId.Events; break;
                    case "Recital": id = ScreenId.Recital; break;
                    case "Proving": id = ScreenId.Proving; break;
                    case "Profile": id = ScreenId.Profile; break;
                    case "Account": id = ScreenId.Account; break;
                    case "Friends":
                    case "AlliesFriends":
                    case "AlliesFriendsLegacy": id = ScreenId.Friends; break;
                    case "AlliesHub":
                    case "AlliesHubLegacy": id = ScreenId.MainMenu; break;
                    case "AlliesGuild":
                    case "AlliesGuildLegacy": id = ScreenId.Guild; break;
                    case "FriendTeam": id = ScreenId.FriendTeam; break;
                    case "Settings": id = ScreenId.Settings; break;
                    // The same page scrolled to its foot: the Credits card is below the fold.
                    case "SettingsCredits": id = ScreenId.Settings; break;
                    // The same page scrolled to the DEVICE LOG card (R78), which sits just above YOUR SAVE.
                    case "SettingsDeviceLog": id = ScreenId.Settings; break;
                    // R83: the Playtest page opened from Settings (FirstRunPolishSwitch), at its top and at its foot.
                    case "SettingsPlaytest": id = ScreenId.Settings; break;
                    case "SettingsPlaytestEnd": id = ScreenId.Settings; break;
                    case "Guild": id = ScreenId.Guild; break;
                    case "GuildRequests": id = ScreenId.GuildRequests; break;
                    case "GuildChat": id = ScreenId.GuildChat; break;
                    case "Battle": id = ScreenId.Battle; break;
                    // R17 ability card and wall chest targets. BattleCard=<stage id> fights it and opens a
                    // unit's card a moment in; AbilityCard=<hero id> opens the hero's busiest ability card;
                    // StageCard=<stage id> selects that stage on the campaign page.
                    case "BattleCard": id = ScreenId.Battle; break;
                    case "AbilityCard": id = ScreenId.HeroDetail; break;
                    case "StageCard": id = ScreenId.Campaign; break;
                    // R81 answer walls: the campaign page standing at wall 2-6 with the switch on, and the same with it off.
                    // R86: WallCard runs with the lines off (the default), WallCardLines with R81's line drawn.
                    case "WallCard":
                    case "WallCardLines":
                    case "WallCardOff": id = ScreenId.Campaign; break;
                    case "Orders":
                    case "OrdersHalf":
                    case "OrdersClaimed":
                    case "OrdersCalendar1":
                    case "OrdersCalendar4": id = ScreenId.Orders; break;
                    case "Armory":
                    case "ArmoryBought":
                    case "ArmorySoldOut":
                    case "ArmoryPicker": id = ScreenId.Armory; break;
                    case "Archive":
                    case "ArchiveBought":
                    case "ArchiveSoldOut":
                    case "ArchivePicker": id = ScreenId.Archive; break;
                    case "Quartermaster":
                    case "QuartermasterBought": id = ScreenId.Quartermaster; break;
                    case "RelicShopUpgrade": id = ScreenId.RelicShop; break;
                    case "WayfarersRoad":
                    case "WayfarersRoadPaid":
                    case "WayfarersRoadPage2":
                    case "WayfarersRoadPage2Claimed":
                    case "WayfarersRoadPicker": id = ScreenId.WayfarersRoad; break;
                    case "LiveEventsWeekly":
                    case "LiveEventsMonthly":
                    case "LiveEventsTrack":
                    case "EventsA2Default":
                    case "EventsA2Idle":
                    case "EventsA2Track":
                    case "EventsA2DefaultLegacy":
                    case "EventsA2IdleLegacy":
                    case "EventsA2TrackLegacy": id = ScreenId.LiveEvents; break;
                    case "HubEvents": id = ScreenId.MainMenu; break;
                    case "ProvingSinksOn":
                    case "ProvingSinksOff": id = ScreenId.Proving; break;
                    case "RecitalSinksOn":
                    case "RecitalSinksOff": id = ScreenId.Recital; break;
                    case "RecitalBand":
                    case "RecitalSecondLine": id = ScreenId.Recital; break;
                    case "StorePass":
                    case "StorePassPremium":
                    case "StorePacks":
                    case "StorePacksPicker":
                    case "StorePacksLedger":
                    case "StorePacksGrowth":
                    case "StorePurchase":
                    case "StoreComingSoon":
                    case "StorePickWaiting":
                    case "StoreA2Packs":
                    case "StoreA2PacksPick":
                    case "StoreA2Pass":
                    case "StoreA2Skins":
                    case "StoreA2Shops":
                    case "StoreA2PacksLegacy":
                    case "StoreA2PacksPickLegacy":
                    case "StoreA2PassLegacy":
                    case "StoreA2SkinsLegacy":
                    case "StoreA2ShopsLegacy":
                    case "StoreShops": id = ScreenId.Store; break;
                    case "HubStore": id = ScreenId.MainMenu; break;
                    case "StoreRelicPacks":
                    case "StoreRelicPicker":
                    case "StoreSkins": id = ScreenId.Store; break;
                    case "HeroSkin": id = ScreenId.HeroDetail; break;
                    case "Result": id = ScreenId.Battle; break;
                    case "AudioFight": id = ScreenId.Battle; break;
                    case "BattleMoment": id = ScreenId.Battle; break;
                    case "AudioSummon": id = ScreenId.Summon; break;
                    case "AudioRoundTrip": id = ScreenId.MainMenu; break;
                    case "WaveResult":
                    case "WaveResultAuto":
                    case "WaveResultCleared":
                    case "WaveResultLost":
                    case "WaveStatsLost":
                    case "WaveStatsCleared":
                    case "WaveReplay":
                    case "WaveReplayResult":
                    case "WaveReplayHeal":
                    // R81: a wave lost at wall 2-6 with the answer walls switch on, and the same with it off.
                    // R86: WallLost runs with the lines off (the default), WallLostLines with R81's line drawn.
                    case "WallLost":
                    case "WallLostLines":
                    case "WallLostOff": id = ScreenId.WaveResult; break;
                    // The ability breakdown is a DIALOG over the hero page rather than a screen,
                    // so it routes to the page and opens the dialog a frame later, exactly as the
                    // Hub's layers do below.
                    case "AbilityNumbers": id = ScreenId.HeroDetail; break;
                    // R26: the Marketplace with every door open (the capture bypass), and the same page on a
                    // profile that has cleared through 2-4 only, with the gate live, so the locks show.
                    case "Marketplace":
                    case "MarketplaceLocked": id = ScreenId.Marketplace; break;
                    case "HeroDetailCap": id = ScreenId.HeroDetail; break;
                    case "HeroDetailRecollect": id = ScreenId.HeroDetail; break;
                }

                // THE ROSTER SHEET (R15): every unit of one side in one clip, built through the battle's own
                // door, with no UI over it. Screen:RosterSheet=<side>[.<clip>][.v1|.v2]. It shows no screen,
                // so nothing is routed; the generic shot below photographs it. See RosterSheetShots.
                if (name == "RosterSheet")
                {
                    RosterSheetShots.Build(app, SessionState.GetString(BattleStageKey, ""));
                    Debug.Log("PlayModeScreenshot: showing " + name);
                    return;
                }

                // THE HUB'S THREE LAYERS ABOVE THE MAP are targets of their own, because none of
                // them is a screen the router owns: a popup, a panel sheet and a menu are opened
                // BY the Hub, over it, and a capture schedule that only ever calls Router.Show
                // can photograph none of the three. MainMenuScreen.OpenLayerForCapture is the
                // door they already have, and it opens each one the way a tap does.
                // THE TOAST is not a screen either: it lands on top of whatever is showing. The Hub
                // is put up here and the message is sent just before the shot, below, because a
                // toast only holds for a second and a half.
                // THE BOOT SPLASH (UiKitSplash) is built the way GameApp builds it, over the Hub, but held for the shot.
                if (name == "Splash")
                {
                    app.Router.Show(ScreenId.MainMenu);
                    if (UiKitSplash.Show(app.OverlayLayer, true) == null)
                        Debug.LogWarning("PlayModeScreenshot: no splash art (Screen:Splash+kit needs the kit on and Art/UIKit/splash), the Hub is shot as it is.");
                    Debug.Log("PlayModeScreenshot: showing the boot splash over the Hub");
                    return;
                }
                if (name == "Toast" || name == "ToastLong")
                {
                    app.Router.Show(ScreenId.MainMenu);
                    return;
                }
                if (name == "Claim" || name == "Sheet" || name == "Menu"
                    || name == "Gallery" || name == "Dialog")
                {
                    app.Router.Show(ScreenId.MainMenu);
                    OpenHubLayer(app, name);
                    Debug.Log("PlayModeScreenshot: opened the Hub layer for " + name);
                    return;
                }
                // HeroDetail is the one generic target that is about a SUBJECT rather than a
                // screen, so it is handed one the way HeroesScreen hands it one - the first hero
                // the profile actually owns, through the same SetHero the game calls. Skipped
                // rather than faked if the profile owns nobody: a detail page for a hero the
                // player does not have is a screenshot of something no player can reach.
                if (name == "AbilityCard")
                {
                    // The menu items and the nightly name no hero: the first owned one stands in, under the same file name.
                    string askedHero = SessionState.GetString(BattleStageKey, "");
                    if (askedHero.Length == 0 && app.Session.Profile.Heroes.Count > 0) askedHero = app.Session.Profile.Heroes[0].DefId;
                    HeroDef cardDef = app.Session.Content.GetHero(askedHero);
                    if (cardDef == null)
                    {
                        Debug.LogWarning("PlayModeScreenshot: no hero '" + SessionState.GetString(BattleStageKey, "")
                                         + "' for AbilityCard (Screen:AbilityCard=<hero id>), skipping it.");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    HeroInstance cardHero = app.Session.Profile.FindHeroByDefId(cardDef.Id);
                    if (cardHero != null) app.Router.HeroDetail.SetHero(cardHero);
                    else app.Router.HeroDetail.SetLockedHero(cardDef);
                    SessionState.SetString(AbilityKey, "1");
                }
                if ((name == "HeroSkin" || skinBattle) && !SeedSkins(app))
                {
                    Debug.LogError("PlayModeScreenshot: FAILED " + (skinBattle ? "BattleSkin" : name) + ": Azure Kael is not worn, so the shot would prove nothing. Skipping it.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }
                if (name == "HeroDetail" || name == "HeroSkin" || name == "AbilityNumbers" || name == "HeroDetailCap"
                    || name == "HeroDetailRecollect")
                {
                    List<HeroInstance> owned = app.Session.Profile.Heroes;
                    if (owned == null || owned.Count == 0)
                    {
                        Debug.LogWarning("PlayModeScreenshot: profile owns no heroes, skipping " + name + ".");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    // The ability dialog gets the BUSIEST hero the player owns rather than the
                    // first, because the only thing that capture can disprove is that the block
                    // runs out of the panel, and it only can when an ability carries several
                    // numbers. The hero page itself is photographed on owned[0] as before.
                    // R26: the first hero raised to the cap its stars and ascension allow, through the same
                    // HeroLevelCapOf the screen reads, so the page shows its level cap note and the disabled buttons.
                    if (name == "HeroDetailCap") owned[0].Level = app.Session.HeroLevelCapOf(owned[0]);
                    // PG3: the same hero at its cap with RecollectionSwitch on and three tiers bought, Gold to spare, so the
                    // Level button reads RECOLLECT with its price and the hint line names tier 4's Gold and Stones.
                    if (name == "HeroDetailRecollect")
                    {
                        RecollectionSwitch.Enabled = true;
                        owned[0].Level = app.Session.HeroLevelCapOf(owned[0]);
                        owned[0].Recollection = 3;
                        if (app.Session.Profile.Gold < 100000) app.Session.Profile.Gold = 100000;
                    }
                    app.Router.HeroDetail.SetHero(name == "AbilityNumbers" ? BusiestHero(owned) : name == "HeroSkin" ? SkinSubject(owned) : owned[0]);
                    // A frame apart from the Show for the same reason the Hub's layers are:
                    // ScreenRouter.Show closes every open layer before it changes screens, so a
                    // dialog opened in this call would be opened and closed again.
                    if (name == "AbilityNumbers") SessionState.SetString(AbilityKey, "1");
                }

                // THE TALENT PAGE NEEDS A HERO WITH SOMETHING STILL LOCKED, which is the one
                // state the page was rebuilt around and the one a fresh profile cannot show. A
                // starter is a five-star at ascension tier 0, so it reaches talent 1 and the other
                // two cards read LOCKED - which photographs the gate but not the page, because
                // the interesting frame is the one where some are open and one is not. So the
                // subject is ascended ONCE, through the same GameSession.Ascend the forge calls
                // and with the copy it charges granted first: two cards live, one shut, which is
                // every state the page has in one frame.
                if (name == "Talents" || IsR62Target(name))
                {
                    HeroInstance subject = IsR62Target(name) ? R62Subject(app, R62Core(name)) : TalentSubject(app);
                    if (subject == null)
                    {
                        Debug.LogWarning("PlayModeScreenshot: no owned hero authors talents, skipping Talents.");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    app.Router.Talents.SetHero(subject);
                }

                // THE FUSION PAGE IS TWO LAYOUTS AND NEEDS TWO SUBJECTS, because its two tabs
                // share nothing but the header and the action bar. The ascend tab wants a
                // five-star with the copies its next tier costs, so the cost line reads as met and
                // the before-and-after rows carry real figures rather than a blocked card. The
                // convert tab wants a low-star of a SEED aspect, because the seed rule is the one
                // thing on that tab a capture can disprove and only Umbra and Lumen show it.
                //
                // Both are seeded through GrantHeroDirect, the same door the summon's duplicate
                // path uses, for the reason PopulateItems rolls armour through ArmorRoller: a
                // screenshot of state no code path produces is evidence of nothing.
                if (name == "Fusion" || name == "FusionConvert")
                {
                    HeroInstance subject = name == "Fusion" ? FusionAscendSubject(app)
                                                            : FusionConvertSubject(app);
                    if (subject == null)
                    {
                        Debug.LogWarning("PlayModeScreenshot: no subject for " + name + ", skipping it.");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    app.Router.Fusion.ShowHero(subject);
                }

                // THE ITEM SCREENS NEED ITEMS. A fresh profile owns no armour and no relics, so
                // the inventory and the forge photograph as two empty boxes - which proves the
                // empty state and nothing at all about the grid, the detail panel or the item
                // cards, and those are the whole of both pages.
                //
                // Granted through the same ArmorRoller.Roll and GameSession.GrantRelic the drop
                // and the shop call, exactly as PopulateEvents drives real Summon and BuyRelic
                // calls rather than poking the profile: a screenshot of state no code path
                // produces is evidence of nothing.
                if (name == "Inventory" || name == "Forge" || name == "ForgeCombined" || IsR64Target(name)) PopulateItems(app);
                if (name == "MarketplaceLocked") SeedMarketplaceLocks(app);
                if (IsN1SummonTarget(name)) SeedN1Summon(app, name);

                // THE DAILY LOOP'S STATES are seeded through DailyLoop's own calls, on the same
                // clock the page reads, never by writing the state. HubLoopOff seeds nothing: it
                // photographs the Hub as a build without the loop draws it, and says so loudly if
                // the switch is on or the page exists, since a shot of the wrong build is not evidence.
                if (IsLoopScreen(name)) SeedLoop(app, name);
                if (IsSinksScreen(name)) SeedSinks(app, name);
                if (name == "RecitalBand" || name == "RecitalSecondLine") SeedLabyrinth(app, name);
                if (IsR17SinkScreen(name)) SeedR17Sinks(app, name);
                if (IsStoreScreen(name)) SeedStore(app, name);
                if (IsLiveEventScreen(name)) SeedLiveEvents(app, name);
                if (name == "HubLoopOff") CheckLoopIsOff(app);
                if (name == "ProvingSinksOff" || name == "RecitalSinksOff") CheckSinksAreOff(app);

                // A moment shot may ask for the Legacy profile (".off"), and that has to be in force
                // before the fight is shown, because the profile is read as the fight plays.
                // ".v1" and ".v2" do the same for the R15 feel preset, so one batch can shoot both
                // looks of the same moment whatever vfx.json says.
                if (name == "BattleMoment")
                {
                    string momentSpec = SessionState.GetString(MomentKey, "");
                    Juice.ForceForCapture(MomentHasToken(momentSpec, "off") ? (bool?)false : null);
                    Feel.ForceForCapture(MomentHasToken(momentSpec, "v1") ? (bool?)false : (MomentHasToken(momentSpec, "v2") ? (bool?)true : null));
                }

                if (name == "Battle" || name == "Result" || name == "AudioFight" || name == "BattleMoment" || name == "BattleCard")
                {
                    if (chestResult)
                    {
                        if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            Debug.LogError("PlayModeScreenshot: ChestResult fields a line and rewrites progress, so it only runs on the scratch identity. Skipping.");
                            SessionState.SetInt(StageKey, slot + 1);
                            return;
                        }
                        FieldLine(app.Session, WaveLine);
                        // A win on purpose: the first clear of a wall stage is what shows the chest, so the
                        // fielded line is levelled to its cap (the starters at level 1 lost 1-6).
                        List<HeroInstance> fielded = app.Session.Profile.TeamHeroes();
                        for (int h = 0; h < fielded.Count; h++)
                            fielded[h].Level = Math.Max(fielded[h].Level, app.Session.HeroLevelCapOf(fielded[h]));
                    }
                    // R29: a full five hero line on the left, so B1 and B2 of the formation are seen. The scratch
                    // identity holds a three hero squad; FieldLine grants the five WaveLine heroes straight into
                    // that scratch profile (never the real one, which this refuses to touch) and deploys them.
                    bool fiveLine = SessionState.GetInt(FiveLineKey, 0) == 1
                                    || MomentHasToken(SessionState.GetString(MomentKey, ""), "five");
                    if (fiveLine)
                    {
                        if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            Debug.LogError("PlayModeScreenshot: a five hero line rewrites the squad, so it only runs on the scratch identity. Skipping.");
                            SessionState.SetInt(StageKey, slot + 1);
                            return;
                        }
                        FieldLine(app.Session, WaveLine);
                    }
                    string asked = SessionState.GetString(BattleStageKey, "");
                    // Screen:Battle=<stage>+env_<id>+five fights the stage on another backdrop (capture only; the loaded
                    // content is re-read every play session, so the change is gone with it). It is how the generated
                    // backdrops (proving, deep, tidal, coast) are shot without playing the mode that owns them.
                    string envAsked = "";
                    int envAt = asked.IndexOf("+env_", StringComparison.Ordinal);
                    if (envAt >= 0) { envAsked = asked.Substring(envAt + 5); asked = asked.Substring(0, envAt); }
                    StageDef next = asked.Length > 0 ? app.Session.Content.GetStage(asked) : app.Session.NextStage;
                    if (next != null && envAsked.Length > 0) next.Environment = envAsked;
                    if (next == null)
                    {
                        Debug.LogWarning("PlayModeScreenshot: no campaign stage to fight"
                                         + (asked.Length > 0 ? " (no stage '" + asked + "')" : "")
                                         + ", skipping Battle.");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    app.Router.Battle.SetStage(next);
                }
                // R81: the answer walls switch as the target asks, shipped default for every other target.
                AnswerWallSwitch.Enabled = R81WallsOn(name);
                // R86: the answer wall lines as the target asks, shipped default (off) for every other target.
                AnswerWallLinesSwitch.Enabled = R86LinesOn(name);
                // R28a: the Leaderboards and REMINDERS states put up their own backends and show their own screen (R28aCaptures).
                int r28a = R28aCaptures.Open(app, name);
                if (r28a == 2) { SessionState.SetInt(StageKey, slot + 1); return; }
                if (IsWaveResultTarget(name))
                {
                    // Not Router.Show: the screen resolves a wave as it opens, so it has to be
                    // started the way the Campaign screen starts it, with a stage and a seeded
                    // profile behind it.
                    // A replay is watched from a won mid-stage wave, so it seeds as one.
                    _waveStageOverride = IsWallLostTarget(name) ? R81WallStage : "";
                    StageDef waveStage = SeedWaveResult(app, name == "WaveReplay" || name == "WaveReplayResult" || name == "WaveReplayHeal" ? "WaveResult" : WaveBase(name));
                    if (waveStage == null)
                    {
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    CampaignFlow.LaunchResult went = CampaignFlow.Launch(app, waveStage);
                    if (went != CampaignFlow.LaunchResult.Resolved)
                        Debug.LogWarning("PlayModeScreenshot: CampaignFlow.Launch returned " + went
                                         + " for " + name + ", not Resolved.");
                }
                else if (r28a == 0) app.Router.Show(id);
                _shownId = id;
                _shownPlain = r28a == 0 && id != ScreenId.MainMenu && !IsWaveResultTarget(name);
                if (name == "StageCard") app.Router.Campaign.SelectStageForCapture(SessionState.GetString(BattleStageKey, ""));
                if (N1CampaignStage(name).Length > 0 && N1StandAt(app, N1CampaignStage(name)))
                    app.Router.Campaign.SelectStageForCapture(N1CampaignStage(name));
                if ((name == "WallCard" || name == "WallCardLines" || name == "WallCardOff") && R81StandAtWall(app))
                    app.Router.Campaign.SelectStageForCapture(R81WallStage);
                if (IsSinksScreen(name)) OpenSinksPicker(app, name);
                if (name == "WayfarersRoadPicker") OpenRoadPicker(app);
                if ((name == "WayfarersRoadPage2" || name == "WayfarersRoadPage2Claimed") && app.Router.WayfarersRoad != null)
                    app.Router.WayfarersRoad.PageForCapture(1);
                if (name == "ForgeCombined") CombineForCapture(app);
                if (name == "ItemTiers" && app.Router.Inventory != null)
                    ItemTileGallery.Build(app.Router.Inventory.Root, app.Session.Content.Relics);
                if (IsStoreScreen(name)) OpenStoreView(app, name);
                string liveCore = IsR61Target(name) ? R61Core(name) : name;
                if (liveCore == "LiveEventsWeekly" || liveCore == "LiveEventsIdle" || liveCore == "LiveEventsTrack") ShowLiveSlot(app, LiveEventSlot.Weekly);
                if (liveCore == "LiveEventsMonthly") ShowLiveSlot(app, LiveEventSlot.Monthly);
                Debug.Log("PlayModeScreenshot: showing " + name);
            }

            // R28a: the cues an R28a state waits for (a refresh, a tap, a scroll), counted from the frame it was shown.
            if (frame > showAt) R28aCaptures.Tick(app, name, frame - showAt);
            if (frame > showAt && frame < shotAt) KeepGameViewFresh(frame);

            // THE WAVE RESULT waits on the screen, not on a frame count: how long a wave takes to
            // resolve depends on how far the line gets, and the screen paints only after the
            // resolve. Painted is its own answer, and the same paint delay as the battle result
            // lets the layout settle before the shot. The outcome is logged and checked against
            // the target's name, because a capture of the wrong outcome is a wrong capture.
            if (IsWaveResultTarget(name))
            {
                if (frame <= showAt) return;
                if (name == "WaveReplay" || name == "WaveReplayResult" || name == "WaveReplayHeal")
                {
                    PumpWaveReplay(app, name, frame, showAt, slot, BattleWaitCeiling, BattlePaintDelay);
                    return;
                }

                int armed = SessionState.GetInt(BattleArmKey, 0);
                if (armed == 0)
                {
                    WaveResultScreen waveScreen = app.Router.WaveResult;
                    if (waveScreen != null && waveScreen.Painted)
                    {
                        SessionState.SetInt(BattleArmKey, frame);
                        ReportWaveOutcome(WaveBase(name), waveScreen.Result);
                        // The stats targets open the panel on the scope it opens on by itself.
                        if (name == "WaveStatsLost" || name == "WaveStatsCleared") waveScreen.StatsForCapture(false);
                    }
                    else if (frame > showAt + BattleWaitCeiling)
                    {
                        SessionState.SetInt(BattleArmKey, frame);
                        Debug.LogWarning("PlayModeScreenshot: the wave result never painted within "
                                         + BattleWaitCeiling + " frames. Shooting anyway.");
                    }
                    return;
                }

                if (frame == armed + BattlePaintDelay - 5) Canvas.ForceUpdateCanvases();
                if (frame == armed + BattlePaintDelay) Shoot(name, frame, slot);
                return;
            }

            // A NAMED MOMENT of a fight (R12): a hit, a crit, a skill, a heal or a death, frozen a few
            // frames after it plays. Has no menu item and no literal Begin call, like AudioFight, so
            // the nightly sweep (which reads those) does not run it. See PumpBattleMoment.
            if (name == "BattleMoment")
            {
                PumpBattleMoment(app, name, frame, showAt, slot, BattleWaitCeiling);
                return;
            }

            // Battle takes over the schedule from here: it arms when the round starts, or when
            // the ceiling runs out, and shoots BattlePaintDelay frames later so the strip has a
            // frame to lay out and paint before it is photographed.
            // R17: the unit card, paused over a fight. Waits for the first round like Battle, lets the
            // fight play a moment, opens the first player unit's card (which stops the clock) and shoots
            // once the sheet has painted.
            if (name == "BattleCard")
            {
                if (frame <= shotAt) return;
                int cardArmed = SessionState.GetInt(BattleArmKey, 0);
                if (cardArmed == 0)
                {
                    BattleScreen cardBattle = app.Router.Battle;
                    if (cardBattle != null && cardBattle.RoundUnderway) SessionState.SetInt(BattleArmKey, frame);
                    else if (frame > showAt + BattleWaitCeiling)
                    {
                        SessionState.SetInt(BattleArmKey, frame);
                        Debug.LogWarning("PlayModeScreenshot: no round started within " + BattleWaitCeiling + " frames. Opening the card anyway.");
                    }
                    return;
                }
                if (frame == cardArmed + 40) app.Router.Battle.OpenUnitCardForCapture();
                if (frame == cardArmed + 60) Canvas.ForceUpdateCanvases();
                if (frame == cardArmed + 70) Shoot(name, frame, slot);
                return;
            }

            if (name == "Battle")
            {
                // Everything below this block is the fixed-frame path and Battle must not reach
                // it. `frame > shotAt` on this line alone was not enough: the generic shot fires
                // on `frame == shotAt`, which is one frame BEFORE that became true, so the first
                // run of this rewrite still shot on the old schedule and still caught PREPARING.
                if (frame <= shotAt) return;

                int armed = SessionState.GetInt(BattleArmKey, 0);
                if (armed == 0)
                {
                    BattleScreen battle = app.Router.Battle;
                    if (battle != null && battle.RoundUnderway)
                    {
                        SessionState.SetInt(BattleArmKey, frame);
                        Debug.Log("PlayModeScreenshot: the first round is underway at frame " + frame
                                  + "; shooting the battle HUD in " + BattlePaintDelay + " frames.");
                    }
                    else if (frame > showAt + BattleWaitCeiling)
                    {
                        SessionState.SetInt(BattleArmKey, frame);
                        Debug.LogWarning("PlayModeScreenshot: no round started within "
                                         + BattleWaitCeiling + " frames. Shooting anyway - the"
                                         + " capture then shows whatever the screen is stuck on.");
                    }
                    return;
                }

                if (frame == armed + BattlePaintDelay - 5) Canvas.ForceUpdateCanvases();
                if (frame == armed + BattlePaintDelay) Shoot(skinBattle ? "BattleSkin" : name, frame, slot);
                return;
            }

            // AUDIO PLAY PROOF, THE ROUND TRIP (R14-MUSIC): hub, map, one fight, hub. See
            // PumpAudioRoundTrip. Has no menu item and no literal Begin call on purpose, so the nightly
            // sweep does not run it: it is long and its point is the cue log.
            if (name == "AudioRoundTrip")
            {
                PumpAudioRoundTrip(app, name, frame, showAt, slot);
                return;
            }

            // AUDIO PLAY PROOF, THE SUMMON (R10-AUDIO): a pull played through its reveal. See
            // PumpAudioSummon. Has no menu item and no literal Begin call on purpose, so the nightly
            // sweep (which reads those) does not run it: it is long and its point is the cue log.
            if (name == "AudioSummon")
            {
                PumpAudioSummon(app, name, frame, showAt, slot);
                return;
            }

            // AUDIO PLAY PROOF (R10-AUDIO): one whole fight in the battle screen at the speed the
            // player has set, in real time and untouched, so the cue log (EMBERFALL_CUE_LOG) records
            // every sound a fight makes: hits, crits, casts, impacts, heals, shields, deaths and the
            // result. It waits for the result panel instead of skipping, which is the opposite of
            // Result below. Pick the stage like Battle does (Screen:AudioFight=<stage id>); a later
            // stage has more skills, crits, deaths and heals in it. The ceiling is generous because
            // a fight can run a minute or two at 1x. No menu item and no literal Begin call, like
            // AudioSummon, so the nightly sweep does not run it.
            if (name == "AudioFight")
            {
                if (frame <= showAt) { _audioFightStart = -1f; return; }
                BattleScreen fight = app.Router.Battle;
                // A ceiling in real seconds, not frames: the editor runs far above 60 fps, so a frame count
                // is a different number of seconds on every machine and cut a fight off at about 57 s.
                const float FightCeilingSeconds = 240f;
                if (_audioFightStart < 0f) _audioFightStart = Time.realtimeSinceStartup;
                int fightArmed = SessionState.GetInt(BattleArmKey, 0);
                if (fightArmed == 0)
                {
                    if (fight != null && fight.Finished) { SessionState.SetInt(BattleArmKey, frame); return; }
                    if (Time.realtimeSinceStartup - _audioFightStart > FightCeilingSeconds)
                    {
                        SessionState.SetInt(BattleArmKey, frame);
                        Debug.LogWarning("PlayModeScreenshot: the fight did not finish within " + FightCeilingSeconds + " s. Shooting anyway.");
                    }
                    return;
                }
                if (frame == fightArmed + BattlePaintDelay - 5) Canvas.ForceUpdateCanvases();
                if (frame == fightArmed + BattlePaintDelay) Shoot(name, frame, slot);
                return;
            }

            // THE RESULT PANEL is the same fight photographed at its other end, and it is a
            // target of its own because it is the screen a player sees after EVERY battle in the
            // game and no capture in this repository has ever looked at it.
            //
            // It presses SKIP rather than sitting through the playback: how long a fight lasts is
            // a property of which five heroes are deployed and how many waves the stage has, and
            // 144 battles at playback speed is not a schedule. Skip is a real control on the real
            // screen, so what this photographs is what a player who taps it sees.
            if (name == "Result")
            {
                if (frame <= shotAt) return;

                BattleScreen screen = app.Router.Battle;
                if (screen == null)
                {
                    Debug.LogWarning("PlayModeScreenshot: no battle screen, skipping Result.");
                    SessionState.SetInt(StageKey, slot + 1);
                    return;
                }

                int armed = SessionState.GetInt(BattleArmKey, 0);
                if (armed == 0)
                {
                    if (screen.Finished) { SessionState.SetInt(BattleArmKey, frame); return; }
                    if (screen.RoundUnderway) screen.SkipToEndForCapture();
                    else if (frame > showAt + BattleWaitCeiling)
                    {
                        SessionState.SetInt(BattleArmKey, frame);
                        Debug.LogWarning("PlayModeScreenshot: no round started within "
                                         + BattleWaitCeiling + " frames, so the result never"
                                         + " arrived. Shooting anyway - the capture shows"
                                         + " whatever the screen is stuck on.");
                    }
                    return;
                }

                if (dropResult && frame == armed + BattlePaintDelay - 8) screen.ShowArmorDropForCapture();
                if (frame == armed + BattlePaintDelay - 5) Canvas.ForceUpdateCanvases();
                if (frame == armed + BattlePaintDelay) Shoot(dropResult ? "ResultArmorDrop" : name, frame, slot);
                return;
            }

            // The Hub's layers open one frame after the Show that put the Hub up, because
            // ScreenRouter.Show closes every open layer before it changes screens - opening one
            // in the same call opens it and closes it again.
            if (SessionState.GetString(AbilityKey, "").Length > 0 && frame == showAt + 6)
            {
                SessionState.SetString(AbilityKey, "");
                HeroDetailScreen page = app.Router.HeroDetail;
                if (page == null) Debug.LogWarning("PlayModeScreenshot: no hero page to open an ability on.");
                else page.OpenAbilityForCapture();
            }

            string pendingLayer = SessionState.GetString(HubLayerKey, "");
            if (pendingLayer.Length > 0 && frame == showAt + 6)
            {
                SessionState.SetString(HubLayerKey, "");
                MainMenuScreen hub = app.Router.MainMenu;
                if (hub == null) Debug.LogWarning("PlayModeScreenshot: no Hub screen to open a layer on.");
                else hub.OpenLayerForCapture(HubLayerName(pendingLayer));
            }

            if ((name == "Toast" || name == "ToastLong") && frame == shotAt - 30) app.Notify(ToastSample(name));

            if (IsStoreScreen(name)) PumpStore(app, name, frame, showAt);
            if (IsR61Target(name) && frame == showAt + 70) LogR61(app, name);
            if (IsR62Target(name) && frame == showAt + 30) app.Router.Talents.SelectForCapture(R62Selection(R62Core(name)));
            if (IsR64Target(name) && frame == showAt + 30 && !R64Apply(app, R64Core(name)))
                Debug.LogWarning("PlayModeScreenshot: BAG the wanted item for " + name + " is not in the seeded profile, the shot shows the default.");

            // R46: a plain screen target must be photographing its own screen. A batch of 45 once came back with the
            // Hub where Settings, Account or Inventory had been shown ("showing X" was logged and nothing threw), so
            // the router is checked here, a long way ahead of the shot, and the screen is put up again if it is not
            // on it. The line is logged either way, so a wrong picture can be traced to a wrong router.
            if (_shownPlain && frame == shotAt - 45 && app.Router.Current != null && app.Router.Current.Id != _shownId)
            {
                Debug.LogWarning("PlayModeScreenshot: " + name + " was shown but the router is on " + app.Router.Current.Id
                                 + ". Showing " + _shownId + " again.");
                app.Router.Show(_shownId);
            }
            if (frame == shotAt - 20) Canvas.ForceUpdateCanvases();
            if (frame == shotAt)
            {
                if (_shownPlain)
                    Debug.Log("PlayModeScreenshot: shot of " + name + ", router shows "
                              + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing"));
                Shoot(name, frame, slot);
            }
        }

        private static ScreenId _shownId;
        private static bool _shownPlain;

        /// <summary>
        /// R46: a Game view that did not present what the router shows photographs the Hub it last drew (the stale frame
        /// hazard of Docs/CAPTURE.md). Settings, Account, Inventory, Events and Profile came back as the Hub in a few
        /// batches with the router logged on the right screen, so every plain target now asks for a canvas pass and a
        /// player loop every sixth frame between the show and the shot, as the R28a states always did.
        /// </summary>
        internal static void KeepGameViewFresh(int frame)
        {
            if (frame % 6 != 0) return;
            Canvas.ForceUpdateCanvases();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        // ------------------------------------------------------------------ the daily loop

        /// <summary>
        /// Puts the scratch profile at a frontier worth showing (the first sixteen stages, which
        /// opens the Proving) and the loop in the state the target names. The stages are cleared
        /// FIRST through GrantBattleResult and the loop's record of them is then discarded, so the
        /// board starts at zero whatever the clears counted.
        /// </summary>
        private static void SeedLoop(GameApp app, string name)
        {
            GameSession session = app.Session;
            long now = TimeUtil.NowUnix();
            List<StageDef> stages = session.Content.AllStages;
            for (int i = 0; i < stages.Count && i < 16; i++) session.GrantBattleResult(stages[i], true, now);
            session.Profile.DailyLoop = new DailyLoopState();
            session.Profile.Gold += 5000;

            switch (name)
            {
                case "OrdersHalf":
                case "HubLoopOn":
                    // One claimed, one finished and waiting, one part way, two untouched.
                    DailyLoop.Roll(session, now);
                    FinishOrder(session, 0, now, 1f, true);
                    FinishOrder(session, 1, now, 1f, false);
                    FinishOrder(session, 2, now, 0.5f, false);
                    break;
                case "OrdersClaimed":
                    // The last four days all finished, so the week's counter and the chest show.
                    for (int d = 3; d >= 0; d--)
                    {
                        long t = now - d * 86400L;
                        DailyLoop.Roll(session, t);
                        for (int i = 0; i < 5; i++) FinishOrder(session, i, t, 1f, true);
                    }
                    break;
                case "OrdersCalendar4":
                    // Three days already taken: the next claim is day 4.
                    for (int d = 3; d >= 1; d--) DailyLoop.ClaimCalendar(session, now - d * 86400L);
                    break;
            }
            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: seeded the daily loop for " + name);
        }


        /// <summary>MarketplaceLocked: the scratch profile has cleared the campaign through 2-4 and nothing more,
        /// the moment the Marketplace first opens. The gate stays live for the run (CaptureForceLocks, set by
        /// Pump), so the Proving Armory card is open and the Relic Shop, Quartermaster and Recital Archive
        /// cards show their lock lines.</summary>
        private static void SeedMarketplaceLocks(GameApp app)
        {
            ContentDatabase content = app.Session.Content;
            StageDef gate = content.GetStage("ch2_4");
            if (gate == null) { Debug.LogWarning("PlayModeScreenshot: no stage ch2_4, MarketplaceLocked shows the page as it is."); return; }
            PlayerProfile p = app.Session.Profile;
            for (int i = 0; i < content.AllStages.Count; i++)
                if (content.AllStages[i].GlobalIndex <= gate.GlobalIndex && !p.HasClearedStage(content.AllStages[i].Id)) p.ClearedStageIds.Add(content.AllStages[i].Id);
            app.RefreshHud();
        }

        // THE SINKS (DESIGN-SINKS.md). Each target forces SinksSwitch ON for its run, seeds a scratch
        // profile through SinkShop.Buy and photographs a shop or the door that leads to one. Nothing
        // is written to a profile except through the rules, and nothing runs on a real identity.
        private static bool IsSinksScreen(string name)
        {
            switch (name)
            {
                case "Armory":
                case "ArmoryBought":
                case "ArmorySoldOut":
                case "ArmoryPicker":
                case "Archive":
                case "ArchiveBought":
                case "ArchiveSoldOut":
                case "ArchivePicker":
                case "ProvingSinksOn":
                case "RecitalSinksOn":
                    return true;
            }
            return false;
        }

        /// <summary>1 forces the switch ON, 2 forces it OFF (the rollback shots), 0 leaves it.</summary>
        private static int SinksForceFor(string target)
        {
            if (!target.StartsWith("Screen:")) return 0;
            string name = target.Substring(7);
            if (name == "ProvingSinksOff" || name == "RecitalSinksOff") return 2;
            return IsSinksScreen(name) ? 1 : 0;
        }

        /// <summary>Applies the run's sinks switch, the way ApplyLoopForce applies the daily loop's.</summary>
        private static void ApplySinksForce()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            int force = SessionState.GetInt(SinksForceKey, 0);
            if (force == 1) SinksSwitch.Enabled = true;
            else if (force == 2) SinksSwitch.Enabled = false;
        }

        private static void CheckSinksAreOff(GameApp app)
        {
            bool off = !SinksSwitch.Enabled && app.Router.Armory == null && app.Router.Archive == null && app.Session.Profile.Sinks.IsEmpty;
            Debug.Log(off
                ? "PlayModeScreenshot: [ok] the sinks are off: no Armory, no Archive, no sinks state, so the page below is the page without them."
                : "PlayModeScreenshot: [FAIL] the sinks are NOT off (switch " + SinksSwitch.Enabled + ", Armory " + (app.Router.Armory != null)
                  + "). This capture is not the page without the sinks.");
        }

        /// <summary>
        /// Puts the scratch profile where the shops have something to show (the Proving and the
        /// Recital open, standing 9, floor 12, two full purses, both banks empty) and then makes the
        /// purchases the target names, all through SinkShop.Buy. Scratch identity only: on anything
        /// else it refuses and says so.
        /// </summary>
        private static void SeedSinks(GameApp app, string name)
        {
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: refusing to seed the sinks on a real identity.");
                return;
            }
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            List<StageDef> stages = session.Content.AllStages;
            for (int i = 0; i < stages.Count; i++)
                if (!profile.ClearedStageIds.Contains(stages[i].Id)) profile.ClearedStageIds.Add(stages[i].Id);
            profile.StagesCleared = CampaignProgress.CountCleared(profile, session.Content);
            profile.ProvingStanding = 9;
            profile.ProvingHighestStanding = 9;
            profile.RecitalHighestFloor = 12;
            profile.RecitalCurrentFloor = 13;
            profile.Valor = 20000;
            profile.Coda = 20000;
            profile.ProvingBrandsBanked = 0;
            profile.ProvingBrandsClockUnix = now;
            profile.RecitalEchoesBanked = 0;
            profile.RecitalEchoesClockUnix = now;
            profile.Sinks = new SinksState();

            string archiveHero = session.Content.Sinks.Item("archive_hero") != null
                ? session.Content.Sinks.Item("archive_hero").Heroes[0] : null;
            string armoryHero = session.Content.Sinks.Item("armory_hero") != null
                ? session.Content.Sinks.Item("armory_hero").Heroes[0] : null;

            switch (name)
            {
                case "ArmoryBought":
                    SinkShop.Buy(session, "armory_weapon", null, now);
                    SinkShop.Buy(session, "armory_brand", null, now);
                    SinkShop.Buy(session, "armory_brand", null, now);
                    break;
                case "ArmorySoldOut":
                    SinkShop.Buy(session, "armory_weapon", null, now);
                    SinkShop.Buy(session, "armory_helm", null, now);
                    SinkShop.Buy(session, "armory_plate", null, now);
                    for (int i = 0; i < 3; i++) SinkShop.Buy(session, "armory_brand", null, now);
                    SinkShop.Buy(session, "armory_hero", armoryHero, now);
                    break;
                case "ArchiveBought":
                    SinkShop.Buy(session, "archive_hero", archiveHero, now);
                    break;
                case "ArchiveSoldOut":
                    SinkShop.Buy(session, "archive_hero", archiveHero, now);
                    profile.Coda = 0;
                    break;
            }
            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: seeded the sinks for " + name);
        }

        // ================================================================== R60: the A2 Store screen
        //
        // Five states, each with a Legacy twin that forces StoreA2Switch off and shows the screen as it was before R60 on the same
        // seeded profile (they ride on the existing Store seeds, SeedStore and OpenStoreView, through R60Core):
        //
        //   Screen:StoreA2Packs       PACKS, the first pack selected (the Starter Pact, which needs a hero)
        //   Screen:StoreA2PacksPick   PACKS, the Starter Pact with the hero pick opened and a hero chosen
        //   Screen:StoreA2Pass        PASS, mid season
        //   Screen:StoreA2Skins       SKINS, one test skin owned
        //   Screen:StoreA2Shops       SHOPS
        //
        // Each shot logs the fonts, the smallest size, the visible graphics and the buttons.

        private static string R60Core(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            switch (core)
            {
                case "StoreA2Packs": return "StorePacks";
                case "StoreA2PacksPick": return "StorePacksPicker";
                case "StoreA2Pass": return "StorePass";
                case "StoreA2Skins": return "StoreSkins";
                case "StoreA2Shops": return "StoreShops";
            }
            return null;
        }

        private static bool IsR60Target(string name)
        {
            return R60Core(name) != null;
        }

        private static int R60Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR60Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        private static void LogR60(GameApp app, string name)
        {
            bool legacy = name.EndsWith("Legacy");
            StoreScreen store = app.Router.Store;
            UnityEngine.UI.Text[] texts = store.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Dictionary<string, int> byFont = new Dictionary<string, int>();
            int smallest = int.MaxValue;
            int shown = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                string fontName = texts[i].font != null ? texts[i].font.name : "none";
                int n;
                byFont.TryGetValue(fontName, out n);
                byFont[fontName] = n + 1;
                if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne") && texts[i].gameObject.activeInHierarchy)
                    Debug.Log("PlayModeScreenshot: STORE FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/"
                              + texts[i].name + " text '" + texts[i].text + "'");
                if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                {
                    shown++;
                    int size = texts[i].resizeTextForBestFit ? texts[i].resizeTextMinSize : texts[i].fontSize;
                    if (size < smallest) smallest = size;
                    if (!legacy && size < 22)
                        Debug.Log("PlayModeScreenshot: STORE SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/"
                                  + texts[i].name + " '" + texts[i].text + "'");
                }
            }
            string summary = "";
            foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
            Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
            Debug.Log("PlayModeScreenshot: STORE FONTS " + name + " on screen (" + texts.Length + " Text components, " + shown + " with text): "
                      + summary.Trim() + ", smallest active size " + smallest);
            UnityEngine.UI.Graphic[] graphics = store.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
            int live = 0;
            for (int i = 0; i < graphics.Length; i++) if (graphics[i].gameObject.activeInHierarchy && graphics[i].color.a > 0.01f) live++;
            UnityEngine.UI.Button[] buttons = store.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            int liveButtons = 0;
            for (int i = 0; i < buttons.Length; i++) if (buttons[i].gameObject.activeInHierarchy && buttons[i].interactable) liveButtons++;
            Debug.Log("PlayModeScreenshot: STORE GRAPHICS " + name + " active visible " + live + ", text with words " + shown + ", live buttons " + liveButtons);
            Debug.Log("PlayModeScreenshot: STORE FLAGS " + name + " StoreA2Switch.Enabled=" + StoreA2Switch.Enabled + ", IsA2=" + store.IsA2);
        }

        // ================================================================== R63: Friends and Guild while the build has no cloud
        //
        // Three states, each with a Legacy twin that forces SocialSwitch.HideOffline and SocialSwitch.A2Enabled off, which is the Hub
        // and the two pages as they were before R63, on the same seeded profile (the capture tooling forces the build offline):
        //
        //   Screen:AlliesHub       the Hub with the Friends rail door and the GUILD nav cell left out
        //   Screen:AlliesFriends   the Friends page reached some other way (a deep link): the offline face
        //   Screen:AlliesGuild     the Guild page reached some other way: the offline face
        //
        // Each shot logs the fonts, the smallest size, the visible graphics, the buttons and the smallest touch target.

        private static bool IsR63Target(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            return core == "AlliesHub" || core == "AlliesFriends" || core == "AlliesGuild";
        }

        private static int R63Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR63Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        private static int CountActiveNamed(Transform root, string nodeName)
        {
            int n = 0;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == nodeName && all[i].gameObject.activeInHierarchy) n++;
            return n;
        }

        private static void LogR63(GameApp app, string name)
        {
            bool legacy = name.EndsWith("Legacy");
            string core = legacy ? name.Substring(0, name.Length - 6) : name;
            UIScreen screen = core == "AlliesHub" ? (UIScreen)app.Router.MainMenu : core == "AlliesFriends" ? (UIScreen)app.Router.Friends : (UIScreen)app.Router.Guild;
            if (screen == null) { Debug.LogWarning("PlayModeScreenshot: ALLIES no page for " + name); return; }
            UnityEngine.UI.Text[] texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Dictionary<string, int> byFont = new Dictionary<string, int>();
            int smallest = int.MaxValue;
            int shown = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                if (!texts[i].gameObject.activeInHierarchy || texts[i].text.Length == 0) continue;
                string fontName = texts[i].font != null ? texts[i].font.name : "none";
                int n;
                byFont.TryGetValue(fontName, out n);
                byFont[fontName] = n + 1;
                shown++;
                int size = texts[i].resizeTextForBestFit ? texts[i].resizeTextMinSize : texts[i].fontSize;
                if (size < smallest) smallest = size;
                if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                    Debug.Log("PlayModeScreenshot: ALLIES FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/" + texts[i].name + " text '" + texts[i].text + "'");
                if (!legacy && size < 22)
                    Debug.Log("PlayModeScreenshot: ALLIES SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/" + texts[i].name + " '" + texts[i].text + "'");
            }
            string summary = "";
            foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
            Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
            Debug.Log("PlayModeScreenshot: ALLIES FONTS " + name + " on screen (" + shown + " active Text with words): " + summary.Trim() + ", smallest active size " + smallest);
            UnityEngine.UI.Graphic[] graphics = screen.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
            int live = 0;
            for (int i = 0; i < graphics.Length; i++) if (graphics[i].gameObject.activeInHierarchy && graphics[i].color.a > 0.01f) live++;
            UnityEngine.UI.Button[] buttons = screen.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            int liveButtons = 0;
            int smallestHit = int.MaxValue;
            string names = "";
            Canvas canvas = screen.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale <= 0f) scale = 1f;
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].gameObject.activeInHierarchy || !buttons[i].interactable) continue;
                liveButtons++;
                names += buttons[i].name + " ";
                RectTransform rt = buttons[i].transform as RectTransform;
                if (rt == null) continue;
                rt.GetWorldCorners(corners);
                float small = Mathf.Min(Mathf.Abs(corners[2].x - corners[0].x), Mathf.Abs(corners[2].y - corners[0].y)) / scale;
                if (small < smallestHit) smallestHit = Mathf.RoundToInt(small);
                if (!legacy && small < 48f)
                    Debug.Log("PlayModeScreenshot: ALLIES SMALL TARGET " + Mathf.RoundToInt(small) + " on " + buttons[i].name);
            }
            Debug.Log("PlayModeScreenshot: ALLIES GRAPHICS " + name + " active visible " + live + ", text with words " + shown + ", live buttons " + liveButtons
                      + ", smallest touch target " + smallestHit);
            Debug.Log("PlayModeScreenshot: ALLIES BUTTONS " + name + ": " + names.Trim());
            Debug.Log("PlayModeScreenshot: ALLIES FLAGS " + name + " HideOffline=" + SocialSwitch.HideOffline + ", A2Enabled=" + SocialSwitch.A2Enabled
                      + ", CloudExpected=" + app.CloudExpected + ", router " + (app.Router.Current != null ? app.Router.Current.Id.ToString() : "nothing")
                      + ", slim top bar " + (app.Router.Current != null && app.Router.Current.SlimTopBar));
            if (core == "AlliesHub")
                Debug.Log("PlayModeScreenshot: ALLIES DOORS " + name + " Friends rail nodes " + CountActiveNamed(screen.transform, "RailFriends")
                          + ", Guild nav nodes " + CountActiveNamed(screen.transform, "NavGuild"));
            if (core == "AlliesFriends") Debug.Log("PlayModeScreenshot: ALLIES FACE " + name + " offline face " + app.Router.Friends.IsOfflineFace);
            if (core == "AlliesGuild") Debug.Log("PlayModeScreenshot: ALLIES FACE " + name + " offline face " + app.Router.Guild.IsOfflineFace);
        }

        // ================================================================== R64: the A2 Bag screen
        //
        // Four states, each with a Legacy twin that forces BagA2Switch off and shows the Bag as it was before R64 on the same
        // seeded profile (PopulateItems: hero one wears one piece of every slot, half the relics are owned and unworn):
        //
        //   Screen:BagDefault   EVERYTHING, the first item selected (what the screen lands on)
        //   Screen:BagRelic     RELICS, the first relic selected
        //   Screen:BagWorn      EVERYTHING, the first item somebody wears selected (UNEQUIP and CHANGE HERO)
        //   Screen:BagFew       the first slot tab (a category with few items), an unworn piece selected
        //
        // Each shot logs the fonts, the smallest size, the visible graphics, the buttons and the smallest touch target.

        private static string R64Core(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            switch (core)
            {
                case "BagDefault":
                case "BagRelic":
                case "BagWorn":
                case "BagFew": return core;
            }
            return null;
        }

        private static bool IsR64Target(string name)
        {
            return R64Core(name) != null;
        }

        private static int R64Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR64Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        /// <summary>Puts the Bag on the state this target names. Returns false when the wanted item is not in the seeded profile.</summary>
        private static bool R64Apply(GameApp app, string core)
        {
            InventoryScreen bag = app.Router.Inventory;
            if (bag == null) return false;
            switch (core)
            {
                case "BagRelic": return bag.ApplyCaptureState(1, "relic");
                case "BagWorn": return bag.ApplyCaptureState(0, "worn");
                case "BagFew": return bag.ApplyCaptureState(2, "armor");
            }
            return bag.ApplyCaptureState(0, "first");
        }

        /// <summary>The size the best-fit actually used, read through the text generator by reflection (the harness shim has no such member). 0 when it cannot be read.</summary>
        private static int R64UsedFit(UnityEngine.UI.Text text)
        {
            System.Reflection.PropertyInfo prop = typeof(UnityEngine.UI.Text).GetProperty("cachedTextGenerator");
            if (prop == null) return 0;
            object generator = prop.GetValue(text, null);
            if (generator == null) return 0;
            System.Reflection.PropertyInfo used = generator.GetType().GetProperty("fontSizeUsedForBestFit");
            return used == null ? 0 : (int)used.GetValue(generator, null);
        }

        private static void LogR64(GameApp app, string name)
        {
            bool legacy = name.EndsWith("Legacy");
            InventoryScreen screen = app.Router.Inventory;
            if (screen == null) { Debug.LogWarning("PlayModeScreenshot: BAG no Bag page for " + name); return; }
            UnityEngine.UI.Text[] texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Dictionary<string, int> byFont = new Dictionary<string, int>();
            int smallest = int.MaxValue;
            int shown = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                if (!texts[i].gameObject.activeInHierarchy || texts[i].text.Length == 0) continue;
                string fontName = texts[i].font != null ? texts[i].font.name : "none";
                int n;
                byFont.TryGetValue(fontName, out n);
                byFont[fontName] = n + 1;
                shown++;
                int size = texts[i].fontSize;
                if (texts[i].resizeTextForBestFit)
                {
                    int used = R64UsedFit(texts[i]);   // what the fit really chose, not its floor
                    size = used > 0 ? used : texts[i].resizeTextMinSize;
                }
                if (size < smallest) smallest = size;
                if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                    Debug.Log("PlayModeScreenshot: BAG FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/" + texts[i].name + " text '" + texts[i].text + "'");
                if (!legacy && size < 22)
                    Debug.Log("PlayModeScreenshot: BAG SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/" + texts[i].name + " '" + texts[i].text + "'");
            }
            string summary = "";
            foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
            Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
            Debug.Log("PlayModeScreenshot: BAG FONTS " + name + " on screen (" + shown + " active Text with words): " + summary.Trim() + ", smallest active size " + smallest);
            UnityEngine.UI.Graphic[] graphics = screen.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
            int live = 0;
            for (int i = 0; i < graphics.Length; i++) if (graphics[i].gameObject.activeInHierarchy && graphics[i].color.a > 0.01f) live++;
            UnityEngine.UI.Button[] buttons = screen.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            int liveButtons = 0;
            int smallestHit = int.MaxValue;
            string names = "";
            Canvas canvas = screen.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale <= 0f) scale = 1f;
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].gameObject.activeInHierarchy || !buttons[i].interactable) continue;
                liveButtons++;
                names += buttons[i].name + " ";
                RectTransform rt = buttons[i].transform as RectTransform;
                if (rt == null) continue;
                rt.GetWorldCorners(corners);
                float small = Mathf.Min(Mathf.Abs(corners[2].x - corners[0].x), Mathf.Abs(corners[2].y - corners[0].y)) / scale;
                if (small < smallestHit) smallestHit = Mathf.RoundToInt(small);
                if (!legacy && small < 48f)
                    Debug.Log("PlayModeScreenshot: BAG SMALL TARGET " + Mathf.RoundToInt(small) + " on " + buttons[i].name);
            }
            Debug.Log("PlayModeScreenshot: BAG GRAPHICS " + name + " active visible " + live + ", text with words " + shown + ", live buttons " + liveButtons
                      + ", smallest touch target " + smallestHit);
            Debug.Log("PlayModeScreenshot: BAG BUTTONS " + name + ": " + names.Trim());
            Debug.Log("PlayModeScreenshot: BAG FLAGS " + name + " BagA2Switch.Enabled=" + BagA2Switch.Enabled + ", IsA2=" + screen.IsA2
                      + ", slim top bar " + screen.SlimTopBar + ", selected '" + screen.SelectedKeyForCapture + "'"
                      + (screen.IsA2 ? ", cells " + screen.CellCountForCapture + ", primary " + (screen.PrimaryForCapture != null)
                                       + ", secondary " + ((screen.SecondaryAForCapture != null ? 1 : 0) + (screen.SecondaryBForCapture != null ? 1 : 0))
                                       + ", picker open " + screen.PickerOpenForCapture : ""));
        }

        // ================================================================== N1: the A2 Rift (Summon) screen
        //
        // Two states, each with a Legacy twin that forces SummonA2Switch off and shows the Rift as it was before N1:
        //
        //   Screen:Summon       the scratch profile as it stands: the opening guarantee live, PULL X10 out of reach (NEED n MORE)
        //   Screen:SummonRich   the same profile with the purse filled, so both pulls are affordable (the Primary, and the Secondary lit)
        //
        // SummonLegacy and SummonRichLegacy force the switch off. The reveal (SummonSequence) is not part of a still.
        // Each shot logs the fonts, the smallest size, the buttons, the smallest touch target and the switch flags.

        private static string N1SummonCore(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            return core == "Summon" || core == "SummonRich" ? core : null;
        }

        private static bool IsN1SummonTarget(string name)
        {
            return N1SummonCore(name) != null;
        }

        private static int N1SummonForce(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsN1SummonTarget(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        /// <summary>The rich states fill the purse so PULL X10 can be paid for. Scratch identity only, in memory, never saved.</summary>
        private static void SeedN1Summon(GameApp app, string name)
        {
            if (N1SummonCore(name) != "SummonRich") return;
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: refusing to seed the Rift on a real identity.");
                return;
            }
            if (app.Session.Profile.Shards < 5000) app.Session.Profile.Shards = 5000;
            app.RefreshHud();
        }

        private static void LogN1Summon(GameApp app, string name)
        {
            bool legacy = name.EndsWith("Legacy");
            SummonScreen screen = app.Router.Summon;
            if (screen == null) { Debug.LogWarning("PlayModeScreenshot: RIFT no Rift page for " + name); return; }
            UnityEngine.UI.Text[] texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Dictionary<string, int> byFont = new Dictionary<string, int>();
            int smallest = int.MaxValue;
            int shown = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                if (!texts[i].gameObject.activeInHierarchy || texts[i].text.Length == 0) continue;
                string fontName = texts[i].font != null ? texts[i].font.name : "none";
                int n;
                byFont.TryGetValue(fontName, out n);
                byFont[fontName] = n + 1;
                shown++;
                int size = texts[i].fontSize;
                if (texts[i].resizeTextForBestFit)
                {
                    int used = R64UsedFit(texts[i]);
                    size = used > 0 ? used : texts[i].resizeTextMinSize;
                }
                if (size < smallest) smallest = size;
                if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                    Debug.Log("PlayModeScreenshot: RIFT FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/" + texts[i].name + " text '" + texts[i].text + "'");
                if (!legacy && size < 22)
                    Debug.Log("PlayModeScreenshot: RIFT SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/" + texts[i].name + " '" + texts[i].text + "'");
            }
            string summary = "";
            foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
            Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
            Debug.Log("PlayModeScreenshot: RIFT FONTS " + name + " on screen (" + shown + " active Text with words): " + summary.Trim() + ", smallest active size " + smallest);
            UnityEngine.UI.Button[] buttons = screen.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            int liveButtons = 0;
            int smallestHit = int.MaxValue;
            string names = "";
            Canvas canvas = screen.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale <= 0f) scale = 1f;
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].gameObject.activeInHierarchy || !buttons[i].interactable) continue;
                liveButtons++;
                names += buttons[i].name + " ";
                RectTransform rt = buttons[i].transform as RectTransform;
                if (rt == null) continue;
                rt.GetWorldCorners(corners);
                float small = Mathf.Min(Mathf.Abs(corners[2].x - corners[0].x), Mathf.Abs(corners[2].y - corners[0].y)) / scale;
                if (small < smallestHit) smallestHit = Mathf.RoundToInt(small);
                if (!legacy && small < 48f)
                    Debug.Log("PlayModeScreenshot: RIFT SMALL TARGET " + Mathf.RoundToInt(small) + " on " + buttons[i].name);
            }
            Debug.Log("PlayModeScreenshot: RIFT BUTTONS " + name + " live " + liveButtons + ", smallest touch target " + smallestHit + ": " + names.Trim());
            Debug.Log("PlayModeScreenshot: RIFT FLAGS " + name + " SummonA2Switch.Enabled=" + SummonA2Switch.Enabled + ", IsA2=" + screen.IsA2
                      + ", slim top bar " + screen.SlimTopBar + ", hides top bar " + screen.HidesTopBar);
        }

        // ================================================================== N1: the A2 Campaign screen
        //
        // Three states, each with a Legacy twin that forces CampaignA2Switch off and shows the Campaign as it was before N1 on
        // the same profile:
        //
        //   Screen:Campaign      the profile as it is (the frontier stage), switch on
        //   Screen:CampaignMid   a profile that cleared everything before ch3_6 (the city painting), ch3_6 selected
        //   Screen:CampaignLate  a profile that cleared everything before ch5_3 (the divided realm painting), ch5_3 selected
        //
        // The Mid and Late states rewrite campaign progress, so they run only on the scratch identity (as the wall targets do).
        // Each shot logs the fonts, the smallest size, the buttons, the smallest touch target and which painting is behind.

        private const string N1MidStage = "ch3_6";
        private const string N1LateStage = "ch5_3";

        private static string N1CampaignCore(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            switch (core)
            {
                case "Campaign":
                case "CampaignMid":
                case "CampaignLate": return core;
            }
            return null;
        }

        private static bool IsN1CampaignTarget(string name)
        {
            return N1CampaignCore(name) != null;
        }

        private static int N1CampaignForce(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsN1CampaignTarget(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        /// <summary>The stage a Mid or Late target stands at, empty for the plain Campaign targets.</summary>
        private static string N1CampaignStage(string name)
        {
            string core = N1CampaignCore(name);
            if (core == "CampaignMid") return N1MidStage;
            if (core == "CampaignLate") return N1LateStage;
            return "";
        }

        /// <summary>Rebuilds the scratch campaign to stand at the given stage (every earlier stage cleared). Refuses on any identity but the scratch one.</summary>
        private static bool N1StandAt(GameApp app, string stageId)
        {
            if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Debug.LogError("PlayModeScreenshot: the Campaign state targets rewrite campaign progress, so they only run on the scratch identity. Skipping.");
                return false;
            }
            List<StageDef> stages = app.Session.Content.AllStages;
            int index = stages.IndexOf(app.Session.Content.GetStage(stageId));
            if (index < 0) return false;
            int level = 1;
            List<HeroInstance> team = app.Session.Profile.TeamHeroes();
            for (int i = 0; i < team.Count; i++) level = Math.Max(level, team[i].Level);
            _waveNow = 0;
            _waveArmorBase = app.Session.Profile.OwnedArmor.Count;
            RebuildCampaign(app, stages, index, 1, level);
            return true;
        }

        private static void LogN1Campaign(GameApp app, string name)
        {
            bool legacy = name.EndsWith("Legacy");
            CampaignScreen screen = app.Router.Campaign;
            if (screen == null) { Debug.LogWarning("PlayModeScreenshot: CAMPAIGN no Campaign page for " + name); return; }
            UnityEngine.UI.Text[] texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Dictionary<string, int> byFont = new Dictionary<string, int>();
            int smallest = int.MaxValue;
            int shown = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                if (!texts[i].gameObject.activeInHierarchy || texts[i].text.Length == 0) continue;
                string fontName = texts[i].font != null ? texts[i].font.name : "none";
                int n;
                byFont.TryGetValue(fontName, out n);
                byFont[fontName] = n + 1;
                shown++;
                int size = texts[i].fontSize;
                if (texts[i].resizeTextForBestFit)
                {
                    int used = R64UsedFit(texts[i]);
                    size = used > 0 ? used : texts[i].resizeTextMinSize;
                }
                if (size < smallest) smallest = size;
                if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne"))
                    Debug.Log("PlayModeScreenshot: CAMPAIGN FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/" + texts[i].name + " text '" + texts[i].text + "'");
                if (!legacy && size < 22)
                    Debug.Log("PlayModeScreenshot: CAMPAIGN SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/" + texts[i].name + " '" + texts[i].text + "'");
            }
            string summary = "";
            foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
            Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
            Debug.Log("PlayModeScreenshot: CAMPAIGN FONTS " + name + " on screen (" + shown + " active Text with words): " + summary.Trim() + ", smallest active size " + smallest);
            UnityEngine.UI.Button[] buttons = screen.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            int liveButtons = 0;
            int smallestHit = int.MaxValue;
            string names = "";
            Canvas canvas = screen.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale <= 0f) scale = 1f;
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].gameObject.activeInHierarchy || !buttons[i].interactable) continue;
                liveButtons++;
                names += buttons[i].name + " ";
                RectTransform rt = buttons[i].transform as RectTransform;
                if (rt == null) continue;
                rt.GetWorldCorners(corners);
                float small = Mathf.Min(Mathf.Abs(corners[2].x - corners[0].x), Mathf.Abs(corners[2].y - corners[0].y)) / scale;
                if (small < smallestHit) smallestHit = Mathf.RoundToInt(small);
                if (!legacy && small < 48f)
                    Debug.Log("PlayModeScreenshot: CAMPAIGN SMALL TARGET " + Mathf.RoundToInt(small) + " on " + buttons[i].name);
            }
            Debug.Log("PlayModeScreenshot: CAMPAIGN BUTTONS " + name + " (" + liveButtons + " live, smallest touch target " + smallestHit + "): " + names.Trim());
            Debug.Log("PlayModeScreenshot: CAMPAIGN FLAGS " + name + " CampaignA2Switch.Enabled=" + CampaignA2Switch.Enabled + ", IsA2=" + screen.IsA2
                      + ", slim top bar " + screen.SlimTopBar + (screen.IsA2 ? ", painting '" + screen.PaintingIdForCapture + "'" : ""));
        }

        // ================================================================== R62: the A2 Talents screen
        //
        // Five states, each with a Legacy twin that forces TalentsA2Switch off and shows the page as it was before R62 on the same
        // seeded profile. Kael (a starter 5-star) is ascended once, so talents I and II are open and III is shut:
        //
        //   Screen:TalentsA2Default    Kael, talent I running and lit (RUNNING chip, no button)
        //   Screen:TalentsA2Runnable   Kael, talent II lit (the one Primary, RUN THIS TALENT)
        //   Screen:TalentsA2Locked     Kael, talent III lit (a Secondary ASCEND TO TIER n and the hint)
        //   Screen:TalentsA2Costly     Nysera, ascended once, no pick, talent I lit (the audited cost plate and the Primary)
        //   Screen:TalentsA2Hero       a second 5-star with talent II running and lit, so the hero strip carries two discs
        //
        // Each shot logs the fonts, the smallest size, the visible graphics, the buttons and the smallest touch target.

        private static string R62Core(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            switch (core)
            {
                case "TalentsA2Default":
                case "TalentsA2Runnable":
                case "TalentsA2Locked":
                case "TalentsA2Costly":
                case "TalentsA2Hero": return core;
            }
            return null;
        }

        private static bool IsR62Target(string name)
        {
            return R62Core(name) != null;
        }

        private static int R62Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR62Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        /// <summary>The talent node lit for reading once the page is up.</summary>
        private static int R62Selection(string core)
        {
            switch (core)
            {
                case "TalentsA2Runnable": return 2;
                case "TalentsA2Locked": return 3;
            }
            return 1;
        }

        /// <summary>An owned copy of this 5-star, ascended once through the same calls the forge makes. Null when the hero is not in the content.</summary>
        private static HeroInstance R62Owned(GameApp app, string defId, string skipId)
        {
            HeroInstance hero = null;
            List<HeroInstance> owned = app.Session.Profile.Heroes;
            for (int i = 0; i < owned.Count && hero == null; i++)
                if (owned[i].DefId == defId) hero = owned[i];
            if (hero == null)
            {
                HeroDef def = null;
                List<HeroDef> heroes = app.Session.Content.Heroes;
                for (int i = 0; i < heroes.Count && def == null; i++)
                {
                    if (defId != null) { if (heroes[i].Id == defId) def = heroes[i]; continue; }
                    if (heroes[i].Stars >= 5 && heroes[i].Talents.Count >= HeroDef.MaxTalents && heroes[i].Id != skipId
                        && heroes[i].Id != "kael_the_unyielding" && heroes[i].Id != "nysera_the_missing_arrow") def = heroes[i];
                }
                if (def == null) return null;
                hero = app.Session.GrantHeroDirect(def, 0);
                if (hero == null) return null;
            }
            if (hero.Ascension == 0)
            {
                for (int guard = 0; guard < 8 && app.Session.AscensionBlocker(hero) != null; guard++)
                    app.Session.GrantHeroDirect(hero.Def, 0);
                AscensionResult result = app.Session.Ascend(hero);
                if (!result.Success)
                    Debug.LogWarning("PlayModeScreenshot: could not ascend " + hero.Def.Name + " for the talent page - " + result.Message);
            }
            return hero;
        }

        private static HeroInstance R62Subject(GameApp app, string core)
        {
            if (core == "TalentsA2Costly")
            {
                HeroInstance nysera = R62Owned(app, "nysera_the_missing_arrow", null);
                if (nysera == null) { Debug.LogWarning("PlayModeScreenshot: TALENTS Nysera is not in the content, the costly state is skipped."); return null; }
                app.Session.SelectTalent(nysera, 0);
                return nysera;
            }
            HeroInstance kael = TalentSubject(app);
            if (kael == null || core != "TalentsA2Hero") return kael;
            HeroInstance other = R62Owned(app, null, kael.DefId);
            if (other == null) { Debug.LogWarning("PlayModeScreenshot: TALENTS no second 5-star with talents, the hero shot shows Kael alone."); return kael; }
            app.Session.SelectTalent(other, 2);
            return other;
        }

        private static void LogR62(GameApp app, string name)
        {
            bool legacy = name.EndsWith("Legacy");
            TalentsScreen screen = app.Router.Talents;
            if (screen == null) { Debug.LogWarning("PlayModeScreenshot: TALENTS no Talents page for " + name); return; }
            UnityEngine.UI.Text[] texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Dictionary<string, int> byFont = new Dictionary<string, int>();
            int smallest = int.MaxValue;
            int shown = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                string fontName = texts[i].font != null ? texts[i].font.name : "none";
                int n;
                byFont.TryGetValue(fontName, out n);
                byFont[fontName] = n + 1;
                if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne") && texts[i].gameObject.activeInHierarchy)
                    Debug.Log("PlayModeScreenshot: TALENTS FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/"
                              + texts[i].name + " text '" + texts[i].text + "'");
                if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                {
                    shown++;
                    int size = texts[i].resizeTextForBestFit ? texts[i].resizeTextMinSize : texts[i].fontSize;
                    if (size < smallest) smallest = size;
                    if (!legacy && size < 22)
                        Debug.Log("PlayModeScreenshot: TALENTS SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/"
                                  + texts[i].name + " '" + texts[i].text + "'");
                }
            }
            string summary = "";
            foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
            Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
            Debug.Log("PlayModeScreenshot: TALENTS FONTS " + name + " on screen (" + texts.Length + " Text components, " + shown + " with text): "
                      + summary.Trim() + ", smallest active size " + smallest);
            UnityEngine.UI.Graphic[] graphics = screen.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
            int live = 0;
            for (int i = 0; i < graphics.Length; i++) if (graphics[i].gameObject.activeInHierarchy && graphics[i].color.a > 0.01f) live++;
            UnityEngine.UI.Button[] buttons = screen.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            int liveButtons = 0;
            int smallestHit = int.MaxValue;
            Canvas canvas = screen.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale <= 0f) scale = 1f;
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].gameObject.activeInHierarchy || !buttons[i].interactable) continue;
                liveButtons++;
                RectTransform rt = buttons[i].transform as RectTransform;
                if (rt == null) continue;
                rt.GetWorldCorners(corners);
                float small = Mathf.Min(Mathf.Abs(corners[2].x - corners[0].x), Mathf.Abs(corners[2].y - corners[0].y)) / scale;
                if (small < smallestHit) smallestHit = Mathf.RoundToInt(small);
                if (!legacy && small < 48f)
                    Debug.Log("PlayModeScreenshot: TALENTS SMALL TARGET " + Mathf.RoundToInt(small) + " on " + buttons[i].name);
            }
            Debug.Log("PlayModeScreenshot: TALENTS GRAPHICS " + name + " active visible " + live + ", text with words " + shown + ", live buttons " + liveButtons
                      + ", smallest touch target " + smallestHit);
            Debug.Log("PlayModeScreenshot: TALENTS FLAGS " + name + " TalentsA2Switch.Enabled=" + TalentsA2Switch.Enabled + ", IsA2=" + screen.IsA2
                      + (screen.IsA2 ? ", selected " + screen.SelectedForCapture : ""));
        }

        // ================================================================== R61: the A2 Events screen
        //
        // Three states, each with a Legacy twin that forces EventsA2Switch off and shows the page as it was before R61 on the same
        // seeded profile (they ride on SeedLiveEvents and ShowLiveSlot, through R61Core):
        //
        //   Screen:EventsA2Default    the weekly event, one quest ready to claim, the monthly event running beside it
        //   Screen:EventsA2Idle       the weekly event with every quest half done: nothing to claim
        //   Screen:EventsA2Track      the weekly event with the Event Track bought and the tiers claimed
        //
        // Each shot logs the fonts, the smallest size, the visible graphics, the buttons and the smallest touch target.

        private static string R61Core(string name)
        {
            string core = name.EndsWith("Legacy") ? name.Substring(0, name.Length - 6) : name;
            switch (core)
            {
                case "EventsA2Default": return "LiveEventsWeekly";
                case "EventsA2Idle": return "LiveEventsIdle";
                case "EventsA2Track": return "LiveEventsTrack";
            }
            return null;
        }

        private static bool IsR61Target(string name)
        {
            return R61Core(name) != null;
        }

        private static int R61Force(string target)
        {
            string name = target.StartsWith("Screen:") ? target.Substring(7) : target;
            if (!IsR61Target(name)) return 0;
            return name.EndsWith("Legacy") ? 2 : 1;
        }

        private static void LogR61(GameApp app, string name)
        {
            bool legacy = name.EndsWith("Legacy");
            LiveEventsScreen screen = app.Router.LiveEvents;
            if (screen == null) { Debug.LogWarning("PlayModeScreenshot: EVENTS no Events page for " + name); return; }
            UnityEngine.UI.Text[] texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Dictionary<string, int> byFont = new Dictionary<string, int>();
            int smallest = int.MaxValue;
            int shown = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                string fontName = texts[i].font != null ? texts[i].font.name : "none";
                int n;
                byFont.TryGetValue(fontName, out n);
                byFont[fontName] = n + 1;
                if (!legacy && !fontName.StartsWith("Nunito") && !fontName.StartsWith("LilitaOne") && texts[i].gameObject.activeInHierarchy)
                    Debug.Log("PlayModeScreenshot: EVENTS FONTS other font '" + fontName + "' on " + texts[i].transform.parent.name + "/"
                              + texts[i].name + " text '" + texts[i].text + "'");
                if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                {
                    shown++;
                    int size = texts[i].resizeTextForBestFit ? texts[i].resizeTextMinSize : texts[i].fontSize;
                    if (size < smallest) smallest = size;
                    if (!legacy && size < 22)
                        Debug.Log("PlayModeScreenshot: EVENTS SMALL TEXT " + size + " on " + texts[i].transform.parent.name + "/"
                                  + texts[i].name + " '" + texts[i].text + "'");
                }
            }
            string summary = "";
            foreach (KeyValuePair<string, int> pair in byFont) summary += pair.Key + "=" + pair.Value + " ";
            Debug.Log("PlayModeScreenshot: " + A2Kit.FontReport() + ", FontsLoaded=" + A2Kit.FontsLoaded);
            Debug.Log("PlayModeScreenshot: EVENTS FONTS " + name + " on screen (" + texts.Length + " Text components, " + shown + " with text): "
                      + summary.Trim() + ", smallest active size " + smallest);
            UnityEngine.UI.Graphic[] graphics = screen.GetComponentsInChildren<UnityEngine.UI.Graphic>(false);
            int live = 0;
            for (int i = 0; i < graphics.Length; i++) if (graphics[i].gameObject.activeInHierarchy && graphics[i].color.a > 0.01f) live++;
            UnityEngine.UI.Button[] buttons = screen.GetComponentsInChildren<UnityEngine.UI.Button>(false);
            int liveButtons = 0;
            int smallestHit = int.MaxValue;
            Canvas canvas = screen.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (scale <= 0f) scale = 1f;
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].gameObject.activeInHierarchy || !buttons[i].interactable) continue;
                liveButtons++;
                RectTransform rt = buttons[i].transform as RectTransform;
                if (rt == null) continue;
                rt.GetWorldCorners(corners);
                float small = Mathf.Min(Mathf.Abs(corners[2].x - corners[0].x), Mathf.Abs(corners[2].y - corners[0].y)) / scale;
                if (small < smallestHit) smallestHit = Mathf.RoundToInt(small);
                if (!legacy && small < 48f)
                    Debug.Log("PlayModeScreenshot: EVENTS SMALL TARGET " + Mathf.RoundToInt(small) + " on " + buttons[i].name);
            }
            Debug.Log("PlayModeScreenshot: EVENTS GRAPHICS " + name + " active visible " + live + ", text with words " + shown + ", live buttons " + liveButtons
                      + ", smallest touch target " + smallestHit);
            Debug.Log("PlayModeScreenshot: EVENTS FLAGS " + name + " EventsA2Switch.Enabled=" + EventsA2Switch.Enabled + ", IsA2=" + screen.IsA2);
        }

        // R19 STORE targets (Docs/DESIGN-STORE.md). Builder A's block. Every target seeds the scratch identity
        // through the rules (StoreOffers.Fulfil is internal to Core, so purchases here go through the debug
        // store and the purchase flow, exactly as a tap does) and shows a tab. Nothing runs on a real identity.
        private static bool IsStorePassScreen(string name)
        {
            return name == "StorePass" || name == "StorePassPremium";
        }

        private static bool IsLiveEventScreen(string name)
        {
            return name == "LiveEventsWeekly" || name == "LiveEventsMonthly" || name == "LiveEventsTrack" || name == "HubEvents" || IsR61Target(name);
        }

        private static void ShowLiveSlot(GameApp app, LiveEventSlot slot)
        {
            if (app.Router.LiveEvents == null) { Debug.LogWarning("PlayModeScreenshot: no Events page (LiveEventsSwitch is off)."); return; }
            app.Router.LiveEvents.ShowSlotForCapture(slot);
        }

        /// <summary>
        /// Seeds the live events through the rules: the clean scratch profile and the scripted debug store of the Store
        /// targets (SeedStore), then quests counted through LiveEvents.Record and claimed through the engine's claims, and
        /// the Event Track bought through the purchase flow exactly as the Buy button does. Scratch identity only.
        /// </summary>
        internal static void SeedLiveEvents(GameApp app, string name)
        {
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: refusing to seed the live events on a real identity.");
                return;
            }
            if (IsR61Target(name)) name = R61Core(name);
            SeedStore(app, name);
            GameSession session = app.Session;
            long now = TimeUtil.NowUnix();
            // The paid event offers open at 3-1 (store.json requiresStage): clear the campaign through it, in order.
            List<StageDef> campaign = session.Content.AllStages;
            for (int i = 0; i < campaign.Count; i++)
            {
                if (!session.Profile.ClearedStageIds.Contains(campaign[i].Id)) session.Profile.ClearedStageIds.Add(campaign[i].Id);
                if (campaign[i].Id == "ch3_1") break;
            }
            session.Profile.StagesCleared = CampaignProgress.CountCleared(session.Profile, session.Content);
            LiveEventSlot slot = name == "LiveEventsMonthly" ? LiveEventSlot.Monthly : LiveEventSlot.Weekly;
            LiveEventDef ev = LiveEvents.EventNow(session, slot, now);
            if (ev == null) { Debug.LogWarning("PlayModeScreenshot: no " + slot + " event is running; nothing to seed."); return; }

            // Half of every quest, and the first quests finished; the Track target finishes all of them.
            for (int i = 0; i < ev.Quests.Count; i++)
            {
                EventQuestDef q = ev.Quests[i];
                bool idle = name == "LiveEventsIdle";
                bool full = name == "LiveEventsTrack" || (!idle && i < 3);
                int amount = full ? q.Target : idle ? Mathf.Max(0, q.Target / 2) : Mathf.Max(1, q.Target / 2);
                if (amount <= 0) continue;
                if (q.Kind == EventQuestKind.AspectWin) { for (int k = 0; k < amount; k++) LiveEvents.RecordStageWin(session, now); }
                else LiveEvents.Record(session, q.Kind, amount, now);
            }
            // The first two quests claimed (the rest wait, so the page shows both states and the Hub's dot is lit);
            // the Track target claims every quest.
            for (int i = 0; i < ev.Quests.Count; i++)
                if (name == "LiveEventsTrack" || (name != "LiveEventsIdle" && i < 2)) LiveEvents.ClaimQuest(session, slot, ev.Quests[i].Id, now);

            if (name == "LiveEventsTrack")
            {
                StoreBuy(app, "event_track_weekly", "");
                for (int t = 1; t <= 4; t++) LiveEvents.ClaimFree(session, slot, t, now);
                for (int t = 1; t <= 3; t++) LiveEvents.ClaimPaid(session, slot, t, now);
            }
            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: seeded the live events for " + name + " (" + ev.Id + ", points " + session.Profile.LiveEvents.Of(slot).Points + ")");
        }

        private static bool IsStoreScreen(string name)
        {
            if (IsR60Target(name)) return true;
            switch (name)
            {
                case "StorePass":
                case "StorePassPremium":
                case "StorePacks":
                case "StorePacksPicker":
                case "StorePacksLedger":
                case "StorePacksGrowth":
                case "StorePurchase":
                case "StoreComingSoon":
                case "StoreShops":
                case "StorePickWaiting":
                case "StoreRelicPacks":
                case "StoreRelicPicker":
                case "StoreSkins":
                case "HubStore":
                    return true;
            }
            return false;
        }

        /// <summary>Buys an offer in the debug store, the way the Buy button does: the flow begins it, the debug store
        /// answers, the ledger grants once. The store is ticked by hand so the capture does not wait on frames.</summary>
        private static bool StoreBuy(GameApp app, string offerId, string heroId)
        {
            PurchaseService svc = PurchaseService.Instance;
            if (svc == null || svc.Flow == null) return false;
            PurchaseResult begun = svc.Flow.Buy(offerId, heroId);
            if (!begun.Success) { Debug.LogWarning("PlayModeScreenshot: the debug store would not begin " + offerId + ": " + begun.Message); return false; }
            for (int i = 0; i < 40 && svc.Flow.IsPending(offerId); i++) svc.Tick(0.1f);
            return !svc.Flow.IsPending(offerId);
        }

        private static void SeedStore(GameApp app, string name)
        {
            if (IsR60Target(name)) name = R60Core(name);
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: refusing to seed the Store on a real identity.");
                return;
            }
            // A CLEAN SCRATCH PROFILE for every Store target: the scratch identity's save carries the last target's purchases
            // (SOLD OUT, BOUGHT, 71K Gold, a Starter hero), so a fresh profile is written over it and adopted before anything
            // is seeded. Scratch identity only (the guard above); the real save is never touched.
            // Marked past the first session exactly as GameApp marks a scratch profile under the capture tools'
            // SuppressFirstRunKey (CreateNewProfile, then Onboarding.MarkComplete), or the story intro covers every shot.
            PlayerProfile fresh = GameSession.CreateNewProfile(app.Session.Content, TimeUtil.NowUnix());
            Onboarding.MarkComplete(fresh);
            SaveService.Save(fresh);
            app.AdoptSaveFromDisk();
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            // The debug store, scripted, with its account in the temp folder so a capture never touches the
            // player's own debug account; a NEW account file every run, so an earlier target's purchases are not
            // delivered again; fast, so a buy finishes inside the capture.
            PurchaseService.ForceDebugStore = true;
            PurchaseService.DebugAccountPath = Path.Combine(Path.GetTempPath(), "emberfall-capture-store-account-" + DateTime.UtcNow.Ticks + ".json");
            StoreScreen.CaptureComingSoon = name == "StoreComingSoon";
            TestStoreBanner.Capture = name == "StorePacks" || name == "StorePurchase";   // R26: the TEST STORE chip without the define

            // 2-12 cleared: a frontier with real numbers, and the Growth Fund's first milestone in reach.
            List<StageDef> stages = session.Content.AllStages;
            for (int i = 0; i < stages.Count; i++)
            {
                int chapter;
                string id = stages[i].ChapterId;
                if (id.Length > 2 && int.TryParse(id.Substring(2), out chapter) && chapter <= 2 && !profile.ClearedStageIds.Contains(stages[i].Id))
                    profile.ClearedStageIds.Add(stages[i].Id);
            }
            profile.StagesCleared = CampaignProgress.CountCleared(profile, session.Content);
            profile.Valor = 5000;
            profile.Coda = 5000;
            profile.ProvingHighestStanding = 5;
            profile.RecitalHighestFloor = 10;
            profile.LastIdleClaimUnix = now - 4 * 3600;
            StoreOffers.Bind(session);
            if (PurchaseService.Instance == null)
            {
                List<StoreOffer> offers = new List<StoreOffer>();
                for (int i = 0; i < session.Content.Store.Offers.Count; i++) offers.Add(session.Content.Store.Offers[i].Built);
                PurchaseService.Ensure(StoreRules.Shared, offers);
            }
            if (PurchaseService.Instance != null && PurchaseService.Instance.DebugStore != null) PurchaseService.Instance.DebugStore.DelaySeconds = 0.05;

            if (name == "StorePass" || name == "StorePassPremium")
            {
                for (int i = 0; i < 70; i++) WayfarersRoad.OnClaim(session, PassPointSource.Order, now);   // 560 points: tier 12
                for (int t = 1; t <= 4; t++) WayfarersRoad.Claim(session, t, null, now);
                if (name == "StorePassPremium")
                {
                    StoreBuy(app, StoreOffers.PassOfferId, "");
                    WayfarersRoad.ClaimPaid(session, 5, null, now);
                    WayfarersRoad.ClaimPaid(session, 10, null, now);
                }
            }
            else if (name == "StorePacksLedger")
            {
                StoreBuy(app, "ember_ledger", "");
            }
            else if (name == "StorePacksGrowth")
            {
                StoreBuy(app, "growth_fund", "");
            }
            else if (name == "HubStore")
            {
                StoreBuy(app, "ember_ledger", "");   // so the dot on the door has something to say
            }
            else if (name == "StorePickWaiting")
            {
                // R19 B: the store finishes a Starter Pact purchase and the app never had the pick (a restart, a timeout).
                PurchaseService waitSvc = PurchaseService.Instance;
                StoreOffer starter = StoreRules.Shared.Find("starter_pact");
                if (waitSvc != null && waitSvc.DebugStore != null && starter != null)
                {
                    waitSvc.DebugStore.Purchase(starter.ProductId);
                    waitSvc.Tick(1f);
                }
            }
            if (name == "StoreRelicPacks" || name == "StoreRelicPicker" || name == "StoreSkins") SeedR24Store(app, name);
            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: seeded the Store for " + name);
        }

        /// <summary>R24: chapters 1 to 4 cleared (the Relic Shop opens at 3-1, so the relic packs are open, and the Hero
        /// Contract at 4-1), then one purchase through the debug store so each target shows both states: a Satchel bought
        /// (sold out for the week) beside a Chest and a Choice still open, and a skin owned beside skins still for sale.</summary>
        private static void SeedR24Store(GameApp app, string name)
        {
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            List<StageDef> stages = session.Content.AllStages;
            for (int i = 0; i < stages.Count; i++)
            {
                int chapter;
                string chapterId = stages[i].ChapterId;
                if (chapterId.Length > 2 && int.TryParse(chapterId.Substring(2), out chapter) && chapter <= 4 && !profile.ClearedStageIds.Contains(stages[i].Id))
                    profile.ClearedStageIds.Add(stages[i].Id);
            }
            profile.StagesCleared = CampaignProgress.CountCleared(profile, session.Content);
            if (name == "StoreSkins") StoreBuy(app, "skin_kael_azure_test", "");
            else StoreBuy(app, "relic_dust_satchel", "");
        }

        /// <summary>R24: gives the scratch profile Azure Kael (the shipped test skin) through the grant path and puts it on
        /// Kael, so the Hero screen and the battle show the skin. Scratch identity only.</summary>
        private static bool SeedSkins(GameApp app)
        {
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: refusing to seed a skin on a real identity.");
                return false;
            }
            GameSession session = app.Session;
            HeroInstance kael = session.Profile.FindHeroByDefId("kael_the_unyielding");
            SkinDef skin = session.Content.Skins.Skin("kael_azure_test");
            if (kael == null || skin == null)
            {
                Debug.LogError("PlayModeScreenshot: no Kael (" + (kael != null) + ") or no test skin (" + (skin != null) + ") to seed; test skins visible: " + SkinsConfig.TestVisible + ".");
                return false;
            }
            // Granted through the one grant path, as a purchase or an event reward is, then worn through the rules.
            bool granted = StoreOffers.GrantSkinForCapture(session, skin.Id, TimeUtil.NowUnix());
            bool worn = HeroSkins.Equip(session, kael, skin.Id);
            SkinDef seen = HeroSkins.Worn(session.Profile, kael, session.Content);
            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: skin seed: granted " + granted + ", equipped " + worn + ", owned " + session.Profile.OwnsSkin(skin.Id)
                      + ", Kael wears " + (seen != null ? seen.Name + " (" + seen.BonusLine() + ")" : "NOTHING"));
            return seen != null;
        }

        private static HeroInstance SkinSubject(List<HeroInstance> owned)
        {
            for (int i = 0; i < owned.Count; i++) if (owned[i].DefId == "kael_the_unyielding") return owned[i];
            return owned[0];
        }

        /// <summary>
        /// Frame-based help for the Store targets (R19 A). 15 frames after the Show it says which screen is up and
        /// puts the Store back if anything else is (a shot of the Hub is a failed shot, and the log must say why). The
        /// purchase target buys the Weekly Pack 30 frames after the Show, through the debug store and the flow exactly
        /// as the Buy button does, and the screen refreshes on the flow's own Finished event; the shot is 60 frames later.
        /// </summary>
        private static void PumpStore(GameApp app, string name, int frame, int showAt)
        {
            if (!EditorScratchIdentity.IsScratch) return;   // never buy on a real profile: SeedStore refuses one, and so does this pump
            StoreScreen store = app.Router.Store;
            if (store == null) return;
            if (IsR60Target(name))
            {
                if (frame == showAt + 70) LogR60(app, name);
                name = R60Core(name);
            }
            if (frame == showAt + 15)
            {
                UIScreen current = app.Router.Current;
                Debug.Log("PlayModeScreenshot: " + name + " frame " + frame + ": screen is " + (current != null ? current.Id.ToString() : "none")
                          + ", gold " + app.Session.Profile.Gold + ", sealed gold " + app.Session.Profile.Sealed.Gold);
                if (name != "HubStore" && (current == null || current.Id != ScreenId.Store))
                {
                    Debug.LogWarning("PlayModeScreenshot: " + name + " is not showing the Store; showing it again.");
                    app.Router.Show(ScreenId.Store);
                    OpenStoreView(app, name);
                }
            }
            if (name == "StorePurchase" && frame == showAt + 30)
            {
                long goldBefore = app.Session.Profile.Gold;
                bool done = StoreBuy(app, "weekly_pack", "");
                Debug.Log("PlayModeScreenshot: StorePurchase bought the Weekly Pack in the debug store: finished " + done + ", gold " + goldBefore + " to " + app.Session.Profile.Gold
                          + ", sealed gold " + app.Session.Profile.Sealed.Gold);
                store.SelectForCapture("weekly_pack");
            }
        }

        /// <summary>Opens the tab a target photographs, after the Show.</summary>
        private static void OpenStoreView(GameApp app, string name)
        {
            if (IsR60Target(name)) name = R60Core(name);
            StoreScreen store = app.Router.Store;
            if (store == null) return;
            switch (name)
            {
                case "StorePass":
                case "StorePassPremium": store.OpenTab(StoreScreen.Tab.Pass); break;
                case "StoreShops": store.OpenTab(StoreScreen.Tab.Shops); break;
                case "StoreRelicPacks": store.SelectForCapture("relic_of_choice"); break;
                case "StoreRelicPicker": store.PickForCapture("relic_of_choice", app.Session.Content.Relics.Count > 0 ? app.Session.Content.Relics[0].Id : ""); break;
                case "StoreSkins": store.OpenTab(StoreScreen.Tab.Skins); break;
                case "StorePickWaiting": store.WaitingPickForCapture("brenna_the_remaining_wall"); break;
                case "StorePacks": store.SelectForCapture("starter_pact"); break;
                case "StorePacksLedger": store.SelectForCapture("ember_ledger"); break;
                case "StorePacksGrowth": store.SelectForCapture("growth_fund"); break;
                case "StoreComingSoon": store.SelectForCapture("weekly_pack"); break;
                case "StorePurchase":
                    store.SelectForCapture("weekly_pack");   // the buy itself runs later, on a frame (PumpStore)
                    break;
                case "StorePacksPicker":
                    if (store.IsA2) store.ChooseForCapture("starter_pact", "brenna_the_remaining_wall");
                    else store.PickForCapture("starter_pact", "brenna_the_remaining_wall");
                    break;
            }
            if (name == "StorePass" || name == "StorePassPremium")
            {
                store.OpenTab(StoreScreen.Tab.Pass);
                int passPage = SessionState.GetInt(PassPageKey, 0);
                if (passPage > 1) store.PageForCapture(passPage - 1);
            }
        }

        // THE R17 SINKS: the Quartermaster and the Relic Shop's upgrades. A separate block, kept apart
        // from the sinks above.
        private static bool IsR17SinkScreen(string name)
        {
            return name == "Quartermaster" || name == "QuartermasterBought" || name == "RelicShopUpgrade"
                || name == "WayfarersRoad" || name == "WayfarersRoadPaid" || name == "WayfarersRoadPicker"
                || name == "WayfarersRoadPage2" || name == "WayfarersRoadPage2Claimed";
        }

        /// <summary>
        /// Clears the campaign on the scratch profile (so the armor bag, the Quartermaster at 3-12 and the
        /// relics at 3-1 are open) and then does what the target names, all through the rules: the
        /// shelf is rolled by Quartermaster.Open and bought from by Quartermaster.Buy, the relics are
        /// granted by GrantRelic and raised by UpgradeRelic. Scratch identity only.
        /// </summary>
        private static void SeedR17Sinks(GameApp app, string name)
        {
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: refusing to seed the R17 sinks on a real identity.");
                return;
            }
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            List<StageDef> stages = session.Content.AllStages;
            for (int i = 0; i < stages.Count; i++)
                if (!profile.ClearedStageIds.Contains(stages[i].Id)) profile.ClearedStageIds.Add(stages[i].Id);
            profile.StagesCleared = CampaignProgress.CountCleared(profile, session.Content);

            if (name == "Quartermaster" || name == "QuartermasterBought")
            {
                profile.Gold = 60000000;
                Quartermaster.Open(session, now);
                if (name == "QuartermasterBought")
                {
                    Quartermaster.Buy(session, 0, now);
                    Quartermaster.Buy(session, 2, now);
                }
            }
            else if (name == "RelicShopUpgrade")
            {
                // Three relics at tiers 1, 2 and 3, and Dust left to show the next price and a button that works.
                profile.RelicDust = 2000000;
                List<RelicDef> relics = session.Content.Relics;
                for (int i = 0; i < 3 && i < relics.Count; i++)
                {
                    session.GrantRelic(relics[i].Id);
                    for (int t = 0; t < i; t++) session.UpgradeRelic(relics[i].Id, now);
                }
            }
            else if (name == "WayfarersRoad" || name == "WayfarersRoadPaid" || name == "WayfarersRoadPicker"
                     || name == "WayfarersRoadPage2" || name == "WayfarersRoadPage2Claimed")
            {
                // Mid-season: points through the pass's own call (the daily loop's claims are its only source),
                // the first six tiers claimed through Claim, Valor and Coda in hand for the buy buttons.
                // Every target sets the paid switch itself, so one shot cannot leak it into the next.
                PassPaidSwitch.Enabled = name == "WayfarersRoadPaid";
                profile.Valor = 5000;
                profile.Coda = 5000;
                int orders = name == "WayfarersRoadPicker" || name == "WayfarersRoadPage2" || name == "WayfarersRoadPage2Claimed" ? 90 : 50;   // 8 points each, 46 a tier: 720 points is tier 15, 400 is tier 8
                for (int i = 0; i < orders; i++) WayfarersRoad.OnClaim(session, PassPointSource.Order, now);
                for (int t = 1; t <= 6; t++) WayfarersRoad.Claim(session, t, null, now);
                if (name == "WayfarersRoadPage2Claimed")
                {
                    // R46: page two with tiers 11 to 15 claimed too, the selector's claimed tile (the dimmest state of its icon).
                    List<HeroDef> pool = WayfarersRoad.SelectorHeroes(session, 4);
                    for (int t = 11; t <= 15; t++) WayfarersRoad.Claim(session, t, t == 15 && pool.Count > 0 ? pool[0].Id : null, now);
                }
            }
            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: seeded the R17 sinks for " + name);
        }

        /// <summary>The picker target opens tier 15's four-star picker with the first listed hero chosen, after the Show.</summary>
        private static void OpenRoadPicker(GameApp app)
        {
            if (app.Router.WayfarersRoad == null) return;
            List<HeroDef> pool = WayfarersRoad.SelectorHeroes(app.Session, 4);
            if (pool.Count > 0) app.Router.WayfarersRoad.PickForCapture(15, pool[Mathf.Min(2, pool.Count - 1)].Id);
        }

        /// <summary>The picker targets open the hero picker with a hero chosen, after the Show.</summary>
        private static void OpenSinksPicker(GameApp app, string name)
        {
            if (name == "ArmoryPicker" && app.Router.Armory != null)
            {
                SinkItemDef item = app.Session.Content.Sinks.Item("armory_hero");
                if (item != null) app.Router.Armory.PickForCapture(item.Id, item.Heroes[Mathf.Min(2, item.Heroes.Count - 1)]);
            }
            if (name == "ArchivePicker" && app.Router.Archive != null)
            {
                SinkItemDef item = app.Session.Content.Sinks.Item("archive_hero");
                if (item != null) app.Router.Archive.PickForCapture(item.Id, item.Heroes[Mathf.Min(2, item.Heroes.Count - 1)]);
            }
        }

        /// <summary>Counts a fraction of an order's target through the rules (the kind's own counter,
        /// as a played wave or summon would) and optionally claims it.</summary>
        private static void FinishOrder(GameSession session, int index, long now, float fraction, bool claim)
        {
            DailyLoopState st = session.Profile.DailyLoop;
            if (index < 0 || index >= st.Orders.Count) return;
            OrderDef def = session.Content.Orders.Order(st.Orders[index].Id);
            if (def == null) return;
            int amount = Mathf.RoundToInt(def.Target * fraction);
            if (amount > 0) DailyLoop.Record(session, def.Kind, amount, now);
            if (claim) DailyLoop.ClaimOrder(session, def.Id, now);
        }

        private static void CheckLoopIsOff(GameApp app)
        {
            bool off = !DailyLoopSwitch.Enabled && app.Router.Orders == null && app.Session.Profile.DailyLoop.IsEmpty;
            Debug.Log(off
                ? "PlayModeScreenshot: [ok] the daily loop is off: no Orders page, no loop state, so the Hub below is the Hub without it."
                : "PlayModeScreenshot: [FAIL] the daily loop is NOT off (switch " + DailyLoopSwitch.Enabled + ", Orders page "
                  + (app.Router.Orders != null) + "). This capture is not the Hub without the loop.");
        }

        /// <summary>
        /// What the toast targets say. "Toast" is the sentence the live guild dungeon actually
        /// raised when floor 2 was asked for too early - the one that ran past both ends of the
        /// strip. "ToastLong" is longer than any one line can hold at either aspect, so the strip
        /// has to wrap and grow rather than only widen.
        /// </summary>
        private static string ToastSample(string name)
        {
            if (name == "Toast")
                return "The attempt was not recorded, so it was not spent. floor 2 opens when somebody in your guild clears floor 1";
            return "The attempt was not recorded, so it was not spent. The server said: no attempts left on floor 1 this "
                 + "cycle (3 of 3). Your three attempts come back when the cycle turns over, and the boards keep "
                 + "your best clear until then.";
        }

        /// <summary>
        /// Gives the profile a handful of real armour pieces and every relic, so the item screens
        /// have something to draw.
        ///
        /// One piece per slot per owned hero at one temper would be a wall of identical cards, so
        /// the tempers cycle: what a capture of these pages has to show is four different rarity
        /// borders and four different pip counts side by side, which is the whole of the item
        /// card's rarity read.
        /// </summary>
        /// <summary>
        /// Screen:ForgeCombined: the Forge after a Combine, made with the screen's own buttons. Three unworn Honed
        /// helms are rolled, one is tapped in the tray, COMBINE is pressed, and the forged Gilded helm is tapped so
        /// it sits on the anvil. Scratch identity only, nothing is saved.
        /// </summary>
        private static void CombineForCapture(GameApp app)
        {
            if (!EditorScratchIdentity.IsScratch)
            {
                Debug.LogError("PlayModeScreenshot: ForgeCombined seeds a profile, so it only runs on the scratch identity.");
                return;
            }
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            profile.Slag = 100000;
            string first = "";
            for (int i = 0; i < 3; i++)
            {
                ArmorPiece piece = ArmorRoller.Roll(session.Content.Armor, ArmorSlot.Helm, ArmorTemper.Honed,
                                                    Aspect.Lumen, 771000 + i);
                if (piece == null) continue;
                piece.Uid = profile.AllocateArmorUid();
                profile.OwnedArmor.Add(piece);
                if (first.Length == 0) first = piece.Uid;
            }
            app.Router.Show(ScreenId.Forge);
            bool picked = PressForCapture(app, "Tray_" + first);
            bool combined = PressForCapture(app, "Combine");
            ArmorPiece forged = profile.OwnedArmor[profile.OwnedArmor.Count - 1];
            bool shown = PressForCapture(app, "Tray_" + forged.Uid);
            Debug.Log("PlayModeScreenshot: FORGE combine picked " + picked + " pressed " + combined + " shown " + shown
                      + ", forged " + forged.Temper + " " + forged.Slot);
        }

        /// <summary>Presses the newest button of this name on the Forge. A rebuild destroys the old one only at
        /// the end of the frame, so the last match is the live one.</summary>
        private static bool PressForCapture(GameApp app, string name)
        {
            UnityEngine.UI.Button[] buttons = app.Router.Current.Root.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            UnityEngine.UI.Button last = null;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i].name == name) last = buttons[i];
            if (last == null || !last.interactable) return false;
            last.onClick.Invoke();
            return true;
        }

        internal static void PopulateItems(GameApp app)
        {
            GameSession session = app.Session;
            ArmorConfig config = session.Content != null ? session.Content.Armor : null;
            if (config == null || !config.IsUsable)
            {
                Debug.LogWarning("PlayModeScreenshot: the armor config is not usable, so the item"
                                 + " screens will photograph empty.");
                return;
            }

            PlayerProfile profile = session.Profile;
            if (profile.OwnedArmor.Count == 0)
            {
                int seed = 770000;
                for (int h = 0; h < profile.Heroes.Count && h < 4; h++)
                {
                    HeroInstance hero = profile.Heroes[h];
                    if (hero.Def == null) continue;
                    for (int sIdx = 0; sIdx < ArmorInfo.AllSlots.Length; sIdx++)
                    {
                        ArmorTemper temper = (ArmorTemper)((h + sIdx) % 4);
                        ArmorPiece piece = ArmorRoller.Roll(config, ArmorInfo.AllSlots[sIdx], temper,
                                                            hero.Def.Aspect, seed++);
                        if (piece == null) continue;
                        piece.Uid = profile.AllocateArmorUid();
                        profile.OwnedArmor.Add(piece);
                        if (h == 0) session.EquipArmor(hero, piece.Uid);
                    }
                }
            }

            // HALF the relics, not all of them. Granting every relic makes the shop photograph as
            // ten OWNED cards, which shows one of that screen's two states and hides the other -
            // and the one it hides is the card with a price and a BUY on it, which is what the
            // shop is for.
            for (int i = 0; i < session.Content.Relics.Count; i += 2)
                session.GrantRelic(session.Content.Relics[i].Id);

            app.RefreshHud();
            Debug.Log("PlayModeScreenshot: the profile now holds " + profile.OwnedArmor.Count
                      + " armor pieces and " + profile.OwnedRelics.Count + " relics.");
        }

        /// <summary>
        /// Opens one of the Hub's layers, one frame after the Hub itself is shown.
        ///
        /// A frame apart on purpose: ScreenRouter.Show closes every open layer before it changes
        /// screens, so opening a popup in the same call that shows the Hub opens it and closes it
        /// again. The schedule below runs this on the frame AFTER the Show.
        /// </summary>
        private static void OpenHubLayer(GameApp app, string name)
        {
            SessionState.SetString(HubLayerKey, name);
        }

        private const string HubLayerKey = "PlayModeScreenshot.HubLayer";
        private const string AbilityKey = "PlayModeScreenshot.AbilityBreakdown";

        /// <summary>
        /// A hero to photograph the talent page on, ascended exactly one tier so the page shows
        /// both of the states the ascension gate has: two cards the player can run and one that
        /// reads LOCKED with the tier that opens it (DESIGN-TALENTS T6).
        ///
        /// The ascension is real. GameSession.Ascend is the only way a tier moves in the game, it
        /// charges copies, and the copy is granted through GrantHeroDirect first - the same reason
        /// PopulateItems rolls armour through ArmorRoller instead of poking the profile. A
        /// screenshot of a tier no code path produces would be evidence of nothing.
        ///
        /// Returns null when the profile owns no hero that authors talents, and the caller skips
        /// the shot rather than faking one.
        /// </summary>
        internal static HeroInstance TalentSubject(GameApp app)
        {
            List<HeroInstance> owned = app.Session.Profile.Heroes;
            if (owned == null) return null;
            HeroInstance subject = null;
            // Kael first when the profile has him: he is a starter, and the hero the trial's
            // confidence batches were diagnosed on, so his page is the one that shows a reading
            // taking more than forty fights to settle. Any other talent hero is the fallback.
            for (int i = 0; i < owned.Count && subject == null; i++)
                if (owned[i].DefId == "kael_the_unyielding" && owned[i].Def != null
                    && owned[i].Def.Talents.Count >= HeroDef.MaxTalents) subject = owned[i];
            for (int i = 0; i < owned.Count && subject == null; i++)
                if (owned[i].Def != null && owned[i].Def.Talents.Count >= HeroDef.MaxTalents) subject = owned[i];
            if (subject == null) return null;

            // One tier, no more: at tier 1 the third card is still shut, which is the frame worth
            // taking. A fully ascended subject would photograph a page with nothing locked on it.
            if (subject.Ascension == 0)
            {
                for (int guard = 0; guard < 8 && app.Session.AscensionBlocker(subject) != null; guard++)
                    app.Session.GrantHeroDirect(subject.Def, 0);
                AscensionResult result = app.Session.Ascend(subject);
                if (!result.Success)
                    Debug.LogWarning("PlayModeScreenshot: could not ascend " + subject.Def.Name
                                     + " for the talent page - " + result.Message
                                     + ". Shooting it at tier 0, where all three cards read LOCKED but the first.");
            }
            app.Session.SelectTalent(subject, 1);
            return subject;
        }

        /// <summary>
        /// A five-star holding the copies its next ascension costs, so the ascend tab photographs
        /// a card that can actually be pressed.
        ///
        /// The copies are granted, the ascension is NOT taken: the frame worth having is the one
        /// before the step, because the before-and-after rows and the level-reset warning are the
        /// whole of what that tab exists to say and they are gone the moment it is pressed.
        ///
        /// Returns null when the profile owns no five-star at all, and the caller skips the shot.
        /// </summary>
        private static HeroInstance FusionAscendSubject(GameApp app)
        {
            List<HeroInstance> owned = app.Session.Profile.Heroes;
            if (owned == null) return null;

            // A TIER-0 FIVE-STAR STANDING AT ITS CAP, which is the frame the card's three rows are
            // checked against: tier level 9 » 1, Level 9 » 10, cap 9 » 18. The capture profile
            // carries heroes from before the star-gated caps at Level 60 (DESIGN-BUILD-ORDER,
            // Known bugs), and one of those photographs four correct figures for a hero that
            // should not exist. So an owned hero already at its cap is taken first, and failing
            // that an unowned five-star is granted and levelled to its cap through the same
            // LevelUpHero the hero page calls. Each level's price is seeded first, the way
            // DebugCheatPanel seeds gold: a fresh profile cannot pay for nine levels, and the
            // frame stopped at Level 3 the first time this ran.
            HeroInstance subject = null;
            for (int i = 0; i < owned.Count && subject == null; i++)
            {
                HeroInstance h = owned[i];
                if (h.Def != null && h.Def.Stars >= 5 && h.Ascension == 0
                    && h.Level == app.Session.HeroLevelCapOf(h)) subject = h;
            }
            List<HeroDef> heroes = app.Session.Content.Heroes;
            for (int i = 0; i < heroes.Count && subject == null; i++)
            {
                HeroDef def = heroes[i];
                if (def.Stars < 5 || def.Talents.Count < HeroDef.MaxTalents || app.Session.Profile.Owns(def.Id)) continue;
                HeroInstance granted = app.Session.GrantHeroDirect(def, 0);
                if (granted == null) continue;
                for (int guard = 0; guard < 100 && granted.Level < app.Session.HeroLevelCapOf(granted); guard++)
                {
                    app.Session.Profile.Gold += app.Session.LevelUpCost(granted);
                    app.Session.LevelUpHero(granted, 1);
                }
                if (granted.Level != app.Session.HeroLevelCapOf(granted))
                    Debug.LogWarning("PlayModeScreenshot: " + def.Name + " stopped at Level " + granted.Level
                                     + " short of its cap.");
                subject = granted;
            }
            for (int i = 0; i < owned.Count && subject == null; i++)
                if (owned[i].Def != null && owned[i].Def.Stars >= 5) subject = owned[i];
            if (subject == null) return null;

            for (int guard = 0; guard < 8 && app.Session.AscensionBlocker(subject) != null; guard++)
                app.Session.GrantHeroDirect(subject.Def, 0);
            if (app.Session.AscensionBlocker(subject) != null)
                Debug.LogWarning("PlayModeScreenshot: " + subject.Def.Name + " still cannot ascend - "
                                 + app.Session.AscensionBlocker(subject)
                                 + ". Shooting the ascend tab blocked, which is also a state it has.");
            return subject;
        }

        /// <summary>
        /// A low-star hero of a SEED aspect, with generic fodder beside it, so the convert tab
        /// photographs the rule that only Umbra and Lumen carry.
        ///
        /// FusionScreen.ShowHero sends anything below five stars to the convert tab on its own
        /// aspect, so handing it one of these is the same door a player comes through from the
        /// hero page - not a second way in written for the camera.
        ///
        /// The fodder is granted rather than assumed: a fresh profile owns a handful of heroes and
        /// an empty grid proves the empty state and nothing about the cells, the points meter or
        /// the not-this-aspect tag, which are the whole of that tab.
        /// </summary>
        private static HeroInstance FusionConvertSubject(GameApp app)
        {
            List<HeroDef> heroes = app.Session.Content.Heroes;
            HeroInstance seed = null;
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroDef def = heroes[i];
                if (def.Stars >= 5 || def.Stars < 1) continue;
                bool seedAspect = app.Session.IsSeedAspect(def.Aspect);
                // Two copies of the seed and one of everything else: the seed needs a spare body
                // to be offerable at all, and one of each of the rest fills the grid without
                // making the shot a picture of a collection nobody has.
                app.Session.GrantHeroDirect(def, 0);
                if (seedAspect)
                {
                    app.Session.GrantHeroDirect(def, 0);
                    if (seed == null) seed = app.Session.Profile.FindHeroByDefId(def.Id);
                }
            }
            return seed;
        }

        /// <summary>
        /// The owned hero whose busiest single ability carries the most printable numbers.
        ///
        /// Counted from the effect data rather than guessed, and counted the way the card counts:
        /// AbilityMath.Carries is the same predicate the hero page reads. Falls back to the first
        /// hero when nobody owns anything with a number on it.
        /// </summary>
        private static HeroInstance BusiestHero(List<HeroInstance> owned)
        {
            HeroInstance best = owned[0];
            int bestCount = -1;
            for (int i = 0; i < owned.Count; i++)
            {
                HeroDef def = owned[i].Def;
                if (def == null) continue;
                int most = 0;
                most = Math.Max(most, CountValues(def.BasicAttack));
                most = Math.Max(most, CountValues(def.Active));
                for (int p = 0; p < def.Passives.Count; p++)
                    most = Math.Max(most, CountValues(AbilityMath.AsAbility(def.Passives[p])));
                if (most > bestCount) { bestCount = most; best = owned[i]; }
            }
            return best;
        }

        private static int CountValues(AbilityDef ability)
        {
            if (ability == null) return 0;
            int n = 0;
            for (int i = 0; i < ability.Effects.Count; i++)
                if (AbilityMath.Carries(ability.Effects[i])) n++;
            return n;
        }

        // ------------------------------------------------------------------ audio play proof

        /// <summary>The tiers the audio summon plays: a 1-star (the flat reveal), a 3-star and a
        /// 5-star (the biggest reveal and its five star pings), so every summon.reveal.N a batch can
        /// hit that matters fires once.</summary>
        private static readonly int[] AudioSummonTiers = { 1, 3, 5 };

        private static int _roundTripPhase;
        private static float _roundTripAt;          // Time.realtimeSinceStartup when the phase began
        private static int _roundTripFrame;         // the frame the closing shot is counted from
        private static float _audioFightStart = -1f;

        /// <summary>
        /// AudioRoundTrip (R14-MUSIC), started as Screen:AudioRoundTrip=&lt;stage id&gt; (the next
        /// stage when none is named): the hub, the map, one whole fight, and the hub again, each calm
        /// screen held long enough to hear it (4 s, 3 s, and 4 s on the way back, in real seconds). The cue log (EMBERFALL_CUE_LOG) must show music.hub, then
        /// music.map as a same-track carry, then the fight's battle track (a crossfade), the victory
        /// duck and stinger, and the hub again after the fight. The fight is played in real time like
        /// AudioFight, so a skill moment in it writes its DUCK line too. Nothing here decides anything:
        /// it presses the same Router.Show a tap does.
        /// </summary>
        private static void PumpAudioRoundTrip(GameApp app, string name, int frame, int showAt, int slot)
        {
            // Every hold and the fight ceiling are real seconds: the editor's frame rate is not 60.
            const float HubHold = 4f;
            const float MapHold = 3f;     // long enough to see the carry and no restart
            const float Hold = 1f;        // a beat on the result before leaving it
            const float FightCeiling = 240f;
            const int PaintDelay = 20;
            float clock = Time.realtimeSinceStartup;

            if (frame == showAt)
            {
                _roundTripPhase = 0;
                _roundTripAt = clock;
                return;
            }
            if (frame < showAt) return;

            switch (_roundTripPhase)
            {
                case 0:
                    if (clock - _roundTripAt < HubHold) return;
                    app.Router.Show(ScreenId.Campaign);
                    Debug.Log("PlayModeScreenshot: AudioRoundTrip is on the map at frame " + frame + ".");
                    _roundTripPhase = 1;
                    _roundTripAt = clock;
                    return;
                case 1:
                    if (clock - _roundTripAt < MapHold) return;
                    string asked = SessionState.GetString(BattleStageKey, "");
                    // Screen:Battle=<stage>+env_<id>+five fights the stage on another backdrop (capture only; the loaded
                    // content is re-read every play session, so the change is gone with it). It is how the generated
                    // backdrops (proving, deep, tidal, coast) are shot without playing the mode that owns them.
                    string envAsked = "";
                    int envAt = asked.IndexOf("+env_", StringComparison.Ordinal);
                    if (envAt >= 0) { envAsked = asked.Substring(envAt + 5); asked = asked.Substring(0, envAt); }
                    StageDef next = asked.Length > 0 ? app.Session.Content.GetStage(asked) : app.Session.NextStage;
                    if (next != null && envAsked.Length > 0) next.Environment = envAsked;
                    if (next == null)
                    {
                        Debug.LogWarning("PlayModeScreenshot: no campaign stage to fight, skipping AudioRoundTrip.");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    app.Router.Battle.SetStage(next);
                    app.Router.Show(ScreenId.Battle);
                    Debug.Log("PlayModeScreenshot: AudioRoundTrip is fighting " + next.Id + " at frame " + frame + ".");
                    _roundTripPhase = 2;
                    _roundTripAt = clock;
                    return;
                case 2:
                    BattleScreen fight = app.Router.Battle;
                    bool timedOut = clock - _roundTripAt > FightCeiling;
                    if ((fight != null && fight.Finished) || timedOut)
                    {
                        if (timedOut) Debug.LogWarning("PlayModeScreenshot: the fight did not finish within " + FightCeiling + " s. Leaving it.");
                        _roundTripPhase = 3;
                        _roundTripAt = clock;
                    }
                    return;
                case 3:
                    if (clock - _roundTripAt < Hold) return;
                    app.Router.Show(ScreenId.MainMenu);
                    Debug.Log("PlayModeScreenshot: AudioRoundTrip is back on the hub at frame " + frame + ".");
                    _roundTripPhase = 4;
                    _roundTripAt = clock;
                    return;
                case 4:
                    if (clock - _roundTripAt < HubHold) return;
                    _roundTripPhase = 5;
                    _roundTripFrame = frame;
                    return;
                default:
                    if (frame == _roundTripFrame + PaintDelay - 5) Canvas.ForceUpdateCanvases();
                    if (frame == _roundTripFrame + PaintDelay) Shoot(name, frame, slot);
                    return;
            }
        }

        private static int _audioSummonStart;
        private static int _audioSummonSettledAt;
        private static int _audioSummonSettledIndex;
        private static int _audioSummonSummaryAt;
        private static int _audioSummonDoneAt;

        /// <summary>
        /// AudioSummon: plays a summon through its press, buildup, tell, flash, reveals, star pings
        /// and summary, in real time, so the cue log (EMBERFALL_CUE_LOG) records summon.start,
        /// summon.charge (LOOP+ and LOOP-), summon.reveal.1, .3 and .5, and summon.star.
        ///
        /// It uses SummonScreen.DebugPreview, so the tiers are SEEDED: nothing is rolled, no shard
        /// is spent and no hero is granted (a real pull cannot be made to land a 5-star). The sound
        /// path is the real one: the sequence fires the same SummonBeat calls either way. Each
        /// settled hero is tapped after a short wait, the way a player taps TAP TO CONTINUE; the
        /// summary is held for a moment and then the sequence is aborted, which also exercises the
        /// abort path that used to leave the charge loop running (the log must show LOOP- before it).
        /// </summary>
        private static void PumpAudioSummon(GameApp app, string name, int frame, int showAt, int slot)
        {
            const int Ceiling = 9000;
            const int SettleHold = 90;
            const int SummaryHold = 150;
            const int PaintDelay = 20;

            if (frame == showAt)
            {
                _audioSummonStart = 0;
                _audioSummonSettledAt = 0;
                _audioSummonSettledIndex = -1;
                _audioSummonSummaryAt = 0;
                _audioSummonDoneAt = 0;
                return;
            }
            if (frame < showAt) return;

            SummonScreen summon = app.Router.Summon;
            SummonSequence seq = summon != null ? summon.DebugSequence : null;
            if (seq == null)
            {
                Debug.LogWarning("PlayModeScreenshot: no summon screen or sequence, skipping AudioSummon.");
                SessionState.SetInt(StageKey, slot + 1);
                return;
            }

            if (_audioSummonStart == 0)
            {
                if (frame < showAt + 30) return;
                summon.DebugPreview(AudioSummonTiers);
                _audioSummonStart = frame;
                Debug.Log("PlayModeScreenshot: AudioSummon started a seeded preview of tiers 1, 3 and 5 at frame " + frame + ".");
                return;
            }

            if (_audioSummonDoneAt == 0)
            {
                bool timedOut = frame > _audioSummonStart + Ceiling;
                if (!seq.Running || timedOut)
                {
                    if (timedOut)
                    {
                        Debug.LogWarning("PlayModeScreenshot: the summon did not finish within " + Ceiling + " frames. Aborting it.");
                        seq.Abort();
                    }
                    _audioSummonDoneAt = frame;
                    return;
                }

                if (seq.Current == SummonSequence.Phase.Summary)
                {
                    if (_audioSummonSummaryAt == 0) _audioSummonSummaryAt = frame;
                    else if (frame - _audioSummonSummaryAt >= SummaryHold)
                    {
                        seq.Abort();
                        _audioSummonDoneAt = frame;
                    }
                    return;
                }

                if (seq.IsSettled)
                {
                    if (_audioSummonSettledIndex != seq.Index) { _audioSummonSettledIndex = seq.Index; _audioSummonSettledAt = frame; }
                    else if (frame - _audioSummonSettledAt >= SettleHold)
                    {
                        _audioSummonSettledAt = frame;
                        seq.Tap();
                    }
                }
                return;
            }

            if (frame == _audioSummonDoneAt + PaintDelay - 5) Canvas.ForceUpdateCanvases();
            if (frame == _audioSummonDoneAt + PaintDelay) Shoot(name, frame, slot);
        }

        /// <summary>P2: a Tap* target takes its own captures through ShotOnDemand, so it only advances the schedule when its script is done.</summary>
        internal static void TapTargetDone(int slot, int frame)
        {
            SessionState.SetInt(LastShotKey, frame);
            SessionState.SetInt(StageKey, slot + 1);
        }

        /// <summary>Requests one screen's PNG and advances the schedule to the next screen.
        ///
        /// The frame size is in the FILE NAME, not only in the log. Two captures of one screen at
        /// two aspects are two pieces of evidence about two different layouts, and writing both
        /// to one path means the second silently replaces the first and the run reports two
        /// successes for one surviving file.</summary>
        private static void Shoot(string name, int frame, int slot)
        {
            string file = "screen_" + name + SessionState.GetString(SuffixKey, "") + ".png";
            // The talent page measures on its own frames, and a capture that fired mid-trial
            // would photograph "Measuring..." or a reading still on its first batch.
            if ((name == "Talents" || IsR62Target(name)) && GameApp.Instance != null) GameApp.Instance.Router.Talents.FinishTrialForCapture();
            if (IsR62Target(name) && GameApp.Instance != null) LogR62(GameApp.Instance, name);
            if (IsR63Target(name) && GameApp.Instance != null) LogR63(GameApp.Instance, name);
            if (IsR64Target(name) && GameApp.Instance != null) LogR64(GameApp.Instance, name);
            if (IsN1SummonTarget(name) && GameApp.Instance != null) LogN1Summon(GameApp.Instance, name);
            if (IsN1CampaignTarget(name) && GameApp.Instance != null) LogN1Campaign(GameApp.Instance, name);
            if (name == "SettingsCredits" && GameApp.Instance != null) GameApp.Instance.Router.Settings.ScrollToEndForCapture();
            if (name == "SettingsDeviceLog" && GameApp.Instance != null) GameApp.Instance.Router.Settings.ScrollToDeviceLogForCapture();
            if ((name == "SettingsPlaytest" || name == "SettingsPlaytestEnd") && GameApp.Instance != null)
                GameApp.Instance.Router.Settings.OpenPlaytestForCapture(name == "SettingsPlaytestEnd");
            ButtonHierarchyCheck.Report(file);   // R53: one BUTTONCHECK line per capture, read by Tools/button-check-table.ps1
            ScreenCapture.CaptureScreenshot(OutputPath(file), 1);
            Debug.Log("PlayModeScreenshot: requested " + file);
            SessionState.SetInt(LastShotKey, frame);
            SessionState.SetInt(StageKey, slot + 1);
            // Cleared here rather than at the next screen's start: Battle and Result both arm on
            // this key, so an ALL run that left it set would shoot the second of them on the
            // first one's arming frame and photograph a screen that had not been shown yet.
            SessionState.SetInt(BattleArmKey, 0);
        }

        /// <summary>The target name a capture asks for, as the door the Hub already has.</summary>
        private static string HubLayerName(string target)
        {
            switch (target)
            {
                case "Claim": return "claim";
                case "Sheet": return "profile";
                case "Menu": return "menu";
                case "Gallery": return "gallery";
            }
            return "dialog";
        }

        // ================================================================== wave result

        private static bool IsWaveResultTarget(string name)
        {
            return name == "WaveResult" || name == "WaveResultAuto" || name == "WaveResultCleared"
                   || name == "WaveResultLost" || name == "WaveReplay" || name == "WaveReplayResult"
                   || name == "WaveReplayHeal" || name == "WaveStatsLost" || name == "WaveStatsCleared"
                   || IsWallLostTarget(name);
        }

        /// <summary>The R81 and R86 loss targets at the wall: lines off, lines on, walls off.</summary>
        private static bool IsWallLostTarget(string name)
        {
            return name == "WallLost" || name == "WallLostLines" || name == "WallLostOff";
        }

        /// <summary>The wall the R81 targets stand at: 2-6, a front wall the starter line does not answer.</summary>
        private const string R81WallStage = "ch2_6";

        /// <summary>Whether a target runs with the answer walls switch on: WallCard and WallLost on, their Off twins
        /// off, every other target at the shipped default.</summary>
        private static bool R81WallsOn(string name)
        {
            if (name == "WallCard" || name == "WallLost" || name == "WallCardLines" || name == "WallLostLines") return true;
            if (name == "WallCardOff" || name == "WallLostOff") return false;
            return AnswerWallSwitch.ShippedDefault;
        }

        /// <summary>R86: whether a target draws the answer wall lines: only the Lines twins, which show R81's line;
        /// every other target, WallCard and WallLost included, runs at the shipped default (off).</summary>
        private static bool R86LinesOn(string name)
        {
            if (name == "WallCardLines" || name == "WallLostLines") return true;
            return AnswerWallLinesSwitch.ShippedDefault;
        }

        /// <summary>Rebuilds the scratch campaign to stand at the first battle of the R81 wall, the line at its own
        /// levels. Refuses on any identity but the scratch one, as SeedWaveResult does.</summary>
        private static bool R81StandAtWall(GameApp app)
        {
            if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Debug.LogError("PlayModeScreenshot: the wall targets rewrite campaign progress, so they only run on the scratch identity. Skipping.");
                return false;
            }
            List<StageDef> stages = app.Session.Content.AllStages;
            int index = stages.IndexOf(app.Session.Content.GetStage(R81WallStage));
            if (index < 0) return false;
            int level = 1;
            List<HeroInstance> team = app.Session.Profile.TeamHeroes();
            for (int i = 0; i < team.Count; i++) level = Math.Max(level, team[i].Level);
            _waveNow = 0;
            _waveArmorBase = app.Session.Profile.OwnedArmor.Count;
            RebuildCampaign(app, stages, index, 1, level);
            return true;
        }

        /// <summary>The wave target whose seeded state a stats target photographs: the panel is
        /// opened over the lost wave or over the stage clear those targets already build.</summary>
        private static string WaveBase(string name)
        {
            if (name == "WaveStatsLost") return "WaveResultLost";
            if (name == "WaveStatsCleared") return "WaveResultCleared";
            if (IsWallLostTarget(name)) return "WaveResultLost";
            return name;
        }

        private const string ReplayStageKey = "PlayModeScreenshot.ReplayStage";

        /// <summary>True when a dotted moment spec carries a suffix token ("off", "v1", "v2") after
        /// the kind. The first part is the kind and never a suffix.</summary>
        private static bool MomentHasToken(string spec, string token)
        {
            string[] parts = spec.Split('.');
            for (int i = 1; i < parts.Length; i++)
                if (string.Equals(parts[i], token, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>"kind[.aspect][.off][.v1|.v2]" to its parts. False for anything else.</summary>
        private static bool ParseMoment(string spec, out MomentKind kind, out Aspect? aspect, out bool off)
        {
            kind = MomentKind.None;
            aspect = null;
            off = false;
            string[] parts = spec.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].ToLowerInvariant();
                if (i == 0)
                {
                    if (p == "hit") kind = MomentKind.Hit;
                    else if (p == "crit") kind = MomentKind.Crit;
                    else if (p == "skill") kind = MomentKind.Skill;
                    else if (p == "heal") kind = MomentKind.Heal;
                    else if (p == "death") kind = MomentKind.Death;
                    else if (p == "buff") kind = MomentKind.Buff;
                    else if (p == "debuff") kind = MomentKind.Debuff;
                    else if (p == "shield") kind = MomentKind.Shield;
                    else return false;
                }
                else if (p == "off") off = true;
                else if (p == "five") { }                 // a full five hero line, read by MomentHasToken
                else if (p == "v1" || p == "v2") { }     // the R15 feel preset, read by MomentHasToken
                else
                {
                    Aspect a;
                    if (!Enum.TryParse(p, true, out a)) return false;
                    aspect = a;
                }
            }
            return kind != MomentKind.None;
        }

        /// <summary>Frames to let a moment play on after it arrives, so the shot lands on its look:
        /// the flash is at its peak and the number is still popping for a hit or a crit, the dim and
        /// the ring are at their strongest for a skill, the heal ring is out, a death is mid-sink.</summary>
        private static int MomentSettleFrames(MomentKind kind)
        {
            // R15 v2: a hit flash is a 0.06 s tint and a basic puff lasts 0.14 s, so those shots are
            // taken early; the skill burst and the buff, debuff and shield looks are shot near their peak.
            if (Feel.V2)
            {
                switch (kind)
                {
                    case MomentKind.Hit: return 1;
                    case MomentKind.Crit: return 1;
                    case MomentKind.Skill: return 8;
                    case MomentKind.Heal: return 8;
                    case MomentKind.Buff: return 12;
                    case MomentKind.Debuff: return 12;
                    case MomentKind.Shield: return 5;
                }
            }
            switch (kind)
            {
                case MomentKind.Skill: return 4;
                case MomentKind.Heal: return 6;
                case MomentKind.Death: return 14;
                default: return 3;
            }
        }

        /// <summary>
        /// Screen:BattleMoment. Stage 0 waits for the first round, checks the record holds the
        /// moment (MOMENT-ABSENT and a skipped slot if not, so the batch reports the target FAILED
        /// within seconds and the caller picks another stage), and arms the screen. Stage 1 waits
        /// for the screen to play it. Stage 2 lets a few frames of game time pass (the clock is held
        /// at 60 frames a second for the shot, so frames mean game time), freezes, and shoots.
        /// </summary>
        private static void PumpBattleMoment(GameApp app, string name, int frame, int showAt, int slot, int waitCeiling)
        {
            if (frame <= showAt) return;
            string requested = SessionState.GetString(RequestedKey, SessionState.GetString(TargetKey, name));
            string spec = SessionState.GetString(MomentKey, "");
            MomentKind kind;
            Aspect? aspect;
            bool off;
            if (!ParseMoment(spec, out kind, out aspect, out off))
            {
                Debug.LogError("PlayModeScreenshot: [FAIL] " + requested + ": '" + spec + "' is not kind[.aspect][.off][.v1|.v2] with kind hit, crit, skill, heal, buff, debuff, shield or death. Not shooting.");
                SkipMoment(slot);
                return;
            }

            BattleScreen battle = app.Router.Battle;
            int stage = SessionState.GetInt(MomentStageKey, 0);
            int armed = SessionState.GetInt(BattleArmKey, 0);

            if (stage == 0)
            {
                if (battle != null && battle.RoundUnderway)
                {
                    if (!battle.MomentPresent(kind, aspect))
                    {
                        Debug.LogWarning("PlayModeScreenshot: MOMENT-ABSENT " + requested + ": no " + kind
                                         + (aspect != null ? " by " + aspect.Value : "") + " in this fight, pick another stage");
                        SkipMoment(slot);
                        return;
                    }
                    battle.ArmMomentCapture(kind, aspect);
                    Debug.Log("BattleMoment: line aspects " + battle.DescribeLineForCapture() + "; waiting for " + kind
                              + (aspect != null ? " by " + aspect.Value : "") + (off ? " with the pre-R12 profile" : "") + ", Feel.V2 " + Feel.V2 + ".");
                    // Frames mean game time from here to the shot, whatever the editor's speed.
                    Time.captureFramerate = 60;
                    SessionState.SetInt(MomentFrameKey, Time.frameCount);
                    SessionState.SetInt(MomentStageKey, 1);
                    SessionState.SetInt(BattleArmKey, frame);
                }
                else if (frame > showAt + waitCeiling)
                {
                    Debug.LogWarning("PlayModeScreenshot: no round started within " + waitCeiling + " frames. Skipping " + requested + ".");
                    SkipMoment(slot);
                }
                return;
            }

            if (stage == 1)
            {
                // A fight at 1x takes a minute to reach round four, so it runs at 4x until a few events
                // before the moment and then drops to 1x, so the moment itself plays at the player's
                // speed. The progress line says where the fight is, so a fight that stops moving is
                // told apart from one that is only far from its moment.
                if (battle != null && battle.MomentEventIndex >= 0)
                    battle.SpeedForCapture = battle.PlayedEventIndex < battle.MomentEventIndex - 6 ? 4f : 1f;
                if (battle != null && (frame - armed) % 600 == 0)
                    Debug.Log("BattleMoment: progress event " + battle.PlayedEventIndex + " of " + battle.EventCount + ", the moment is event "
                              + battle.MomentEventIndex + ", " + battle.RoundLabelForCapture + ", speed " + battle.SpeedForCapture
                              + ", timeScale " + Time.timeScale + ", deltaTime " + Time.deltaTime.ToString("0.0000")
                              + ", captureFramerate " + Time.captureFramerate + ", game frame " + (Time.frameCount - SessionState.GetInt(MomentFrameKey, 0))
                              + " after arming, game time " + Time.time.ToString("0.0") + " s, editor update " + (frame - armed) + ".");
                if (battle != null && battle.MomentArrived)
                {
                    battle.SpeedForCapture = 1f;
                    int settleFrames = battle.SettleFramesForCapture(MomentSettleFrames(kind));
                    SessionState.SetInt(MomentSettleKey, settleFrames);
                    Debug.Log("PlayModeScreenshot: " + requested + " arrived at game frame " + (Time.frameCount - SessionState.GetInt(MomentFrameKey, 0))
                              + " after arming, shooting in " + settleFrames + " game frames.");
                    SessionState.SetInt(MomentFrameKey, Time.frameCount);
                    SessionState.SetInt(MomentStageKey, 2);
                }
                else if (frame > armed + waitCeiling * 10)
                {
                    Debug.LogWarning("PlayModeScreenshot: " + requested + " never played within " + waitCeiling * 10 + " editor updates (stopped at event "
                                     + (battle != null ? battle.PlayedEventIndex + " of " + battle.EventCount : "?") + "). Skipping it.");
                    SkipMoment(slot);
                }
                return;
            }

            // Stages 2 and 3 count GAME frames: settle, freeze the clock, let the canvas lay out, shoot.
            int gameFrame = Time.frameCount;
            int settleFrom = SessionState.GetInt(MomentFrameKey, gameFrame);
            if (stage == 2)
            {
                if (gameFrame - settleFrom >= SessionState.GetInt(MomentSettleKey, MomentSettleFrames(kind)))
                {
                    Time.timeScale = 0f;
                    SessionState.SetInt(MomentFrameKey, gameFrame);
                    SessionState.SetInt(MomentStageKey, 3);
                }
                return;
            }
            Canvas.ForceUpdateCanvases();
            if (gameFrame - settleFrom >= 3)
            {
                Color backdrop = app.Router.Battle != null ? app.Router.Battle.BackdropColorForCapture : Color.white;
                Debug.Log("BattleMoment: shot taken, backdrop _Color (" + backdrop.r.ToString("0.00") + ", " + backdrop.g.ToString("0.00") + ", " + backdrop.b.ToString("0.00")
                          + ") (1.00 is undimmed, 0.70 is the full skill dim), Juice.On " + Juice.On + ", Feel.V2 " + Feel.V2 + ".");
                Shoot(name, frame, slot);
                SessionState.SetInt(MomentStageKey, 0);
                Juice.ForceForCapture(null);
                Feel.ForceForCapture(null);
                Time.captureFramerate = 0;
                Time.timeScale = 1f;
            }
        }

        /// <summary>Gives the slot up and puts back everything a moment shot changes.</summary>
        private static void SkipMoment(int slot)
        {
            SessionState.SetInt(MomentStageKey, 0);
            SessionState.SetInt(BattleArmKey, 0);
            Juice.ForceForCapture(null);
            Feel.ForceForCapture(null);
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            SessionState.SetInt(StageKey, slot + 1);
        }

        /// <summary>
        /// WaveReplay: waits for the won wave to paint, presses WATCH through the screen's own
        /// handler, waits for the replay to be underway with a hit effect alive, freezes time, and
        /// shoots. Time is frozen rather than the shot timed because an effect lives a fraction of
        /// a second and a frame count cannot land on one; a frozen particle system still renders.
        /// Stage 0 waits on the result, 1 on the effect, 2 is frozen and counting down to the shot.
        /// </summary>
        private static void PumpWaveReplay(GameApp app, string name, int frame, int showAt, int slot, int waitCeiling, int paintDelay)
        {
            // WaveReplayResult is the same walk to the same replay, ended at the other end: it skips
            // the fight to its result panel, where the replay's BACK button lives, instead of
            // freezing a hit mid-fight.
            bool toResult = name == "WaveReplayResult";
            // WaveReplayHeal freezes on a Heal being played instead of a blow, to photograph the heal flipbook.
            bool onHeal = name == "WaveReplayHeal";
            int stage = SessionState.GetInt(ReplayStageKey, 0);
            int armed = SessionState.GetInt(BattleArmKey, 0);

            if (stage == 0)
            {
                WaveResultScreen waveScreen = app.Router.WaveResult;
                if (waveScreen != null && waveScreen.Painted)
                {
                    ReportWaveOutcome("WaveResult", waveScreen.Result);
                    if (waveScreen.Result == null || waveScreen.Result.Replay == null)
                    {
                        Debug.LogWarning("PlayModeScreenshot: the wave kept no replay to watch. Skipping WaveReplay.");
                        SessionState.SetInt(StageKey, slot + 1);
                        return;
                    }
                    waveScreen.WatchForCapture();
                    Debug.Log("PlayModeScreenshot: WATCH pressed on wave " + waveScreen.Result.Replay.Wave
                              + ", battle " + waveScreen.Result.Replay.Battle + ", seed " + waveScreen.Result.Replay.Seed + ".");
                    SessionState.SetInt(ReplayStageKey, 1);
                    SessionState.SetInt(BattleArmKey, frame);
                }
                else if (frame > showAt + waitCeiling)
                {
                    Debug.LogWarning("PlayModeScreenshot: the wave result never painted. Skipping WaveReplay.");
                    SessionState.SetInt(StageKey, slot + 1);
                }
                return;
            }

            if (stage == 1)
            {
                BattleScreen battle = app.Router.Battle;
                if (toResult)
                {
                    if (battle != null && battle.RoundUnderway)
                    {
                        battle.SkipToEndForCapture();
                        SessionState.SetInt(ReplayStageKey, 2);
                        SessionState.SetInt(BattleArmKey, frame);
                    }
                    else if (frame > armed + waitCeiling)
                    {
                        Debug.LogWarning("PlayModeScreenshot: the replay never got underway. Skipping WaveReplayResult.");
                        SessionState.SetInt(ReplayStageKey, 0);
                        SessionState.SetInt(StageKey, slot + 1);
                    }
                    return;
                }
                VfxDirector director = UnityEngine.Object.FindFirstObjectByType<VfxDirector>();
                int live = 0;
                if (director != null)
                {
                    ParticleSystem[] systems = director.GetComponentsInChildren<ParticleSystem>();
                    for (int i = 0; i < systems.Length; i++) live += systems[i].particleCount;
                }
                if (battle != null && battle.RoundUnderway && (onHeal ? battle.HealJustPlayed : battle.HitJustPlayed) && live >= (onHeal ? 1 : 8))
                {
                    Time.timeScale = 0f;
                    SessionState.SetInt(ReplayStageKey, 2);
                    SessionState.SetInt(BattleArmKey, frame);
                    Debug.Log("PlayModeScreenshot: froze the replay with " + live + " live particles at frame " + frame + ".");
                }
                else if (frame > armed + waitCeiling)
                {
                    Debug.LogWarning("PlayModeScreenshot: no hit effect appeared in the replay within " + waitCeiling
                                     + " frames. Shooting whatever is on screen - do not file it as a hit.");
                    SessionState.SetInt(ReplayStageKey, 2);
                    SessionState.SetInt(BattleArmKey, frame);
                }
                return;
            }

            if (frame == armed + paintDelay - 5) Canvas.ForceUpdateCanvases();
            if (frame == armed + paintDelay)
            {
                Shoot(name, frame, slot);
                Time.timeScale = 1f;
                SessionState.SetInt(ReplayStageKey, 0);
            }
        }

        /// <summary>
        /// Puts the SCRATCH profile in a state where one tap on a stage resolves to the outcome
        /// the target is named for, and returns the stage to launch (null to skip the target).
        ///
        ///   WaveResult         a mid-stage wave of the first 12-wave stage, won whole ("WAVE 4
        ///                      CLEARED"), with the player's AUTO setting off
        ///   WaveResultAuto     the same wave with AUTO on, the countdown held on its first digit
        ///   WaveResultCleared  the last wave of the same stage, which clears it on a FIRST clear
        ///                      that drops armor (the reward tiles with an armor tile)
        ///   WaveResultLost     a wave of the 12-wave stage that is lost part-way, ideally after a
        ///                      few won battles
        ///
        /// WHAT IT DOES. The campaign is rebuilt from nothing on every call - cleared ids emptied,
        /// the cursor reset, then every stage before the target granted its first clear through
        /// GrantBattleResult in campaign order - so the result does not depend on which target ran
        /// before it. The line is then set to a level and the wave tried for real through
        /// GameSession.ResolveWave, which changes the profile; each candidate therefore starts from
        /// that same rebuild. A sweep over level and seed finds the first state that gives the
        /// outcome, and the state is rebuilt once more for the screen's own resolve to run on, with
        /// the winning seed handed to it through WaveResultScreen.CaptureSeed, so the photograph is
        /// the probe's wave. ReportWaveOutcome still checks, rather than assuming it.
        ///
        /// It sets hero levels and credits gold directly, which is why it refuses to run unless the
        /// identity is the scratch one ScratchCaptures installs: the same rule PopulateRecitalLadder
        /// documents for real balances.
        /// </summary>
        private static StageDef SeedWaveResult(GameApp app, string name)
        {
            if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Debug.LogError("PlayModeScreenshot: " + name + " rewrites campaign progress and hero levels, so it"
                               + " only runs on the scratch identity (run it through ScratchCaptures). Skipping.");
                return null;
            }

            GameSession session = app.Session;
            List<StageDef> stages = session.Content.AllStages;
            int index = -1;
            for (int i = 0; i < stages.Count; i++)
            {
                if (!stages[i].HasWaveCurve) continue;
                if (stages[i].WaveCount >= 12) { index = i; break; }
            }
            // R81: the wall targets lose at the wall instead.
            if (!string.IsNullOrEmpty(_waveStageOverride)) index = stages.IndexOf(session.Content.GetStage(_waveStageOverride));
            if (index < 0)
            {
                Debug.LogWarning("PlayModeScreenshot: no stage suits " + name + ", skipping it.");
                return null;
            }
            StageDef stage = stages[index];

            // A CHAPTER 2 WAVE NEEDS A CHAPTER 2 LINE. The scratch profile starts with the three
            // starters, and at their cap they lost battle 1 of ch2_1's fourth wave at every level,
            // so "WAVE 4 CLEARED" could never be photographed with them. The won wave is fielded
            // with the harness's pinned line instead, one five-star per role, which is the kind of
            // line a player at that stage commands. The loss and the stage clear keep the starters:
            // they already produce their outcomes, and a weak line is what a loss looks like.
            // The stage clear is the same stage's twelfth wave, which the starters cannot reach
            // either, so it is fielded with the same line.
            bool auto = name == "WaveResultAuto";
            if (auto) name = "WaveResult";
            WaveResultScreen.AutoAdvance = auto;
            WaveResultScreen.CaptureHoldCountdown = auto;
            if (name == "WaveResult" || name == "WaveResultCleared") FieldLine(session, WaveLine);

            // THE PROBE AND THE PHOTOGRAPH MUST REBUILD THE SAME PROFILE, and two things in it
            // moved between rebuilds: the clock every earlier stage's grant rolled its armor on,
            // and the armor every probe's own drop added. A stage clear's drop is seeded from the
            // clock, the stage and how much armor is owned, so both are pinned here: one clock for
            // the whole search, and the collection cut back to what it held before the search.
            _waveNow = TimeUtil.NowUnix();
            _waveArmorBase = session.Profile.OwnedArmor.Count;

            List<HeroInstance> team = session.Profile.TeamHeroes();
            if (team.Count == 0)
            {
                Debug.LogWarning("PlayModeScreenshot: no deployed hero, skipping " + name + ".");
                return null;
            }
            int cap = 1;
            for (int i = 0; i < team.Count; i++) cap = Math.Max(cap, session.HeroLevelCapOf(team[i]));

            int wave = name == "WaveResultCleared" ? stage.WaveCount : 4;
            int[] waves = name == "WaveResultLost"
                ? new int[] { stage.WaveCount, stage.WaveCount / 2, 1 }
                : new int[] { wave };
            int step = name == "WaveResultLost" ? 1 : 2;

            // THE SEED IS PART OF THE SEARCH, and the screen is handed the one that won it. Probing
            // on a clock seed and then resolving on another let the photograph land a different wave
            // from the one the probe found: the first run shot "lost at battle 1" under
            // WaveResultLost at 2400x1080 after its probe had found a later loss. With fixed seeds
            // the probe and the photograph are the same wave.
            int[] seeds = { 1009, 2003, 3001, 4007 };
            int bestLevel = cap;
            int bestWave = waves[0];
            int bestSeed = seeds[0];
            int bestScore = -1;
            for (int w = 0; w < waves.Length && bestScore < 1000; w++)
            {
                for (int level = 1; level <= cap && bestScore < 1000; level += step)
                {
                    for (int s = 0; s < seeds.Length; s++)
                    {
                        RebuildCampaign(app, stages, index, waves[w], level);
                        WaveResolution probe = session.ResolveWave(stage, seeds[s], _waveNow);
                        int score = ScoreWaveProbe(name, probe);
                        if (score > bestScore) { bestScore = score; bestLevel = level; bestWave = waves[w]; bestSeed = seeds[s]; }
                        if (score >= 1000) break;
                    }
                }
            }

            // A first clear that drops armor: the clear is found above, and the drop is a roll on
            // the clock, so the clock is searched with that clear's level and seed.
            long bestNow = _waveNow;
            if (name == "WaveResultCleared" && bestScore >= 1000)
            {
                bool dropped = false;
                for (int t = 0; t < 400 && !dropped; t++)
                {
                    RebuildCampaign(app, stages, index, bestWave, bestLevel);
                    WaveResolution probe = session.ResolveWave(stage, bestSeed, _waveNow + t);
                    if (probe.StageCleared && probe.Rewards != null && probe.Rewards.ArmorDrop != null)
                    {
                        dropped = true;
                        bestNow = _waveNow + t;
                    }
                }
                if (!dropped) Debug.LogWarning("PlayModeScreenshot: no clock in 400 seconds dropped armor on the clear.");
            }

            RebuildCampaign(app, stages, index, bestWave, bestLevel);
            WaveResultScreen.CaptureSeed = bestSeed;
            WaveResultScreen.CaptureNow = bestNow;
            Debug.Log("PlayModeScreenshot: " + name + " seeded on stage " + stage.DisplayCode + ", wave " + bestWave
                      + ", line level " + bestLevel + " of " + cap + ", seed " + bestSeed + ", clock " + bestNow
                      + ", AUTO " + (auto ? "on" : "off") + " (probe score " + bestScore + ").");
            return stage;
        }

        /// <summary>The one clock and the armor count a wave capture's rebuilds share; see SeedWaveResult.</summary>
        private static long _waveNow;
        private static int _waveArmorBase;
        /// <summary>R81: the stage a wall target loses at, set per target before SeedWaveResult; empty for the rest.</summary>
        private static string _waveStageOverride = "";

        /// <summary>The harness's pinned line (PinnedLine in Tools/DevHarness/Program.cs): one
        /// five-star per role. Restated rather than shared because the harness is not part of the
        /// project; a renamed hero is logged and skipped rather than failing the capture.</summary>
        private static readonly string[] WaveLine =
        {
            "kael_the_unyielding", "aeron_the_unbroken_stride", "nereia_the_field_medic",
            "seraphine_the_closed_volume", "isolde_the_slow_fading",
        };

        /// <summary>Grants the named heroes through GameSession.GrantHeroDirect and deploys them
        /// as the line, in order. Scratch identity only, like everything SeedWaveResult does.</summary>
        private static void FieldLine(GameSession session, string[] ids)
        {
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            List<string> uids = new List<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                HeroDef def = session.Content.GetHero(ids[i]);
                if (def == null) { Debug.LogWarning("PlayModeScreenshot: no hero '" + ids[i] + "' to field, skipping it."); continue; }
                HeroInstance hero = session.GrantHeroDirect(def, now);
                if (hero != null) uids.Add(hero.Uid);
            }
            if (uids.Count == 0) return;
            for (int i = 0; i < profile.Team.Length; i++) profile.ClearTeamSlot(i);
            for (int i = 0; i < uids.Count && i < profile.Team.Length; i++) profile.AssignToTeam(i, uids[i]);
        }

        /// <summary>
        /// How close a probe resolve came to the target's outcome. 1000 or more is the outcome
        /// wanted; below that is a ranking, so a sweep with no perfect level still settles on the
        /// nearest thing and says so.
        /// </summary>
        private static int ScoreWaveProbe(string name, WaveResolution r)
        {
            if (r.Refused != WaveRefusal.None) return -1;
            bool lost = r.LostBattle > 0;
            if (name == "WaveResultLost")
            {
                if (!lost) return 0;
                if (r.LostBattle >= 4) return 1000;
                return r.LostBattle >= 3 ? 500 : 100 + r.LostBattle;
            }
            if (name == "WaveResultCleared") return r.StageCleared ? 1000 : (r.WaveCleared ? 50 : 0);
            // A won mid-stage wave: the whole wave, and one that paid, so the reward chips are in shot.
            if (r.StageCleared || lost) return 0;
            if (!r.WaveCleared) return 0;
            return r.WaveGold > 0 ? 1000 : 500;
        }

        /// <summary>
        /// The campaign as a player who had cleared every stage before the target and stands at
        /// the start of the given wave of it, with the deployed line at the given level (never past
        /// a hero's cap). Rebuilt from nothing each time, through GrantBattleResult for the
        /// earlier stages, so it can be called repeatedly and after any other target.
        /// </summary>
        private static void RebuildCampaign(GameApp app, List<StageDef> stages, int targetIndex, int wave, int level)
        {
            GameSession session = app.Session;
            PlayerProfile profile = session.Profile;
            long now = _waveNow != 0 ? _waveNow : TimeUtil.NowUnix();

            if (profile.OwnedArmor.Count > _waveArmorBase)
                profile.OwnedArmor.RemoveRange(_waveArmorBase, profile.OwnedArmor.Count - _waveArmorBase);
            profile.ClearedStageIds.Clear();
            profile.StagesCleared = 0;
            profile.CampaignCurrentStageId = "";
            profile.CampaignCurrentWave = 1;
            profile.CampaignCurrentBattle = 1;
            for (int i = 0; i < targetIndex; i++) session.GrantBattleResult(stages[i], true, now);

            List<HeroInstance> team = profile.TeamHeroes();
            for (int i = 0; i < team.Count; i++)
                team[i].Level = Math.Max(1, Math.Min(level, session.HeroLevelCapOf(team[i])));

            StageDef target = stages[targetIndex];
            profile.CampaignCurrentStageId = target.Id;
            profile.CampaignCurrentWave = Math.Max(1, Math.Min(wave, target.WaveCount));
            profile.CampaignCurrentBattle = 1;
            app.RefreshHud();
        }

        /// <summary>Logs what the wave actually came to and warns when it is not what the target is
        /// named for. The probe and the screen share a seed, so a mismatch means the state moved
        /// between the two.</summary>
        private static void ReportWaveOutcome(string name, WaveResolution r)
        {
            if (r == null) { Debug.LogWarning("PlayModeScreenshot: " + name + " painted with no resolution."); return; }
            string actual = r.Refused != WaveRefusal.None ? "refused (" + r.Refused + ")"
                          : r.LostBattle > 0 ? "lost at battle " + r.LostBattle + " of " + r.BattleCount
                                               + " (" + r.Battles.Count + " fought from battle " + r.FirstBattle + ")"
                          : r.StageCleared ? "stage cleared" + (r.Rewards != null && r.Rewards.FirstClear ? " (first clear)" : "")
                                             + (r.Rewards != null && r.Rewards.ArmorDrop != null ? " with " + r.Rewards.ArmorDrop.Name : " with no armor")
                          : "wave " + r.Wave + " cleared, +" + r.WaveGold + " gold, +" + r.WaveAccountXp + " XP";
            bool match = name == "WaveResultLost" ? r.LostBattle > 0
                       : name == "WaveResultCleared" ? r.StageCleared && r.Rewards != null && r.Rewards.FirstClear && r.Rewards.ArmorDrop != null
                       : r.WaveCleared && !r.StageCleared;
            Debug.Log("PlayModeScreenshot: " + name + " outcome: " + actual + ", AUTO " + (WaveResultScreen.AutoAdvance ? "on" : "off") + ".");
            if (!match)
                Debug.LogWarning("PlayModeScreenshot: " + name + " did NOT produce its named outcome (" + actual
                                 + "). Do not file this capture under that name.");
        }

        private static void PumpRecital(int frame)
        {
            int stage = SessionState.GetInt(StageKey, 0);
            GameApp app = GameApp.Instance;

            if (stage == 0 && frame >= 10)
            {
                if (app == null) { Debug.LogError("PlayModeScreenshot: GameApp.Instance never appeared."); Stop(); return; }
                PopulateRecitalLadder(app);
                app.Router.Show(ScreenId.Recital);
                Debug.Log("PlayModeScreenshot: climbed the Recital ladder and opened the Recital screen.");
                SessionState.SetInt(StageKey, 1);
                stage = 1;
            }

            if (stage == 1 && frame == 60) Canvas.ForceUpdateCanvases();

            string screenPath = ShotPath("recital_screen.png");
            if (stage == 1 && frame == 70)
            {
                ScreenCapture.CaptureScreenshot(OutputPath("recital_screen.png"), 1);
                Debug.Log("PlayModeScreenshot: requested recital_screen.png");
                SessionState.SetInt(StageKey, 2);
            }

            if (stage == 2 && frame == 90)
            {
                int floor = app.Session.Profile.RecitalCurrentFloor;
                // Peek only, exactly like RecitalScreen.OnFight - BattleScreen.OnShow is the one
                // and only place an Echo is actually spent (it runs next, from Show(Battle) below).
                // The first version of this method called TryStartRecitalAttempt here directly,
                // which spent an Echo BEFORE BattleScreen.OnShow spent a second one for the same
                // attempt - the exact double-spend RecitalScreen's real code avoids, reproduced by
                // this test script instead. That is what actually happened on the first live run:
                // it emptied the bank one call early, so BattleScreen's own gate then correctly
                // refused and bounced back to the Recital screen instead of ever fighting.
                if (app.Session.PeekRecitalEchoes(TimeUtil.NowUnix()).Banked > 0)
                {
                    app.Router.Battle.SetRecitalFloor(floor);
                    app.Router.Show(ScreenId.Battle);
                    Debug.Log("PlayModeScreenshot: launched a real floor " + floor + " attempt through BattleScreen.");
                }
                else
                {
                    Debug.LogWarning("PlayModeScreenshot: out of Echoes, could not launch a floor attempt.");
                }
                SessionState.SetInt(StageKey, 3);
            }

            // Mid-playback, well after RunSimulation has built the world and bars - the first live
            // run of this capture landed here too early (frame 75, ~20 frames after the battle
            // launched) and caught a solid black frame, because BuildWorld/RunSimulation and the
            // first real render of a freshly constructed 3D scene do not complete in the same frame
            // Show(Battle) is called on. Pushed much later to give the scene time to actually paint.
            string battlePath = ShotPath("recital_battle.png");
            if (stage == 3 && frame == 200)
            {
                ScreenCapture.CaptureScreenshot(OutputPath("recital_battle.png"), 1);
                Debug.Log("PlayModeScreenshot: requested recital_battle.png");
                SessionState.SetInt(StageKey, 4);
            }

            // Stop is gated on both files actually existing on disk, not a fixed frame count -
            // ScreenCapture.CaptureScreenshot writes asynchronously, and the first live run of this
            // tool lost recital_screen.png entirely because Stop (which exits Play Mode, which
            // triggers a domain reload) fired before that write had finished landing on disk. A
            // generous frame ceiling (400) still exists as a safety net against hanging forever if
            // a write genuinely never completes.
            if (stage == 4)
            {
                bool bothExist = File.Exists(screenPath) && File.Exists(battlePath);
                if (bothExist || frame >= 400)
                {
                    Debug.Log("PlayModeScreenshot: done. screenExists=" + File.Exists(screenPath) + " battleExists=" + File.Exists(battlePath));
                    Stop();
                }
            }
        }

        /// <summary>Climbs several real floors via TryStartRecitalAttempt/GrantRecitalResult - the
        /// same two calls the real UI makes - so RecitalHighestFloor, the Echo bank and the cycle
        /// position all reflect genuine session state rather than being poked directly.
        ///
        /// Touches ONLY Recital fields (Echoes, floor) - never Gold/Shards/RelicDust or anything
        /// else pre-existing on the profile. Those are real, earned currency on whatever save this
        /// runs against (this automation is explicitly meant to run against an already-open live
        /// session, not an isolated copy), and exiting Play Mode persists whatever is in memory via
        /// OnApplicationQuit -> SaveNow. The first version of this method set Profile.Gold directly
        /// for convenience and it went straight to disk, overwriting a real balance - do not repeat
        /// that. Echoes are topped up directly here for the same reason Gold must NOT be: Recital
        /// fields did not exist on this save before this feature shipped, so there is no prior real
        /// value here to protect - only floor position and Echo count, both created by this feature.
        /// </summary>
        private static void PopulateRecitalLadder(GameApp app)
        {
            GameSession session = app.Session;
            long now = TimeUtil.NowUnix();
            session.Profile.RecitalEchoesBanked = session.Balance.RecitalEchoesMax;
            session.Profile.RecitalEchoesClockUnix = now;

            for (int i = 0; i < 4; i++)
            {
                int floor = session.Profile.RecitalCurrentFloor;
                if (!session.TryStartRecitalAttempt(now)) break;
                session.GrantRecitalResult(floor, true, now);
            }

            // Leave a full bank behind for the battle stage that follows, rather than whatever
            // remainder the climb above left - RecitalScreen.OnFight only peeks affordability and
            // BattleScreen.OnShow is the sole real spend point (see PumpRecital below), so this
            // must NOT itself call TryStartRecitalAttempt - that would be the exact double-spend
            // bug this comment exists to not repeat a second way.
            session.Profile.RecitalEchoesBanked = session.Balance.RecitalEchoesMax;

            app.RefreshHud();
        }

        // ================================================================== R28a: Leaderboards and the REMINDERS card
        //
        // (run R28-SCREENS, builder a.) Every state the spec lists for the two screens, reachable offline: the
        // Leaderboards through LeaderboardBackends.Override (an in-memory board that answers, holds, fails or goes
        // offline on cue) and the REMINDERS card through NotificationBackends.Override (a stand-in that reports a
        // permission and never shows a prompt). Nothing here talks to a server, and nothing runs off the scratch
        // identity: the hooks in PumpScreen (Open before the screen is shown, Tick after) refuse otherwise.
        //
        // Each target is Screen:<Name> and takes the usual @1920x1080 or @2400x1080 suffix; the list is in
        // Tools/capture-r28a-targets.txt. Unsupported is the real state of the game (no notification package), so its
        // target sets no override at all.
        public static class R28aCaptures
        {
            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, offline, no cloud in the build", false, 400)]
            public static void CaptureLeaderboardsOfflineNoCloud() { Begin("Screen:LeaderboardsOfflineNoCloud"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, offline, signed out (TRY AGAIN)", false, 401)]
            public static void CaptureLeaderboardsOfflineSignedOut() { Begin("Screen:LeaderboardsOfflineSignedOut"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, loading", false, 402)]
            public static void CaptureLeaderboardsLoading() { Begin("Screen:LeaderboardsLoading"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, locked board (lock line)", false, 403)]
            public static void CaptureLeaderboardsLocked() { Begin("Screen:LeaderboardsLocked"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, ready (own row highlighted)", false, 404)]
            public static void CaptureLeaderboardsReady() { Begin("Screen:LeaderboardsReady"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, ready, own row pinned", false, 405)]
            public static void CaptureLeaderboardsPinned() { Begin("Screen:LeaderboardsPinned"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, refreshing over rows", false, 406)]
            public static void CaptureLeaderboardsRefreshing() { Begin("Screen:LeaderboardsRefreshing"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, banner: refresh failed", false, 407)]
            public static void CaptureLeaderboardsBannerFailed() { Begin("Screen:LeaderboardsBannerFailed"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, banner: offline with rows", false, 408)]
            public static void CaptureLeaderboardsBannerOffline() { Begin("Screen:LeaderboardsBannerOffline"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, empty", false, 409)]
            public static void CaptureLeaderboardsEmpty() { Begin("Screen:LeaderboardsEmpty"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, empty, this week", false, 410)]
            public static void CaptureLeaderboardsEmptyWeekly() { Begin("Screen:LeaderboardsEmptyWeekly"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, error (TRY AGAIN)", false, 411)]
            public static void CaptureLeaderboardsError() { Begin("Screen:LeaderboardsError"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, not open yet (no TRY AGAIN)", false, 412)]
            public static void CaptureLeaderboardsNotOpen() { Begin("Screen:LeaderboardsNotOpen"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, this week tab", false, 413)]
            public static void CaptureLeaderboardsWeekly() { Begin("Screen:LeaderboardsWeekly"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, the Proving tab", false, 414)]
            public static void CaptureLeaderboardsProving() { Begin("Screen:LeaderboardsProving"); }

            [MenuItem("Emberfall/Capture/R28 screens/Leaderboards, campaign tab", false, 415)]
            public static void CaptureLeaderboardsCampaign() { Begin("Screen:LeaderboardsCampaign"); }

            [MenuItem("Emberfall/Capture/R28 screens/Settings, REMINDERS: not available on this device (today)", false, 420)]
            public static void CaptureSettingsRemindersUnsupported() { Begin("Screen:SettingsRemindersUnsupported"); }

            [MenuItem("Emberfall/Capture/R28 screens/Settings, REMINDERS: not asked, no stage cleared", false, 421)]
            public static void CaptureSettingsRemindersNoStage() { Begin("Screen:SettingsRemindersNoStage"); }

            [MenuItem("Emberfall/Capture/R28 screens/Settings, REMINDERS: not asked (ALLOW REMINDERS)", false, 422)]
            public static void CaptureSettingsRemindersNotAsked() { Begin("Screen:SettingsRemindersNotAsked"); }

            [MenuItem("Emberfall/Capture/R28 screens/Settings, REMINDERS: asking", false, 423)]
            public static void CaptureSettingsRemindersAsking() { Begin("Screen:SettingsRemindersAsking"); }

            [MenuItem("Emberfall/Capture/R28 screens/Settings, REMINDERS: denied (OPEN PHONE SETTINGS)", false, 424)]
            public static void CaptureSettingsRemindersDenied() { Begin("Screen:SettingsRemindersDenied"); }

            [MenuItem("Emberfall/Capture/R28 screens/Settings, REMINDERS: allowed, with the COMING UP list", false, 425)]
            public static void CaptureSettingsRemindersGranted() { Begin("Screen:SettingsRemindersGranted"); }

            [MenuItem("Emberfall/Capture/R28 screens/Settings, REMINDERS: allowed, Reminders off", false, 426)]
            public static void CaptureSettingsRemindersOff() { Begin("Screen:SettingsRemindersOff"); }

            [MenuItem("Emberfall/Capture/R28 screens/Profile with the LEADERBOARDS door", false, 430)]
            public static void CaptureProfileDoor() { Begin("Screen:ProfileLeaderboardsDoor"); }

            [MenuItem("Emberfall/Capture/R28 screens/Recital with the BOARDS door", false, 431)]
            public static void CaptureRecitalDoor() { Begin("Screen:Recital"); }

            [MenuItem("Emberfall/Capture/R28 screens/Proving with the BOARDS door", false, 432)]
            public static void CaptureProvingDoor() { Begin("Screen:Proving"); }

            // ---------------------------------------------------------------- the hooks PumpScreen calls

            /// <summary>0: not an R28a target (the in-memory backends are put back and the generic path shows the screen).
            /// 1: shown here. 2: refused, and the caller skips the target.</summary>
            public static int Open(GameApp app, string name)
            {
                // Put back first, on every target: with the domain reload off a backend left by the last target would
                // otherwise answer the next one.
                Emberfall.Game.Cloud.LeaderboardBackends.Override = null;
                Emberfall.Game.Notifications.NotificationBackends.Override = null;
                if (!IsLeaderboards(name) && !IsReminders(name) && name != "ProfileLeaderboardsDoor") return 0;

                if (Application.persistentDataPath.IndexOf("Emberfall Scratch", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Debug.LogError("PlayModeScreenshot: " + name + " seeds a profile and the device switches, so it only runs on the scratch identity. Skipping.");
                    return 2;
                }

                if (name == "ProfileLeaderboardsDoor")
                {
                    // The page's first frame, with the door in the identity card.
                    app.Router.Show(ScreenId.Profile);
                    return 1;
                }
                if (IsLeaderboards(name))
                {
                    OpenLeaderboards(app, name);
                    return 1;
                }
                OpenReminders(app, name);
                return 1;
            }

            /// <summary>The screen a target is meant to photograph.</summary>
            private static ScreenId ExpectedScreen(string name)
            {
                switch (name)
                {
                    case "ProfileLeaderboardsDoor": return ScreenId.Profile;
                }
                return IsReminders(name) ? ScreenId.Settings : ScreenId.Leaderboards;
            }

            /// <summary>Called every frame after the screen is shown, with the frames since: the cues a state waits for.</summary>
            public static void Tick(GameApp app, string name, int since)
            {
                bool mine = IsLeaderboards(name) || IsReminders(name) || name == "ProfileLeaderboardsDoor";
                if (mine && since >= 10 && since <= 88 && since % 6 == 0)
                {
                    // A stale frame is a Game view that did not present what the router shows (the capture hazard of
                    // Docs/CAPTURE.md): ask the editor for a player loop and a canvas pass as well as the repaint every tick makes.
                    Canvas.ForceUpdateCanvases();
                    EditorApplication.QueuePlayerLoopUpdate();
                }
                if (mine && since == 84)
                {
                    // One line per target saying what the router showed just before the shot, so a Hub frame in a PNG can be
                    // told from a router that really went home. If it did, show the screen again (the shot is six frames on).
                    ScreenId expected = ExpectedScreen(name);
                    ScreenId current = app.Router.Current != null ? app.Router.Current.Id : ScreenId.MainMenu;
                    Debug.Log("PlayModeScreenshot: R28a verify " + name + ": router shows " + current + ", expected " + expected
                              + (current == expected ? ", ok" : ", NOT the screen asked for, showing it again"));
                    if (current != expected) app.Router.Show(expected);
                }
                if (IsLeaderboards(name))
                {
                    if (since == 24 && name == "LeaderboardsBannerOffline" && _board != null) _board.IsReady = false;
                    bool refresh = name == "LeaderboardsRefreshing" || name == "LeaderboardsBannerFailed" || name == "LeaderboardsBannerOffline";
                    if (since == 25 && refresh) app.Router.Leaderboards.RefreshForCapture();
                    return;
                }
                if (!IsReminders(name)) return;
                Emberfall.Game.Notifications.NotificationSettingsController card = app.Router.Settings.RemindersForCapture;
                if (since == 5 && card != null && name == "SettingsRemindersAsking") card.PermissionButton();
                if (since == 5 && card != null && name == "SettingsRemindersOff") card.Toggle(null);
                // Twice: the card changes height when a state arrives, and the page is scrolled to its top edge after.
                if (since == 3 || since == 30) app.Router.Settings.ScrollToRemindersForCapture();
            }

            private static bool IsLeaderboards(string name) { return name.StartsWith("Leaderboards", StringComparison.Ordinal); }
            private static bool IsReminders(string name) { return name.StartsWith("SettingsReminders", StringComparison.Ordinal); }

            // ---------------------------------------------------------------- the leaderboards

            private static BoardBackend _board;

            private static void OpenLeaderboards(GameApp app, string name)
            {
                BoardBackend b = new BoardBackend();
                b.MeName = app.Session.Profile.PlayerName;
                Emberfall.Core.Cloud.LeaderboardBoard board = Emberfall.Core.Cloud.LeaderboardBoard.Recital;
                // Cleared through 3-1 the lock line is gone; the Locked target keeps the scratch profile as it is, so the
                // Recital's own lock line shows over the board.
                if (name != "LeaderboardsLocked") ClearThrough(app, "ch3_1");
                else app.Session.Profile.ClearedStageIds.Clear();   // whatever an earlier target left on the scratch profile
                switch (name)
                {
                    case "LeaderboardsOfflineNoCloud":
                        b.IsReady = false; b.Connectable = false; b.Reason = "This build has no online features, so there are no boards.";
                        break;
                    case "LeaderboardsOfflineSignedOut":
                        b.IsReady = false; b.Connectable = true; b.Reason = "You are offline, so the boards cannot be reached.";
                        break;
                    case "LeaderboardsLoading":
                        b.HoldFirst = true;
                        break;
                    case "LeaderboardsLocked":
                    case "LeaderboardsReady":
                        break;
                    case "LeaderboardsPinned":
                        b.Count = 100; b.MeRank = 312;
                        break;
                    case "LeaderboardsRefreshing":
                        b.HoldLater = true;
                        break;
                    case "LeaderboardsBannerFailed":
                        b.LaterFailure = Emberfall.Core.Cloud.LeaderboardFailure.Server;
                        break;
                    case "LeaderboardsBannerOffline":
                        break;
                    case "LeaderboardsEmpty":
                        b.Count = 0; b.MeRank = 0;
                        break;
                    case "LeaderboardsEmptyWeekly":
                        b.Count = 0; b.MeRank = 0;
                        board = Emberfall.Core.Screens.LeaderboardsPresenter.WeeklyBoard;
                        break;
                    case "LeaderboardsError":
                        b.FirstFailure = Emberfall.Core.Cloud.LeaderboardFailure.Server;
                        break;
                    case "LeaderboardsNotOpen":
                        b.FirstFailure = Emberfall.Core.Cloud.LeaderboardFailure.NotDeployed;
                        break;
                    case "LeaderboardsWeekly":
                        board = Emberfall.Core.Screens.LeaderboardsPresenter.WeeklyBoard;
                        break;
                    case "LeaderboardsProving":
                        board = Emberfall.Core.Cloud.LeaderboardBoard.Proving;
                        break;
                    case "LeaderboardsCampaign":
                        board = Emberfall.Core.Cloud.LeaderboardBoard.Campaign;
                        break;
                    default:
                        Debug.LogWarning("PlayModeScreenshot: no R28a leaderboards state '" + name + "', showing the ready board.");
                        break;
                }
                _board = b;
                Emberfall.Game.Cloud.LeaderboardBackends.Override = b;
                app.Router.Leaderboards.OpenBoard(board);
            }

            /// <summary>An in-memory board: answers at once, or holds, or fails, or goes offline, on the cue its target sets.</summary>
            private sealed class BoardBackend : Emberfall.Game.Cloud.ILeaderboardBackend
            {
                public bool IsReady = true;
                public bool Connectable = true;
                public string Reason = "";
                public int Count = 40;
                public int MeRank = 2;
                public string MeName = "Wayfarer";
                public bool HoldFirst;
                public bool HoldLater;
                public Emberfall.Core.Cloud.LeaderboardFailure FirstFailure;
                public Emberfall.Core.Cloud.LeaderboardFailure LaterFailure;
                private int _topCalls;

                public bool Ready { get { return IsReady; } }
                public string NotReadyReason { get { return Reason; } }
                public bool CanEverConnect { get { return Connectable; } }

                public System.Collections.IEnumerator Submit(Action<Emberfall.Core.Cloud.LeaderboardSubmitResult, Emberfall.Core.Cloud.LeaderboardFailure> done)
                {
                    yield return null;
                    long now = TimeUtil.NowUnix();
                    Emberfall.Core.Cloud.LeaderboardSubmitResult r = new Emberfall.Core.Cloud.LeaderboardSubmitResult();
                    r.ServerTimeUnix = now;
                    r.WeekStartUnix = Emberfall.Core.Cloud.LeaderboardCodec.NextWeekResetUnix(now) - 7L * 86400L;
                    r.Recital.Verdict = Emberfall.Core.Cloud.LeaderboardVerdict.Raised; r.Recital.Value = 41;
                    r.Proving.Verdict = Emberfall.Core.Cloud.LeaderboardVerdict.Kept; r.Proving.Value = 30;
                    r.Campaign.Verdict = Emberfall.Core.Cloud.LeaderboardVerdict.Kept; r.Campaign.Value = 24;
                    done(r, Emberfall.Core.Cloud.LeaderboardFailure.None);
                }

                public System.Collections.IEnumerator Top(Emberfall.Core.Cloud.LeaderboardBoard board, int limit,
                                                          Action<List<Emberfall.Core.Cloud.LeaderboardRow>, Emberfall.Core.Cloud.LeaderboardFailure> done)
                {
                    int call = ++_topCalls;
                    yield return null;
                    if (call == 1 ? HoldFirst : HoldLater)
                    {
                        while (true) yield return null;
                    }
                    Emberfall.Core.Cloud.LeaderboardFailure failure = call == 1 ? FirstFailure : LaterFailure;
                    if (failure != Emberfall.Core.Cloud.LeaderboardFailure.None)
                    {
                        done(null, failure);
                        yield break;
                    }
                    done(RowsFor(board, Count, MeRank, MeName), Emberfall.Core.Cloud.LeaderboardFailure.None);
                }
            }

            private static readonly string[] Names =
            {
                "Ana", "Bo", "Cass", "Dov", "Eli", "Fenn", "Gia", "Hale", "Ines", "Jory", "Kit", "Lio",
                "Mara", "Nox", "Orla", "Pike", "Quill", "Rhea", "Sol", "Tove", "Uma", "Vance", "Wren", "Yara"
            };

            /// <summary>Best first, ties sharing a rank the way the server ranks them. The caller's own row is at meRank, and
            /// after the top list when that is below it, as leaderboard_top sends it.</summary>
            private static List<Emberfall.Core.Cloud.LeaderboardRow> RowsFor(Emberfall.Core.Cloud.LeaderboardBoard board, int count, int meRank, string meName)
            {
                long top = board == Emberfall.Core.Cloud.LeaderboardBoard.Proving ? 2400L
                         : board == Emberfall.Core.Cloud.LeaderboardBoard.Campaign ? 118L
                         : board == Emberfall.Core.Cloud.LeaderboardBoard.RecitalWeek ? 64L : 412L;
                long step = board == Emberfall.Core.Cloud.LeaderboardBoard.Proving ? 17L : 1L;
                List<Emberfall.Core.Cloud.LeaderboardRow> rows = new List<Emberfall.Core.Cloud.LeaderboardRow>();
                long rank = 0;
                long value = top;
                for (int i = 1; i <= count; i++)
                {
                    // Two players share a value now and then: they share a rank, and the next rank skips.
                    bool tie = i > 1 && i % 7 == 0;
                    if (!tie) { rank = i; if (i > 1) value = Math.Max(1L, value - step * (1 + i % 3)); }
                    Emberfall.Core.Cloud.LeaderboardRow r = new Emberfall.Core.Cloud.LeaderboardRow();
                    r.Rank = rank;
                    r.Value = value;
                    r.IsMe = i == meRank;
                    r.DisplayName = r.IsMe ? meName : Names[(i - 1) % Names.Length] + (i > Names.Length ? " " + (1 + (i - 1) / Names.Length) : "");
                    rows.Add(r);
                }
                if (meRank > count)
                {
                    Emberfall.Core.Cloud.LeaderboardRow me = new Emberfall.Core.Cloud.LeaderboardRow();
                    me.Rank = meRank;
                    me.DisplayName = meName;
                    me.Value = Math.Max(1L, value / 6L);
                    me.IsMe = true;
                    rows.Add(me);
                }
                return rows;
            }

            // ---------------------------------------------------------------- the REMINDERS card

            private static void OpenReminders(GameApp app, string name)
            {
                // The switches start from the default (all on) so a target never inherits another's. PlayerPrefs of the
                // scratch identity, never the player's.
                Emberfall.Game.Notifications.NotificationPrefsStore.Save(new NotificationPrefs());

                switch (name)
                {
                    case "SettingsRemindersUnsupported":
                        // No override at all: this is the game as it ships today, no notification package.
                        break;
                    case "SettingsRemindersNoStage":
                        app.Session.Profile.ClearedStageIds.Clear();   // the point of this state: nothing cleared yet
                        Emberfall.Game.Notifications.NotificationBackends.Override = new StandIn(Emberfall.Core.Screens.NotificationPermission.NotAsked);
                        break;
                    case "SettingsRemindersNotAsked":
                    case "SettingsRemindersAsking":
                        ClearThrough(app, "ch1_3");
                        Emberfall.Game.Notifications.NotificationBackends.Override = new StandIn(Emberfall.Core.Screens.NotificationPermission.NotAsked);
                        break;
                    case "SettingsRemindersDenied":
                        ClearThrough(app, "ch1_3");
                        Emberfall.Game.Notifications.NotificationBackends.Override = new StandIn(Emberfall.Core.Screens.NotificationPermission.Denied);
                        break;
                    case "SettingsRemindersGranted":
                    case "SettingsRemindersOff":
                        ClearThrough(app, "ch1_6");
                        // The idle chest fills in a few hours, so the list has a reminder to show.
                        app.Session.Profile.LastIdleClaimUnix = TimeUtil.NowUnix() - 3600L;
                        Emberfall.Game.Notifications.NotificationBackends.Override = new StandIn(Emberfall.Core.Screens.NotificationPermission.Granted);
                        break;
                    default:
                        Debug.LogWarning("PlayModeScreenshot: no R28a reminders state '" + name + "', showing the page as it is.");
                        break;
                }
                app.Router.Show(ScreenId.Settings);
            }

            /// <summary>A notification backend that reports one permission and never shows a prompt or schedules anything.</summary>
            private sealed class StandIn : Emberfall.Game.Notifications.INotificationBackend
            {
                private readonly Emberfall.Core.Screens.NotificationPermission _permission;
                public StandIn(Emberfall.Core.Screens.NotificationPermission permission) { _permission = permission; }
                public Emberfall.Core.Screens.NotificationPermission Permission { get { return _permission; } }
                public void RequestPermission(Action<Emberfall.Core.Screens.NotificationPermission> done) { }
                public void OpenSystemSettings() { }
                public void CancelAll() { }
                public void Schedule(PlannedNotification note) { }
            }

            // ---------------------------------------------------------------- a scratch profile that has cleared some stages

            private static void ClearThrough(GameApp app, string throughStageId)
            {
                ContentDatabase content = app.Session.Content;
                PlayerProfile p = app.Session.Profile;
                for (int i = 0; i < content.AllStages.Count; i++)
                {
                    string id = content.AllStages[i].Id;
                    if (!p.HasClearedStage(id)) p.ClearedStageIds.Add(id);
                    if (id == throughStageId) break;
                }
                app.RefreshHud();
            }
        }
    }
}
#endif
