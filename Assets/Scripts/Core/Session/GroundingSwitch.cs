using System;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE GROUNDING SWITCH (GROUNDING-MAPS): battle units stand ON the painted backdrop. ON by default; define
    /// EMBERFALL_GROUNDING_OFF to build the battle with the look it had before: the painting centred in the frame and the
    /// old blob under each unit (the same opt-out shape as HeroIdleSwitch). The field is writable so the harness and the
    /// capture targets can force it; whatever sets it puts it back.
    ///
    /// Two things sit behind the one switch. (1) The painting is re-fitted so the ground band of its own backdrop
    /// (its "groundBands" entry in the presentation data) reaches up to the highest feet of the formation, where the centred fit would leave
    /// the back rank's feet on the buildings and walls. (2) A soft contact shadow under every unit's feet.
    ///
    /// OFF IS THE OLD LOOK, EXACTLY. The backdrop quad takes the size and place it always had, and the unit's blob keeps its
    /// old footprint and its old alpha. Presentation only: it reads nothing from a save, writes nothing to one, and never
    /// reaches a fight, so no stat, kit, turn order or combat number can move.
    /// </summary>
    public static class GroundingSwitch
    {
#if EMBERFALL_GROUNDING_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }
}
