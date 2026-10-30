#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Emberfall.Battle;
using Emberfall.Game;
using Emberfall.Game.Telemetry;
using Emberfall.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Session;
using Emberfall.Core.Progression;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// Entry point for the v3 trailer render (Tools-free: launched by D:\Emberfall\Trailer\render-v3.ps1 with
    /// -executeMethod Emberfall.EditorTools.TrailerV3Runner.Run). PlayModeScreenshot dispatches only to the old
    /// CinematicDirector, so this is a standalone driver with its own update pump. Every safety the other capture
    /// tools have is kept: the scratch identity (EditorScratchIdentity), the forced offline switch
    /// (EditorCaptureGuard.EnterPlayMode, the one door to Play mode) and a Verify before any profile is written.
    ///
    /// Phases, kept in SessionState so they survive the domain reload on entering Play mode:
    ///   start    edit mode, waits out the editor's start-up, then swaps the identity and enters Play mode.
    ///   playing  play mode, builds the profile and the director, runs it until Done.
    ///   leaving  edit mode again, hands the identity back, checks ProjectSettings.asset, exits the editor.
    /// </summary>
    [InitializeOnLoad]
    public static class TrailerV3Runner
    {
        private const string PhaseKey = "TrailerV3.Phase";
        private const string IdleKey = "TrailerV3.Idle";
        private const string ExitInKey = "TrailerV3.ExitIn";
        private const string OrigCompanyKey = "TrailerV3.OrigCompany";
        private const string ScratchProduct = "Emberfall Scratch Trailer V3";
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const int StartAfterTicks = 60;
        private const int PlayStartFrame = 30;
        private const int GiveUpFrames = 4000;
        private const int ExitTicks = 120;

        // Play-domain state (rebuilt after the reload, so it is plain statics).
        private static TrailerV3Director _director;
        private static int _frame;
        private static int _doneAt;
        private static bool _verified;
        private static bool _leaveRequested;
        private static bool _failed;

        static TrailerV3Runner()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        /// <summary>The -executeMethod target. Only arms the run; Tick does the work once the editor is idle.</summary>
        public static void Run()
        {
            SessionState.SetString(OrigCompanyKey, PlayerSettings.companyName);
            SessionState.SetString(PhaseKey, "start");
            SessionState.SetInt(IdleKey, 0);
            SessionState.SetInt(ExitInKey, 0);
            Debug.Log("TrailerV3: armed, product " + ScratchProduct);
        }

        private static string Phase { get { return SessionState.GetString(PhaseKey, ""); } }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode && Phase == "leaving")
                EditorScratchIdentity.LeaveWhenIdle();
        }

        private static void Tick()
        {
            string phase = Phase;
            if (phase.Length == 0) return;
            if (phase == "start") TickStart();
            else if (phase == "playing") TickPlaying();
            else if (phase == "leaving") TickLeaving();
        }

        // ------------------------------------------------------------------ start (edit mode)

        private static void TickStart()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            int idle = SessionState.GetInt(IdleKey, 0) + 1;
            SessionState.SetInt(IdleKey, idle);
            if (idle < StartAfterTicks) return;

            Juice.ForceForCapture(null);
            Feel.ForceForCapture(null);
            Time.captureFramerate = 0;

            if (!EditorScratchIdentity.Enter(ScratchProduct))
            {
                Debug.LogError("TrailerV3: could not switch to the scratch identity. Refusing to enter Play mode on the real one.");
                SessionState.SetString(PhaseKey, "");
                EditorApplication.Exit(2);
                return;
            }
            // A fresh scratch profile every run, and the first run card suppressed (as for every other capture).
            EditorPrefs.SetBool(GameApp.SuppressFirstRunKey, true);
            string telemetry = Path.Combine(Application.persistentDataPath, TelemetryService.FileName);
            if (File.Exists(telemetry)) File.Delete(telemetry);
            SessionState.SetBool(TelemetryService.PromptInEditorKey, false);

            if (!GameViewSize.Apply(1920, 1080))
                Debug.LogWarning("TrailerV3: could not pin the Game view to 1920x1080; the frames will be whatever size it is.");
            EditorSceneManager.OpenScene(ScenePath);

            SessionState.SetString(PhaseKey, "playing");
            Debug.Log("TrailerV3: play entry requested");
            EditorCaptureGuard.EnterPlayMode();
        }

        // ------------------------------------------------------------------ playing

        private static void TickPlaying()
        {
            if (!EditorApplication.isPlaying) return;
            _frame++;
            if (_frame % 600 == 1) Debug.Log("TrailerV3: play heartbeat, frame " + _frame);
            RepaintGameView();

            GameApp app = GameApp.Instance;
            if (app == null || app.Session == null)
            {
                if (_frame > GiveUpFrames) Fail("GameApp never came up");
                return;
            }
            if (!_verified)
            {
                _verified = true;
                bool ok = EditorCaptureGuard.Verify("TrailerV3", true);
                FeatureGates.CaptureBypass = true;
                if (!ok) { Fail("EditorCaptureGuard.Verify failed"); return; }
            }
            if (_frame < PlayStartFrame) return;

            if (_director == null)
            {
                if (!EditorScratchIdentity.IsScratch) { Fail("not on the scratch identity"); return; }
                PlayerProfile fresh = GameSession.CreateNewProfile(app.Session.Content, TimeUtil.NowUnix());
                Onboarding.MarkComplete(fresh);
                SaveService.Save(fresh);
                app.AdoptSaveFromDisk();
                FieldLine(app.Session, TrailerV3Director.Squad);
                _director = new TrailerV3Director(app, 8801);
                _director.Prepare();
                app.StartCoroutine(_director.Run());
                Debug.Log("TrailerV3: started, seed 8801");
                return;
            }

            PlayModeScreenshot.KeepGameViewFresh(_frame);
            if (!_director.Done) return;
            if (_doneAt == 0)
            {
                _doneAt = _frame;
                Debug.Log("TrailerV3: done, " + _director.Written + " frames written to " + _director.OutDir
                          + (string.IsNullOrEmpty(_director.Error) ? "" : ", ERROR " + _director.Error));
                if (!string.IsNullOrEmpty(_director.Error)) _failed = true;
                // Not a PNG for capture-batch: a one line marker file the launcher reads.
                string marker = Path.Combine(_director.OutDir, "..", "render-done.txt");
                try
                {
                    File.WriteAllText(marker, (_failed ? "ERROR " + _director.Error : "OK") + " " + _director.Written + "\n");
                }
                catch (Exception e) { Debug.LogWarning("TrailerV3: could not write the marker: " + e.Message); }
            }
            if (_frame > _doneAt + 30 && !_leaveRequested)
            {
                _leaveRequested = true;
                SessionState.SetString(PhaseKey, "leaving");
                EditorApplication.isPlaying = false;
            }
        }

        private static void Fail(string why)
        {
            Debug.LogError("TrailerV3: " + why + ". Stopping.");
            _failed = true;
            if (_leaveRequested) return;
            _leaveRequested = true;
            SessionState.SetString(PhaseKey, "leaving");
            EditorApplication.isPlaying = false;
        }

        // ------------------------------------------------------------------ leaving (edit mode)

        private static void TickLeaving()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int exitIn = SessionState.GetInt(ExitInKey, 0);
            if (exitIn > 0)
            {
                SessionState.SetInt(ExitInKey, exitIn - 1);
                if (exitIn == 1)
                {
                    string orig = SessionState.GetString(OrigCompanyKey, PlayerSettings.companyName);
                    if (PlayerSettings.companyName != orig)
                        Debug.LogWarning("TrailerV3: the company name is '" + PlayerSettings.companyName + "' at exit, expected '" + orig + "'.");
                    SessionState.SetString(PhaseKey, "");
                    Debug.Log("TrailerV3: exiting the editor");
                    EditorApplication.Exit(0);
                }
                return;
            }
            // Wait for EditorScratchIdentity to hand the real identity back, then give it a few seconds to settle.
            if (EditorScratchIdentity.IsScratch) return;
            SessionState.SetInt(ExitInKey, ExitTicks);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Same as PlayModeScreenshot.ForceGameViewRepaint (private there): the Game view pane has to be
        /// asked to repaint or a headless-ish editor never hands ScreenCapture a fresh frame.</summary>
        private static void RepaintGameView()
        {
            Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameViewType == null) return;
            EditorWindow window = EditorWindow.GetWindow(gameViewType, false, null, false);
            if (window == null) return;
            window.Focus();
            window.Repaint();
        }

        /// <summary>Grants the named heroes through GameSession.GrantHeroDirect and deploys them as the line, in order
        /// (the same as PlayModeScreenshot.FieldLine, which is private). Scratch identity only.</summary>
        private static void FieldLine(GameSession session, string[] ids)
        {
            PlayerProfile profile = session.Profile;
            long now = TimeUtil.NowUnix();
            List<string> uids = new List<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                HeroDef def = session.Content.GetHero(ids[i]);
                if (def == null) { Debug.LogWarning("TrailerV3: no hero '" + ids[i] + "' to field, skipping it."); continue; }
                HeroInstance hero = session.GrantHeroDirect(def, now);
                if (hero != null) uids.Add(hero.Uid);
            }
            if (uids.Count == 0) return;
            for (int i = 0; i < profile.Team.Length; i++) profile.ClearTeamSlot(i);
            for (int i = 0; i < uids.Count && i < profile.Team.Length; i++) profile.AssignToTeam(i, uids[i]);
        }
    }
}
#endif
