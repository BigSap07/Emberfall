using Emberfall.Core.Data;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE PAINTED ICONS SWITCH (R67): the A2 screens draw the painted icons the game already owns (the currency
    /// marks, the chest, the check and padlock, the order and offer marks) where they used to draw small flat glyphs
    /// from TextureLab. ON by default; define EMBERFALL_ICONS_PAINTED_OFF to build the A2 screens with the old glyphs
    /// (the same opt-out shape as OrdersA2Switch). The field is writable so the harness and the capture targets can
    /// force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD GLYPHS, EXACTLY. Every call site asks IconsPick for a key and the loader for the sprite; with the
    /// switch off the loader answers null, and null always means "draw the old glyph in its old tint at its old size".
    /// The switch is a presentation preference of the build: it reads nothing from a save, writes nothing to one, and
    /// never reaches a fight.
    /// </summary>
    public static class IconsPaintedSwitch
    {
#if EMBERFALL_ICONS_PAINTED_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// WHICH PAINTED PIECE STANDS FOR WHICH MEANING on the A2 screens, as plain strings, so the harness can prove every
    /// key has a file and the old glyphs come back with the switch off. A key is a path under Resources/Art/UIKit/
    /// without the extension. A meaning with no fitting painted piece answers null: that glyph stays as it is and is on
    /// the NEEDS PAINTED ICONS list. Nothing here decides a game rule.
    /// </summary>
    public static class IconsPick
    {
        public const string Gold = "gold";
        public const string Shards = "shards";
        public const string Chest = "chest";
        public const string Check = "check";
        public const string Lock = "lock";

        /// <summary>The Orders row mark by order kind. Spend gold (and anything unnamed) is the gold stack.</summary>
        public static string OrderKey(OrderKind kind)
        {
            switch (kind)
            {
                case OrderKind.Waves: return "nav_campaign";
                case OrderKind.Stage: return "crown";
                case OrderKind.Level: return "xp_gem";
                case OrderKind.Summon: return "nav_summon";
                case OrderKind.Arena: return "nav_heroes";
                default: return Gold;
            }
        }

        /// <summary>The Store row mark for an offer that has no card of its own, or null when no painted piece fits
        /// (the starter pact has a card, a skin has no fitting mark).</summary>
        public static string OfferKey(StoreOfferKind kind)
        {
            switch (kind)
            {
                case StoreOfferKind.Pack: return Chest;
                case StoreOfferKind.Ledger: return "hourglass";
                case StoreOfferKind.Growth: return Shards;
                case StoreOfferKind.Pass: return "nav_pass";
                case StoreOfferKind.Contract: return "nav_heroes";
                case StoreOfferKind.RelicChoice: return "nav_relics";
                default: return null;
            }
        }

        /// <summary>Every key the table can answer with, for the harness's file check.</summary>
        public static string[] AllKeys()
        {
            return new[]
            {
                Gold, Shards, Chest, Check, Lock, "nav_campaign", "crown", "xp_gem", "nav_summon", "nav_heroes",
                "hourglass", "nav_pass", "nav_relics"
            };
        }
    }
}
