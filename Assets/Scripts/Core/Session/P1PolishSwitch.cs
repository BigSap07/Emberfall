namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE P1 POLISH SWITCH: five presentation fixes on the A2 screens. The Hub's small text (rail captions, nav captions and
    /// map labels) is set at 22, the Events Track spreads its quests and keeps the progress figure on one line, and the
    /// Marksman role chip is drawn with a light plate and a dark mark so the mark reads. ON by default; define
    /// EMBERFALL_P1POLISH_OFF to build every one of those places as it was before this pass (the same opt-out shape as
    /// IconsPaintedSwitch). The field is writable so the harness and the capture targets can force it; whatever sets it
    /// puts it back.
    ///
    /// OFF IS THE OLD LAYOUT, EXACTLY. Each call site asks this switch and falls back to the old size, rect or colour.
    /// The switch is a presentation preference of the build: it reads nothing from a save, writes nothing to one, and
    /// never reaches a fight, a price or a reward.
    /// </summary>
    public static class P1PolishSwitch
    {
#if EMBERFALL_P1POLISH_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }
}

namespace Emberfall.Core.Session
{
    /// <summary>
    /// P1 polish, the Marksman role chip: the numbers, as plain functions so the harness can prove the ratio the screens draw.
    /// The painted piece (Resources/Art/UIKit/role_marksman) is a mid-brown line drawing, so no tint can lighten it; the chip
    /// goes light and the mark is darkened by MarkTint instead. MarkMeanRgb is the mean colour of the piece's opaque pixels
    /// (alpha at least 230) read from the png, and ChipFillRgb is A2Kit.Cream.
    /// </summary>
    public static class P1Contrast
    {
        public static readonly int[] MarkMeanRgb = { 128, 91, 56 };
        public static readonly int[] OldChipFillRgb = { 0x4B, 0x2A, 0x16 };   // A2Kit.Ink, what the chip was drawn with
        public static readonly int[] ChipFillRgb = { 0xF6, 0xE7, 0xC8 };      // A2Kit.Cream
        public const float MarkTint = 0.5f;                                   // multiplies the piece's colour (Image.color)
        public const float MinRatio = 4.5f;

        private static double Linear(double v)
        {
            double c = v / 255.0;
            return c <= 0.04045 ? c / 12.92 : System.Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        public static double Luminance(double r, double g, double b)
        {
            return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
        }

        /// <summary>WCAG contrast ratio of two colours given as 0-255 channels, always 1 or more.</summary>
        public static double Ratio(int[] a, double aScale, int[] b)
        {
            double la = Luminance(a[0] * aScale, a[1] * aScale, a[2] * aScale);
            double lb = Luminance(b[0], b[1], b[2]);
            double hi = System.Math.Max(la, lb);
            double lo = System.Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        /// <summary>The mark against the chip as it was drawn before this pass.</summary>
        public static double OldRatio() { return Ratio(MarkMeanRgb, 1.0, OldChipFillRgb); }

        /// <summary>The mark, darkened by MarkTint, against the light chip.</summary>
        public static double NewRatio() { return Ratio(MarkMeanRgb, MarkTint, ChipFillRgb); }
    }
}

namespace Emberfall.Core.Session
{
    /// <summary>
    /// P1 polish, Events detail pane: the arithmetic of EventsGapFit as a plain function, so the harness can run it. The
    /// quest list is cut to whole rows (a row is rowHeight, rows are rowGap apart), and what the pane has left over after
    /// the rows and the offers is returned as one third, the extra gap above the next-up card, under it, and above the offers.
    /// </summary>
    public static class P1Layout
    {
        /// <summary>How many whole rows the quest viewport shows: at least one, never more than are open, never a cut row.</summary>
        public static int RowsShown(float available, int openQuests, float rowHeight, float rowGap)
        {
            if (openQuests <= 0) return 0;
            int fit = (int)System.Math.Floor((available + rowGap) / (rowHeight + rowGap));
            if (fit < 1) fit = 1;
            return System.Math.Min(openQuests, fit);
        }

        /// <summary>The extra gap, 0 when the rows already fill the room. available is the pane height less the room above the
        /// list and the offers block under it.</summary>
        public static float ExtraGap(float available, int openQuests, float rowHeight, float rowGap)
        {
            if (available <= 0f || openQuests <= 0) return 0f;
            int shown = RowsShown(available, openQuests, rowHeight, rowGap);
            float viewport = shown * (rowHeight + rowGap) - rowGap;
            return System.Math.Max(0f, available - viewport) / 3f;
        }
    }
}