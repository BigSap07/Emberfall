namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE SUMMON A2 SWITCH (N1): the Rift (SummonScreen) drawn to the A2 language. A round back disc and the word RIFT on
    /// the left, the shared top bar slimmed to Gold and Lilies on the right, the painted rift portal turning on the
    /// backdrop (the same sprite the summon sequence grows behind its light), and one cream plate under it holding what
    /// the next pull does, the odds, the two pull buttons and the opening guarantee. ON by default; define
    /// EMBERFALL_SUMMON_A2_OFF to build the screen as it was before N1 (the same opt-out shape as BagA2Switch). The field
    /// is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD SCREEN, EXACTLY. SummonScreen takes its old Build path when this is off, hides the shared top bar
    /// and draws its own currency strip and the two flat rings, as before. The switch is a presentation preference of the
    /// build: it reads nothing from a save, writes nothing to one, and changes no price, no odds and no rule. A pull is
    /// still GameSession.Summon in a loop, saved as before, and the reveal is still SummonSequence.
    /// </summary>
    public static class SummonA2Switch
    {
#if EMBERFALL_SUMMON_A2_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the A2 Rift SAYS and which control leads, as plain functions so the harness can prove it without an engine.
    /// Nothing here decides a game rule: what a pull costs, what it can draw and how the opening guarantee counts are
    /// GameSession's (SummonCost, Summon, PityGuaranteedSummons). This words them and picks the control.
    /// </summary>
    public static class SummonPick
    {
        /// <summary>What the purse can pay for. Exactly one holds.</summary>
        public const int StateBoth = 0;      // one pull and ten pulls are both affordable
        public const int StateOneOnly = 1;   // one pull is affordable, ten are not
        public const int StateNone = 2;      // not even one pull is affordable

        /// <summary>The smallest a touch target may be, and the smallest text, at the 1920x1080 reference.</summary>
        public const float TouchMin = 48f;
        public const int TextMin = 22;

        /// <summary>
        /// How far a disabled PULL greys when it is disabled only for want of Lilies. It stays orange (a low mix), as the
        /// language doc's rule for a Primary that waits on a currency. The ten-pull, a Secondary, keeps the default.
        /// </summary>
        public const float PrimaryWaitingMix = 0.3f;

        /// <summary>How many pulls the ten-pull is.</summary>
        public const int TenCount = 10;

        /// <summary>Which state the purse is in for a unit price. A price of zero or less is always affordable.</summary>
        public static int State(long unitCost, long lilies)
        {
            if (!Affordable(unitCost, lilies)) return StateNone;
            return Affordable(unitCost * TenCount, lilies) ? StateBoth : StateOneOnly;
        }

        public static bool Affordable(long cost, long lilies)
        {
            return lilies >= cost;
        }

        /// <summary>The single pull always leads: the one orange Primary on the screen, enabled or waiting.</summary>
        public static bool OneIsPrimary(int state)
        {
            return true;
        }

        /// <summary>The ten-pull is never the Primary: it stays a Secondary beside the single pull, in every state.</summary>
        public static bool TenIsPrimary(int state)
        {
            return false;
        }

        /// <summary>True when the single pull can be tapped.</summary>
        public static bool OneEnabled(int state)
        {
            return state != StateNone;
        }

        /// <summary>True when the ten-pull can be tapped.</summary>
        public static bool TenEnabled(int state)
        {
            return state == StateBoth;
        }

        /// <summary>The disabled mix for the single pull: it stays orange while it waits on Lilies.</summary>
        public static float OneDisabledMix(int state)
        {
            return state == StateNone ? PrimaryWaitingMix : 0.65f;
        }

        public static string OneLabel { get { return "PULL"; } }
        public static string TenLabel { get { return "PULL X10"; } }
        public static string TitleWord { get { return "RIFT"; } }

        /// <summary>The line on a pull button: the price, or the shortfall when it cannot be paid. Same words the old screen used.</summary>
        public static string CostText(long cost, long lilies)
        {
            return Affordable(cost, lilies) ? cost.ToString() : "NEED " + (cost - lilies) + " MORE";
        }

        /// <summary>How many pulls of the opening guarantee are left (never below zero).</summary>
        public static int GuaranteeLeft(int totalSummons, int cap)
        {
            int left = cap - totalSummons;
            return left < 0 ? 0 : left;
        }

        /// <summary>How full the guarantee bar is, 0 to 1. A guarantee of zero pulls reads as full.</summary>
        public static float GuaranteeRatio(int totalSummons, int cap)
        {
            if (cap <= 0) return 1f;
            int used = totalSummons < cap ? totalSummons : cap;
            if (used < 0) used = 0;
            return used / (float)cap;
        }

        /// <summary>The small print under the bar. Same words the old screen used.</summary>
        public static string GuaranteeText(int left)
        {
            if (left > 0)
                return "OPENING GUARANTEE  -  " + left
                     + (left == 1 ? " PULL LEFT THAT CANNOT DUPLICATE" : " PULLS LEFT THAT CANNOT DUPLICATE");
            return "OPENING GUARANTEE SPENT  -  PULLS NOW DRAW FROM THE FULL POOL";
        }
    }
}
