using System;
using System.Collections.Generic;
using System.Globalization;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// R84 (MemoryTrimSwitch): the least recently used bookkeeping of the battle's unit sheet cache. It holds keys only, never a
    /// texture, so it runs in the harness. BattleAssets touches a key on every load and every cache hit, asks OverCap after a
    /// load and drops what it names, and asks TrimAll when a battle ends or the hero views close. Dropping a key only drops the
    /// cache's reference: a sheet still on screen stays referenced by its material or image.
    /// </summary>
    public sealed class SheetCachePolicy
    {
        /// <summary>Ten fighters times the seven clips a battle can play (BattleClips.Played) is 70; ten more for the hero
        /// views. At 1.70 MB a sheet in the capped APK that is 136 MB, at 4.06 MB uncapped 325 MB.</summary>
        public const int DefaultCap = 80;

        private readonly Dictionary<string, long> _lastUse = new Dictionary<string, long>();
        private long _tick;

        public SheetCachePolicy(int cap) { Cap = Math.Max(1, cap); }

        public int Cap { get; private set; }

        public int Count { get { return _lastUse.Count; } }

        public bool Contains(string key) { return key != null && _lastUse.ContainsKey(key); }

        /// <summary>Marks the key as used now, adding it when new.</summary>
        public void Touch(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _tick++;
            _lastUse[key] = _tick;
        }

        public void Forget(string key)
        {
            if (key != null) _lastUse.Remove(key);
        }

        /// <summary>The keys to drop so that no more than Cap stay, least recently used first. They are forgotten here.</summary>
        public List<string> OverCap()
        {
            List<string> drop = new List<string>();
            if (_lastUse.Count <= Cap) return drop;
            List<KeyValuePair<string, long>> byAge = new List<KeyValuePair<string, long>>(_lastUse);
            byAge.Sort(delegate (KeyValuePair<string, long> a, KeyValuePair<string, long> b) { return a.Value.CompareTo(b.Value); });
            for (int i = 0; i < byAge.Count - Cap; i++) drop.Add(byAge[i].Key);
            foreach (string k in drop) _lastUse.Remove(k);
            return drop;
        }

        /// <summary>Every key, oldest first; all of them are forgotten here.</summary>
        public List<string> TrimAll()
        {
            List<KeyValuePair<string, long>> byAge = new List<KeyValuePair<string, long>>(_lastUse);
            byAge.Sort(delegate (KeyValuePair<string, long> a, KeyValuePair<string, long> b) { return a.Value.CompareTo(b.Value); });
            List<string> drop = new List<string>();
            foreach (KeyValuePair<string, long> kv in byAge) drop.Add(kv.Key);
            _lastUse.Clear();
            return drop;
        }
    }

    /// <summary>
    /// R84: what a texture costs on the GPU of an Android phone. ASTC is uploaded as it is packed, so one texture with no mips
    /// costs ceil(w / block) * ceil(h / block) * 16 bytes. The unit sheets are ASTC 6x6, not readable, no mips, and the APK
    /// packs them under ApkTexturePolicy's cap (3024x3168 becomes 1955x2048).
    /// </summary>
    public static class TextureMemoryMath
    {
        public const int SheetBlock = 6;

        public static long AstcBytes(int width, int height, int block)
        {
            if (width <= 0 || height <= 0 || block <= 0) return 0;
            long bx = (width + block - 1) / block;
            long by = (height + block - 1) / block;
            return bx * by * 16L;
        }

        /// <summary>A unit sheet of this source size as the APK packs it: ASTC 6x6 under the cap (capped true) or at full size.</summary>
        public static long SheetBytes(int width, int height, bool capped)
        {
            int w, h;
            ApkTexturePolicy.PackedSize(width, height, capped ? ApkTexturePolicy.MaxTextureSize : 0, out w, out h);
            return AstcBytes(w, h, SheetBlock);
        }

        public static string Megabytes(long bytes)
        {
            return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }
    }

    /// <summary>R84: the words of the texture memory overlay and of the Playtest page's MEMORY card.</summary>
    public static class MemoryOverlayText
    {
        public const string CardHeading = "MEMORY";
        public const string CardNote = "Shows how much texture memory the game holds right now. Leave it off unless we ask for a number.";
        public const string ShowButton = "SHOW TEXTURE MEMORY";
        public const string HideButton = "HIDE TEXTURE MEMORY";

        /// <summary>The overlay's lines. runtimeBytes is what the engine reports for every loaded texture; the sheet lines
        /// count the unit sheets resident and what they cost as the capped APK packs them.</summary>
        public static string Format(int textures, long runtimeBytes, int sheets, long sheetBytesCapped, long sheetBytesFull,
                                    int cached, int cap, int deviceMb)
        {
            return "TEXTURES " + textures + " loaded, " + TextureMemoryMath.Megabytes(runtimeBytes) + "\n"
                 + "UNIT SHEETS " + sheets + " resident, " + TextureMemoryMath.Megabytes(sheetBytesCapped) + " as packed ("
                 + TextureMemoryMath.Megabytes(sheetBytesFull) + " uncapped)\n"
                 + "SHEET CACHE " + cached + " of " + cap + (MemoryTrimSwitch.Enabled ? "" : ", trim off") + "\n"
                 + "DEVICE RAM " + deviceMb + " MB";
        }
    }
}
