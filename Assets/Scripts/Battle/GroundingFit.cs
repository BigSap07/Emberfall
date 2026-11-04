using System;

namespace Emberfall.Battle
{
    /// <summary>The walkable ground of one painted backdrop, as fractions of the PAINTING's height measured from its top:
    /// Top is the line where the floor, road or field starts (below the horizon and below the bases of walls and buildings),
    /// Bottom is the lowest line a unit's feet may be drawn at before the painting's foreground ends.</summary>
    public struct GroundBand
    {
        public readonly float Top;
        public readonly float Bottom;

        public GroundBand(float top, float bottom) { Top = top; Bottom = bottom; }

        public bool Valid { get { return Top > 0.2f && Bottom <= 1f && Bottom - Top >= 0.1f; } }
    }

    /// <summary>Where the backdrop quad goes so its ground band reaches the formation's feet. Sizes are world units of the
    /// orthographic frame, measured DOWN from the frame's top edge.</summary>
    public struct BackdropFit
    {
        /// <summary>False when the cap on the zoom could not bring the band up to the feet: the stage keeps the centred fit.</summary>
        public bool Grounded;
        public float QuadW;
        public float QuadH;
        /// <summary>How far the quad's centre sits ABOVE the frame's centre (the centred fit is 0).</summary>
        public float LiftUp;
        /// <summary>QuadH over the centred fit's height (1 = the painting is not enlarged).</summary>
        public float Zoom;
        /// <summary>Where the band's top and bottom land, as fractions of the frame height from its top.</summary>
        public float BandTopFrame;
        public float BandBottomFrame;
    }

    /// <summary>
    /// GROUNDING-MAPS: the maths that makes the units stand on the painted ground. Free of UnityEngine so the harness proves it
    /// without the editor (GroundingChecks.cs), and the one place the numbers live.
    ///
    /// THE FORMATION KEEPS ITS TABLE. FormationLayout's rows are pinned by the R29 and S4 geometry checks (no body overlap past 0.40
    /// of the smaller body, bars under nobody): the rows are 0.13 apart where the least the checks allow is 0.12, so the ranks
    /// cannot be squeezed into a shallow band. The painting moves instead: its ground band is brought UP to the highest feet by
    /// anchoring the painting low in the frame and, where that is not enough, enlarging it, never past MaxZoom. A backdrop whose
    /// band is already above the feet in the centred fit is left exactly as it was. A backdrop the cap cannot reach keeps the
    /// centred fit and is reported (Grounded false); the harness lists them.
    /// </summary>
    public static class GroundingFit
    {
        /// <summary>The painting is never enlarged past this (its source is about 1920 wide, drawn at about 1920 on screen).</summary>
        public const float MaxZoom = 1.45f;

        /// <summary>The highest feet stand this far (of the frame height) below the band's top line, so a foot never rests on the edge.</summary>
        public const float FootMargin = 0.02f;

        /// <summary>The painting overhangs the frame by this much per side so a camera shake never shows past its edge
        /// (BattleStage.FitBackdrop; the value is the same one).</summary>
        public const float ShakeMargin = 0.30f;

        /// <summary>
        /// The quad for a frame. imageAspect is the painting's width over height (0 = the frame's own). highestFeet and lowestFeet are
        /// the formation's highest and lowest feet as fractions of the frame (the camera viewport) height from its top.
        /// With the switch off, or no band, the caller never gets here: it keeps its own centred fit.
        /// </summary>
        public static BackdropFit Solve(GroundBand band, float imageAspect, float frameW, float frameH, float highestFeet)
        {
            BackdropFit fit = new BackdropFit();
            float needW = frameW + ShakeMargin * 2f;
            float needH = frameH + ShakeMargin * 2f;
            float aspect = imageAspect > 0f ? imageAspect : frameW / frameH;

            float quadH0 = needH;
            float quadW0 = quadH0 * aspect;
            if (quadW0 < needW) { quadW0 = needW; quadH0 = quadW0 / aspect; }

            // The centred fit: the quad's top edge is at (frameH - quadH0) / 2 below the frame's top.
            float top0 = (frameH - quadH0) * 0.5f;
            float bandTop0 = top0 + band.Top * quadH0;
            float target = (highestFeet - FootMargin) * frameH;

            fit.Grounded = true;
            fit.QuadW = quadW0;
            fit.QuadH = quadH0;
            fit.LiftUp = 0f;
            fit.Zoom = 1f;
            float top = top0;

            if (bandTop0 > target)
            {
                // Bring the band's top up to the target. The quad may not leave the frame's far edge bare (its bottom stays at
                // or past frameH + ShakeMargin), which fixes the least height that reaches.
                float d = Math.Max(quadH0, (frameH + ShakeMargin - target) / (1f - band.Top));
                float zoom = d / quadH0;
                if (zoom > MaxZoom)
                {
                    fit.Grounded = false;
                }
                else
                {
                    top = target - band.Top * d;
                    fit.QuadH = d;
                    fit.QuadW = d * aspect;
                    fit.Zoom = zoom;
                    fit.LiftUp = frameH * 0.5f - (top + d * 0.5f);
                }
            }

            if (!fit.Grounded)
            {
                // Reported as the centred fit.
                fit.QuadW = quadW0; fit.QuadH = quadH0; fit.LiftUp = 0f; fit.Zoom = 1f; top = top0;
            }
            fit.BandTopFrame = (top + band.Top * fit.QuadH) / frameH;
            fit.BandBottomFrame = (top + band.Bottom * fit.QuadH) / frameH;
            return fit;
        }

        /// <summary>
        /// The highest and lowest feet of the formation, both teams, as fractions of the VIEWPORT's height from its top (the safe
        /// area is what the table is written against; the viewport is what the quad fills). Read through FormationLayout.Feet, so
        /// the table is never copied here.
        /// </summary>
        public static void FeetRange(BattleFraming.CanvasRect safe, BattleFraming.CanvasRect view, out float highest, out float lowest)
        {
            highest = 1f;
            lowest = 0f;
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < FormationLayout.Count; slot++)
                {
                    BattleFraming.CanvasPoint feet = FormationLayout.Feet(side == 0, slot, safe);
                    float f = (view.YMax - feet.Y) / view.Height;
                    if (f < highest) highest = f;
                    if (f > lowest) lowest = f;
                }
            }
        }
    }
}
