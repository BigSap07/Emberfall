#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Emberfall.Core.Session;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// THE APK TEXTURE CAP, applied and put back (R78, ApkTexturePolicy). It sets Unity's import override
    /// EditorUserBuildSettings.overrideMaxTextureSize, which lives in the Library and in no tracked file, so no .meta and
    /// no source art changes. Two callers:
    ///
    ///   - EmberfallBuild.BuildAndroidPlaytest applies it for the length of the build and restores it in a finally;
    ///   - a capture editor started with EMBERFALL_APK_TEXTURE_PREVIEW=1 applies it on its first editor tick and restores
    ///     it when the editor quits, so a capture shows what the APK packs.
    ///
    /// A session that dies before it restores leaves a note in Library/Emberfall/apk-texture-cap.txt with the value to put
    /// back, and the next editor start without the preview variable puts it back. Changing the override reimports the
    /// textures it touches; Unity keeps the artifacts of both values, so going back and forth is a cache lookup after the
    /// first time. While it is applied the battle sheets also import as ASTC 8x8 (ApkSheetFormat).
    /// </summary>
    [InitializeOnLoad]
    public static class ApkTextureCap
    {
        private const string NoteRelative = "Library/Emberfall/apk-texture-cap.txt";

        /// <summary>A sheet whose packed size the log reports, so an editor log proves the cap reached the importer.</summary>
        private const string ProbeSheet = "Assets/Resources/Sprites/Units/aeron_the_unbroken_stride_basic.png";

        static ApkTextureCap()
        {
            bool preview = ApkTexturePolicy.PreviewRequested(Environment.GetEnvironmentVariable(ApkTexturePolicy.PreviewVariable));
            if (!preview && !File.Exists(NotePath())) return;
            // Every domain load registers the restore, because a play mode entry reloads the domain and drops the handler
            // the first load added. It acts only while a note is there.
            if (preview) EditorApplication.quitting += RestoreFromNote;
            if (preview) Debug.Log("ApkTextureCap: " + ApkTexturePolicy.PreviewVariable + "=1 seen, the cap applies on the first editor tick");
            // The update loop, not delayCall: under ScratchCaptures a delayCall from the first domain was seen to wait until
            // play mode, after the capture's own ticks had started.
            EditorApplication.update += OnFirstTick;
        }

        private static void RestoreFromNote()
        {
            int previous;
            if (TryReadNote(out previous)) Restore(previous);
        }

        private static void OnFirstTick()
        {
            EditorApplication.update -= OnFirstTick;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.Log("ApkTextureCap: first tick came in play mode, nothing applied or restored in this domain");
                return;
            }
            bool preview = ApkTexturePolicy.PreviewRequested(Environment.GetEnvironmentVariable(ApkTexturePolicy.PreviewVariable));
            if (preview)
            {
                if (File.Exists(NotePath())) return; // already applied in this session (a domain reload), the note holds the old value
                int previous = Apply(ApkTexturePolicy.MaxTextureSize);
                Debug.Log("Emberfall: " + ApkTexturePolicy.PreviewVariable + "=1, texture cap " + ApkTexturePolicy.MaxTextureSize +
                          " applied for this session (was " + previous + "); " + ProbeReport());
                return;
            }
            int left;
            if (TryReadNote(out left))
            {
                Restore(left);
                Debug.Log("Emberfall: a session ended without putting the APK texture cap back; restored the override to " + left + ".");
            }
        }

        /// <summary>Sets the override, reimports what it touches, and returns the value it replaced. The note is written
        /// first, so a session killed in the reimport still knows what to put back.</summary>
        public static int Apply(int size)
        {
            int previous = EditorUserBuildSettings.overrideMaxTextureSize;
            int stillToRestore;
            if (TryReadNote(out stillToRestore)) previous = stillToRestore;
            WriteNote(previous);
            ApkSheetFormat.Register(true);
            EditorUserBuildSettings.overrideMaxTextureSize = size;
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return previous;
        }

        /// <summary>Whether the probe sheet is imported within the cap, so the cap reached the importer.</summary>
        public static bool ProbeCapped(int size)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ProbeSheet);
            return tex != null && Math.Max(tex.width, tex.height) <= size;
        }

        /// <summary>Puts the override back and clears the note. Nothing is reimported here: the next import that needs it
        /// (the next editor start or build) finds the old artifacts again.</summary>
        public static void Restore(int previous)
        {
            EditorUserBuildSettings.overrideMaxTextureSize = previous;
            string note = NotePath();
            if (File.Exists(note)) File.Delete(note);
            ApkSheetFormat.Register(false);
        }

        /// <summary>Whether the cap is applied right now: the note is there exactly from Apply to Restore. Read by
        /// ApkSheetFormat during an import, which may run in an import worker, so it goes by the file and not by a field;
        /// the path is relative to the project folder, which is every Unity process's working directory.</summary>
        public static bool Active
        {
            get { return File.Exists(NoteRelative); }
        }

        /// <summary>The probe sheet's imported size, for the log.</summary>
        public static string ProbeReport()
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ProbeSheet);
            return tex == null ? "probe sheet not loaded" : "probe sheet imported at " + tex.width + "x" + tex.height + " " + tex.format;
        }

        private static string NotePath()
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, NoteRelative);
        }

        private static void WriteNote(int previous)
        {
            string note = NotePath();
            Directory.CreateDirectory(Path.GetDirectoryName(note));
            File.WriteAllText(note, previous.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private static bool TryReadNote(out int previous)
        {
            previous = 0;
            string note = NotePath();
            return File.Exists(note) && int.TryParse(File.ReadAllText(note).Trim(), System.Globalization.NumberStyles.Integer,
                                                      System.Globalization.CultureInfo.InvariantCulture, out previous);
        }
    }
}
#endif
