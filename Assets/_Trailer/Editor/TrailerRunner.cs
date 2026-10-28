#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using Emberfall.EditorTools;

namespace Emberfall.Trailer
{
    /// <summary>
    /// Trailer-only entry point. Lives under an Editor folder (not an asmdef, because an asmdef
    /// cannot reference Assembly-CSharp where GameApp lives), so it can never reach a player build.
    /// Menu: Emberfall/Trailer/Record default shots, or call TrailerRunner.Record("12_boss_intro;14_boss_down").
    /// The queue is a ';' list of shot ids kept in SessionState.
    /// </summary>
    [InitializeOnLoad]
    public static class TrailerRunner
    {
        public const string QueueKey = "Trailer.Queue";
        public const string ActiveKey = "Trailer.Active";
        public const string ScenePath = "Assets/_Trailer/TrailerCapture.unity";
        public const string ClipDir = @"D:\Emberfall\Trailer\assets\clips";
        public const string StillDir = @"D:\Emberfall\Trailer\assets\stills";

        static TrailerRunner()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            TrailerController.StartRecordingHook = StartRec;
            TrailerController.StopRecordingHook = StopRec;
        }

        private static RecorderController _rec;

        private static void StartRec(string name)
        {
            RecorderControllerSettings cs = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            MovieRecorderSettings m = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            m.name = name; m.Enabled = true;
            m.OutputFormat = MovieRecorderSettings.VideoRecorderOutputFormat.MP4;
            m.VideoBitRateMode = VideoBitrateMode.High;
            m.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            m.AudioInputSettings.PreserveAudio = false;
            m.OutputFile = Path.Combine(ClipDir, "shot_" + name);
            cs.AddRecorderSettings(m);
            cs.SetRecordModeToManual();
            cs.FrameRate = 60f;
            cs.CapFrameRate = true;
            _rec = new RecorderController(cs);
            _rec.PrepareRecording();
            _rec.StartRecording();
        }

        private static void StopRec()
        {
            if (_rec != null) _rec.StopRecording();
        }

        [MenuItem("Emberfall/Trailer/Record default shots")]
        public static void RecordDefault()
        {
            Record("01_crit_hook;02_summon_idle;03_summon_t5_burst;04_summon_t5_hero;12_boss_intro;13_boss_hit;14_boss_down;05_battle_wide;06_skill_ember;07_skill_tide;08_skill_verdant;09_skill_gale;10_skill_umbra;11_skill_lumen;18_lineup;16_hero_idle_a");
        }

        public static void Record(string queue)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Trailer: already playing"); return; }
            Directory.CreateDirectory(ClipDir);
            Directory.CreateDirectory(StillDir);
            if (!EditorScratchIdentity.Enter("Emberfall Scratch Trailer"))
            {
                Debug.LogError("Trailer: could not enter the scratch identity, not recording.");
                return;
            }
            GameViewSize.Apply(1920, 1080);
            EnsureScene();
            SessionState.SetString(QueueKey, queue);
            SessionState.SetBool(ActiveKey, true);
            EditorCaptureGuard.EnterPlayMode();
        }

        private static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                GameObject go = new GameObject("TrailerController");
                go.AddComponent<TrailerController>();
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ActiveKey, false))
            {
                SessionState.SetBool(ActiveKey, false);
                EditorScratchIdentity.LeaveWhenIdle();
                Debug.Log("Trailer: run finished, back in edit mode.");
            }
        }
    }
}
#endif
