using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R71 HERO IDLE: the idle loop on the Hero Detail portrait tile, proved without Unity. The frame and layout maths are plain
    /// functions in Core (HeroIdlePick) and run here; the wiring of the UI is read out of the source, the way R70RoleIconsChecks does
    /// it (the UI is not compiled into the harness). The uvRect probe against the real sheet is a capture target, not a harness check.
    /// </summary>
    internal static partial class Program
    {
        private static bool Near71(float a, float b)
        {
            return Math.Abs(a - b) < 1e-4f;
        }

        private static void CheckR71HeroIdle(string contentDir)
        {
            Line("");
            Line("R71 HERO IDLE - the portrait tile plays the battle idle loop for a drawn, owned hero; pending, locked, switch off or a bad clip keep the still portrait");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on in the shipped build, a writable field the capture force sets and restores.
            Check(HeroIdleSwitch.ShippedDefault, "SWITCH: the idle tile is on in the shipped build");
            bool was = HeroIdleSwitch.Enabled;
            HeroIdleSwitch.Enabled = false;
            Check(!HeroIdlePick.WantsLoop(HeroIdleSwitch.Enabled, false, false), "ROLLBACK: with the switch off no hero plays the loop (the still portrait is built)");
            HeroIdleSwitch.Enabled = was;

            // Who plays the loop.
            Check(HeroIdlePick.WantsLoop(true, false, false), "WHO: a drawn, owned hero plays the loop");
            Check(!HeroIdlePick.WantsLoop(true, true, false), "WHO: a pending hero keeps today's still portrait");
            Check(!HeroIdlePick.WantsLoop(true, false, true), "WHO: a hero not yet summoned keeps the still portrait");

            // The frame maths is the battle's: the clip time steps by fps times the playback speed, the frame wraps at the clip length.
            float t = HeroIdlePick.Advance(0f, 0.4f, 30f, 1f);
            Check(Near71(t, 12f) && HeroIdlePick.LocalFrame(t, 70) == 12, "FRAMES: 0.4 s of a 30 fps clip is frame 12");
            Check(HeroIdlePick.LocalFrame(69.9f, 70) == 69 && HeroIdlePick.LocalFrame(70f, 70) == 0 && HeroIdlePick.LocalFrame(70.5f, 70) == 0,
                  "FRAMES: the frame wraps at the clip length (69, then 0)");
            Check(Near71(HeroIdlePick.Advance(0f, 1f, 30f, 2f), 60f) && Near71(HeroIdlePick.Advance(0f, 1f, 30f, 0f), 30f),
                  "FRAMES: the playback speed multiplies fps, and a zero speed means the default of one, as in SpriteAnimator");
            Check(Near71(HeroIdlePick.Duration(70, 30f, 1f), 70f / 30f) && Near71(HeroIdlePick.Duration(70, 30f, 2f), 35f / 30f),
                  "FRAMES: a pass takes frames over fps over speed, the battle's ClipDuration");
            int distinct = 0;
            int[] seenFrames = new int[4];
            for (int i = 0; i < 4; i++)
            {
                int f = HeroIdlePick.LocalFrame(HeroIdlePick.Advance(0f, 0.4f * i, 30f, 1f), 70);
                bool dup = false;
                for (int k = 0; k < i; k++) if (seenFrames[k] == f) dup = true;
                seenFrames[i] = f;
                if (!dup) distinct++;
            }
            Check(distinct == 4, "FRAMES: the loop shows four different frames at 0, 0.4, 0.8 and 1.2 s (" + seenFrames[0] + ", " + seenFrames[1] + ", " + seenFrames[2] + ", " + seenFrames[3] + ")");

            // The UV cell: the same cell SpriteAnimator.ApplyFrame writes, with a negative width for a mirrored sprite.
            float x, y, w, h;
            HeroIdlePick.Cell(0, 9, 8, false, out x, out y, out w, out h);
            Check(Near71(x, 0f) && Near71(y, 1f - 1f / 8f) && Near71(w, 1f / 9f) && Near71(h, 1f / 8f), "UV: frame 0 is the top left cell of the 9 by 8 sheet");
            HeroIdlePick.Cell(69, 9, 8, false, out x, out y, out w, out h);
            Check(Near71(x, 6f / 9f) && Near71(y, 1f - 8f / 8f) && Near71(w, 1f / 9f), "UV: frame 69 is column 6 of row 7 (the last frame of Kael's idle)");
            HeroIdlePick.Cell(10, 9, 8, true, out x, out y, out w, out h);
            Check(Near71(x, 2f / 9f) && Near71(w, -1f / 9f) && Near71(y, 1f - 2f / 8f), "UV: a mirrored sprite keeps its cell and flips it with a negative width");

            // The layout: the cell keeps its own aspect (never stretched), the feet sit a margin above the tile foot, and the figure fits.
            float foot = HeroIdlePick.Foot(0.223f, 0.1f);
            float lw, lh, bottom;
            bool laid = HeroIdlePick.Layout(860f, 560f, 14f, 336f, 396f, foot, out lw, out lh, out bottom);
            Check(laid && Near71(lw / lh, 336f / 396f), "LAYOUT: the frame cell keeps its own aspect, so the sprite is never stretched");
            Check(laid && Near71(bottom + foot * lh, 14f), "LAYOUT: the feet sit one margin above the tile foot");
            Check(laid && Near71((1f - foot) * lh, 560f - 28f), "LAYOUT: the figure (the cell above the feet) fills the tile height less a margin at head and foot, so the head is not cut");
            Check(!HeroIdlePick.Layout(0f, 560f, 14f, 336f, 396f, foot, out lw, out lh, out bottom) && !HeroIdlePick.Layout(860f, 20f, 14f, 336f, 396f, foot, out lw, out lh, out bottom),
                  "LAYOUT: a tile with no size, or no room inside its margin, lays out nothing");
            Check(Near71(HeroIdlePick.Foot(-1f, 0.15f), 0.15f) && Near71(HeroIdlePick.Foot(-1f, -1f), 0f) && Near71(HeroIdlePick.Foot(0.223f, 0.15f), 0.223f),
                  "LAYOUT: the clip's own foot margin wins, else the hero's, else none");

            // The wiring, read out of the source.
            string detail = Read(root, "Assets/Scripts/UI/Screens/HeroDetailScreenA2.cs");
            string screen = Read(root, "Assets/Scripts/UI/Screens/HeroDetailScreen.cs");
            string view = Read(root, "Assets/Scripts/UI/HeroIdleView.cs");
            string animator = Read(root, "Assets/Scripts/Battle/SpriteAnimator.cs");
            Check(detail.Contains("HeroIdlePick.WantsLoop(HeroIdleSwitch.Enabled, pending, locked)") && detail.Contains("HeroIdleView.TryBuild(tile, def.Id, visual, 4f)"),
                  "WIRING: the identity block asks the switch and the hero before it builds the idle tile");
            Check(detail.Contains("if (_idleView == null)") && detail.Contains("FormationScreen.BuildCrop(window.rectTransform, def, FormationScreen.A2SlotCrop, FormationScreen.A2SlotFocus, Color.white);"),
                  "ROLLBACK: the framed face window is still built whenever there is no idle tile");
            Check(detail.Contains("HeroSkins.VisualFor(visual, HeroSkins.Worn(session.Profile, _hero, session.Content))"), "WIRING: a worn skin's sprite is the one whose idle plays");
            Check(screen.Contains("ReleaseIdleView();") && detail.Contains("if (_idleView != null) _idleView.Release();"), "MEMORY: hiding the page releases the idle sheet");
            Check(view.Contains("BattleAssets.UnitAnimClip(sprite, BattleClips.Idle)"), "WIRING: the clip is loaded by the battle's own loader, read only");
            Check(view.Contains("Debug.LogWarning(") && view.Contains("Warned.Add(heroId + \"|\" + path)") && view.Contains("return null;"), "FALLBACK: a missing or failing clip warns once with hero and path and returns no tile");
            Check(view.Contains("_raw.texture = null;") && view.Contains("private void OnDestroy()"), "MEMORY: the view drops the texture on release and on destroy");
            Check(view.Contains("RectMask2D") && view.Contains("raw.raycastTarget = false;"), "LAYOUT: the tile clips to itself and the sprite takes no taps");
            Check(!animator.Contains("HeroIdle"), "SpriteAnimator is not touched by the idle tile");
            int tickAt = view.IndexOf("public void Tick(float dt)", StringComparison.Ordinal);
            int tickEnd = view.IndexOf("private void Lay(", StringComparison.Ordinal);
            string loop = tickAt >= 0 && tickEnd > tickAt ? view.Substring(tickAt, tickEnd - tickAt) : "";
            Check(loop.Length > 0 && !loop.Contains("new List") && !loop.Contains("Instantiate") && !loop.Contains("string.Format") && !loop.Contains(" + \""),
                  "MEMORY: the per-frame path allocates nothing but a Rect value");

            string[] files = { "Assets/Scripts/Core/Session/HeroIdleSwitch.cs", "Assets/Scripts/UI/HeroIdleView.cs", "Tools/DevHarness/R71HeroIdleChecks.cs" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string text = Read(root, files[i]);
                if (text.IndexOf((char)0x2014) >= 0 || text.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R71 files");
        }
    }
}
