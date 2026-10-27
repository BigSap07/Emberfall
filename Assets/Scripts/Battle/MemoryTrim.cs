using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Emberfall.Core.Session;

namespace Emberfall.Battle
{
    /// <summary>
    /// R84 (MemoryTrimSwitch): lets the unit sheets go when a battle ends or a hero view closes. Request drops the sheet cache's
    /// references at once (BattleAssets.TrimUnitSheets) and, when it dropped any, runs Resources.UnloadUnusedAssets two frames
    /// later: Destroy is deferred to the end of the frame, so the closing screen's world and images still hold their sheets in
    /// the frame that asks, and a screen opened in that frame (the next battle of a chain) has loaded its own by then and keeps
    /// them. UnloadUnusedAssets never unloads a referenced asset. Nothing with the switch off.
    /// </summary>
    public static class MemoryTrim
    {
        private sealed class Runner : MonoBehaviour { }

        private static Runner _runner;
        private static bool _pending;

        /// <summary>How many trims ran an unload this session (the capture walk reads it).</summary>
        public static int Unloads { get; private set; }

        public static void Request(string reason)
        {
            if (!MemoryTrimSwitch.Enabled) return;
            int dropped = BattleAssets.TrimUnitSheets();
            if (dropped == 0 || _pending || !Application.isPlaying) return;
            if (_runner == null)
            {
                GameObject host = new GameObject("MemoryTrim");
                host.hideFlags = HideFlags.HideInHierarchy;
                Object.DontDestroyOnLoad(host);
                _runner = host.AddComponent<Runner>();
            }
            _pending = true;
            Debug.Log("Emberfall memory: " + reason + " let go of " + dropped + " unit sheet(s); unloading what nothing draws.");
            _runner.StartCoroutine(UnloadSoon());
        }

        private static IEnumerator UnloadSoon()
        {
            yield return null;
            yield return null;
            _pending = false;
            Unloads++;
            yield return Resources.UnloadUnusedAssets();
        }
    }

    /// <summary>
    /// R84: what textures are loaded right now, for the overlay and the capture walk's MEMORY PROBE lines. The unit sheets are
    /// the textures BattleAssets loaded from Sprites/Units that are still resident; their cost is given as the APK packs them
    /// (TextureMemoryMath). The all textures figure is the format's own size of every loaded Texture2D and its mips, so in the
    /// editor it is the Windows format, on a phone the ASTC one.
    /// </summary>
    public static class MemoryProbe
    {
        public struct Snapshot
        {
            public int Textures;
            public long TextureBytes;
            public int Sheets;
            public long SheetBytesCapped;
            public long SheetBytesFull;
            public int Cached;
            public int Cap;
            public int DeviceMb;
        }

        public static Snapshot Take()
        {
            Snapshot s = new Snapshot();
            Texture2D[] all = Resources.FindObjectsOfTypeAll<Texture2D>();
            for (int i = 0; i < all.Length; i++)
            {
                Texture2D t = all[i];
                if (t == null) continue;
                s.Textures++;
                s.TextureBytes += Bytes(t);
                if (BattleAssets.IsUnitSheetName(t.name))
                {
                    s.Sheets++;
                    s.SheetBytesCapped += TextureMemoryMath.SheetBytes(t.width, t.height, true);
                    s.SheetBytesFull += TextureMemoryMath.SheetBytes(t.width, t.height, false);
                }
            }
            s.Cached = BattleAssets.CachedSheetCount;
            s.Cap = BattleAssets.SheetCacheCap;
            s.DeviceMb = SystemInfo.systemMemorySize;
            return s;
        }

        public static string Text(Snapshot s)
        {
            return MemoryOverlayText.Format(s.Textures, s.TextureBytes, s.Sheets, s.SheetBytesCapped, s.SheetBytesFull,
                                            s.Cached, s.Cap, s.DeviceMb);
        }

        /// <summary>One line for the editor log: "MEMORY PROBE label: ...".</summary>
        public static string Line(string label)
        {
            Snapshot s = Take();
            return "MEMORY PROBE " + label + ": textures " + s.Textures + " (" + TextureMemoryMath.Megabytes(s.TextureBytes)
                 + "), unit sheets " + s.Sheets + " (" + TextureMemoryMath.Megabytes(s.SheetBytesCapped) + " capped APK, "
                 + TextureMemoryMath.Megabytes(s.SheetBytesFull) + " uncapped), cache " + s.Cached + " of " + s.Cap
                 + ", trim " + (MemoryTrimSwitch.Enabled ? "on" : "off");
        }

        private static long Bytes(Texture2D t)
        {
            GraphicsFormat f = t.graphicsFormat;
            if (f == GraphicsFormat.None) return 0;
            long total = 0;
            int w = t.width, h = t.height;
            int mips = Mathf.Max(1, t.mipmapCount);
            for (int m = 0; m < mips; m++)
            {
                total += GraphicsFormatUtility.ComputeMipmapSize(Mathf.Max(1, w >> m), Mathf.Max(1, h >> m), f);
            }
            return total;
        }
    }
}
