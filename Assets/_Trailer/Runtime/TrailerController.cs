#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Battle;
using Emberfall.Core.Combat;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Session;
using Emberfall.UI;
using Emberfall.UI.Screens;
using Emberfall.UI.Summon;
using Emberfall.Game;

namespace Emberfall.Trailer
{
    /// <summary>
    /// Pass 2 capture driver. Plays inside the trailer scene in Play Mode only. GameBootstrap makes the game;
    /// this drives the real screens and records one clip per storyboard shot id ("3.1", "4.3", ...).
    ///
    /// N1  A moment is armed by unit and kind: the controller reads the played battle record (BattleScreen._result,
    ///     reached by reflection, no game code touched) and finds the event whose SourceId (TargetId for a death)
    ///     is the unit. Caster = BattleEvent.SourceId, target = BattleEvent.TargetId, both resolved to a unit def
    ///     through BattleResult.FindUnit.
    /// N2  Explicit squad in slot order.   N3  Per-shot push amount, duration and pre-roll (push can be 0).
    /// N4  Hero Detail for a chosen hero.  N5  Summon reveal for a chosen hero (best effort).
    /// N6  Faster fast-forward (up to 8x) and a 15 minute guard.   N7  Reopen with a fresh seed, up to 5 tries.
    ///
    /// Every clip gets a sidecar json next to it with the impact time inside the clip, the squad, the units on
    /// screen, the pending-sprite list and the played event timeline. The camera is only touched by an eased
    /// ortho change; the strip under the hidden top bar is won back by a trailer-owned full-rect camera (ApplyFull).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class TrailerController : MonoBehaviour
    {
        public const string QueueKey = "Trailer.Queue";
        public const string ClipDir = @"D:\Emberfall\Trailer\assets\clips_v2";
        public const float Fps = 60f;

        // ---- squads
        private const string Kael = "kael_the_unyielding", Kiva = "kiva_the_forsaken_oath", Isara = "isara_the_second_chance",
            Hale = "hale_the_relentless_hunter", Nereia = "nereia_the_field_medic";
        private static readonly string[] Story = { Kael, Kiva, Isara, Hale, Nereia };
        private static readonly string[] Fillers = { "kael_the_unyielding", "nereia_the_field_medic", "sylven_the_unfading_blade", "aeron_the_unbroken_stride", "isolde_the_slow_fading" };

        private static string[] LeadF(string lead)
        {
            List<string> ids = new List<string> { lead };
            for (int i = 0; i < Fillers.Length && ids.Count < 5; i++) if (!ids.Contains(Fillers[i])) ids.Add(Fillers[i]);
            return ids.ToArray();
        }

        // ---- the shot list
        private enum Mode { Moment, Open, HeroDetail, SummonIdle, SummonBurst, SummonReveal, Formation, Debug }

        private sealed class MomentSpec
        {
            public MomentKind Kind;
            public string Unit;        // def id of the caster (target for a death), or null for any
            public string TargetUnit;  // def id the event must hit, or null
            public MomentSpec(MomentKind kind, string unit, string targetUnit = null) { Kind = kind; Unit = unit; TargetUnit = targetUnit; }
            public override string ToString() { return Kind + (Unit != null ? " by " + Unit : "") + (TargetUnit != null ? " on " + TargetUnit : ""); }
        }

        private sealed class Shot
        {
            public string Id; public Mode Mode; public string Stage; public string[] Squad;
            public MomentSpec Spec, Fallback;
            public float Lead, Tail, Seconds;          // seconds before the impact, after it, or the length of a BO/SC clip
            public float Push, PushSeconds;            // fraction of the ortho size (battle) or of the screen scale (screens)
            public string Hero;                        // hero for HeroDetail and SummonReveal
            public float Zoom = 1f, PanX, PanY;        // framing
            public float[] Levels = { 1f };            // hero level as a fraction of the cap, per attempt
            public int[] EnemyBonus = { 0 };           // trailer copy only: levels added to every enemy, per attempt, so a slow-energy hero (Kiva) lives to cast
            public string Note;
            // v5 first-rounds gate (0 = off). The moment must land in round MaxRound or earlier, from a hero, with every
            // enemy standing when it lands and at least MinAlive standing after Tail seconds; the clip is rejected when an
            // enemy is cut by the frame edge, bunched against it, or a pending-art unit is on screen.
            public int MinAlive, MaxRound; public bool HeroCaster;
            // v7: how many of our heroes must be alive, drawn and on screen at the first frame, at the impact, at the end and in
            // every sampled frame of the clip (0 = off).
            public int NeedHeroes;
        }

        private static Shot G(string id, string stage, MomentKind kind, float lead, float tail, int maxRound, float level)
        {
            Shot s = M(id, stage, Story, kind, null, lead, tail, 0f);
            s.MinAlive = 4; s.MaxRound = maxRound; s.HeroCaster = true; s.Levels = new[] { level };
            return s;
        }

        /// <summary>v7 fight shot: its own squad of five (front pair first, then the back rank of three), the v5 gate with all five
        /// enemies up and all five of our heroes alive and on screen.</summary>
        private static Shot G7(string id, string stage, string[] squad, MomentKind kind, float lead, float tail, int maxRound, float level)
        {
            Shot s = M(id, stage, squad, kind, null, lead, tail, 0f);
            s.MinAlive = 4; s.MaxRound = maxRound; s.HeroCaster = true; s.Levels = new[] { level }; s.NeedHeroes = 5;
            return s;
        }

        // v7 squads: front pair (slots 0 and 1), back rank (slots 2 to 4). Only heroes with painted battle art, no pending sprites,
        // never Celen and Nereia together, and no hero in two shots.
        private static readonly string[] Squad71 = { "kael_the_unyielding", "kiva_the_forsaken_oath", "hale_the_relentless_hunter", "marrow_the_irrevocable_vow", "seraphine_the_closed_volume" };
        private static readonly string[] Squad72 = { "rovan_the_adaptive_commander", "vaelis_the_unfixed_blade", "talren_the_wayfinder", "nereia_the_field_medic", "rheia_the_revision_scribe" };
        private static readonly string[] Squad73 = { "brenna_the_remaining_wall", "sylven_the_unfading_blade", "edrin_the_distant_bell", "isara_the_second_chance", "elyra_the_patient_warden" };
        private static readonly string[] Squad74 = { "aeron_the_unbroken_stride", "dahlia_the_wayward_hymn", "zella_the_slow_argument", "merek_the_sequence_thief", "oris_the_unwritten_path" };
        private static readonly string[] Squad75 = { "darian_the_hidden_bulwark", "velis_the_hollow_vow", "nysera_the_missing_arrow", "cyrra_the_burden_bearer", "mireth_the_erased_name" };
        private static readonly string[] Squad76 = { "caldus_the_appointed_guard", "isolde_the_slow_fading", "arden_the_precise_measure", "aminah_the_true_measure", "altheon_the_first_witness" };

        private static Shot M(string id, string stage, string[] squad, MomentKind kind, string unit, float lead, float tail, float push, string target = null)
        {
            return new Shot { Id = id, Mode = Mode.Moment, Stage = stage, Squad = squad, Spec = new MomentSpec(kind, unit, target), Lead = lead, Tail = tail, Push = push, PushSeconds = lead + tail };
        }

        private static readonly Dictionary<string, Shot> Shots = Build();

        // Storyboard rev 3 shot lengths in seconds. A clip must run at least this plus 1 s (the editor's handle),
        // so a short pre-roll or tail is padded at the end of the take (capture timing only, no combat input).
        private static readonly Dictionary<string, float> StoryLen = new Dictionary<string, float>
        {
            { "1.3", 4.8f }, { "2.1", 2.4f }, { "2.2", 2.4f }, { "2.3", 2.4f }, { "2.4", 2.4f }, { "2.5", 2.4f },
            { "4.1", 4.8f }, { "4.2", 4.8f }, { "4.3", 6.0f }, { "4.5", 1.2f }, { "4.6", 1.2f }, { "4.7", 2.4f }, { "5.1", 3.6f },
            { "1.2", 4.8f }, { "3.1", 2.4f }, { "3.2", 3.6f }, { "3.3", 3.0f }, { "3.4", 1.8f }, { "3.5", 1.2f }, { "3.6", 1.2f },
            { "3.7", 1.2f }, { "3.8", 1.2f }, { "3.9", 1.2f }, { "3.10", 1.2f }, { "3.11", 1.2f },
        };

        /// <summary>Frames still to record so the clip reaches its storyboard length plus 1.2 s.</summary>
        private int PadFrames(Shot s)
        {
            float len;
            if (!StoryLen.TryGetValue(s.Id, out len)) return 0;
            return Mathf.Max(0, Mathf.CeilToInt((len + 1.2f) * Fps) - _recFrame);
        }

        private static Dictionary<string, Shot> Build()
        {
            Dictionary<string, Shot> d = new Dictionary<string, Shot>();
            Action<Shot> add = s => d[s.Id] = s;
            add(new Shot { Id = "dbg", Mode = Mode.Debug, Stage = "ch1_12", Squad = Story, Seconds = 2f });
            add(new Shot { Id = "fps", Mode = Mode.Debug, Seconds = 5f });
            add(new Shot { Id = "probe", Mode = Mode.Debug, Stage = "ch1_12", Squad = Story, Seconds = 2f, Note = "hold" });
            add(M("1.2", "ch2_12", Story, MomentKind.Skill, "the_shepherd", 2.5f, 2.5f, 0f));
            add(new Shot { Id = "1.3", Mode = Mode.HeroDetail, Hero = Kael, Seconds = 6f, Push = 0.04f, PushSeconds = 6f });
            add(new Shot { Id = "2.1", Mode = Mode.SummonIdle, Seconds = 5f, Push = 0.05f, PushSeconds = 5f });
            add(new Shot { Id = "2.2", Mode = Mode.SummonBurst, Seconds = 7f });
            add(new Shot { Id = "2.3", Mode = Mode.SummonReveal, Hero = Kiva, Seconds = 6f, Push = 0.04f, PushSeconds = 5f });
            add(new Shot { Id = "2.4", Mode = Mode.Formation, Squad = Story, Seconds = 5f, Push = 0.04f, PushSeconds = 5f });
            add(new Shot { Id = "2.5", Mode = Mode.Open, Stage = "ch1_1", Squad = Story, Seconds = 4f, Push = 0.08f, PushSeconds = 6f });
            float[] early = { 0f, 0f, 0f, 0f, 0f };   // an early stage ends before a skill has its energy at the cap
            add(M("3.1", "ch1_2", Story, MomentKind.Hit, Kiva, 3f, 1.6f, 0.05f));   // Kiva's skill is saved for the boss (4.5), so 3.1 is her first basic attack
            add(M("3.2", "ch1_3", Story, MomentKind.Skill, Isara, 4f, 1.6f, 0.05f)); d["3.2"].Levels = early; d["3.2"].EnemyBonus = new[] { 0, 3, 6, 9, 12 };
            add(M("3.3", "ch1_5", Story, MomentKind.Skill, Hale, 4f, 1.4f, 0f)); d["3.3"].Levels = early; d["3.3"].EnemyBonus = new[] { 0, 3, 6, 9, 12 };
            add(M("3.4", "ch2_1", LeadF("vaelis_the_unfixed_blade"), MomentKind.Crit, "vaelis_the_unfixed_blade", 2.4f, 1.2f, 0f));
            add(M("3.5", "ch2_2", LeadF("zella_the_slow_argument"), MomentKind.Skill, "zella_the_slow_argument", 2f, 1f, 0f));
            add(M("3.6", "ch2_3", LeadF("seraphine_the_closed_volume"), MomentKind.Skill, "seraphine_the_closed_volume", 2f, 1f, 0f));
            add(M("3.7", "ch2_4", LeadF("cyrra_the_burden_bearer"), MomentKind.Skill, "cyrra_the_burden_bearer", 2f, 1f, 0f));
            add(M("3.8", "ch2_5", LeadF("brenna_the_remaining_wall"), MomentKind.Skill, "brenna_the_remaining_wall", 2f, 1f, 0f));
            add(M("3.9", "ch2_6", LeadF("talren_the_wayfinder"), MomentKind.Skill, "talren_the_wayfinder", 2f, 1f, 0f));
            add(M("3.10", "ch2_7", LeadF("altheon_the_first_witness"), MomentKind.Skill, "altheon_the_first_witness", 2f, 1f, 0f));
            add(M("3.11", "ch2_8", LeadF("mireth_the_erased_name"), MomentKind.Skill, "mireth_the_erased_name", 2f, 1f, 0f));
            add(new Shot { Id = "4.1", Mode = Mode.Open, Stage = "ch1_12", Squad = Story, Seconds = 6f, Push = 0.08f, PushSeconds = 6f });
            add(M("4.2", "ch1_12", Story, MomentKind.Skill, "the_collector", 3f, 2f, 0.04f));
            add(M("4.3", "ch1_12", Story, MomentKind.Skill, Kael, 6f, 2f, 0f));   // 4.3 and 4.4 are one take
            add(M("4.5", "ch1_12", Story, MomentKind.Skill, Kiva, 2f, 1f, 0f)); d["4.5"].EnemyBonus = new[] { 3, 5, 7, 9, 11 };
            add(M("4.6", "ch1_12", Story, MomentKind.Skill, Isara, 2f, 1f, 0f));
            Shot s47 = M("4.7", "ch1_12", Story, MomentKind.Buff, "the_collector", 2f, 1.6f, 0.04f);
            s47.Fallback = new MomentSpec(MomentKind.Crit, Hale, "the_collector");
            add(s47);
            add(M("5.1", "ch1_12", Story, MomentKind.Death, "the_collector", 3f, 3f, 0.05f));
            // v5 fight montage candidates: chapter 3 to 5 stages with five painted enemies, first rounds only.
            add(G("6.1", "ch3_9", MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.2", "ch3_10", MomentKind.Crit, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.3", "ch3_11", MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.4", "ch4_9", MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.5", "ch4_10", MomentKind.Crit, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.6", "ch4_11", MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.7", "ch5_9", MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.8", "ch5_10", MomentKind.Crit, 1.6f, 2.0f, 4, 0.7f));
            add(G("6.9", "ch5_11", MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            // v7 fight montage: the v6 stages in the v6 cut order (6.1, 6.4, 6.8, 6.3, 6.5, 6.9), a different squad of five in each.
            add(G7("7.1", "ch3_9", Squad71, MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G7("7.2", "ch4_9", Squad72, MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G7("7.3", "ch5_10", Squad73, MomentKind.Crit, 1.6f, 2.0f, 4, 0.7f));
            add(G7("7.4", "ch3_11", Squad74, MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            add(G7("7.5", "ch4_10", Squad75, MomentKind.Crit, 1.6f, 2.0f, 4, 0.7f));
            add(G7("7.6", "ch5_11", Squad76, MomentKind.Skill, 1.6f, 2.0f, 4, 0.7f));
            // 7.1 and 7.4 lost a hero by round 4 in every attempt at level 0.7 (the five-hero gate), so they climb the level per attempt.
            d["7.1"].Levels = new[] { 0.7f, 0.8f, 0.9f, 1f, 1f };
            d["7.4"].Levels = new[] { 1f, 1f, 1f, 1f, 1f };
            // 7.4: the front hero fell before the clip in all ten attempts at any hero level, so the enemies of this trailer copy get weaker per attempt.
            d["7.4"].EnemyBonus = new[] { -2, -4, -6, -8, -10 };
            return d;
        }

        // ---- sidecar
        [Serializable] private sealed class UnitInfo
        {
            public int id, slot; public string side, defId, name; public bool boss, spritePending;
            public float feetX, feetY, minX, minY, maxX, maxY, visibleFraction;
        }
        [Serializable] private sealed class EvInfo
        {
            public int index; public string type, srcDef, tgtDef, ability; public int src, tgt, value; public bool crit; public int frame; public float t;
        }
        [Serializable] private sealed class Sidecar
        {
            public string shot, mode, stage, status, momentSpec, momentKind, momentUnit, note;
            public string[] squadRequested, squadActual;
            public bool squadOrderOk, formationOk, formationEnabled;
            public int attempt, attempts, eventCount, castEventIndex, impactEventIndex, startEventIndex;
            public float fps = Fps, recordFps, fpsBefore, clipSeconds, requestedLead, requestedTail, preRollSeconds, impactClipTime, freezeClipTime, tailSeconds;
            public int impactFrame, frames;
            public float[] secondaryImpactTimes;
            public float pushAmount, pushSeconds, zoom, panX, panY;
            public string[] pendingSprites;
            public List<UnitInfo> unitsFirstFrame = new List<UnitInfo>();
            public List<UnitInfo> unitsAtImpact = new List<UnitInfo>();
            public List<EvInfo> timeline = new List<EvInfo>();
            public string battleLine;
            public string clip, still, firstStill;
            public string warnings;
        }

        // ---- state
        private GameApp _app;
        private bool _recording;
        private bool _hideButtons;       // screens: hide every button (TAP TO CONTINUE etc.)
        private bool _hideBattleChrome;  // battle: stage bar, turn bar, SKIP, 2x, AUTO, HOME
        private bool _fullFrame;
        private int _recFrame;
        private Camera _bcam;
        private bool _tune; private float _baseOrtho, _zoom = 1f, _pushAmount, _pushT0, _pushDur;
        private float _panX, _panY;
        private RectTransform _pushRoot; private float _pushScale, _pushRootT0, _pushRootDur;
        private Sidecar _sc; private int _lastSeen; private List<float> _secondary = new List<float>();
        private string _warn = "";
        private readonly Dictionary<string, HeroInstance[]> _uidCache = new Dictionary<string, HeroInstance[]>();

        private static void TLog(string msg)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + " Trailer: " + msg;
            Debug.Log(line);
            try { File.AppendAllText(Path.Combine(ClipDir, "_trailer_log.txt"), line + "\n"); } catch { }
        }

        /// <summary>One line per unit plus the count of each moment kind by acting unit, for the log when a moment is absent.</summary>
        private static string Dump(BattleResult r)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < r.Units.Count; i++) sb.Append("[u" + r.Units[i].Id + " " + (r.Units[i].IsPlayer ? "P" : "E") + r.Units[i].Slot + " " + r.Units[i].DefId + "] ");
            MomentKind[] kinds = JuiceMath.ClassifyAll(r.Events);
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < r.Events.Count; i++)
            {
                if (kinds[i] == MomentKind.None || kinds[i] == MomentKind.Hit) continue;
                string k = kinds[i] + ":" + DefOf(r, JuiceMath.AspectUnit(r.Events[i], kinds[i]));
                int n; counts.TryGetValue(k, out n); counts[k] = n + 1;
            }
            foreach (KeyValuePair<string, int> kv in counts) sb.Append(kv.Key + "=" + kv.Value + " ");
            int casts = 0; for (int i = 0; i < r.Events.Count; i++) if (r.Events[i].Type == BattleEventType.AbilityCast) casts++;
            sb.Append("events=" + r.Events.Count + " casts=" + casts + " rounds=" + r.Rounds + " victory=" + r.Victory + " levels=");
            for (int i = 0; i < r.Units.Count; i++) sb.Append(r.Units[i].Level + "/" + r.Units[i].StartEnergy + "/" + r.Units[i].EnergyMax + (i + 1 < r.Units.Count ? "," : ""));
            Dictionary<string, int> types = new Dictionary<string, int>();
            for (int i = 0; i < r.Events.Count; i++) { string k = r.Events[i].Type.ToString(); int n; types.TryGetValue(k, out n); types[k] = n + 1; }
            sb.Append(" types:");
            foreach (KeyValuePair<string, int> kv in types) sb.Append(" " + kv.Key + "=" + kv.Value);
            return sb.ToString();
        }

        private void Awake() { DontDestroyOnLoad(gameObject); }
        private void OnEnable() { Camera.onPreCull += PreCull; Camera.onPostRender += PostRender; Canvas.willRenderCanvases += LateChrome; }
        private void OnDisable() { Camera.onPreCull -= PreCull; Camera.onPostRender -= PostRender; Canvas.willRenderCanvases -= LateChrome; }

        // ---- frame rate guard. HARD RULE: below 20 fps nothing is recorded.
        public const float MinFps = 20f;
        private float _fps;
        private bool _abort;

        private IEnumerator MeasureFps(float seconds)
        {
            float t0 = Time.realtimeSinceStartup; int f = 0;
            while (Time.realtimeSinceStartup - t0 < seconds) { yield return null; f++; }
            float dt = Time.realtimeSinceStartup - t0;
            _fps = dt > 0f ? f / dt : 0f;
        }

        private IEnumerator Start()
        {
            while (GameApp.Instance == null || GameApp.Instance.Session == null || GameApp.Instance.Router == null || !GameApp.BootCompleted) yield return null;
            _app = GameApp.Instance;
            EditorUtility.audioMasterMute = true;
            Application.runInBackground = true;
            Directory.CreateDirectory(ClipDir);
            for (int i = 0; i < 90; i++) yield return null;
            string queue = SessionState.GetString(QueueKey, "");
            string[] ids = queue.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in ids)
            {
                string id = raw.Trim();
                yield return MeasureFps(2f);
                TLog("FPS before " + id + ": " + _fps.ToString("0.0"));
                if (_fps < MinFps && id != "fps")
                {
                    TLog("FPS-LOW " + _fps.ToString("0.0") + " is under " + MinFps + ", stopping the queue before " + id + ", nothing recorded");
                    _abort = true;
                    break;
                }
                TLog("SHOT start " + id);
                bool ok = true;
                string err = "";
                // Unity would run a nested IEnumerator on its own and an exception in it would kill this coroutine
                // past the catch, so the nesting is walked here by hand.
                Stack<IEnumerator> stack = new Stack<IEnumerator>();
                stack.Push(RunShot(id));
                while (stack.Count > 0)
                {
                    IEnumerator top = stack.Peek();
                    bool more;
                    try { more = top.MoveNext(); }
                    catch (Exception e) { ok = false; err = e.ToString(); break; }
                    if (!more) { stack.Pop(); continue; }
                    IEnumerator nested = top.Current as IEnumerator;
                    if (nested != null) stack.Push(nested);
                    else yield return top.Current;
                }
                if (_recording) StopRec();
                // ScreenCapture writes at the end of the frame; a still taken on a shot's last step must still see
                // the shot's camera and chrome state, so the reset waits two frames.
                yield return null; yield return null;
                ResetShotState();
                TLog("SHOT " + (ok ? "done " : "FAILED ") + id + " " + err);
                if (_abort) { TLog("queue stopped: " + _abortWhy); break; }
                for (int i = 0; i < 30; i++) yield return null;
                _app.Router.Show(ScreenId.MainMenu, false);
                for (int i = 0; i < 30; i++) yield return null;
            }
            TLog("all shots done");
            EditorApplication.isPlaying = false;
        }

        private void ResetShotState()
        {
            _tune = false; _zoom = 1f; _panX = _panY = 0f; _hideButtons = false; _hideBattleChrome = false; _fullFrame = false;
            if (_pushRoot != null) _pushRoot.localScale = Vector3.one;
            _pushRoot = null;
            Time.timeScale = 1f;
            RestoreFull();
            if (_tcam != null) _tcam.enabled = false;
            _bcam = null;
        }

        // ------------------------------------------------------------ per frame

        private void LateUpdate()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            if (_recording) Time.timeScale = 1f;
            HideChrome();
            if (_tune && _bcam != null)
            {
                float t = _pushDur > 0f ? Mathf.Clamp01((Time.unscaledTime - _pushT0) / _pushDur) : 0f;
                if (_recording) t = _pushDur > 0f ? Mathf.Clamp01(_recFrame / (Fps * _pushDur)) : 0f;
                float e = t * t * (3f - 2f * t);
                _bcam.orthographicSize = _baseOrtho / _zoom * (1f - _pushAmount * e);
            }
            if (_pushRoot != null)
            {
                float t = _pushRootDur > 0f ? Mathf.Clamp01((_recording ? _recFrame / Fps : Time.unscaledTime - _pushRootT0) / _pushRootDur) : 0f;
                float e = t * t * (3f - 2f * t);
                _pushRoot.localScale = Vector3.one * (1f + _pushScale * e);
            }
        }

        private void HideChrome()
        {
            Text[] texts = FindObjectsByType<Text>(FindObjectsInactive.Exclude);
            for (int i = 0; i < texts.Length; i++)
            {
                string s = texts[i].text;
                if (string.IsNullOrEmpty(s)) continue;
                if (s.Contains("EDITOR PREVIEW") || s.StartsWith("FPS") || s.Contains("DEBUG")) texts[i].enabled = false;
            }
            if (_hideButtons)
            {
                Button[] b = FindObjectsByType<Button>(FindObjectsInactive.Exclude);
                for (int i = 0; i < b.Length; i++) Fade(b[i].gameObject);
            }
            if (_hideBattleChrome && _app != null && _app.Router.Battle != null && _app.Router.Battle.Root != null)
            {
                RectTransform root = _app.Router.Battle.Root;
                Transform top = root.Find("TopHud");
                if (top != null) Fade(top.gameObject);
                Transform pill = root.Find("TurnOrder");
                if (pill != null) Fade(pill.gameObject);
            }
        }

        // Runs right before canvases render, after every LateUpdate, so whatever the battle screen set this frame
        // (the ability callout fades itself in and out, the result panel rises at the end) is overridden.
        // Banners are the callout ("Unusable Cover, KAEL, PASSIVE"), the top bar, the turn pill and the result panel.
        // Graphics are disabled rather than the object, so the screen's own SetActive logic is left alone.
        private void LateChrome()
        {
            if (_fullFrame || _tcam != null) ApplyFull(_fullFrame ? BattleCam() : null);
            if (!_hideBattleChrome || _app == null || _app.Router == null || _app.Router.Battle == null || _app.Router.Battle.Root == null) return;
            RectTransform root = _app.Router.Battle.Root;
            string[] names = { "TopHud", "TurnOrder", "Callout", "Result" };
            for (int i = 0; i < names.Length; i++)
            {
                Transform t = root.Find(names[i]);
                if (t == null) continue;
                Graphic[] gs = t.GetComponentsInChildren<Graphic>(true);
                for (int k = 0; k < gs.Length; k++) gs[k].enabled = false;
                CanvasGroup cg = t.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 0f;
            }
        }

        private static void Fade(GameObject go)
        {
            CanvasGroup g = go.GetComponent<CanvasGroup>();
            if (g == null) g = go.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            g.blocksRaycasts = false;
        }

        // Full frame. The battle viewport stops under the 100 unit top bar (rect height 0.91) and BattleScreen resets it
        // every frame it differs. Measured: a rect written to BattleCamera from Canvas.willRenderCanvases or
        // Camera.onPreCull never reaches the render (its clear still stops at y 100 while ortho and pose writes do land),
        // so the top 100 px were never drawn by any camera and showed the stale backbuffer: the old IdleCamera clear
        // (6,4,12) or a leftover hub frame. Fix: a trailer-owned camera that is full rect from birth renders the battle
        // instead. Each frame it copies BattleCamera with ortho/rect.height and the camera and backdrop shifted, so every
        // world point lands on the same screen pixel it had in the narrowed view (plates, placed in LateUpdate, still
        // match) and the strip above shows more of the same sky. BattleCamera itself is never resized; it only gets
        // cullingMask 0 for its own render, restored in its PostRender, so the game never sees a change.
        private bool _pc; private int _pcMask; private Transform _pcBackdrop; private Vector3 _pcBdPos, _pcBdScale;
        private Camera _tcam;

        private Camera BattleCam()
        {
            if (_bcam != null) return _bcam;
            GameObject go = GameObject.Find("BattleCamera");
            if (go != null) _bcam = go.GetComponent<Camera>();
            return _bcam;
        }

        private int _pcCalls, _pcBattle, _pcApplied; private string _pcLast = "", _pcArrive = "", _pcPost = "";

        private void PreCull(Camera c)
        {
            _pcCalls++;
            if (c != null && c == _tcam) { _pcBattle++; if (_pcBattle % 200 == 1) _pcArrive = "arrive pixelRect " + c.pixelRect + " pc " + _pc; }
        }

        // Called from Canvas.willRenderCanvases (LateChrome), after every LateUpdate (shake, push-in) and before the
        // cameras render, so the copy carries this frame's pose. Safe to call more than once a frame: it restores first.
        private void ApplyFull(Camera c)
        {
            RestoreFull();
            if (!_fullFrame || c == null || !c.isActiveAndEnabled)
            {
                if (_tcam != null) _tcam.enabled = false;
                return;
            }
            if (_tcam == null)
            {
                GameObject go = new GameObject("TrailerFullFrameCamera");
                DontDestroyOnLoad(go);
                _tcam = go.AddComponent<Camera>();
                // Set once, outside the render callbacks: a rect written from willRenderCanvases is ignored by that
                // frame's render (measured, twice), so Camera.CopyFrom (which writes the rect) is not used here.
                _tcam.rect = new Rect(0f, 0f, 1f, 1f);
            }
            Rect r = c.rect;
            float rh = Mathf.Max(0.01f, r.height);
            float ortho = c.orthographicSize;
            Vector3 pos = c.transform.position;
            _tcam.clearFlags = c.clearFlags;
            _tcam.backgroundColor = c.backgroundColor;
            _tcam.cullingMask = c.cullingMask;
            _tcam.orthographic = c.orthographic;
            _tcam.nearClipPlane = c.nearClipPlane;
            _tcam.farClipPlane = c.farClipPlane;
            _tcam.allowHDR = c.allowHDR;
            _tcam.allowMSAA = c.allowMSAA;
            _tcam.transparencySortMode = c.transparencySortMode;
            _tcam.transparencySortAxis = c.transparencySortAxis;
            _tcam.depth = c.depth + 0.5f;
            _tcam.orthographicSize = ortho / rh;
            Vector3 up = c.transform.up;
            float d = (1f - 2f * r.y - r.height) * ortho / rh;
            float halfH = _tcam.orthographicSize, halfW = halfH * _tcam.aspect;
            _tcam.transform.SetPositionAndRotation(pos + up * d + c.transform.right * (_panX * 2f * halfW) + up * (_panY * 2f * halfH), c.transform.rotation);
            _tcam.enabled = true;

            Transform bd = c.transform.parent != null ? c.transform.parent.parent != null ? c.transform.parent.parent.Find("Backdrop") : null : null;
            if (bd == null)
            {
                GameObject b = GameObject.Find("Backdrop");
                bd = b != null ? b.transform : null;
            }
            _pcBackdrop = bd;
            if (bd != null)
            {
                _pcBdPos = bd.position; _pcBdScale = bd.localScale;
                bd.position = _pcBdPos + up * d;
                bd.localScale = new Vector3(_pcBdScale.x / rh, _pcBdScale.y / rh, _pcBdScale.z);
            }
            _pcMask = c.cullingMask;
            c.cullingMask = 0;
            _pc = true; _pcApplied++;
            _pcLast = "tcam rect " + _tcam.rect + " pixelRect " + _tcam.pixelRect + " ortho " + _tcam.orthographicSize + " depth " + _tcam.depth + " bc depth " + c.depth;
        }

        private void RestoreFull()
        {
            if (!_pc) return;
            if (_bcam != null) _bcam.cullingMask = _pcMask;
            if (_pcBackdrop != null) { _pcBackdrop.position = _pcBdPos; _pcBackdrop.localScale = _pcBdScale; }
            _pc = false;
        }

        private void PostRender(Camera c)
        {
            if (!_pc || c == null || c != _tcam) return;
            _pcPost = "post pixelRect " + c.pixelRect + " enabled " + c.enabled;
            RestoreFull();
        }

        // ------------------------------------------------------------ recorder

        /// <summary>Set by the Editor-side TrailerRunner: starts and stops a Unity Recorder movie for one clip.</summary>
        public static Action<string> StartRecordingHook;
        public static Action StopRecordingHook;

        private void StartRec(string name)
        {
            if (StartRecordingHook == null) throw new Exception("no recorder hook");
            StartRecordingHook(name);
            _recording = true;
            _recFrame = 0;
            _recWall0 = Time.realtimeSinceStartup;
            TLog("recording " + name);
        }

        private float _recWall0; private string _abortWhy = "";

        private void StopRec()
        {
            if (!_recording) return;
            float wall = Time.realtimeSinceStartup - _recWall0;
            float avg = wall > 0f ? _recFrame / wall : 0f;
            if (StopRecordingHook != null) StopRecordingHook();
            _recording = false;
            TLog("stopped recording after " + _recFrame + " frames, wall " + wall.ToString("0.0") + " s, average " + avg.ToString("0.0") + " fps");
            LogFrameTimes();
            if (_sc != null) _sc.recordFps = avg;
            if (avg < MinFps)
            {
                _abort = true; _abortWhy = "SLOW-CLIP average " + avg.ToString("0.0") + " fps is under " + MinFps;
                TLog(_abortWhy + ", this clip is not usable");
                if (_sc != null) _sc.warnings += "SLOW-CLIP " + avg.ToString("0.0") + " fps; ";
            }
        }

        private IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>One frame while recording: counts it, then reads the played events.</summary>
        private IEnumerator RecFrame(BattleScreen b)
        {
            yield return null;
            _recFrame++;
            if (_recFrame == 10) TLog("while recording: captureFramerate " + Time.captureFramerate + " deltaTime " + (Time.deltaTime * 1000f).ToString("0.0") + " ms");
            float now = Time.realtimeSinceStartup;
            if (_recLast > 0f) _recDeltas.Add(now - _recLast);
            _recLast = now;
            if (b != null) Pump(b);
            if (_sampleHeroes > 0 && b != null && _recFrame % 4 == 0)
            {
                int shown = HeroesShown(Units(b));
                if (shown < _minHeroesShown) { _minHeroesShown = shown; _minHeroesFrame = _recFrame; }
            }
        }

        // v7 gate: the fewest of our heroes drawn and on screen in any sampled frame of the clip, and the frame that had it.
        private int _sampleHeroes, _minHeroesShown = 99, _minHeroesFrame;

        // Per-frame wall times while recording, logged at the end so a slow take says where the time goes.
        private readonly System.Collections.Generic.List<float> _recDeltas = new System.Collections.Generic.List<float>();
        private float _recLast;

        private void LogFrameTimes()
        {
            if (_recDeltas.Count == 0) return;
            var s = new System.Collections.Generic.List<float>(_recDeltas); s.Sort();
            var head = new System.Text.StringBuilder();
            for (int i = 0; i < Mathf.Min(12, _recDeltas.Count); i++) head.Append((_recDeltas[i] * 1000f).ToString("0")).Append(' ');
            TLog("frame ms first: " + head + "| median " + (s[s.Count / 2] * 1000f).ToString("0") + " min " + (s[0] * 1000f).ToString("0") + " max " + (s[s.Count - 1] * 1000f).ToString("0")
                + " | captureFramerate " + Time.captureFramerate + " timeScale " + Time.timeScale + " vSync " + QualitySettings.vSyncCount + " screen " + Screen.width + "x" + Screen.height);
            int stalls = 0; float stallSum = 0f;
            foreach (float d in _recDeltas) if (d > 0.1f) { stalls++; stallSum += d; }
            TLog("frame stalls over 100 ms: " + stalls + " of " + _recDeltas.Count + ", together " + stallSum.ToString("0.0") + " s");
            try { File.WriteAllLines(Path.Combine(ClipDir, _sc != null ? _sc.shot + "_frames.csv" : "frames.csv"), _recDeltas.ConvertAll(d => (d * 1000f).ToString("0"))); } catch { }
            _recDeltas.Clear(); _recLast = 0f;
        }

        private IEnumerator RecFrames(BattleScreen b, int n) { for (int i = 0; i < n; i++) yield return RecFrame(b); }
        private IEnumerator RecSeconds(BattleScreen b, float s) { yield return RecFrames(b, Mathf.RoundToInt(s * Fps)); }

        private string StillPath(string suffix, string id) { return Path.Combine(ClipDir, id + suffix + ".png"); }

        private void Still(string id, string suffix)
        {
            string p = StillPath(suffix, id);
            ScreenCapture.CaptureScreenshot(p, 1);
            TLog("still " + p);
        }

        // ------------------------------------------------------------ battle record access (reflection, no game code)

        private static readonly FieldInfo ResultField = typeof(BattleScreen).GetField("_result", BindingFlags.NonPublic | BindingFlags.Instance);

        private static BattleResult ResultOf(BattleScreen b) { return ResultField != null ? ResultField.GetValue(b) as BattleResult : null; }

        private static string DefOf(BattleResult r, int unit)
        {
            UnitSnapshot u = unit >= 0 ? r.FindUnit(unit) : null;
            return u != null ? u.DefId : "";
        }

        /// <summary>Index of the event the spec asks for, or -1. Reads the record only.</summary>
        private static int FindEvent(BattleResult r, MomentSpec spec)
        {
            IList<BattleEvent> ev = r.Events;
            MomentKind[] kinds = JuiceMath.ClassifyAll(ev);
            for (int i = 0; i < ev.Count; i++)
            {
                if (kinds[i] != spec.Kind) continue;
                if (spec.Unit != null && DefOf(r, JuiceMath.AspectUnit(ev[i], spec.Kind)) != spec.Unit) continue;
                if (spec.TargetUnit != null && DefOf(r, ev[i].TargetId) != spec.TargetUnit) continue;
                return i;
            }
            return -1;
        }

        private static int EnemyTotal(BattleResult r)
        {
            int n = 0;
            for (int i = 0; i < r.Units.Count; i++) if (!r.Units[i].IsPlayer) n++;
            return n;
        }

        /// <summary>Enemies not yet dead once the events up to and including upto have played.</summary>
        private static int EnemiesAlive(BattleResult r, int upto)
        {
            HashSet<int> dead = new HashSet<int>();
            for (int i = 0; i <= upto && i < r.Events.Count; i++)
            {
                BattleEvent e = r.Events[i];
                if (e.Type != BattleEventType.Death) continue;
                UnitSnapshot u = r.FindUnit(e.TargetId);
                if (u != null && !u.IsPlayer) dead.Add(u.Id);
            }
            return EnemyTotal(r) - dead.Count;
        }

        private static int HeroTotal(BattleResult r)
        {
            int n = 0;
            for (int i = 0; i < r.Units.Count; i++) if (r.Units[i].IsPlayer) n++;
            return n;
        }

        /// <summary>Heroes not yet dead once the events up to and including upto have played.</summary>
        private static int HeroesAlive(BattleResult r, int upto)
        {
            HashSet<int> dead = new HashSet<int>();
            for (int i = 0; i <= upto && i < r.Events.Count; i++)
            {
                BattleEvent e = r.Events[i];
                if (e.Type != BattleEventType.Death) continue;
                UnitSnapshot u = r.FindUnit(e.TargetId);
                if (u != null && u.IsPlayer) dead.Add(u.Id);
            }
            return HeroTotal(r) - dead.Count;
        }

        /// <summary>Our heroes that are drawn (a renderer is on, painted art) and wholly inside the frame sideways.</summary>
        private static int HeroesShown(List<UnitInfo> units)
        {
            int n = 0;
            for (int i = 0; i < units.Count; i++)
            {
                UnitInfo u = units[i];
                if (u.side != "player" || u.spritePending) continue;
                float w = u.maxX - u.minX;
                if (w < 1e-3f) continue;
                float vis = Mathf.Max(0f, Mathf.Min(u.maxX, 1f) - Mathf.Max(u.minX, 0f)) / w;
                if (vis >= 0.97f) n++;
            }
            return n;
        }

        /// <summary>FindEvent with the v5 first-rounds gate: round limit, hero caster, all enemies up at the impact, MinAlive after the tail.</summary>
        private static int FindEventGated(BattleResult r, Shot s, MomentSpec spec)
        {
            if (s.MinAlive <= 0) return FindEvent(r, spec);
            IList<BattleEvent> ev = r.Events;
            MomentKind[] kinds = JuiceMath.ClassifyAll(ev);
            int total = EnemyTotal(r);
            for (int i = 0; i < ev.Count; i++)
            {
                if (s.MaxRound > 0 && ev[i].Round > s.MaxRound) break;
                if (kinds[i] != spec.Kind) continue;
                int actor = JuiceMath.AspectUnit(ev[i], spec.Kind);
                if (spec.Unit != null && DefOf(r, actor) != spec.Unit) continue;
                if (spec.TargetUnit != null && DefOf(r, ev[i].TargetId) != spec.TargetUnit) continue;
                UnitSnapshot caster = actor >= 0 ? r.FindUnit(actor) : null;
                if (s.HeroCaster && (caster == null || !caster.IsPlayer)) continue;
                if (EnemiesAlive(r, i) < total) continue;
                if (EnemiesAlive(r, Mathf.Min(ev.Count - 1, i + Mathf.CeilToInt(s.Tail * 5f) + 4)) < s.MinAlive) continue;
                return i;
            }
            return -1;
        }

        /// <summary>The v5 clip gate after recording: null when the clip passes, else the reason it is rejected.</summary>
        private string PostGate(Shot s, BattleScreen b, BattleResult r, out string stats)
        {
            List<UnitInfo> end = Units(b);
            List<UnitInfo>[] at = { _sc.unitsFirstFrame, _sc.unitsAtImpact, end };
            string[] label = { "first", "impact", "end" };
            float lo = 9f, hi = -9f, top = 9f; string why = null;
            for (int k = 0; k < 3; k++)
            {
                int seen = 0;
                for (int i = 0; i < at[k].Count; i++)
                {
                    UnitInfo u = at[k][i];
                    if (u.side != "enemy") continue;
                    seen++;
                    if (u.spritePending) why = why ?? "pending art " + u.defId;
                    // Renderer bounds carry transparent sprite padding, so only the sides and the top count; the feet row sits near the bottom edge by design.
                    float vis = Mathf.Max(0f, Mathf.Min(u.maxX, 1f) - Mathf.Max(u.minX, 0f)) / Mathf.Max(1e-4f, u.maxX - u.minX);
                    if (vis < 0.97f || u.minY < 0f) why = why ?? label[k] + ": " + u.defId + " cut by the frame (side " + vis.ToString("0.00") + ", top " + u.minY.ToString("0.00") + ")";
                    if (k < 2) { lo = Mathf.Min(lo, u.minX); hi = Mathf.Max(hi, u.maxX); top = Mathf.Min(top, u.minY); }
                    if (k < 2 && (u.maxX > 0.985f || u.minX < 0.015f)) why = why ?? label[k] + ": " + u.defId + " against the edge (x " + u.minX.ToString("0.00") + " to " + u.maxX.ToString("0.00") + ")";
                }
                if (k == 0 && seen < EnemyTotal(r)) why = why ?? "first frame shows " + seen + " of " + EnemyTotal(r) + " enemies";
            }
            int alive = EnemiesAlive(r, b.PlayedEventIndex);
            if (alive < s.MinAlive) why = why ?? "only " + alive + " enemies standing at the end";
            if (_sc.pendingSprites != null && _sc.pendingSprites.Length > 0) why = why ?? "pending sprites " + string.Join(",", _sc.pendingSprites);
            if (!_sc.formationOk) why = why ?? "not the two-rank formation";
            string heroStats = "";
            if (s.NeedHeroes > 0)
            {
                int heroAlive = HeroesAlive(r, b.PlayedEventIndex);
                int shownFirst = HeroesShown(_sc.unitsFirstFrame), shownImpact = HeroesShown(_sc.unitsAtImpact), shownEnd = HeroesShown(end);
                int minShown = Mathf.Min(_minHeroesShown, Mathf.Min(shownFirst, Mathf.Min(shownImpact, shownEnd)));
                heroStats = " heroesAlive(end)=" + heroAlive + " heroesShown first/impact/end " + shownFirst + "/" + shownImpact + "/" + shownEnd + " min over the clip " + minShown;
                if (heroAlive < s.NeedHeroes) why = why ?? "only " + heroAlive + " heroes alive at the end";
                if (shownFirst < s.NeedHeroes) why = why ?? "first frame shows " + shownFirst + " of " + s.NeedHeroes + " heroes";
                if (shownImpact < s.NeedHeroes) why = why ?? "impact frame shows " + shownImpact + " of " + s.NeedHeroes + " heroes";
                if (shownEnd < s.NeedHeroes) why = why ?? "last frame shows " + shownEnd + " of " + s.NeedHeroes + " heroes";
                if (minShown < s.NeedHeroes) why = why ?? "only " + minShown + " heroes on screen in frame " + _minHeroesFrame;
            }
            stats = "enemiesAlive(end)=" + alive + " enemyX " + lo.ToString("0.00") + ".." + hi.ToString("0.00") + " enemyTopY " + top.ToString("0.00") + heroStats;
            return why;
        }

        /// <summary>Index of the AbilityCast that opened the skill whose damage is at idx, or idx itself.</summary>
        private static int CastBefore(BattleResult r, int idx)
        {
            for (int i = idx; i >= 0 && i > idx - 40; i--)
            {
                BattleEvent e = r.Events[i];
                if (e.Type == BattleEventType.AbilityCast) return i;
                if (e.Type == BattleEventType.TurnStart || e.Type == BattleEventType.BasicAttack) break;
            }
            return idx;
        }

        /// <summary>Further damage events of the same cast after the first one (a double or a sweep), up to 6.</summary>
        private static List<int> SameCast(BattleResult r, int idx)
        {
            List<int> list = new List<int>();
            MomentKind[] kinds = JuiceMath.ClassifyAll(r.Events);
            if (kinds[idx] != MomentKind.Skill) return list;
            int src = r.Events[idx].SourceId;
            for (int j = idx + 1; j < r.Events.Count && j < idx + 60 && list.Count < 6; j++)
            {
                BattleEvent e = r.Events[j];
                if (e.Type == BattleEventType.TurnStart || e.Type == BattleEventType.BasicAttack || e.Type == BattleEventType.AbilityCast) break;
                if (kinds[j] == MomentKind.Skill && e.SourceId == src) list.Add(j);
            }
            return list;
        }

        // ------------------------------------------------------------ squad and battle

        private HeroInstance[] SquadHeroes(string[] defs)
        {
            string key = string.Join(",", defs);
            HeroInstance[] cached;
            if (_uidCache.TryGetValue(key, out cached)) return cached;
            GameSession s = _app.Session;
            long now = TimeUtil.NowUnix();
            List<HeroInstance> list = new List<HeroInstance>();
            for (int i = 0; i < defs.Length; i++)
            {
                HeroDef def = s.Content.GetHero(defs[i]);
                if (def == null) throw new Exception("no hero " + defs[i]);
                HeroInstance h = s.GrantHeroDirect(def, now);
                if (h == null) throw new Exception("could not grant " + defs[i]);
                list.Add(h);
            }
            cached = list.ToArray();
            _uidCache[key] = cached;
            return cached;
        }

        /// <summary>N2: the squad in exactly this slot order. levelFraction scales every hero's level against its cap:
        /// a squad at the cap ends the early stages before any skill has its energy, so a skill moment asks for less.</summary>
        private void SetSquad(string[] defs, float levelFraction = 1f)
        {
            HeroInstance[] heroes = SquadHeroes(defs);
            for (int i = 0; i < heroes.Length; i++)
                heroes[i].Level = Mathf.Max(1, Mathf.RoundToInt(_app.Session.HeroLevelCapOf(heroes[i]) * levelFraction));
            PlayerProfile p = _app.Session.Profile;
            for (int i = 0; i < p.Team.Length; i++) p.ClearTeamSlot(i);
            for (int i = 0; i < heroes.Length && i < p.Team.Length; i++) p.AssignToTeam(i, heroes[i].Uid);
        }

        private IEnumerator OpenBattle(string stageId, string[] squad, float levelFraction = 1f, int enemyBonus = 0)
        {
            SetSquad(squad, levelFraction);
            StageDef stage = _app.Session.Content.GetStage(stageId);
            if (stage == null) throw new Exception("no stage " + stageId);
            stage = TrailerCopy(stage, enemyBonus);
            _hideBattleChrome = true; _fullFrame = true;
            _app.Router.Battle.SetStage(stage);
            _app.Router.Show(ScreenId.Battle);
            int guard = 0;
            while (!_app.Router.Battle.RoundUnderway && guard++ < 1200) yield return null;
            if (!_app.Router.Battle.RoundUnderway) throw new Exception("round never started");
            _bcam = null; BattleCam();
        }

        private static readonly MethodInfo CloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);

        // Trailer sandbox only, nothing is written back to the content: a copy of the stage with every enemy whose
        // art is a pending stand-in swapped for a finished one. ch1_12 has wild_bear (drawn as the thornback boar art),
        // approved fallback: a second hollowed_guard in its place. campaign.json and enemies.json are not touched.
        // Any other pending enemy is an error: no placeholder art ever goes on screen.
        private StageDef TrailerCopy(StageDef stage, int enemyBonus = 0)
        {
            StageDef copy = (StageDef)CloneMethod.Invoke(stage, null);
            copy.Enemies = new List<EnemySpawn>();
            for (int i = 0; i < stage.Enemies.Count; i++)
            {
                EnemySpawn src = stage.Enemies[i];
                EnemySpawn e = new EnemySpawn { EnemyId = src.EnemyId, Level = Mathf.Max(1, src.Level + enemyBonus) };
                if (e.EnemyId == "wild_bear") { e.EnemyId = "hollowed_guard"; TLog("trailer copy of " + stage.Id + ": wild_bear replaced by hollowed_guard (level " + e.Level + ")"); }
                copy.Enemies.Add(e);
            }
            for (int i = 0; i < copy.Enemies.Count; i++)
            {
                EnemyDef def = _app.Session.Content.GetEnemy(copy.Enemies[i].EnemyId);
                if (def == null) throw new Exception("PLACEHOLDER-GUARD no enemy def " + copy.Enemies[i].EnemyId);
                if (def.Visual != null && def.Visual.SpritePending) throw new Exception("PLACEHOLDER-GUARD " + stage.Id + " has a pending-art enemy: " + def.Id);
            }
            return copy;
        }

        private IEnumerator LeaveBattle()
        {
            _tune = false; _hideBattleChrome = false;
            _app.Router.Show(ScreenId.MainMenu, false);
            yield return Frames(45);
        }

        private void BeginTune(Shot s)
        {
            if (BattleCam() == null) return;
            _baseOrtho = _bcam.orthographicSize;
            _zoom = Mathf.Max(0.1f, s.Zoom); _panX = s.PanX; _panY = s.PanY;
            _pushAmount = s.Push; _pushDur = s.PushSeconds; _pushT0 = Time.unscaledTime;
            _tune = true;
        }

        // ------------------------------------------------------------ sidecar helpers

        private Sidecar NewSidecar(Shot s, int attempt)
        {
            Sidecar sc = new Sidecar();
            sc.shot = s.Id; sc.mode = s.Mode.ToString(); sc.stage = s.Stage ?? ""; sc.attempt = attempt;
            sc.squadRequested = s.Squad ?? new string[0];
            sc.requestedLead = s.Lead; sc.requestedTail = s.Tail;
            sc.pushAmount = s.Push; sc.pushSeconds = s.PushSeconds; sc.zoom = s.Zoom; sc.panX = s.PanX; sc.panY = s.PanY;
            sc.note = s.Note ?? ""; sc.fpsBefore = _fps;
            sc.formationEnabled = FormationLayout.Enabled;
            sc.castEventIndex = -1; sc.impactEventIndex = -1; sc.impactClipTime = -1f; sc.freezeClipTime = -1f; sc.impactFrame = -1;
            sc.secondaryImpactTimes = new float[0];
            return sc;
        }

        private void FillRecord(Sidecar sc, BattleScreen b)
        {
            BattleResult r = ResultOf(b);
            if (r == null) return;
            sc.eventCount = r.Events.Count;
            sc.battleLine = b.DescribeLineForCapture();
            List<UnitSnapshot> players = new List<UnitSnapshot>();
            List<string> pending = new List<string>();
            for (int i = 0; i < r.Units.Count; i++)
            {
                UnitSnapshot u = r.Units[i];
                if (u.IsPlayer) players.Add(u);
                if (u.Visual != null && u.Visual.SpritePending) pending.Add(u.DefId + (u.IsPlayer ? " (hero)" : " (enemy)"));
            }
            players.Sort((x, y) => x.Slot.CompareTo(y.Slot));
            sc.squadActual = new string[players.Count];
            for (int i = 0; i < players.Count; i++) sc.squadActual[i] = players[i].DefId;
            bool ordered = sc.squadRequested.Length == players.Count;
            for (int i = 0; ordered && i < players.Count; i++) if (sc.squadRequested[i] != players[i].DefId) ordered = false;
            sc.squadOrderOk = ordered;
            sc.pendingSprites = pending.ToArray();
        }

        private List<UnitInfo> Units(BattleScreen b)
        {
            List<UnitInfo> list = new List<UnitInfo>();
            Camera cam = BattleCam();
            if (cam == null) return list;
            UnitActor[] actors = FindObjectsByType<UnitActor>(FindObjectsInactive.Exclude);
            for (int i = 0; i < actors.Length; i++)
            {
                UnitActor a = actors[i];
                if (a.Snapshot == null) continue;
                UnitInfo ui = new UnitInfo();
                ui.id = a.Snapshot.Id; ui.slot = a.Snapshot.Slot; ui.side = a.Snapshot.IsPlayer ? "player" : "enemy";
                ui.defId = a.Snapshot.DefId; ui.name = a.Snapshot.Name; ui.boss = a.Snapshot.IsBoss;
                ui.spritePending = a.Snapshot.Visual != null && a.Snapshot.Visual.SpritePending;
                Vector3 f = cam.WorldToScreenPoint(a.transform.position);
                ui.feetX = f.x / Screen.width; ui.feetY = 1f - f.y / Screen.height;
                Renderer[] rs = a.GetComponentsInChildren<Renderer>();
                bool any = false; Bounds bb = new Bounds();
                for (int k = 0; k < rs.Length; k++) { if (!rs[k].enabled) continue; if (!any) { bb = rs[k].bounds; any = true; } else bb.Encapsulate(rs[k].bounds); }
                if (any)
                {
                    float minX = 1e9f, minY = 1e9f, maxX = -1e9f, maxY = -1e9f;
                    for (int cx = 0; cx < 2; cx++) for (int cy = 0; cy < 2; cy++) for (int cz = 0; cz < 2; cz++)
                    {
                        Vector3 corner = new Vector3(cx == 0 ? bb.min.x : bb.max.x, cy == 0 ? bb.min.y : bb.max.y, cz == 0 ? bb.min.z : bb.max.z);
                        Vector3 sp = cam.WorldToScreenPoint(corner);
                        float nx = sp.x / Screen.width, ny = 1f - sp.y / Screen.height;
                        minX = Mathf.Min(minX, nx); maxX = Mathf.Max(maxX, nx); minY = Mathf.Min(minY, ny); maxY = Mathf.Max(maxY, ny);
                    }
                    ui.minX = minX; ui.maxX = maxX; ui.minY = minY; ui.maxY = maxY;
                    float w = Mathf.Max(1e-4f, maxX - minX), h = Mathf.Max(1e-4f, maxY - minY);
                    float vx = Mathf.Max(0f, Mathf.Min(maxX, 1f) - Mathf.Max(minX, 0f)), vy = Mathf.Max(0f, Mathf.Min(maxY, 1f) - Mathf.Max(minY, 0f));
                    ui.visibleFraction = (vx * vy) / (w * h);
                }
                list.Add(ui);
            }
            list.Sort((x, y) => x.id.CompareTo(y.id));
            return list;
        }

        private bool CheckFormation(List<UnitInfo> units)
        {
            // The current two-rank formation: back rank of three at x 0.13, front pair at x 0.30 (feet).
            int back = 0, front = 0, other = 0;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].side != "player") continue;
                if (Mathf.Abs(units[i].feetX - 0.13f) < 0.05f) back++;
                else if (Mathf.Abs(units[i].feetX - 0.30f) < 0.05f) front++;
                else other++;
            }
            return back == 3 && front == 2 && other == 0;
        }

        private void Pump(BattleScreen b)
        {
            if (_sc == null) return;
            BattleResult r = ResultOf(b);
            if (r == null) return;
            int cur = Mathf.Min(b.PlayedEventIndex, r.Events.Count - 1);
            for (int i = _lastSeen + 1; i <= cur; i++)
            {
                BattleEvent e = r.Events[i];
                EvInfo ei = new EvInfo();
                ei.index = i; ei.type = e.Type.ToString(); ei.src = e.SourceId; ei.tgt = e.TargetId;
                ei.srcDef = DefOf(r, e.SourceId); ei.tgtDef = DefOf(r, e.TargetId); ei.value = e.Value; ei.crit = e.Critical;
                ei.ability = e.AbilityName ?? ""; ei.frame = _recFrame; ei.t = _recFrame / Fps;
                _sc.timeline.Add(ei);
            }
            if (cur > _lastSeen) _lastSeen = cur;
        }

        private void WriteSidecar(Shot s)
        {
            string path = Path.Combine(ClipDir, s.Id + ".json");
            if (_sc.recordFps > 0f && _sc.recordFps < MinFps) _sc.status = "slow";
            File.WriteAllText(path, JsonUtility.ToJson(_sc, true));
            TLog("sidecar " + path);
        }

        // ------------------------------------------------------------ shot runners

        private IEnumerator RunShot(string id)
        {
            Shot s;
            if (!Shots.TryGetValue(id, out s)) throw new Exception("unknown shot " + id);
            switch (s.Mode)
            {
                case Mode.Moment: yield return RunMoment(s); break;
                case Mode.Open: yield return RunOpen(s); break;
                case Mode.Debug: yield return RunDebug(s); break;
                default: yield return RunScreen(s); break;
            }
        }

        /// <summary>No recording: opens a battle, measures the real frame rate under battle load and dumps the cameras and
        /// every visible graphic that touches the top 100 px, so a band or a banner can be named.</summary>
        private IEnumerator RunDebug(Shot s)
        {
            yield return OpenBattle(s.Stage ?? "ch1_1", s.Squad ?? Story);
            yield return Frames(30);
            yield return MeasureFps(s.Seconds);
            TLog("DEBUG battle fps " + _fps.ToString("0.0") + " screen " + Screen.width + "x" + Screen.height);
            TLog("DEBUG precull calls " + _pcCalls + " battle " + _pcBattle + " applied " + _pcApplied + " fullFrame " + _fullFrame + " last [" + _pcLast + "] bcam " + (_bcam != null ? _bcam.name : "null") + " | " + _pcArrive + " | " + _pcPost);
            Camera[] cams = Camera.allCameras;
            for (int i = 0; i < cams.Length; i++)
                TLog("DEBUG camera " + cams[i].name + " rect " + cams[i].rect + " depth " + cams[i].depth + " clear " + cams[i].clearFlags + " bg " + cams[i].backgroundColor + " ortho " + cams[i].orthographic + " size " + cams[i].orthographicSize + " target " + (cams[i].targetTexture != null));
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            for (int i = 0; i < canvases.Length; i++)
                TLog("DEBUG canvas " + canvases[i].name + " mode " + canvases[i].renderMode + " order " + canvases[i].sortingOrder + " root " + canvases[i].isRootCanvas);
            RectTransform root = _app.Router.Battle.Root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name.StartsWith("Plate") || c.name.StartsWith("Bar_")) continue;
                TLog("DEBUG root child " + c.name + " active " + c.gameObject.activeSelf);
            }
            Graphic[] gs = FindObjectsByType<Graphic>(FindObjectsInactive.Exclude);
            Vector3[] corners = new Vector3[4];
            int shown = 0;
            for (int i = 0; i < gs.Length; i++)
            {
                if (!gs[i].enabled || !gs[i].gameObject.activeInHierarchy) continue;
                gs[i].rectTransform.GetWorldCorners(corners);
                Canvas cv = gs[i].canvas;
                Camera uc = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
                float y0 = 1e9f, y1 = -1e9f;
                for (int k = 0; k < 4; k++) { Vector3 p = RectTransformUtility.WorldToScreenPoint(uc, corners[k]); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
                if (y1 < Screen.height - 130f) continue;
                float a = gs[i].canvasRenderer.GetInheritedAlpha() * gs[i].color.a;
                if (a < 0.02f) continue;
                string path = gs[i].name; Transform pt = gs[i].transform.parent;
                for (int d = 0; d < 5 && pt != null; d++) { path = pt.name + "/" + path; pt = pt.parent; }
                if (shown++ < 40) TLog("DEBUG top graphic " + path + " " + gs[i].GetType().Name + " color " + gs[i].color + " alpha " + a.ToString("0.00") + " y " + y0.ToString("0") + ".." + y1.ToString("0"));
            }
            Still(s.Id, "");
            // "probe": hold the battle open (paused at 0.05x) so the frame can be measured from outside.
            if (s.Note == "hold")
            {
                _app.Router.Battle.SpeedForCapture = 0.05f;
                float until = Time.realtimeSinceStartup + 600f;
                while (Time.realtimeSinceStartup < until && !ProbeRelease) yield return null;
                ProbeRelease = false;
            }
        }

        /// <summary>Set from outside (an editor command) to end a "probe" hold early.</summary>
        public static bool ProbeRelease;

        private IEnumerator RunOpen(Shot s)
        {
            yield return OpenBattle(s.Stage, s.Squad);
            BattleScreen b = _app.Router.Battle;
            _sc = NewSidecar(s, 1); _sc.attempts = 1; _lastSeen = b.PlayedEventIndex; _secondary.Clear(); _warn = "";
            FillRecord(_sc, b);
            _sc.startEventIndex = b.PlayedEventIndex;
            BeginTune(s);
            StartRec(s.Id);
            yield return RecFrames(b, 6);
            _sc.unitsFirstFrame = Units(b);
            _sc.formationOk = CheckFormation(_sc.unitsFirstFrame);
            Still(s.Id, "_first");
            yield return RecSeconds(b, s.Seconds - 0.1f);
            _sc.unitsAtImpact = Units(b);
            Still(s.Id, "");
            yield return RecFrames(b, 4 + PadFrames(s));
            Finish(s, b);
        }

        private void Finish(Shot s, BattleScreen b)
        {
            _sc.frames = _recFrame; _sc.clipSeconds = _recFrame / Fps;
            _sc.clip = Path.Combine(ClipDir, s.Id + ".mp4"); _sc.still = StillPath("", s.Id); _sc.firstStill = StillPath("_first", s.Id);
            _sc.warnings = _warn;
            _sc.status = "ok";
            StopRec();
            WriteSidecar(s);
        }

        private IEnumerator RunMoment(Shot s)
        {
            int maxAttempts = 5 + (s.Fallback != null ? 2 : 0);
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                MomentSpec spec = attempt <= 5 ? s.Spec : s.Fallback;
                float lf = s.Levels[Mathf.Min(attempt - 1, s.Levels.Length - 1)];
                int eb = s.EnemyBonus[Mathf.Min(attempt - 1, s.EnemyBonus.Length - 1)];
                if (eb != 0) TLog("" + s.Id + " attempt " + attempt + ": trailer copy raises every enemy by " + eb + " levels so the fight lasts long enough for the skill");
                yield return OpenBattle(s.Stage, s.Squad, lf, eb);
                BattleScreen b = _app.Router.Battle;
                BattleResult r = ResultOf(b);
                if (r == null) throw new Exception("no battle record (reflection on BattleScreen._result failed)");
                int impact = FindEventGated(r, s, spec);
                TLog("" + s.Id + " attempt " + attempt + " " + b.DescribeLineForCapture() + " moment " + spec + " event " + impact + " of " + r.Events.Count);
                if (impact < 0)
                {
                    TLog("MOMENT-ABSENT " + s.Id + " " + spec + " attempt " + attempt + ", reopening with a fresh seed. " + Dump(r));
                    yield return LeaveBattle();
                    continue;
                }
                int cast = CastBefore(r, impact);
                List<int> more = SameCast(r, impact);
                // Pre-roll in events: a generous 3 events per second wanted, the sidecar logs what it really was.
                int k = Mathf.Max(3, Mathf.CeilToInt(s.Lead * 3f));
                int target = Mathf.Max(0, cast - k);

                // fast forward (N6): 8x while far, slower as the target nears so a slow editor cannot overshoot
                float guardT = Time.realtimeSinceStartup + 900f;
                while (b.PlayedEventIndex < target)
                {
                    int remaining = target - b.PlayedEventIndex;
                    b.SpeedForCapture = remaining > 200 ? 8f : remaining > 60 ? 4f : remaining > 20 ? 2f : 1f;
                    if (Time.realtimeSinceStartup > guardT) throw new Exception("fast forward timeout");
                    yield return null;
                }
                b.SpeedForCapture = 1f;
                int into = impact - b.PlayedEventIndex;
                if (b.PlayedEventIndex > cast - Mathf.Max(2, k / 2) && target > 0)
                {
                    TLog("" + s.Id + " overshot the pre-roll (event " + b.PlayedEventIndex + ", cast " + cast + "), reopening");
                    yield return LeaveBattle();
                    continue;
                }

                _sc = NewSidecar(s, attempt); _sc.attempts = attempt; _lastSeen = b.PlayedEventIndex; _warn = "";
                _sc.momentSpec = spec.ToString(); _sc.momentKind = spec.Kind.ToString(); _sc.momentUnit = spec.Unit ?? "";
                _sc.castEventIndex = cast; _sc.impactEventIndex = impact; _sc.startEventIndex = b.PlayedEventIndex;
                FillRecord(_sc, b);
                if (!_sc.squadOrderOk) _warn += "squad order differs from the request; ";
                BeginTune(s);
                _sampleHeroes = s.NeedHeroes; _minHeroesShown = 99; _minHeroesFrame = 0;
                StartRec(s.Id);
                yield return RecFrames(b, 6);
                _sc.unitsFirstFrame = Units(b);
                _sc.formationOk = CheckFormation(_sc.unitsFirstFrame);
                if (!_sc.formationOk) _warn += "first frame is not the two-rank formation; ";
                Still(s.Id, "_first");

                float g2 = Time.realtimeSinceStartup + 300f;
                while (b.PlayedEventIndex < impact)
                {
                    if (Time.realtimeSinceStartup > g2) throw new Exception("moment never arrived");
                    yield return RecFrame(b);
                }
                _sc.impactFrame = _recFrame; _sc.impactClipTime = _recFrame / Fps; _sc.freezeClipTime = Mathf.Max(0f, _sc.impactClipTime - 0.86f);
                _sc.preRollSeconds = _sc.impactClipTime;
                _sc.unitsAtImpact = Units(b);
                // secondary impacts of the same cast
                List<float> sec = new List<float>();
                int next = 0;
                float g3 = Time.realtimeSinceStartup + 60f;
                while (next < more.Count && _recFrame < _sc.impactFrame + Mathf.RoundToInt(Fps * Mathf.Min(s.Tail, 1.2f)))
                {
                    if (b.PlayedEventIndex >= more[next]) { sec.Add(_recFrame / Fps); next++; continue; }
                    if (Time.realtimeSinceStartup > g3) break;
                    yield return RecFrame(b);
                }
                _sc.secondaryImpactTimes = sec.ToArray();
                if (_sc.preRollSeconds < s.Lead * 0.7f) _warn += "pre-roll " + _sc.preRollSeconds.ToString("0.00") + " s is shorter than the " + s.Lead + " s asked; ";
                int already = _recFrame - _sc.impactFrame;
                int tailFrames = Mathf.RoundToInt(s.Tail * Fps);
                if (already < Mathf.RoundToInt(0.5f * Fps)) yield return RecFrames(b, Mathf.RoundToInt(0.5f * Fps) - already);
                Still(s.Id, "");
                already = _recFrame - _sc.impactFrame;
                if (already < tailFrames) yield return RecFrames(b, tailFrames - already);
                int pad = PadFrames(s);
                if (pad > 0) { _warn += "tail padded " + (pad / Fps).ToString("0.00") + " s to reach the storyboard length plus 1 s; "; yield return RecFrames(b, pad); }
                _sc.tailSeconds = (_recFrame - _sc.impactFrame) / Fps;
                if (s.MinAlive > 0)
                {
                    string stats;
                    string why = PostGate(s, b, r, out stats);
                    _sc.warnings = _warn;
                    TLog("" + s.Id + " attempt " + attempt + " gate: " + (why ?? "PASS") + " | " + stats + " | impact round " + r.Events[impact].Round + " of " + r.Rounds + " | squad " + string.Join(",", _sc.squadActual));
                    if (why != null)
                    {
                        _sc.status = "rejected: " + why;
                        StopRec();
                        yield return LeaveBattle();
                        continue;
                    }
                }
                Finish(s, b);
                TLog("" + s.Id + " impact at " + _sc.impactClipTime.ToString("0.000") + " s (frame " + _sc.impactFrame + "), clip " + _sc.clipSeconds.ToString("0.00") + " s, attempt " + attempt + ", warnings: " + _warn);
                yield break;
            }
            throw new Exception("MOMENT-ABSENT after " + maxAttempts + " attempts for " + s.Id);
        }

        private IEnumerator RunScreen(Shot s)
        {
            _sc = NewSidecar(s, 1); _sc.attempts = 1; _lastSeen = -1;
            ScreenId screen = ScreenId.Summon;
            switch (s.Mode)
            {
                case Mode.HeroDetail:
                {
                    HeroDef def = _app.Session.Content.GetHero(s.Hero);
                    if (def == null) throw new Exception("no hero " + s.Hero);
                    HeroInstance h = _app.Session.GrantHeroDirect(def, TimeUtil.NowUnix());
                    h.Level = Math.Max(h.Level, _app.Session.HeroLevelCapOf(h));
                    _app.Router.HeroDetail.SetHero(h);
                    screen = ScreenId.HeroDetail;
                    break;
                }
                case Mode.Formation: SetSquad(s.Squad); screen = ScreenId.Formation; break;
                default: screen = ScreenId.Summon; break;
            }
            _app.Router.Show(screen);
            _hideButtons = s.Mode != Mode.Formation;   // the formation slots and hero tiles are buttons: hiding them empties the screen
            yield return Frames(60);
            RectTransform root = RootOf(screen);
            switch (s.Mode)
            {
                case Mode.SummonBurst:
                    StartRec(s.Id);
                    _app.Router.Summon.DebugPreview(new[] { 5 });
                    break;
                case Mode.SummonReveal:
                    PreviewHero(s.Hero);
                    yield return Frames(Mathf.RoundToInt(4f * Fps));
                    StartRec(s.Id);
                    break;
                default:
                    StartRec(s.Id);
                    break;
            }
            if (s.Push > 0f) { _pushRoot = root; _pushScale = s.Push; _pushRootDur = s.PushSeconds; _pushRootT0 = Time.unscaledTime; }
            yield return RecFrames(null, 6);
            Still(s.Id, "_first");
            yield return RecSeconds(null, s.Seconds - 0.2f);
            Still(s.Id, "");
            yield return RecFrames(null, 6);
            _sc.frames = _recFrame; _sc.clipSeconds = _recFrame / Fps; _sc.status = "ok";
            _sc.clip = Path.Combine(ClipDir, s.Id + ".mp4"); _sc.still = StillPath("", s.Id); _sc.firstStill = StillPath("_first", s.Id);
            StopRec();
            WriteSidecar(s);
        }

        private RectTransform RootOf(ScreenId id)
        {
            switch (id)
            {
                case ScreenId.HeroDetail: return _app.Router.HeroDetail.Root;
                case ScreenId.Formation: return _app.Router.Formation.Root;
                default: return _app.Router.Summon.Root;
            }
        }

        /// <summary>N5: the summon reveal for a chosen hero. DebugPreview picks by tier in content order, so this
        /// builds the same outcome by hand and plays it on the screen's own sequence.</summary>
        private void PreviewHero(string heroId)
        {
            HeroDef def = _app.Session.Content.GetHero(heroId);
            if (def == null) throw new Exception("no hero " + heroId);
            SummonOutcome o = new SummonOutcome { Success = true, Hero = def, IsNew = true };
            List<SummonOutcome> list = new List<SummonOutcome> { o };
            SummonSequence seq = _app.Router.Summon.DebugSequence;
            seq.Abort();
            seq.Play(list, SummonSettings.Current, null, true, delegate { });
        }
    }
}
#endif
