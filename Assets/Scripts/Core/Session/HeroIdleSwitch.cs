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
