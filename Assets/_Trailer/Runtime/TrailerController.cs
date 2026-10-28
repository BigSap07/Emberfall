#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Battle;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Session;
using Emberfall.UI;
using Emberfall.UI.Screens;
using Emberfall.Game;

namespace Emberfall.Trailer
{
    /// <summary>
    /// Plays inside the trailer scene in Play Mode only. GameBootstrap makes the game; this drives the real
    /// screens (Router.Show, BattleScreen moment hooks, SummonScreen.DebugPreview), keeps the frame rate and
    /// time scale out of Recorder's way, hides chrome, and records one clip per shot.
    /// Camera: the battle camera is orthographic and owned by BattleStage, so the push-in is a small eased
    /// orthographicSize change in LateUpdate (Cinemachine would fight BattleStage). Other screens push in by
    /// scaling the screen root.
    /// </summary>
    public sealed class TrailerController : MonoBehaviour
    {
        public const string QueueKey = "Trailer.Queue";
        public const string StillDir = @"D:\Emberfall\Trailer\assets\stills";

        private const string Ember = "kael_the_unyielding", Tide = "nereia_the_field_medic", Verdant = "isara_the_second_chance",
            Gale = "aeron_the_unbroken_stride", Umbra = "velis_the_hollow_vow", Lumen = "isolde_the_slow_fading";

        private static readonly string[] Fillers = { "kael_the_unyielding", "nereia_the_field_medic", "sylven_the_unfading_blade", "aeron_the_unbroken_stride", "isolde_the_slow_fading" };

        private GameApp _app;
        private bool _recording;
        private bool _hideButtons;
        private Camera _pushCam; private float _pushBase, _pushAmount, _pushT0, _pushDur; private bool _push;
        private RectTransform _pushRoot; private float _pushScale;

        private void Awake() { DontDestroyOnLoad(gameObject); }

        private IEnumerator Start()
        {
            while (GameApp.Instance == null || GameApp.Instance.Session == null || GameApp.Instance.Router == null || !GameApp.BootCompleted) yield return null;
            _app = GameApp.Instance;
            for (int i = 0; i < 90; i++) yield return null;
            string queue = SessionState.GetString(QueueKey, "");
            string[] shots = queue.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string shot in shots)
            {
                Debug.Log("Trailer: SHOT start " + shot);
                bool ok = true;
                string err = "";
                IEnumerator run = RunShot(shot);
                while (true)
                {
                    bool more;
                    try { more = run.MoveNext(); }
                    catch (Exception e) { ok = false; err = e.ToString(); break; }
                    if (!more) break;
                    yield return run.Current;
                }
                if (_recording) StopRec();
                _push = false; _hideButtons = false;
                if (_pushRoot != null) _pushRoot.localScale = Vector3.one;
                _pushRoot = null;
                Time.timeScale = 1f;
                Debug.Log("Trailer: SHOT " + (ok ? "done " : "FAILED ") + shot + " " + err);
                for (int i = 0; i < 30; i++) yield return null;
                _app.Router.Show(ScreenId.MainMenu, false);
                for (int i = 0; i < 30; i++) yield return null;
            }
            Debug.Log("Trailer: all shots done");
            EditorApplication.isPlaying = false;
        }

