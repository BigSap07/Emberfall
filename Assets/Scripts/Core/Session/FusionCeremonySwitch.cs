namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE FUSION CEREMONY SWITCH (F1). With it on, a conversion on the Fusion page is committed by holding the Primary
    /// and is then played by CeremonyPlayer: the spent bodies gather, the room tints to the result's aspect, a flash, the
    /// new five-star with its name, aspect and stars, then one tag and one CONTINUE. ON by default; define
    /// EMBERFALL_FUSION_CEREMONY_OFF to build the page as it was before (one tap converts, a toast says what came out).
    /// The field is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    ///
    /// PRESENTATION ONLY. GameSession.Convert decides the result before the ceremony starts, with the same bodies, the
    /// same seed and the same pool as the old tap, and the save is written at once (GameApp.SaveNow), so killing the
    /// app mid-ceremony leaves the result already on disk. The ceremony never decides, rolls, prices or grants anything.
    /// </summary>
    public static class FusionCeremonySwitch
    {
#if EMBERFALL_FUSION_CEREMONY_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>The four parts of a ceremony. Commit happens on the page that owns the action, before the ceremony's own
    /// clock starts; the other three are what CeremonyPlayer draws.</summary>
    public enum CeremonyPhase
    {
        Commit,
        Charge,
        Reveal,
        Aftermath,
    }

    /// <summary>
    /// The ceremony's clock, as plain numbers so the harness can prove them. Times are seconds on the ceremony's own
    /// clock, which starts the moment the hold completes and the game action has run; the hold itself (CommitHold) comes
    /// before it, so the whole of it, hold included, is TotalWithHold, about 3.5 seconds.
    ///
    /// Shared by every ceremony (F1 Fusion now, F2 Ascension later). Nothing here knows what is being revealed.
    /// </summary>
    public static class CeremonyTiming
    {
        /// <summary>How long the Primary is held before the action runs. Releasing earlier cancels at no cost.</summary>
        public const float CommitHold = 0.6f;

        /// <summary>Charge: the inputs lift off their places.</summary>
        public const float LiftEnd = 0.45f;
        /// <summary>Charge: the inputs have reached the centre and the backdrop is fully tinted.</summary>
        public const float GatherEnd = 1.05f;
        /// <summary>Charge ends in one beat of near silence: the music is ducked and nothing new happens.</summary>
        public const float HushStart = 1.05f;
        /// <summary>Reveal starts with the flash.</summary>
        public const float FlashAt = 1.4f;
        /// <summary>The flash is at its brightest; the result is already in place behind it.</summary>
        public const float FlashPeak = 1.52f;
        /// <summary>The flash has gone.</summary>
        public const float FlashEnd = 1.8f;
        /// <summary>The name lands.</summary>
        public const float NameAt = 1.85f;
        /// <summary>The aspect line lands.</summary>
        public const float AspectAt = 2.0f;
        /// <summary>The first star stamps in; the rest follow StarGap apart.</summary>
        public const float StarsAt = 2.15f;
        public const float StarGap = 0.1f;
        /// <summary>The tag and the one Primary appear. The aftermath waits for the player.</summary>
        public const float AftermathAt = 2.9f;
        /// <summary>A tap skips to the end state only after this long, so the finger lifting off the hold is never a skip.</summary>
        public const float SkipAfter = 0.8f;

        /// <summary>The hold plus the played part, up to the moment the aftermath is showing.</summary>
        public const float TotalWithHold = CommitHold + AftermathAt;

        /// <summary>Which part of the ceremony is showing at time t on its own clock. Before zero is still the commit.</summary>
        public static CeremonyPhase PhaseAt(float t)
        {
            if (t < 0f) return CeremonyPhase.Commit;
            if (t < FlashAt) return CeremonyPhase.Charge;
            if (t < AftermathAt) return CeremonyPhase.Reveal;
            return CeremonyPhase.Aftermath;
        }

        /// <summary>Whether a tap at time t skips to the end state.</summary>
        public static bool CanSkip(float t)
        {
            return t >= SkipAfter && t < AftermathAt;
        }

        /// <summary>The ring's fill for a hold this many seconds long, 0 to 1.</summary>
        public static float HoldFill(float held)
        {
            if (held <= 0f) return 0f;
            if (held >= CommitHold) return 1f;
            return held / CommitHold;
        }

        /// <summary>Whether a hold this long commits the action.</summary>
        public static bool HoldCommits(float held)
        {
            return held >= CommitHold;
        }

        /// <summary>How many of a result's stars are showing at time t.</summary>
        public static int StarsShown(float t, int stars)
        {
            if (stars <= 0 || t < StarsAt) return 0;
            int n = 1 + (int)System.Math.Floor((t - StarsAt) / StarGap);
            return n < stars ? n : stars;
        }

        /// <summary>Whether the near silent beat is on at time t: from the end of the gather to the flash.</summary>
        public static bool InHush(float t)
        {
            return t >= HushStart && t < FlashAt;
        }

        /// <summary>The aftermath's tag. A duplicate is named as such, because a duplicate is what an ascension spends.</summary>
        public static string Tag(bool isNew)
        {
            return isNew ? "NEW" : "DUPLICATE";
        }
    }
}
