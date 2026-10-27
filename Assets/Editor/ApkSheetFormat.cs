#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Emberfall.Core.Session;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// THE APK SHEET FORMAT (R78, ApkTexturePolicy): while the APK texture cap is applied (ApkTextureCap, for the length of
    /// an Android playtest build or a preview capture session), a battle sprite sheet imports for Android as
    /// ApkTexturePolicy.SheetFormatName instead of its own ASTC 6x6. The change is made to the importer in memory for that
    /// one import, the way a preprocessor does; the importer is never saved and no .meta is written. Every sheet's import
    /// depends on the custom dependency Dependency, so flipping it (ApkTextureCap.Apply and Restore) reimports the sheets,
    /// and Unity keeps both artifacts, so going back and forth is a cache lookup after the first time.
    /// </summary>
    public sealed class ApkSheetFormat : AssetPostprocessor
    {
        /// <summary>The custom dependency every battle sheet's import depends on.</summary>
        public const string Dependency = "Emberfall/ApkSheetFormat";

        private void OnPreprocessTexture()
        {
            if (!ApkTexturePolicy.SheetFormatApplies(assetPath)) return;
            context.DependsOnCustomDependency(Dependency);
            if (!ApkTextureCap.Active) return;
            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            if (android == null || !android.overridden) return;
            android.format = TextureImporterFormat.ASTC_8x8;
            importer.SetPlatformTextureSettings(android);
        }

        /// <summary>Sets the dependency to match the cap: on, the sheets import as ASTC 8x8; off, as their own format.</summary>
        public static void Register(bool capped)
        {
            AssetDatabase.RegisterCustomDependency(Dependency, Hash128.Compute(capped ? "apk-cap-astc8x8" : "own-format"));
        }
    }
}
#endif
