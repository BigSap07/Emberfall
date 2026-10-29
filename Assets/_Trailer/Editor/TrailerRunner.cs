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
    /// Menu: Emberfall/Trailer/Record default shots, or call TrailerRunner.Record("3.1;4.1") with storyboard shot ids.
    /// The queue is a ';' list of shot ids kept in SessionState.
    /// </summary>
    [InitializeOnLoad]
    public static class TrailerRunner
    {
        public const string QueueKey = "Trailer.Queue";
        public const string ActiveKey = "Trailer.Active";
        public const string ScenePath = "Assets/_Trailer/TrailerCapture.unity";
        public const string ClipDir = @"D:\Emberfall\Trailer\assets\clips_v2";
        public const string StillDir = @"D:\Emberfall\Trailer\assets\stills";

        static TrailerRunner()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            TrailerController.StartRecordingHook = StartRec;
            TrailerController.StopRecordingHook = StopRec;
            EditorApplication.update += PollQueueFile;
        }

        // Drive the open editor without a bridge: write a ';' list of shot ids to this file and the run starts.
        public const string QueueFile = @"D:\Emberfall\Trailer\queue.txt";

        private static bool _refreshed;

        private static void PollQueueFile()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!File.Exists(QueueFile) || new FileInfo(QueueFile).Length == 0) { _refreshed = false; return; }
            if (!_refreshed)
            {
                // Unity only notices script edits when its window regains focus, and a capture keeps it focused.
                _refreshed = true;
                AssetDatabase.Refresh();
                return;
            }
            if (EditorApplication.isPlaying)
            {
                // A manual Play session with no trailer run active would block the queue for good.
                if (!SessionState.GetBool(ActiveKey, false) && new FileInfo(QueueFile).Length > 0) EditorApplication.isPlaying = false;
                return;
            }
            string queue;
            try { queue = File.ReadAllText(QueueFile).Trim(); if (queue.Length > 0) File.WriteAllText(QueueFile, ""); }
            catch { return; }
            if (queue.Length > 0) Record(queue);
        }

        private static RecorderController _rec;

        // The Recorder's MP4 encoder fell behind after about 2 s and stalled every later frame for a second (2 fps).
        // So a clip is written as a JPEG image sequence and encoded with ffmpeg once the shot stops.
        public const string SeqDir = @"D:\Emberfall\Trailer\assets\clips_v2\_seq";
        private const string Ffmpeg = @"C:\Users\Verhaegen\AppData\Local\Microsoft\WinGet\Links\ffmpeg.exe";
        private static string _recName;

        private static void StartRec(string name)
        {
            _recName = name;
            string dir = Path.Combine(SeqDir, name);
            Directory.CreateDirectory(dir);
            RecorderControllerSettings cs = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            ImageRecorderSettings m = ScriptableObject.CreateInstance<ImageRecorderSettings>();
            m.name = name; m.Enabled = true;
            m.OutputFormat = ImageRecorderSettings.ImageRecorderOutputFormat.JPEG;
            m.JpegQuality = 95;
            m.CaptureAlpha = false;
            m.imageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            m.OutputFile = dir + "\\f_" + DefaultWildcard.Frame;   // not Path.Combine: the wildcard has '<' and '>'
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
            if (_recName == null) return;
            string dir = Path.Combine(SeqDir, _recName);
            // Let the writer finish: wait until the file count stops changing.
            int last = -1, same = 0;
            for (int i = 0; i < 60 && same < 3; i++)
            {
                int n = Directory.GetFiles(dir, "f_*.jpg").Length;
                same = n == last ? same + 1 : 0; last = n;
                System.Threading.Thread.Sleep(300);
            }
            string[] files = Directory.GetFiles(dir, "f_*.jpg");
            System.Array.Sort(files);
            if (files.Length == 0) { Debug.LogError("Trailer: no frames written for " + _recName); return; }
            string first = Path.GetFileNameWithoutExtension(files[0]).Substring(2);
            string pattern = "f_%0" + first.Length + "d.jpg";
            string outFile = Path.Combine(ClipDir, _recName + ".mp4");
            var psi = new System.Diagnostics.ProcessStartInfo(Ffmpeg,
                "-y -v error -framerate 60 -start_number " + int.Parse(first) + " -i \"" + Path.Combine(dir, pattern) + "\" -an -c:v libx264 -preset medium -crf 14 -pix_fmt yuv420p \"" + outFile + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) Debug.LogError("Trailer: ffmpeg failed for " + _recName + ": " + err);
            }
            Debug.Log("Trailer: encoded " + files.Length + " frames to " + outFile);
            _recName = null;
        }

        [MenuItem("Emberfall/Trailer/Record default shots")]
        public static void RecordDefault()
        {
            Record("3.1;4.1");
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
