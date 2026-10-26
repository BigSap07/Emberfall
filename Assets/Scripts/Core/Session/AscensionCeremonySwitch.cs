namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE ASCENSION CEREMONY SWITCH (F2). With it on, an ascension on the Fusion page's ASCEND tab is committed by holding
    /// the Primary and is then played by CeremonyPlayer, the same player F1 built for conversion: the spent copies gather
    /// and dissolve into the hero, who stays centre stage on its idle loop; a new tier star ignites with an aspect pulse;
    /// the tier, the tier level (back to 1), the tier cap and the power turn from before to after; the talent the tier
    /// opens lights up in the same moment; then one tag and one CONTINUE. ON by default; define
    /// EMBERFALL_ASCENSION_CEREMONY_OFF to build the tab as it was before (one tap ascends, a toast says so).
    /// The field is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    ///
    /// PRESENTATION ONLY. GameSession.Ascend decides the step before the ceremony starts, exactly as the old tap did, and
    /// the save is written at once (GameApp.SaveNow), so killing the app mid-ceremony leaves the ascension already on disk.
    /// The ceremony never decides, prices, grants or spends anything: every number it shows was read off the hero and
    /// GameSession.PreviewAscension by the page.
    /// </summary>
    public static class AscensionCeremonySwitch
    {
#if EMBERFALL_ASCENSION_CEREMONY_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// The extra beats an ascension adds to CeremonyTiming's shared clock. The charge, hush, flash and aftermath are the
    /// shared ones; what differs is that the hero is on stage from the first frame, and that the reveal is a promotion
    /// rather than a face.
    /// </summary>
    public static class AscensionTiming
    {
        /// <summary>The hero, its name, aspect and stars, and the before figures are all showing by this time.</summary>
        public const float StageIn = 0.35f;
        /// <summary>The new tier star ignites, with the aspect pulse, at the flash's peak.</summary>
        public const float IgniteAt = CeremonyTiming.FlashPeak;
        /// <summary>The tier, tier level, cap and power turn to their after figures, and the talent the tier opens lights,
        /// all in this one moment.</summary>
        public const float PromoteAt = CeremonyTiming.NameAt;
        /// <summary>How bright the flash gets: lower than a fusion's, because the hero is already on stage behind it.</summary>
        public const float FlashAlpha = 0.6f;

        /// <summary>The aftermath's tag for an ascension.</summary>
        public const string Tag = "ASCENDED";

        /// <summary>The line inside the tag.</summary>
        public static string TagNote(int toTier)
        {
            return "TIER " + toTier + " REACHED";
        }

        /// <summary>Whether the new tier star is lit at time t.</summary>
        public static bool Ignited(float t)
        {
            return t >= IgniteAt;
        }

        /// <summary>Whether the figures show their after values at time t.</summary>
        public static bool Promoted(float t)
        {
            return t >= PromoteAt;
        }
    }
}
