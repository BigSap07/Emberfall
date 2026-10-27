using System;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE APK TEXTURE CAP (R78): how big a texture the Android playtest APK packs. The 338 battle sprite sheets are about
    /// 3024x3168 each and made the R77 APK 414 MB. A unit is drawn about 250 to 280 pixels tall on a 1080 pixel high screen,
    /// and a frame is 396 pixels tall in the sheet, so a sheet capped at 2048 on its long side (a frame about 256 pixels
    /// tall) carries what the screen shows. Every other texture the game loads is 2048 or smaller, so the cap reaches the
    /// battle sheets only. The cap alone made a 285 MB APK; the battle sheets also pack as ASTC 8x8 instead of 6x6 for the
    /// same build (SheetFormatName, ApkSheetFormat in Assets/Editor), every other texture keeps its own format.
    ///
    /// HOW: EmberfallBuild.BuildAndroidPlaytest sets Unity's own import override (EditorUserBuildSettings.overrideMaxTextureSize,
    /// held in the Library, never in a .meta) for the length of the build and puts the previous value back afterwards, the
    /// way it puts back the IL2CPP and ARM64 backend. No per asset import setting and no source art changes. The sheet
    /// player slices in UV space (SpriteAnimator.ApplyFrame) and sizes a unit from the frame's aspect, so a smaller sheet
    /// draws the same cells at the same size.
    ///
    /// ROLLBACK: Tools/build-android.ps1 -FullResTextures (the editor argument FullResArgument) builds without the cap, which
    /// is the R77 APK exactly: the override is never touched. Nothing here is read by a fight or written to a save.
    /// </summary>
    public static class ApkTexturePolicy
    {
        /// <summary>The folder of the battle sprite sheets, the only textures the APK packs in SheetFormatName.</summary>
        public const string SheetFolder = "Assets/Resources/Sprites/Units/";

        /// <summary>The Android format the capped build packs a battle sheet in, instead of its own ASTC 6x6 (ApkSheetFormat).
        /// 8x8 blocks are 2 bits a pixel against 6x6's 3.56.</summary>
        public const string SheetFormatName = "ASTC 8x8";

        /// <summary>Whether an asset is a battle sheet the capped build packs in SheetFormatName.</summary>
        public static bool SheetFormatApplies(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;
            string path = assetPath.Replace('\\', '/');
            return path.StartsWith(SheetFolder, StringComparison.Ordinal) && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The longest side a packed texture may have in the APK.</summary>
        public const int MaxTextureSize = 2048;

        /// <summary>The editor argument Tools/build-android.ps1 passes for -FullResTextures.</summary>
        public const string FullResArgument = "-emberfallFullResTextures";

        /// <summary>The environment variable that applies the same cap to a capture editor session, so a capture shows what
        /// the APK packs (ApkTextureCap in Assets/Editor). The session puts the previous value back when it quits.</summary>
        public const string PreviewVariable = "EMBERFALL_APK_TEXTURE_PREVIEW";

        /// <summary>The override a build sets: the cap, or 0 (no override, the old build) when full resolution is asked for.</summary>
        public static int OverrideFor(bool fullRes)
        {
            return fullRes ? 0 : MaxTextureSize;
        }

        /// <summary>Whether the APK packs a texture of this size smaller than its source.</summary>
        public static bool Shrinks(int width, int height, int overrideSize)
        {
            return overrideSize > 0 && Math.Max(width, height) > overrideSize;
        }

        /// <summary>The packed size of a source of width by height under the override: the long side brought down to the cap
        /// with the aspect kept, the way Unity's importer scales a texture over its max size.</summary>
        public static void PackedSize(int width, int height, int overrideSize, out int packedWidth, out int packedHeight)
        {
            packedWidth = width;
            packedHeight = height;
            if (!Shrinks(width, height, overrideSize)) return;
            double scale = (double)overrideSize / Math.Max(width, height);
            packedWidth = Math.Max(1, (int)Math.Round(width * scale));
            packedHeight = Math.Max(1, (int)Math.Round(height * scale));
        }

        /// <summary>Whether a capture session asked for the preview: the variable is exactly "1".</summary>
        public static bool PreviewRequested(string variableValue)
        {
            return variableValue != null && variableValue.Trim() == "1";
        }
    }
}
