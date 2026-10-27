using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R78 APK HARDEN: the Android playtest APK's texture cap, safe area, back button and on-device log. Each is a pure rule
    /// in Core run here with its switch on and off; the wiring is read out of the source.
    /// </summary>
    internal static partial class Program
    {
        private static string R78Root(string contentDir)
        {
            return Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
        }

        private static string R78Read(string root, string relative)
        {
            string path = Path.Combine(root, relative);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }

        private static void CheckR78ApkTexture(string contentDir)
        {
            Line("");
            Line("R78 APK TEXTURE CAP - the Android playtest build packs textures at most " + ApkTexturePolicy.MaxTextureSize +
                 " on the long side through Unity's import override for the length of the build, put back afterwards; -FullResTextures is the R77 build");
            string root = R78Root(contentDir);

            Check(ApkTexturePolicy.OverrideFor(false) == ApkTexturePolicy.MaxTextureSize && ApkTexturePolicy.MaxTextureSize == 2048,
                  "SWITCH: the playtest build caps at 2048");
            Check(ApkTexturePolicy.OverrideFor(true) == 0, "ROLLBACK: -FullResTextures asks for no override (0), so the build never touches it: the R77 APK");
            int pw, ph;
            ApkTexturePolicy.PackedSize(3024, 3168, 0, out pw, out ph);
            bool offSame = pw == 3024 && ph == 3168;
            ApkTexturePolicy.PackedSize(3024, 3168, 2048, out pw, out ph);
            bool onSheet = pw == 1955 && ph == 2048;
            ApkTexturePolicy.PackedSize(1920, 1080, 2048, out pw, out ph);
            bool onBackground = pw == 1920 && ph == 1080;
            Check(offSame && onSheet && onBackground, "SIZE: a 3024x3168 sheet packs at 1955x2048 with the cap and at its own size without; a 1920x1080 background is untouched");
            Check(ApkTexturePolicy.PreviewRequested("1") && ApkTexturePolicy.PreviewRequested(" 1 ") && !ApkTexturePolicy.PreviewRequested(null)
                  && !ApkTexturePolicy.PreviewRequested("0") && !ApkTexturePolicy.PreviewRequested(""),
                  "PREVIEW: only " + ApkTexturePolicy.PreviewVariable + "=1 applies the cap to a capture session");

            // What the cap reaches: every PNG the game can load (Resources) larger than the cap is a battle sheet.
            string resources = Path.Combine(root, "Assets/Resources");
            int sheets = 0, shrunk = 0, frameLow = int.MaxValue;
            string otherShrunk = "";
            if (Directory.Exists(resources))
            {
                foreach (string png in Directory.GetFiles(resources, "*.png", SearchOption.AllDirectories))
                {
                    int w = PngDimR76(png, 16), h = PngDimR76(png, 20);
                    string rel = png.Substring(resources.Length + 1).Replace('\\', '/');
                    bool unit = rel.StartsWith("Sprites/Units/", StringComparison.Ordinal);
                    if (!ApkTexturePolicy.Shrinks(w, h, ApkTexturePolicy.MaxTextureSize)) continue;
                    if (!unit) { otherShrunk += rel + " "; continue; }
                    shrunk++;
                    string sidecar = Path.ChangeExtension(png, ".json");
                    if (!File.Exists(sidecar)) continue;
                    sheets++;
                    string json = File.ReadAllText(sidecar);
                    System.Text.RegularExpressions.Match fh = System.Text.RegularExpressions.Regex.Match(json, "\"frameHeight\"\\s*:\\s*(\\d+)");
                    if (!fh.Success) continue;
                    double scale = (double)ApkTexturePolicy.MaxTextureSize / Math.Max(w, h);
                    int packedFrame = (int)Math.Floor(int.Parse(fh.Groups[1].Value) * scale);
                    if (packedFrame < frameLow) frameLow = packedFrame;
                }
            }
            Check(shrunk > 0 && otherShrunk.Length == 0, "REACH: the cap shrinks " + shrunk + " battle sheet(s) under Resources/Sprites/Units and no other texture the game loads" +
                  (otherShrunk.Length > 0 ? " (also: " + otherShrunk.Trim() + ")" : ""));
            // A unit is drawn 250 to 280 px tall on a 1080 px high screen; a capped frame within 20% of that keeps the look
            // (the R78 before and after battle captures are the eye check).
            Check(sheets > 0 && frameLow >= 220, "LOOK: the smallest capped frame is " + (frameLow == int.MaxValue ? 0 : frameLow) +
                  " px tall across " + sheets + " sheet(s), within 20% of what a unit is drawn at on a 1080 px high screen (250 to 280 px)");

            // The wiring, read: the player slices in UV space, the build applies and restores, the script passes the switch.
            string animator = R78Read(root, "Assets/Scripts/Battle/SpriteAnimator.cs");
            Check(animator.Contains("new Vector2(1f / _current.Columns, 1f / _current.Rows)"), "UV: SpriteAnimator.ApplyFrame slices cells in UV space, so a capped sheet draws the same cells");
            string build = R78Read(root, "Assets/Editor/EmberfallBuild.cs");
            int apply = build.IndexOf("ApkTextureCap.Apply(textureCap)", StringComparison.Ordinal);
            int finallyAt = apply < 0 ? -1 : build.IndexOf("finally", apply, StringComparison.Ordinal);
            int restore = finallyAt < 0 ? -1 : build.IndexOf("if (capApplied) ApkTextureCap.Restore(previousCap);", finallyAt, StringComparison.Ordinal);
            Check(apply > 0 && restore > finallyAt && build.Contains("ApkTexturePolicy.OverrideFor(fullRes)"),
                  "BUILD: BuildAndroidPlaytest applies the cap through ApkTexturePolicy and puts it back in its finally");
            string cap = R78Read(root, "Assets/Editor/ApkTextureCap.cs");
            Check(cap.Contains("EditorUserBuildSettings.overrideMaxTextureSize") && !cap.Contains("TextureImporter") && !cap.Contains("SaveAndReimport"),
                  "BUILD: the cap is Unity's Library-held import override; no importer is edited and no .meta is written");
            string script = R78Read(root, "Tools/build-android.ps1");
            Check(script.Contains("[switch]$FullResTextures") && script.Contains("\"-emberfallFullResTextures\"") &&
                  ApkTexturePolicy.FullResArgument == "-emberfallFullResTextures", "SCRIPT: build-android.ps1 -FullResTextures passes the rollback argument");
        }

        private static void CheckR78SafeArea(string contentDir)
        {
            Line("");
            Line("R78 SAFE AREA - the HUD frame, Hub, Battle and the popups keep inside Screen.safeArea on a landscape notched phone; EMBERFALL_SAFEAREA_OFF draws edge to edge");
            string root = R78Root(contentDir);
            bool saved = SafeAreaSwitch.Enabled;
            try
            {
                Check(SafeAreaSwitch.ShippedDefault, "SWITCH: the safe area is on by default");
                int nx, ny, nw, nh;
                SafeAreaPolicy.Notch(2400, 1080, out nx, out ny, out nw, out nh);
                Check(nx == 132 && ny == 63 && nw == 2136 && nh == 1017,
                      "NOTCH: the simulated 2400x1080 phone keeps 132 px off each short edge and 63 px off the bottom (2136x1017 at 132,63)");
                float rx, ry, rw, rh;
                SafeAreaPolicy.Resolve(true, 2400, 1080, nx, ny, nw, nh, out rx, out ry, out rw, out rh);
                Check(rx == 132f && ry == 63f && rw == 2136f && rh == 1017f, "ON: the game lays out in the reported safe area");
                SafeAreaPolicy.Resolve(true, 2400, 1080, -50, 0, 3000, 1200, out rx, out ry, out rw, out rh);
                bool clamped = rx == 0f && ry == 0f && rw == 2400f && rh == 1080f;
                SafeAreaPolicy.Resolve(true, 2400, 1080, 500, 0, 0, 1080, out rx, out ry, out rw, out rh);
                bool degenerate = rx == 0f && ry == 0f && rw == 2400f && rh == 1080f;
                Check(clamped && degenerate, "ON: a safe area larger than the screen is clamped to it, an empty one falls back to the whole screen");
                SafeAreaSwitch.Enabled = false;
                SafeAreaPolicy.Resolve(SafeAreaSwitch.Enabled, 2400, 1080, nx, ny, nw, nh, out rx, out ry, out rw, out rh);
                Check(rx == 0f && ry == 0f && rw == 2400f && rh == 1080f, "ROLLBACK: with the switch off the game lays out over the whole screen, whatever the device reports");
                Check(SafeAreaPolicy.NotchRequested("1") && !SafeAreaPolicy.NotchRequested(null) && !SafeAreaPolicy.NotchRequested("0"),
                      "CAPTURE: only " + SafeAreaPolicy.NotchVariable + "=1 makes an editor capture pretend to be a notched phone");
            }
            finally
            {
                SafeAreaSwitch.Enabled = saved;
            }

            string rect = R78Read(root, "Assets/Scripts/UI/Hud/SafeAreaRect.cs");
            int current = rect.IndexOf("public static Rect Current", StringComparison.Ordinal);
            int resolve = current < 0 ? -1 : rect.IndexOf("SafeAreaPolicy.Resolve(SafeAreaSwitch.Enabled", current, StringComparison.Ordinal);
            int notch = rect.IndexOf("Environment.GetEnvironmentVariable(SafeAreaPolicy.NotchVariable)", StringComparison.Ordinal);
            int editorOnly = rect.IndexOf("#if UNITY_EDITOR", StringComparison.Ordinal);
            Check(resolve > current && notch > editorOnly && editorOnly > 0,
                  "WIRING: SafeAreaRect.Current passes every rect through SafeAreaPolicy.Resolve, and the notch variable is read in the editor only");
            string hub = R78Read(root, "Assets/Scripts/UI/Screens/MainMenuScreen.cs");
            string battle = R78Read(root, "Assets/Scripts/UI/Screens/BattleScreen.cs");
            string claim = R78Read(root, "Assets/Scripts/UI/Hud/IdleClaimPopup.cs");
            string app = R78Read(root, "Assets/Scripts/Game/GameApp.cs");
            Check(hub.Contains("SafeAreaRect.Attach(_hud)") && battle.Contains("SafeAreaRect.Attach(safe)") && battle.Contains("SafeAreaRect.Current")
                  && claim.Contains("SafeAreaRect.Attach(safe)") && app.Contains("SafeAreaRect.Attach(HudFrame)"),
                  "WIRING: the HUD frame, the Hub, the Battle screen (its frame and its formation) and the idle claim popup read the safe area");
        }

        private static void CheckR78Back(string contentDir)
        {
            Line("");
            Line("R78 ANDROID BACK - back closes the top layer, then steps one screen up, never leaves a fight and never quits; the bare Hub minimizes asking nothing; EMBERFALL_BACKBUTTON_OFF is the R77 bare Hub (nothing)");
            string root = R78Root(contentDir);
            bool saved = BackButtonSwitch.Enabled;
            try
            {
                Check(BackButtonSwitch.ShippedDefault, "SWITCH: the Hub minimize is on by default");
                bool on = BackButtonSwitch.Enabled = true;
                // Decide(switchOn, inputOwned, layerClosed, hasScreen, onHub, screenStepped, inBattle)
                Check(BackRules.Decide(on, true, true, true, true, true, true) == BackAction.Swallow,
                      "ORDER: a forced first session step or the play stats question eats the press before anything else");
                Check(BackRules.Decide(on, false, true, true, true, false, false) == BackAction.CloseLayer
                      && BackRules.Decide(on, false, true, true, false, false, true) == BackAction.CloseLayer,
                      "ORDER: an open modal closes first, on the Hub and in a fight alike");
                Check(BackRules.Decide(on, false, false, true, false, true, false) == BackAction.ScreenStep,
                      "ORDER: then a screen's own step back (a wave result, a campaign replay)");
                Check(BackRules.Decide(on, false, false, true, false, false, false) == BackAction.ScreenBack,
                      "ORDER: then one screen up the history from a sub screen, never out of the app");
                Check(BackRules.Decide(on, false, false, true, false, false, true) == BackAction.Nothing,
                      "BATTLE: back never leaves a fight");
                Check(BackRules.Decide(on, false, false, true, true, false, false) == BackAction.Minimize
                      && BackRules.Consumed(BackAction.Minimize),
                      "HUB: on the bare Hub back sends the app to the background and asks nothing");
                Check(BackRules.Decide(on, false, false, false, false, false, false) == BackAction.Nothing,
                      "BOOT: with no screen up back does nothing");
                BackButtonSwitch.Enabled = false;
                Check(BackRules.Decide(BackButtonSwitch.Enabled, false, false, true, true, false, false) == BackAction.Nothing
                      && !BackRules.Consumed(BackAction.Nothing)
                      && BackRules.Decide(BackButtonSwitch.Enabled, false, false, true, false, false, false) == BackAction.ScreenBack,
                      "ROLLBACK: with the switch off the bare Hub does nothing (the R77 answer) and every other press is the same");
            }
            finally
            {
                BackButtonSwitch.Enabled = saved;
            }
            Check(!Enum.IsDefined(typeof(BackAction), "Quit") && !Enum.IsDefined(typeof(BackAction), "Exit"),
                  "NEVER QUITS: BackAction has no quit answer");

            string app = R78Read(root, "Assets/Scripts/Game/GameApp.cs");
            int handle = app.IndexOf("public bool HandleBack()", StringComparison.Ordinal);
            int decide = handle < 0 ? -1 : app.IndexOf("BackRules.Decide(BackButtonSwitch.Enabled", handle, StringComparison.Ordinal);
            int minimize = app.IndexOf("private static void MinimizeApp()", StringComparison.Ordinal);
            string body = minimize < 0 ? "" : app.Substring(minimize, Math.Min(900, app.Length - minimize));
            Check(decide > handle && app.Contains("return BackRules.Consumed(action);") && app.Contains("case BackAction.Minimize:")
                  && body.Contains("\"moveTaskToBack\", true") && body.Contains("#if UNITY_ANDROID && !UNITY_EDITOR")
                  && !app.Contains("Application.Quit("),
                  "WIRING: GameApp.HandleBack acts on BackRules.Decide; the Hub minimize is Android moveTaskToBack, inert in the editor; nothing in GameApp quits");
        }

        private static void CheckR78DeviceLog(string contentDir)
        {
            Line("");
            Line("R78 DEVICE LOG - the last " + DeviceLogRules.MaxLines + " lines, unhandled exceptions and the build id in " + DeviceLogRules.FileName +
                 " under Application.persistentDataPath, never a secret or the save; Settings shows the path; EMBERFALL_DEVICELOG_OFF is no file, no hook, no card");
            string root = R78Root(contentDir);
            Check(DeviceLogSwitch.ShippedDefault && DeviceLogRules.MaxLines == 500, "SWITCH: the device log is on by default and keeps 500 lines");

            DeviceLogBuffer buffer = new DeviceLogBuffer(DeviceLogRules.MaxLines);
            for (int i = 0; i < 1200; i++) buffer.Add("line " + i);
            string header = DeviceLogRules.Header("BUILD 0.3.0 (abc1234)", "Android", "2026-10-27 11:00:00");
            string[] file = buffer.Render(header).TrimEnd('\n').Split('\n');
            Check(buffer.Count == 500 && file.Length == 501 && file[1] == "line 700" && file[500] == "line 1199",
                  "ROLLING: 1200 lines keep the newest 500, oldest first, under the header");
            Check(file[0].StartsWith(DeviceLogRules.HeaderPrefix, StringComparison.Ordinal) && file[0].Contains("BUILD 0.3.0 (abc1234)"),
                  "BUILD ID: the file starts with the build id (BuildStamp.Label)");
            System.Collections.Generic.List<string> carried = DeviceLogRules.Carried(file);
            Check(carried.Count == 500 && carried[0] == "line 700", "CARRIED: the next start keeps the previous session's lines without its header, so a crash's last lines survive");

            System.Collections.Generic.List<string> crash = DeviceLogRules.Lines("11:00:00", "Unhandled", "NullReferenceException: Object reference not set",
                "Emberfall.UI.BattleScreen.Handle (Emberfall.Core.Combat.BattleEvent e)\nEmberfall.UI.BattleScreen+<Play>d__12.MoveNext ()\n" +
                "a\nb\nc\nd\ne\nf\ng\nh\ni\nj\nk\nl\nm");
            Check(crash.Count == 1 + DeviceLogRules.MaxStackLines && crash[0] == "11:00:00 X! NullReferenceException: Object reference not set"
                  && crash[1] == "    Emberfall.UI.BattleScreen.Handle (Emberfall.Core.Combat.BattleEvent e)",
                  "EXCEPTION: an unhandled exception keeps its message and " + DeviceLogRules.MaxStackLines + " stack lines, the type names readable");
            System.Collections.Generic.List<string> plain = DeviceLogRules.Lines("11:00:01", "Log", "Saved.", "UnityEngine.Debug:Log (object)");
            Check(plain.Count == 1 && plain[0] == "11:00:01 I Saved.", "PLAIN: an ordinary line is one line, no stack");

            string jwt = "eyJhbGciOiJIUzI1NiJ9.eyJyb2xlIjoiYW5vbiIsImlhdCI6MTcwMDAwMDAwMH0.Zm9vYmFyYmF6cXV4MTIzNDU2Nzg5MGFiY2RlZg";
            bool bearer = DeviceLogRules.Clean("Request header Authorization: Bearer abc") == DeviceLogRules.Withheld;
            bool key = DeviceLogRules.Clean("loaded config apikey=sk_live_123") == DeviceLogRules.Withheld;
            string token = DeviceLogRules.Clean("session " + jwt + " ok");
            string url = DeviceLogRules.Clean("POST https://abcd.supabase.co/rest/v1/rpc/submit?sig=0a1b2c3d failed");
            string mail = DeviceLogRules.Clean("signed in as someone@example.com");
            bool save = DeviceLogRules.Clean("{\"saveVersion\":7,\"gold\":1200,\"heroes\":[]}") == DeviceLogRules.Withheld;
            string path = DeviceLogRules.Clean("Loading Assets/Resources/Content/heroes.json");
            Check(bearer && key && save, "SECRETS: a line naming a credential (Authorization, Bearer, apikey) or carrying save JSON is withheld whole");
            Check(!token.Contains("eyJyb2xl") && !token.Contains("Zm9vYmFy") && token.Contains("[redacted]") && url == "POST https://abcd.supabase.co/[path withheld] failed"
                  && mail == "signed in as [email]" && path == "Loading Assets/Resources/Content/heroes.json",
                  "REDACTED: a token (a JWT's payload and signature) becomes [redacted], a URL keeps only its host, an email becomes [email]; a plain path stays readable");
            string longLine = DeviceLogRules.Clean(new string('x', 1000) + "\u0001");
            Check(longLine.Length == DeviceLogRules.MaxLineLength + " [cut]".Length && longLine.EndsWith(" [cut]", StringComparison.Ordinal),
                  "CUT: a line is cut at " + DeviceLogRules.MaxLineLength + " characters with a marker");

            string service = R78Read(root, "Assets/Scripts/Game/DeviceLogService.cs");
            string app = R78Read(root, "Assets/Scripts/Game/GameApp.cs");
            string settings = R78Read(root, "Assets/Scripts/UI/Screens/SettingsScreen.cs");
            Check(service.Contains("if (!DeviceLogSwitch.Enabled) return null;") && service.Contains("Application.persistentDataPath")
                  && service.Contains("Application.logMessageReceivedThreaded += OnLog") && service.Contains("AppDomain.CurrentDomain.UnhandledException += OnUnhandled")
                  && service.Contains("BuildStamp.Label") && !service.Contains("SaveService") && !service.Contains("UnityWebRequest"),
                  "WIRING: DeviceLogService starts only with the switch on, hooks every log and every unhandled exception, writes under persistentDataPath with the build id, and never reads the save or sends anything");
            int install = app.IndexOf("DeviceLogService.Install();", StringComparison.Ordinal);
            int content = app.IndexOf("BootStage = \"ContentService.Load\"", StringComparison.Ordinal);
            Check(install > 0 && install < content && app.Contains("DeviceLogService.Tick(Time.unscaledDeltaTime);")
                  && app.Contains("DeviceLogService.FlushNow();") && app.Contains("DeviceLogService.Shutdown();"),
                  "WIRING: GameApp starts the log before content loads, flushes it every frame it is due, on pause and on quit");
            Check(settings.Contains("if (Core.Session.DeviceLogSwitch.Enabled) BuildDeviceLogCard(content);")
                  && settings.Contains("GUIUtility.systemCopyBuffer = Game.DeviceLogService.FilePath;") && settings.Contains("\"COPY PATH\""),
                  "SETTINGS: the DEVICE LOG card shows the path with COPY PATH, and only with the switch on (off: no card, no file, no hook)");
        }
    }
}
