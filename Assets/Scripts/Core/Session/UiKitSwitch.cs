using System;
using System.Collections.Generic;
using Emberfall.Core.Data;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE UI KIT SWITCH (R20, default flipped in R26): the generated art kit that skins the Hub, the Battle
    /// HUD, the Store, the Hero screen, Victory and Summon. ON by default; define EMBERFALL_UIKIT_OFF to
    /// build the old look (the same opt-out shape as EMBERFALL_STORE_OFF and EMBERFALL_SINKS_OFF). The
    /// field is writable so the harness and the capture targets can force it; whatever sets it puts it
    /// back. ShippedDefault is what this compile ships, so a capture restores to it and not to a literal.
    ///
    /// OFF IS THE OLD LOOK, EXACTLY. Every lookup in UiKitMap answers null while this is off, and every
    /// call site treats null as "draw what was always drawn", so with the switch off no kit sprite is
    /// loaded, no tint changes, no ornament is skipped and no layout moves. The switch is a presentation
    /// preference of the build: it reads nothing from a save, writes nothing to one, and never reaches
    /// a fight.
    /// </summary>
    public static class UiKitSwitch
    {
#if EMBERFALL_UIKIT_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// WHICH KIT PIECE DRAWS WHICH SURFACE, as plain strings, so the harness can prove every mapping
    /// and the rollback without an engine. Every method returns null while UiKitSwitch is off, and null
    /// also means "no piece for this one": the caller then draws what it drew before. A key is a path
    /// under Resources/Art/UIKit/ without the extension; UiKit (the engine half) loads it.
    ///
    /// The tables are the single place a slot or an id meets a piece. Nothing else in the UI names a kit
    /// file, so a swap is one line here.
    /// </summary>
    public static class UiKitMap
    {
        /// <summary>Resources path of the folder every key lives under.</summary>
        public const string Folder = "Art/UIKit/";

        /// <summary>Resources path of the ability atlas map (a .json): "hero__ability" to its cell in
        /// ability_atlas.png. The 254 abilities share 109 icons, so they are one texture, not 254 files.</summary>
        public const string AtlasMapPath = "Art/UIKit/ability_atlas_map";

        // HudSkin slot names (the Hub's frame) to a kit piece.
        private static readonly Dictionary<string, string> HudSlots = new Dictionary<string, string>
        {
            { "hud_nav_heroes", "nav_heroes" },
            { "hud_nav_bag", "nav_relics" },
            { "hud_nav_summon", "nav_summon" },
            { "hud_nav_guild", "nav_guild" },
            { "hud_nav_campaign", "nav_campaign" },
            { "hud_nav_store", "nav_store" },
            { "hud_nav_pass", "nav_pass" },
            { "hud_nav_forge", "nav_forge" },
            { "hud_rail_more", "nav_settings" },
            { "hud_chest", "chest" },
            { "hud_close", "close_x" },
        };

        // EmberforgeArt slot names (the shared surfaces) to a kit piece. A slot that is not here keeps
        // its baked sprite when the kit is on.
        private static readonly Dictionary<string, string> ForgeSlots = new Dictionary<string, string>
        {
            { "forge_panel", "panel_large" },
            { "forge_panel_plain", "panel_small" },
            { "forge_btn_primary", "btn_primary" },
            { "forge_btn_primary_down", "btn_primary" },
            { "forge_btn_secondary", "btn_secondary" },
            { "forge_btn_secondary_down", "btn_secondary" },
            { "forge_btn_disabled", "btn_disabled" },
            // The generic pill (battle callout, turn order, the chest's bubble) is the kit's dark plate
            // with the gold line. The currency pill's own plate has a coin socket painted into its left
            // end, so only CurrencyPill asks for it, by the name below.
            { "forge_pill", "btn_secondary" },
            { "forge_pill_currency", "pill_currency" },
            // R26: the filigree corner (top-left; the UI mirrors it into the other three). Drawn by
            // Tools/uikit-polish-gen.py. With the kit off the slot keeps its baked diamond.
            { "forge_ornament", "corner_ornament" },
            { "forge_tab_on", "tab_on" },
            { "forge_tab_off", "tab_off" },
            { "forge_disc", "btn_round" },
            { "forge_disc_down", "btn_round" },
        };

        // Currency icons by the name the code uses for the purse.
        private static readonly Dictionary<string, string> Currencies = new Dictionary<string, string>
        {
            { "gold", "gold" },
            { "shards", "shards" },
            { "dust", "dust" },
            { "valor", "valor" },
            { "coda", "coda" },
            { "slag", "slag" },
            { "energy", "energy" },
            { "echo", "hourglass" },
        };

        // R44: small glyphs and item marks by the name the call site asks for. Painted in colour, so a call
        // site draws them white; with the kit off none of them is asked for and the old shape is drawn.
        // The road_* pieces: idle, dust, slag and hero are the four free reward kinds of the Wayfarer's Road. gold, energy,
        // summon, chest and relic match no reward kind yet: they load, nothing draws them.
        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            { "item_weapon", "items/weapon" },
            { "item_helm", "items/helm" },
            { "item_plate", "items/plate" },
            { "item_boots", "items/boots" },
            { "item_accessory", "items/accessory" },
            // R45: one mark per aspect set, drawn on the Armory and Quartermaster armor cards.
            { "set_ember", "items/set_ember" },
            { "set_tide", "items/set_tide" },
            { "set_verdant", "items/set_verdant" },
            { "set_gale", "items/set_gale" },
            { "set_umbra", "items/set_umbra" },
            { "set_lumen", "items/set_lumen" },
            { "rift_portal", "rift_portal" },
            { "xp_gem", "xp_gem" },
            { "avatar_ring", "avatar_ring" },
            { "crown", "crown" },
            { "lock", "lock" },
            { "check", "check" },
            { "pip_lit", "pip_lit" },
            { "pip_unlit", "pip_unlit" },
            { "echo_pip", "echo_pip" },
            { "mannequin", "mannequin" },
            { "road_gold", "road/gold" },
            { "road_dust", "road/dust" },
            { "road_energy", "road/energy" },
            { "road_summon", "road/summon" },
            { "road_chest", "road/chest" },
            { "road_relic", "road/relic" },
            { "road_idle", "road/idle" },
            { "road_slag", "road/slag" },
            { "road_hero", "road/hero" },
            // R76: six painted pieces from the R74 and R75 picks. plus_seat is drawn on an empty Formation seat,
            // offer_skin and offer_starter on a Store row with no card, role_marksman as the Marksman role mark
            // (all through IconsPick). order_idle, road_banner and portrait_frame load and are checked; nothing draws
            // them (cosmetic tiers stay 2 h idle, no content change).
            { "plus_seat", "plus_seat" },
            { "order_idle", "order_idle" },
            { "offer_skin", "offer_skin" },
            { "offer_starter", "offer_starter" },
            { "road_banner", "road_banner" },
            { "portrait_frame", "portrait_frame" },
            { "role_marksman", "role_marksman" },
            // ART-IMPORT: the Recollection mark on Hero Detail, one mark per floor condition (by condition id) and
            // the talent effect marks (TalentsPick.Icon*; Energy keeps road_energy). The 24 gear icons are added
            // below, one per slot and temper.
            { "recollection_tier", "recollection_tier" },
            { "condition_dead_air", "condition_dead_air" },
            { "condition_primed_full", "condition_primed_full" },
            { "condition_no_mending", "condition_no_mending" },
            { "condition_one_of_each", "condition_one_of_each" },
            { "condition_no_menders", "condition_no_menders" },
            { "condition_no_legends", "condition_no_legends" },
            { "talent_damage", "talent_damage" },
            { "talent_heal", "talent_heal" },
            { "talent_ward", "talent_ward" },
            { "talent_buff", "talent_buff" },
            { "talent_debuff", "talent_debuff" },
            { "talent_mark", "talent_mark" },
            { "talent_vulnerable", "talent_vulnerable" },
            { "talent_resist_down", "talent_resist_down" },
            { "talent_stack", "talent_stack" },
            { "talent_dot", "talent_dot" },
        };

        static UiKitMap()
        {
            foreach (ArmorSlot slot in Enum.GetValues(typeof(ArmorSlot)))
                foreach (ArmorTemper temper in Enum.GetValues(typeof(ArmorTemper)))
                {
                    string name = GearIconName(slot, temper);
                    Icons.Add(name, "items/" + name);
                }
        }

        /// <summary>The Icon name of an owned or offered piece: gear_&lt;slot&gt;_&lt;temper&gt;.</summary>
        public static string GearIconName(ArmorSlot slot, ArmorTemper temper)
        {
            return "gear_" + slot.ToString().ToLowerInvariant() + "_" + temper.ToString().ToLowerInvariant();
        }

        /// <summary>The Icon name of a floor condition's mark, by condition id.</summary>
        public static string ConditionIconName(string conditionId)
        {
            return string.IsNullOrEmpty(conditionId) ? null : "condition_" + conditionId;
        }

        /// <summary>The Icon name of a talent effect mark, or null for Energy (drawn from road_energy).</summary>
        public static string TalentIconName(int icon)
        {
            switch (icon)
            {
                case TalentsPick.IconDamage: return "talent_damage";
                case TalentsPick.IconHeal: return "talent_heal";
                case TalentsPick.IconWard: return "talent_ward";
                case TalentsPick.IconBuff: return "talent_buff";
                case TalentsPick.IconDebuff: return "talent_debuff";
                case TalentsPick.IconMark: return "talent_mark";
                case TalentsPick.IconVulnerable: return "talent_vulnerable";
                case TalentsPick.IconResistDown: return "talent_resist_down";
                case TalentsPick.IconStack: return "talent_stack";
                case TalentsPick.IconEnergy: return null;
                default: return "talent_dot";
            }
        }

        // Store offer ids (StoreOffers in the Store) to a card.
        private static readonly Dictionary<string, string> OfferCards = new Dictionary<string, string>
        {
            { "starter_pact", "store/offer_starter_pact" },
            { "weekly_pack", "store/offer_weekly" },
            { "monthly_pack", "store/offer_monthly" },
            { "ember_ledger", "store/offer_ember_ledger" },
            { "growth_fund", "store/offer_growth_fund" },
            { "pass_premium", "store/offer_pass_premium" },
        };

        public static string HudSlot(string slot)
        {
            return Look(HudSlots, slot);
        }

        public static string ForgeSlot(string slot)
        {
            return Look(ForgeSlots, slot);
        }

        public static string Currency(string purse)
        {
            return Look(Currencies, purse == null ? null : purse.ToLowerInvariant());
        }

        public static string Icon(string name)
        {
            return Look(Icons, name);
        }

        public static string OfferCard(string offerId)
        {
            return Look(OfferCards, offerId);
        }

        /// <summary>The header on the Pass tab.</summary>
        public static string PassHeader()
        {
            return UiKitSwitch.Enabled ? "store/header_wayfarers_road" : null;
        }

        /// <summary>The boot splash, the key art shown over the Hub for a moment when the app starts.</summary>
        public static string Splash()
        {
            return UiKitSwitch.Enabled ? "splash" : null;
        }

        /// <summary>One icon per relic id in relics.json.</summary>
        public static string RelicIcon(string relicId)
        {
            if (!UiKitSwitch.Enabled || string.IsNullOrEmpty(relicId)) return null;
            return "relics/" + relicId;
        }

        /// <summary>An ability's icon, whatever the slot (basic, active, passive1). The engine half cuts it
        /// from the ability atlas, so a shared icon is one cell.</summary>
        public static string AbilityIcon(string heroId, string abilityId)
        {
            if (!UiKitSwitch.Enabled || string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(abilityId)) return null;
            return "abilities/" + heroId + "__" + abilityId;
        }

        /// <summary>The aspect badge for an aspect name (Ember, Tide, Verdant, Gale, Umbra, Lumen).</summary>
        public static string AspectBadge(string aspect)
        {
            if (!UiKitSwitch.Enabled || string.IsNullOrEmpty(aspect)) return null;
            return "aspect_" + aspect.ToLowerInvariant();
        }

        /// <summary>R76: the painted backdrop (1024x576) behind the Hero Detail idle loop for an aspect name, or null
        /// (kit off, no aspect). A key is bg/bg_ then the lower case aspect.</summary>
        public static string IdleBackdrop(string aspect)
        {
            if (!UiKitSwitch.Enabled || string.IsNullOrEmpty(aspect)) return null;
            return "bg/bg_" + aspect.ToLowerInvariant();
        }

        /// <summary>The same frame with its centre cut out, for drawing over a portrait.</summary>
        public static string CardFrameOpen(int stars)
        {
            string key = CardFrame(stars);
            return key == null ? null : key + "_open";
        }

        /// <summary>The kit's card frame for a star tier (1 to 5), the backing under a portrait.</summary>
        public static string CardFrame(int stars)
        {
            if (!UiKitSwitch.Enabled) return null;
            int tier = stars < 1 ? 1 : (stars > 5 ? 5 : stars);
            return "card_frame_" + tier;
        }

        /// <summary>Every key a table can answer with, for the harness's file check. Reads the tables
        /// directly, so it answers whatever the switch says.</summary>
        public static List<string> AllTableKeys()
        {
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, string> kv in HudSlots) if (!keys.Contains(kv.Value)) keys.Add(kv.Value);
            foreach (KeyValuePair<string, string> kv in ForgeSlots) if (!keys.Contains(kv.Value)) keys.Add(kv.Value);
            foreach (KeyValuePair<string, string> kv in Currencies) if (!keys.Contains(kv.Value)) keys.Add(kv.Value);
            foreach (KeyValuePair<string, string> kv in Icons) if (!keys.Contains(kv.Value)) keys.Add(kv.Value);
            foreach (KeyValuePair<string, string> kv in OfferCards) if (!keys.Contains(kv.Value)) keys.Add(kv.Value);
            string[] aspects = { "ember", "tide", "verdant", "gale", "umbra", "lumen" };
            for (int i = 0; i < aspects.Length; i++) keys.Add("aspect_" + aspects[i]);
            for (int i = 0; i < aspects.Length; i++) keys.Add("bg/bg_" + aspects[i]);
            for (int i = 1; i <= 5; i++) { keys.Add("card_frame_" + i); keys.Add("card_frame_" + i + "_open"); }
            keys.Add("store/header_wayfarers_road");
            keys.Add("splash");
            return keys;
        }

        /// <summary>The slot names the tables are keyed by, for the harness's rollback sweep.</summary>
        public static List<string> AllHudSlots()
        {
            return new List<string>(HudSlots.Keys);
        }

        public static List<string> AllForgeSlots()
        {
            return new List<string>(ForgeSlots.Keys);
        }

        public static List<string> AllIcons()
        {
            return new List<string>(Icons.Keys);
        }

        public static List<string> AllOfferIds()
        {
            return new List<string>(OfferCards.Keys);
        }

        public static List<string> AllCurrencies()
        {
            return new List<string>(Currencies.Keys);
        }

        private static string Look(Dictionary<string, string> table, string name)
        {
            if (!UiKitSwitch.Enabled || string.IsNullOrEmpty(name)) return null;
            string key;
            return table.TryGetValue(name, out key) ? key : null;
        }
    }
}
