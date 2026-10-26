using System;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE HERO IDLE SWITCH (R71): the portrait tile on the A2 Hero Detail left card plays the hero's battle idle loop
    /// instead of the still face. ON by default; define EMBERFALL_HEROIDLE_OFF to build the page with the still
    /// portrait it had before R71 (the same opt-out shape as HeroDetailA2Switch). The field is writable so the harness and
    /// the capture targets can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD TILE, EXACTLY. The identity block builds the framed face window the way it always did. The switch is a
    /// presentation preference of the build: it reads nothing from a save, writes nothing to one, and never reaches a fight.
    /// </summary>
    public static class HeroIdleSwitch
    {
#if EMBERFALL_HEROIDLE_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;

        // R73: the per hero fit and the ground under the feet. ON by default; define EMBERFALL_HEROIDLE_FIT_OFF (or clear Fit)
        // for the R71 tile exactly: the cell sized from the foot line, no shadow, no lift behind the figure.
#if EMBERFALL_HEROIDLE_FIT_OFF
        public static readonly bool FitShippedDefault = false;
#else
        public static readonly bool FitShippedDefault = true;
#endif

        public static bool Fit = FitShippedDefault;

        // R76: the painted aspect backdrop (UIKit/bg) behind the figure, with a darkening wash over it. ON by default; define
        // EMBERFALL_HEROIDLE_BACKDROP_OFF (or clear Backdrop) for the flat aspect colour tile R73 shipped, exactly. It only
        // matters while the UI kit is on.
#if EMBERFALL_HEROIDLE_BACKDROP_OFF
        public static readonly bool BackdropShippedDefault = false;
#else
        public static readonly bool BackdropShippedDefault = true;
#endif

        public static bool Backdrop = BackdropShippedDefault;
    }

    /// <summary>
    /// What the idle tile decides, as plain functions so the harness can prove it without an engine. The frame maths is the
    /// battle's own (SpriteAnimator.Update and ApplyFrame, copied read-only because that class writes into a quad material and
    /// is not to be edited); the layout maths puts the feet at the tile foot without ever stretching the cell.
    /// </summary>
    public static class HeroIdlePick
    {
        /// <summary>Whether the tile plays the loop: the switch is on, the hero is drawn (not the pending mannequin) and owned.</summary>
        public static bool WantsLoop(bool switchOn, bool pending, bool locked)
        {
            return switchOn && !pending && !locked;
        }

        /// <summary>Clip time after dt seconds: the same step SpriteAnimator.Update takes (fps times the clip's playback speed).</summary>
        public static float Advance(float frameTime, float dt, float fps, float playbackSpeed)
        {
            float speed = playbackSpeed > 0f ? playbackSpeed : 1f;
            return frameTime + dt * fps * speed;
        }

        /// <summary>The frame within the clip: a loop, so it wraps at the clip length (SpriteAnimator.Update, looping branch).</summary>
        public static int LocalFrame(float frameTime, int frameCount)
        {
            int count = Math.Max(1, frameCount);
            int local = (int)frameTime;
            if (local < 0) local = 0;
            return local % count;
        }

        /// <summary>One play-through, in seconds, at the clip's own pace (SpriteAnimator.ClipDuration).</summary>
        public static float Duration(int frameCount, float fps, float playbackSpeed)
        {
            float speed = playbackSpeed > 0f ? playbackSpeed : 1f;
            return Math.Max(1, frameCount) / (fps > 0f ? fps : 30f) / speed;
        }

        /// <summary>The foot margin to use: the clip's own when it authors one, else the hero's, else none.</summary>
        public static float Foot(float clipFoot, float heroFoot)
        {
            float f = clipFoot >= 0f ? clipFoot : heroFoot;
            if (f < 0f) return 0f;
            return f > 0.9f ? 0.9f : f;
        }

        /// <summary>
        /// The size and place of the whole frame cell inside a tile of tileW by tileH with a margin on every side. The figure
        /// (the cell minus the empty strip under the feet) is scaled to the tile height less both margins; the cell keeps its
        /// own aspect, so nothing is stretched. cellBottom is the cell's bottom edge above the tile foot: negative, because the
        /// empty strip under the feet hangs below the margin and is clipped. Returns false for a degenerate input.
        /// </summary>
        public static bool Layout(float tileW, float tileH, float margin, float cellW, float cellH, float foot,
                                  out float width, out float height, out float cellBottom)
        {
            width = 0f; height = 0f; cellBottom = 0f;
            if (tileW <= 0f || tileH <= 0f || cellW <= 0f || cellH <= 0f) return false;
            float figureFraction = 1f - foot;
            if (figureFraction <= 0.05f) return false;
            float room = tileH - 2f * margin;
            if (room <= 1f) return false;
            float scale = room / (figureFraction * cellH);
            // A cell wider than the tile would be cropped on its empty sides only (the clip is the tile), never through the head.
            width = cellW * scale;
            height = cellH * scale;
            cellBottom = margin - foot * height;
            return true;
        }

        /// <summary>Share of the tile height the figure (opaque top down to its feet) fills in the fit layout.</summary>
        public const float FitFill = 0.85f;

        /// <summary>Share of the tile height kept under the feet, where the shadow sits.</summary>
        public const float FitFootPad = 0.06f;

        /// <summary>Empty canvas units kept either side of a figure that is wider than it is tall.</summary>
        public const float FitSidePad = 6f;

        /// <summary>R76: how dark the wash over the painted backdrop is, black at this alpha, so the figure keeps standing out. The
        /// base is the same for every aspect; ShadeExtra adds to it for an aspect whose backdrop read too bright on a capture.</summary>
        public const float ShadeBase = 0.22f;

        /// <summary>Extra darkening for one aspect, found by looking at its capture (zero means the base is enough).</summary>
        public static float ShadeExtra(Emberfall.Core.Data.Aspect aspect)
        {
            switch (aspect)
            {
                // Read off the captures: Gale's pale mist swallowed Aeron's cream robes (+0.14), Verdant's lit shaft behind a pale
                // stone figure was busy (+0.06). Ember, Tide, Umbra and Lumen read well at the base.
                case Emberfall.Core.Data.Aspect.Gale: return 0.14f;
                case Emberfall.Core.Data.Aspect.Verdant: return 0.06f;
                default: return 0f;
            }
        }

        public static float ShadeAlpha(Emberfall.Core.Data.Aspect aspect)
        {
            return ShadeBase + ShadeExtra(aspect);
        }

        /// <summary>R76: the UIKit key of the backdrop for an aspect, or null when the backdrop switch or the kit is off.</summary>
        public static string BackdropKey(Emberfall.Core.Data.Aspect aspect)
        {
            return HeroIdleSwitch.Backdrop ? UiKitMap.IdleBackdrop(aspect.ToString()) : null;
        }

        /// <summary>R76: the size that covers the whole tile with an image of the given size, keeping its aspect (the overflow
        /// is cropped by the tile mask, centred). False for a degenerate input.</summary>
        public static bool CoverSize(float tileW, float tileH, float imageW, float imageH, out float width, out float height)
        {
            width = height = 0f;
            if (tileW <= 0f || tileH <= 0f || imageW <= 0f || imageH <= 0f) return false;
            float scale = Math.Max(tileW / imageW, tileH / imageH);
            width = imageW * scale;
            height = imageH * scale;
            return true;
        }

        /// <summary>
        /// The fit layout (R73). Margins are the figure's measured opaque union over all frames, as fractions of the cell
        /// (HeroIdleFit). The figure runs from its top down to base, the lower of the authored foot line and its lowest opaque
        /// pixel, so nothing is cropped under the feet. It is scaled so that run fills FitFill of the tile height, or less when
        /// the figure would be wider than the tile. The cell keeps its own aspect. The feet stand FitFootPad of the tile height
        /// above the tile foot, and the figure's own horizontal centre (not the cell's) sits on the tile centre; mirror swaps the
        /// side margins. cellBottom is the cell's bottom edge above the tile foot, offsetX the cell centre's shift from the tile
        /// centre, footY the feet line above the tile foot and figureW the scaled opaque width. Returns false for a degenerate input.
        /// </summary>
        public static bool FitLayout(float tileW, float tileH, float cellW, float cellH, float foot, bool mirror, HeroIdleFit.Margins m,
                                     out float width, out float height, out float cellBottom, out float offsetX, out float footY, out float figureW)
        {
            width = 0f; height = 0f; cellBottom = 0f; offsetX = 0f; footY = 0f; figureW = 0f;
            if (tileW <= 0f || tileH <= 0f || cellW <= 0f || cellH <= 0f) return false;
            float baseFrac = foot > 0f ? Math.Min(foot, m.Bottom) : m.Bottom;
            float span = 1f - m.Top - baseFrac;
            float figW = 1f - m.Left - m.Right;
            if (span <= 0.05f || figW <= 0.02f) return false;
            float scale = FitFill * tileH / (span * cellH);
            float room = tileW - 2f * FitSidePad;
            if (room <= 1f) return false;
            float widthScale = room / (figW * cellW);
            if (widthScale < scale) scale = widthScale;
            width = cellW * scale;
            height = cellH * scale;
            footY = FitFootPad * tileH;
            cellBottom = footY - baseFrac * height;
            float left = mirror ? m.Right : m.Left;
            float right = mirror ? m.Left : m.Right;
            float centre = (left + (1f - right)) * 0.5f;
            offsetX = (0.5f - centre) * width;
            figureW = figW * width;
            return true;
        }

        /// <summary>The UV cell of frame index (0-based, left to right then top to bottom). A mirrored sprite uses a negative width.</summary>
        public static void Cell(int frameIndex, int columns, int rows, bool mirror, out float x, out float y, out float w, out float h)
        {
            int cols = Math.Max(1, columns);
            int rws = Math.Max(1, rows);
            int col = frameIndex % cols;
            int row = frameIndex / cols;
            float cw = 1f / cols;
            float ch = 1f / rws;
            y = 1f - (row + 1) * ch;
            h = ch;
            if (mirror) { x = (col + 1) * cw; w = -cw; }
            else { x = col * cw; w = cw; }
        }
    }
}
