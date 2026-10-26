using System.Collections.Generic;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE BAG A2 SWITCH (R64): the Bag (Inventory) screen drawn to the A2 language. A round back disc and the word BAG on
    /// the left, the shared top bar slimmed to Gold and Shards on the right, one cream panel under them with a lit category
    /// rail, a tan well of item tiles and one detail card (name, what it is, number rows, the tier as four diamonds with its
    /// word, the aspect strip when the item has an aspect, and one control). ON by default; define EMBERFALL_BAG_A2_OFF to
    /// build the screen as it was before R64 (the same opt-out shape as HeroesA2Switch). The field is writable so the
    /// harness and the capture targets can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD SCREEN, EXACTLY. InventoryScreen takes its old Build path when this is off, and the shared top bar
    /// keeps all three pills and the rank card. The switch is a presentation preference of the build: it reads nothing
    /// from a save, writes nothing to one, and changes no item, no stat, no price and no rule. Equipping is still
    /// GameSession.AssignRelic and EquipArmor, saved as before.
    /// </summary>
    public static class BagA2Switch
    {
#if EMBERFALL_BAG_A2_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the A2 Bag SAYS and which control leads, as plain functions so the harness can prove it without an engine.
    /// Nothing here decides a game rule: what an item is, what it rolls and who wears it are PlayerProfile's, ArmorInfo's
    /// and RelicDef's. This words them and picks the control.
    /// </summary>
    public static class BagPick
    {
        /// <summary>The state of the detail card. Exactly one holds.</summary>
        public const int StateNothing = 0;
        public const int StateWearable = 1;
        public const int StateWorn = 2;

        /// <summary>The number rows an item shows (the language doc's cap for a detail card). A piece with more shows the rest as one line.</summary>
        public const int MaxStatRows = 4;

        /// <summary>The narrowest a rail button may be, and the smallest a touch target may be, at the 1920x1080 reference.</summary>
        public const float RailMinWidth = 96f;
        public const float TouchMin = 48f;

        /// <summary>Which state the card is in. Nothing selected shows no control at all.</summary>
        public static int State(bool hasSelection, bool worn)
        {
            if (!hasSelection) return StateNothing;
            return worn ? StateWorn : StateWearable;
        }

        /// <summary>True when the card carries the one orange Primary: only an item that is not worn yet.</summary>
        public static bool HasPrimary(int state)
        {
            return state == StateWearable;
        }

        /// <summary>How many Secondary buttons the card carries: a worn item offers UNEQUIP and CHANGE HERO.</summary>
        public static int SecondaryCount(int state)
        {
            return state == StateWorn ? 2 : 0;
        }

        public static string EquipLabel { get { return "EQUIP"; } }
        public static string UnequipLabel { get { return "UNEQUIP"; } }
        public static string ChangeLabel { get { return "CHANGE HERO"; } }

        /// <summary>"12 items", "1 item": what the filter shows, in one small count.</summary>
        public static string CountText(int count)
        {
            return count + (count == 1 ? " item" : " items");
        }

        /// <summary>The line under the empty grid: where the missing thing comes from. Same words the old screen used.</summary>
        public static string EmptyHint(bool relicFilter)
        {
            return relicFilter ? "Relics are bought at the Relic Shop." : "Armor drops from stage clears.";
        }

        /// <summary>"Rough" from "ROUGH": the tier word in sentence case, beside the diamonds.</summary>
        public static string TierWord(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            string lower = label.ToLowerInvariant();
            return char.ToUpperInvariant(lower[0]) + lower.Substring(1);
        }

        /// <summary>
        /// The one line of what a piece of armor is: "A rough helm." The slot name is the item's own (ArmorInfo.SlotLabel),
        /// lowered, so "Accessory I" reads "A rough accessory I."
        /// </summary>
        public static string ArmorLine(string temperWord, string slotLabel)
        {
            return "A " + (temperWord ?? "").ToLowerInvariant() + " " + SlotWords(slotLabel) + ".";
        }

        /// <summary>The slot name lowered word by word; a roman numeral (I, II, III) keeps its capitals.</summary>
        private static string SlotWords(string slotLabel)
        {
            if (string.IsNullOrEmpty(slotLabel)) return "";
            string[] words = slotLabel.Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                bool roman = words[i].Length > 0;
                for (int c = 0; c < words[i].Length && roman; c++) if (words[i][c] != 'I' && words[i][c] != 'V' && words[i][c] != 'X') roman = false;
                if (!roman) words[i] = words[i].ToLowerInvariant();
            }
            return string.Join(" ", words);
        }

        /// <summary>The one line of what a relic is: its own rule text when it has one, else a plain statement.</summary>
        public static string RelicLine(string rule)
        {
            return string.IsNullOrEmpty(rule) ? "A relic. One hero wears it." : rule;
        }

        /// <summary>"Worn by Mira" or "Not equipped".</summary>
        public static string WearerLine(string heroName)
        {
            return string.IsNullOrEmpty(heroName) ? "Not equipped" : "Worn by " + heroName;
        }

        /// <summary>
        /// The rows shown and the line for the rest. Of <paramref name="total"/> rolls, MaxStatRows are rows; what is left is
        /// the number of extra lines (0, or 1 for a Radiant piece).
        /// </summary>
        public static int RowsShown(int total)
        {
            return total < MaxStatRows ? (total < 0 ? 0 : total) : MaxStatRows;
        }

        public static string MoreLine(IList<string> rest)
        {
            if (rest == null || rest.Count == 0) return "";
            return "Also " + string.Join(", ", new List<string>(rest).ToArray());
        }
    }
}
