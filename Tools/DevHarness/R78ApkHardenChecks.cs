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

            // The sheet format: a battle sheet packs as ASTC 8x8 while the cap is applied, and only a battle sheet.
            Check(ApkTexturePolicy.SheetFormatApplies("Assets/Resources/Sprites/Units/ember_knight/idle.png")
                  && ApkTexturePolicy.SheetFormatApplies("Assets\\Resources\\Sprites\\Units\\ember_knight\\idle.PNG")
                  && !ApkTexturePolicy.SheetFormatApplies("Assets/Resources/Sprites/Units/ember_knight/idle.json")
                  && !ApkTexturePolicy.SheetFormatApplies("Assets/Resources/Backgrounds/hub.png")
                  && !ApkTexturePolicy.SheetFormatApplies(null) && ApkTexturePolicy.SheetFormatName == "ASTC 8x8",
                  "SHEET: only a PNG under " + ApkTexturePolicy.SheetFolder + " packs as " + ApkTexturePolicy.SheetFormatName + " in the capped build");
            string sheet = R78Read(root, "Assets/Editor/ApkSheetFormat.cs");
            int gate = sheet.IndexOf("if (!ApkTextureCap.Active) return;", StringComparison.Ordinal);
            int depends = sheet.IndexOf("context.DependsOnCustomDependency(Dependency);", StringComparison.Ordinal);
            int format = sheet.IndexOf("android.format = TextureImporterFormat.ASTC_8x8;", StringComparison.Ordinal);
            Check(sheet.Contains("void OnPreprocessTexture()") && sheet.Contains("ApkTexturePolicy.SheetFormatApplies(assetPath)")
                  && depends > 0 && gate > depends && format > gate && sheet.Contains("!android.overridden")
                  && !sheet.Contains("SaveAndReimport") && !sheet.Contains("SetDirty") && !sheet.Contains("WriteImportSettings"),
                  "SHEET: ApkSheetFormat changes the Android format in its preprocessor only while the cap is applied, and only a sheet that already overrides Android; nothing saves an importer");
            int applyAt = cap.IndexOf("public static int Apply(", StringComparison.Ordinal);
            int restoreAt = cap.IndexOf("public static void Restore(", StringComparison.Ordinal);
            int onAt = applyAt < 0 ? -1 : cap.IndexOf("ApkSheetFormat.Register(true);", applyAt, StringComparison.Ordinal);
            int offAt = restoreAt < 0 ? -1 : cap.IndexOf("ApkSheetFormat.Register(false);", restoreAt, StringComparison.Ordinal);
            Check(onAt > applyAt && offAt > restoreAt && cap.Contains("File.Exists(NoteRelative)"),
                  "ROLLBACK: Apply switches the sheet dependency on and Restore switches it off, so the sheets reimport as their own ASTC 6x6 with the cap");
            string script = R78Read(root, "Tools/build-android.ps1");
            Check(script.Contains("[switch]$FullResTextures") && script.Contains("\"-emberfallFullResTextures\"") &&
                  ApkTexturePolicy.FullResArgument == "-emberfallFullResTextures", "SCRIPT: build-android.ps1 -FullResTextures passes the rollback argument");
        }
    }
}