        private void LateUpdate()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            if (_recording) Time.timeScale = 1f;
            HideChrome();
            if (_push)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - _pushT0) / _pushDur);
                float e = t * t * (3f - 2f * t);
                if (_pushCam != null) _pushCam.orthographicSize = _pushBase * (1f - _pushAmount * e);
                if (_pushRoot != null) _pushRoot.localScale = Vector3.one * (1f + _pushScale * e);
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
                for (int i = 0; i < b.Length; i++)
                {
                    CanvasGroup g = b[i].GetComponent<CanvasGroup>();
                    if (g == null) g = b[i].gameObject.AddComponent<CanvasGroup>();
                    g.alpha = 0f;
                }
            }
        }

        /// <summary>Set by the Editor-side TrailerRunner: starts and stops a Unity Recorder movie for one clip.</summary>
        public static Action<string> StartRecordingHook;
        public static Action StopRecordingHook;

        private void StartRec(string name)
        {
            if (StartRecordingHook == null) throw new Exception("no recorder hook");
            StartRecordingHook(name);
            _recording = true;
            Debug.Log("Trailer: recording " + name);
        }

        private void StopRec()
        {
            if (StopRecordingHook != null) StopRecordingHook();
            _recording = false;
            Debug.Log("Trailer: stopped recording");
        }

        private IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        private IEnumerator Seconds(float s)
        {
            if (_recording) { int n = Mathf.RoundToInt(s * 60f); for (int i = 0; i < n; i++) yield return null; }
            else { float t = Time.unscaledTime + s; while (Time.unscaledTime < t) yield return null; }
        }

        private void Still(string name)
        {
            string p = Path.Combine(StillDir, name + ".png");
            ScreenCapture.CaptureScreenshot(p, 1);
            Debug.Log("Trailer: still " + p);
        }

        private void PushBattle(float seconds, float amount)
        {
            _pushCam = null;
            foreach (Camera c in Camera.allCameras) if (c.orthographic && (_pushCam == null || c.depth < _pushCam.depth)) _pushCam = c;
            if (_pushCam == null) return;
            _pushBase = _pushCam.orthographicSize; _pushAmount = amount; _pushT0 = Time.unscaledTime; _pushDur = seconds; _push = true;
        }

        private void PushScreen(RectTransform root, float seconds, float scale)
        {
            _pushRoot = root; _pushScale = scale; _pushCam = null; _pushT0 = Time.unscaledTime; _pushDur = seconds; _push = true;
        }

        private void Squad(string leadId)
        {
            GameSession s = _app.Session;
            long now = TimeUtil.NowUnix();
            List<string> ids = new List<string>();
            if (leadId != null) ids.Add(leadId);
            for (int i = 0; i < Fillers.Length && ids.Count < 5; i++) if (!ids.Contains(Fillers[i])) ids.Add(Fillers[i]);
            List<string> uids = new List<string>();
            for (int i = 0; i < ids.Count; i++)
            {
                HeroDef def = s.Content.GetHero(ids[i]);
                if (def == null) { Debug.LogWarning("Trailer: no hero " + ids[i]); continue; }
                HeroInstance h = s.GrantHeroDirect(def, now);
                if (h != null) { h.Level = Math.Max(h.Level, s.HeroLevelCapOf(h)); uids.Add(h.Uid); }
            }
            PlayerProfile p = s.Profile;
            for (int i = 0; i < p.Team.Length; i++) p.ClearTeamSlot(i);
            for (int i = 0; i < uids.Count && i < p.Team.Length; i++) p.AssignToTeam(i, uids[i]);
        }

        private IEnumerator OpenBattle(string stageId, string lead)
        {
            Squad(lead);
            StageDef stage = _app.Session.Content.GetStage(stageId);
            if (stage == null) throw new Exception("no stage " + stageId);
            _app.Router.Battle.SetStage(stage);
            _app.Router.Show(ScreenId.Battle);
            int guard = 0;
            while (!_app.Router.Battle.RoundUnderway && guard++ < 1200) yield return null;
            if (!_app.Router.Battle.RoundUnderway) throw new Exception("round never started");
        }

        /// <summary>Arms a moment, runs unrecorded at 4x until leadEvents events before it, then records at 1x through the moment and tail seconds after.</summary>
        private IEnumerator Moment(string clip, string stageId, string lead, MomentKind kind, Aspect? aspect, int leadEvents, float tail, bool push)
        {
            yield return OpenBattle(stageId, lead);
            BattleScreen b = _app.Router.Battle;
            if (!b.MomentPresent(kind, aspect)) throw new Exception("MOMENT-ABSENT " + kind + " " + aspect);
            b.ArmMomentCapture(kind, aspect);
            Debug.Log("Trailer: " + clip + " line " + b.DescribeLineForCapture() + " moment event " + b.MomentEventIndex + " of " + b.EventCount);
            float guardT = Time.unscaledTime + 240f;
            while (b.PlayedEventIndex < b.MomentEventIndex - leadEvents && !b.MomentArrived)
            {
                b.SpeedForCapture = 4f;
                if (Time.unscaledTime > guardT) throw new Exception("fast forward timeout");
                yield return null;
            }
            b.SpeedForCapture = 1f;
            _hideButtons = true;
            StartRec(clip);
            if (push) PushBattle(8f, 0.07f);
            yield return Frames(30);
            float g2 = Time.unscaledTime + 120f;
            while (!b.MomentArrived) { if (Time.unscaledTime > g2) throw new Exception("moment never arrived"); yield return null; }
            yield return Seconds(0.5f);
            Still(clip);
            yield return Seconds(tail);
            StopRec();
        }

        private IEnumerator RunShot(string shot)
        {
            const string Mid = "ch1_9", Boss = "ch1_12";
            switch (shot)
            {
                case "01_crit_hook": yield return Moment(shot, Mid, Ember, MomentKind.Crit, null, 3, 1.4f, false); break;
                case "05_battle_wide":
                    yield return OpenBattle(Mid, Ember);
                    _hideButtons = true; StartRec(shot); PushBattle(6f, 0.08f); yield return Seconds(6f); StopRec(); break;
                case "06_skill_ember": yield return Moment(shot, Mid, Ember, MomentKind.Skill, Aspect.Ember, 4, 1.6f, false); break;
                case "07_skill_tide": yield return Moment(shot, Mid, Tide, MomentKind.Skill, Aspect.Tide, 4, 1.6f, false); break;
                case "08_skill_verdant": yield return Moment(shot, Mid, Verdant, MomentKind.Skill, Aspect.Verdant, 4, 1.6f, false); break;
                case "09_skill_gale": yield return Moment(shot, Mid, Gale, MomentKind.Skill, Aspect.Gale, 4, 1.6f, false); break;
                case "10_skill_umbra": yield return Moment(shot, Mid, Umbra, MomentKind.Skill, Aspect.Umbra, 4, 1.6f, false); break;
                case "11_skill_lumen": yield return Moment(shot, Mid, Lumen, MomentKind.Skill, Aspect.Lumen, 4, 1.6f, false); break;
                case "12_boss_intro":
                    yield return OpenBattle(Boss, Ember);
                    _hideButtons = true; StartRec(shot); PushBattle(6f, 0.08f); yield return Seconds(6f); StopRec(); break;
                case "13_boss_hit": yield return Moment(shot, Boss, Ember, MomentKind.Skill, null, 4, 1.6f, false); break;
                case "14_boss_down": yield return Moment(shot, Boss, Ember, MomentKind.Death, Aspect.Umbra, 4, 2.4f, false); break;
                case "02_summon_idle":
                    _app.Router.Show(ScreenId.Summon);
                    yield return Frames(60);
                    _hideButtons = true; StartRec(shot); PushScreen(_app.Router.Summon.Root, 5f, 0.05f); yield return Seconds(5f); StopRec(); break;
                case "03_summon_t5_burst":
                    _app.Router.Show(ScreenId.Summon);
                    yield return Frames(60);
                    _hideButtons = true; StartRec(shot);
                    _app.Router.Summon.DebugPreview(new[] { 5 });
                    yield return Seconds(7f); Still(shot); StopRec(); break;
                case "04_summon_t5_hero":
                    _app.Router.Show(ScreenId.Summon);
                    yield return Frames(60);
                    _app.Router.Summon.DebugPreview(new[] { 5 });
                    yield return Seconds(4f);
                    _hideButtons = true; StartRec(shot); PushScreen(_app.Router.Summon.Root, 5f, 0.04f); yield return Seconds(6f); Still(shot); StopRec(); break;
                case "18_lineup":
                    Squad(Ember); _app.Router.Show(ScreenId.Formation);
                    yield return Frames(60); StartRec(shot); PushScreen(_app.Router.Formation.Root, 5f, 0.04f); yield return Seconds(5f); StopRec(); break;
                case "16_hero_idle_a":
                    Squad(Ember); _app.Router.Show(ScreenId.HeroDetail);
                    yield return Frames(60); StartRec(shot); yield return Seconds(5f); StopRec(); break;
                default: throw new Exception("unknown shot " + shot);
            }
        }
    }
}
#endif
