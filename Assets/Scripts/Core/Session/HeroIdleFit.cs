using System;
using System.Collections.Generic;
using Emberfall.Core.Json;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE HERO IDLE FIT TABLE (R73): where each idle sheet's figure really stands inside its frame cell. The numbers are written
    /// by Tools/hero-idle-fit.py (offline, never at game time) into Resources/Sprites/Units/idle-fit.json, one entry per sprite:
    /// the top, bottom, left and right margins of the union of the opaque pixels over every frame of the clip, as fractions of the
    /// cell. A sprite with no entry keeps the R71 sizing. The sidecars and the sheets are not edited.
    /// </summary>
    public static class HeroIdleFit
    {
        public struct Margins
        {
            public float Top;
            public float Bottom;
            public float Left;
            public float Right;
        }

        private static Dictionary<string, Margins> _table = new Dictionary<string, Margins>();

        /// <summary>Parses the generated file. Returns the number of sprites read, or -1 for text that is not the expected shape.</summary>
        public static int Parse(string text, Dictionary<string, Margins> into)
        {
            JsonValue root;
            string err;
            if (string.IsNullOrEmpty(text) || !JsonValue.TryParse(text, out root, out err) || !root.IsObject) return -1;
            JsonValue sprites = root["sprites"];
            if (!sprites.IsObject) return -1;
            int n = 0;
            foreach (string key in sprites.Keys)
            {
                JsonValue e = sprites[key];
                if (!e.IsObject || !e.Has("top") || !e.Has("bottom") || !e.Has("left") || !e.Has("right")) continue;
                Margins m;
                m.Top = e.GetFloat("top", 0f);
                m.Bottom = e.GetFloat("bottom", 0f);
                m.Left = e.GetFloat("left", 0f);
                m.Right = e.GetFloat("right", 0f);
                into[key] = m;
                n++;
            }
            return n;
        }

        /// <summary>Replaces the table from the generated file's text. Bad text leaves it empty, so every sprite keeps its R71 sizing.</summary>
        public static void Load(string text)
        {
            Dictionary<string, Margins> t = new Dictionary<string, Margins>();
            if (Parse(text, t) < 0) t.Clear();
            _table = t;
        }

        public static bool TryGet(string sprite, out Margins m)
        {
            if (!string.IsNullOrEmpty(sprite)) return _table.TryGetValue(sprite, out m);
            m = new Margins();
            return false;
        }

        public static int Count { get { return _table.Count; } }
    }
}
