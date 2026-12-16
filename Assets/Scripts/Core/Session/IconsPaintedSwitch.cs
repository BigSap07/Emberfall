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

        // R76: the four marks painted from the R74 and R75 picks (the empty Formation seat plus, the skin and starter offer
        // marks, the Marksman role mark). ON by default; define EMBERFALL_ICONS_NEWMARKS_OFF (or clear NewMarks) for the code
        // glyphs those four places drew before R76, exactly. It only matters while Enabled is on.
#if EMBERFALL_ICONS_NEWMARKS_OFF
        public static readonly bool NewMarksShippedDefault = false;
#else
        public static readonly bool NewMarksShippedDefault = true;
#endif

        public static bool NewMarks = NewMarksShippedDefault;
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
        public const string PlusSeat = "plus_seat";
        public const string OfferSkin = "offer_skin";
        public const string OfferStarter = "offer_starter";
        public const string RoleMarksman = "role_marksman";
        public const string Valor = "valor";

        /// <summary>R76: the mark on an empty Formation seat in place of the code drawn plus, or null with the new marks off.</summary>
        public static string SeatKey()
        {
            return IconsPaintedSwitch.NewMarks ? PlusSeat : null;
        }

        /// <summary>
        /// N1: the Arena Coins mark on the Arena Shop (ArmoryScreen), its purse counter and its price pills: the painted valor
        /// coin the Arena Coins purse already wears elsewhere (ShopDoors), in place of the flat square sigil. With the new
        /// marks off it answers null and the old sigil comes back, exactly.
        /// </summary>
        public static string ArenaCoinKey()
        {
            return IconsPaintedSwitch.NewMarks ? Valor : null;
        }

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

        /// <summary>The Store row mark for an offer that has no card of its own, or null when no painted piece fits.
        /// R76: a skin and a starter offer have their own marks (the starter pact still shows its card where the kit has one).</summary>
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
                case StoreOfferKind.Skin: return IconsPaintedSwitch.NewMarks ? OfferSkin : null;
                case StoreOfferKind.Starter: return IconsPaintedSwitch.NewMarks ? OfferStarter : null;
                default: return null;
            }
        }

        /// <summary>
        /// THE ROLE TABLE (R70): the painted piece the game owns for each of the ten roles, in one place. Marksman has had
        /// its own bow since R76 (role_marksman, the R75 pick); with the new marks off it answers null and its code drawn
        /// arrow stays (the explicit code fallback). Every role is a different piece, so no two roles share a picture. The keys are paths under Resources/Art/UIKit.
        /// </summary>
        public static string RoleKey(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Bulwark: return "items/plate";
                case HeroRole.Vanguard: return "items/helm";
                case HeroRole.Striker: return "items/weapon";
                case HeroRole.Breaker: return "nav_forge";
                case HeroRole.Stalker: return "items/boots";
                case HeroRole.Binder: return "items/accessory";
                case HeroRole.Warden: return "nav_relics";
                case HeroRole.Mender: return "xp_gem";
                case HeroRole.Tinkerer: return "energy";
                case HeroRole.Marksman: return IconsPaintedSwitch.NewMarks ? RoleMarksman : null;
                default: return null;
            }
        }

        /// <summary>Every key the table can answer with, for the harness's file check.</summary>
        public static string[] AllKeys()
        {
            return new[]
            {
                Gold, Shards, Chest, Check, Lock, "nav_campaign", "crown", "xp_gem", "nav_summon", "nav_heroes",
                "hourglass", "nav_pass", "nav_relics",
                "items/plate", "items/helm", "items/weapon", "nav_forge", "items/boots", "items/accessory", "energy",
                PlusSeat, OfferSkin, OfferStarter, RoleMarksman, Valor
            };
        }
    }
}
