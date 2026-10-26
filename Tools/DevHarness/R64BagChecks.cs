using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R64 BAG: the A2 Bag screen proved without Unity. The words and the control rule are plain functions in Core (BagPick)
    /// and are run here; the screen's wiring is read out of the source, the way R62TalentsChecks and R63AlliesChecks do it
    /// (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR64Bag(string contentDir)
        {
            Line("");
            Line("R64 BAG - the A2 Bag screen (one Primary per state, the number rows, the tier diamonds with their word, the switch)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, off through one define, writable for the capture twins, and back after.
            string sw = Read(root, "Assets/Scripts/Core/Session/BagA2Switch.cs");
            Check(BagA2Switch.ShippedDefault, "BAG: the A2 Bag is the shipped default");
            Check(sw.Contains("#if EMBERFALL_BAG_A2_OFF") && sw.Contains("ShippedDefault = false"), "BAG ROLLBACK: EMBERFALL_BAG_A2_OFF gives the old screen back");
            bool was = BagA2Switch.Enabled;
            BagA2Switch.Enabled = false;
            Check(!BagA2Switch.Enabled, "BAG ROLLBACK: the switch is writable for the capture twins");
            BagA2Switch.Enabled = was;
            Check(BagA2Switch.Enabled == was, "BAG: the switch is put back");

            // The control rule: exactly one orange Primary when an item can be worn, none otherwise.
            Check(BagPick.State(false, false) == BagPick.StateNothing && BagPick.State(false, true) == BagPick.StateNothing, "BAG: nothing selected is the empty state");
            Check(BagPick.State(true, false) == BagPick.StateWearable, "BAG: an unworn item is the wearable state");
            Check(BagPick.State(true, true) == BagPick.StateWorn, "BAG: a worn item is the worn state");
            int[] states = { BagPick.StateNothing, BagPick.StateWearable, BagPick.StateWorn };
            for (int i = 0; i < states.Length; i++)
            {
                int primaries = BagPick.HasPrimary(states[i]) ? 1 : 0;
                Check(primaries <= 1, "BAG: state " + states[i] + " carries at most one Primary");
                Check(BagPick.SecondaryCount(states[i]) <= 2, "BAG: state " + states[i] + " carries at most two Secondary buttons");
                Check(primaries + BagPick.SecondaryCount(states[i]) <= 2, "BAG: state " + states[i] + " carries at most two buttons in all");
            }
            Check(BagPick.HasPrimary(BagPick.StateWearable) && !BagPick.HasPrimary(BagPick.StateWorn) && !BagPick.HasPrimary(BagPick.StateNothing),
                  "BAG: EQUIP is the Primary only for an item nobody wears");
            Check(BagPick.SecondaryCount(BagPick.StateWorn) == 2, "BAG: a worn item offers UNEQUIP and CHANGE HERO as the two Secondary buttons");
            Check(BagPick.EquipLabel == "EQUIP" && BagPick.UnequipLabel == "UNEQUIP" && BagPick.ChangeLabel == "CHANGE HERO", "BAG: the three control words");

            // The words.
            Check(BagPick.CountText(1) == "1 item" && BagPick.CountText(12) == "12 items" && BagPick.CountText(0) == "0 items", "BAG: the count reads 1 item, 12 items, 0 items");
            Check(BagPick.TierWord("ROUGH") == "Rough" && BagPick.TierWord("PLATE") == "Plate" && BagPick.TierWord("") == "", "BAG: the tier word is sentence case");
            Check(BagPick.ArmorLine("Rough", "Helm") == "A rough helm.", "BAG: the armor line reads A rough helm.");
            Check(BagPick.ArmorLine("Plate", "Accessory I") == "A plate accessory I." && BagPick.ArmorLine("Honed", "Accessory II") == "A honed accessory II.",
                  "BAG: the armor line lowers the slot name but keeps a roman numeral in capitals");
            Check(BagPick.RelicLine("") == "A relic. One hero wears it." && BagPick.RelicLine("Heals 5%") == "Heals 5%", "BAG: a relic says its own rule, else a plain statement");
            Check(BagPick.WearerLine("Mira") == "Worn by Mira" && BagPick.WearerLine("") == "Not equipped" && BagPick.WearerLine(null) == "Not equipped", "BAG: the wearer line");
            Check(BagPick.EmptyHint(true) == "Relics are bought at the Relic Shop." && BagPick.EmptyHint(false) == "Armor drops from stage clears.",
                  "BAG: the empty hints keep the old words");
            Check(BagPick.RowsShown(0) == 0 && BagPick.RowsShown(3) == 3 && BagPick.RowsShown(4) == 4 && BagPick.RowsShown(9) == BagPick.MaxStatRows && BagPick.RowsShown(-2) == 0,
                  "BAG: the card shows at most " + BagPick.MaxStatRows + " number rows");
            Check(BagPick.MoreLine(null) == "" && BagPick.MoreLine(new List<string>()) == "" && BagPick.MoreLine(new List<string> { "a", "b" }) == "Also a, b", "BAG: the rest of the rolls is one line");

            // Sizes the screen must keep.
            Check(BagPick.RailMinWidth >= 96f && BagPick.TouchMin >= 48f, "BAG: the rail is at least 96 wide and a touch target at least 48");

            // The wiring: the old Build stays, the A2 half sits beside it, the shared picker and actions are untouched.
            string screen = Read(root, "Assets/Scripts/UI/Screens/InventoryScreen.cs");
            string a2 = Read(root, "Assets/Scripts/UI/Screens/InventoryScreenA2.cs");
            Check(screen.Contains("sealed partial class InventoryScreen") && screen.Contains("if (BagA2Switch.Enabled) { BuildA2(); return; }"),
                  "WIRING: Build takes the A2 half only while the switch is on, the old Build follows it unchanged");
            Check(screen.Contains("if (_a2) { OnShowA2(); return; }") && screen.Contains("if (_a2) { RebuildA2(); return; }"), "WIRING: OnShow and RebuildAll branch to the A2 half");
            Check(screen.Contains("private void OpenPicker(") && screen.Contains("private void OnPickerAssign(") && screen.Contains("private void OnPickerUnassign("),
                  "WIRING: the hero picker and its assign and unassign paths are the shared code, not copied");
            Check(a2.Contains("OpenPicker(") || a2.Contains("OpenArmorPicker("), "WIRING: the A2 controls open the same picker");
            Check(a2.Contains("OnPickerUnassign()") && screen.Contains("App.Session.UnequipArmor(wearer, piece.Slot)") && screen.Contains("App.Session.UnassignRelic(holder)"),
                  "WIRING: UNEQUIP goes through the shared OnPickerUnassign, which calls the session's UnequipArmor and UnassignRelic");
            Check(a2.Contains("public override bool SlimTopBar") && a2.Contains("SlimTopBar { get { return _a2; } }"), "WIRING: the shared top bar slims to Gold and Shards only while the A2 Bag is up");

            // Node names the coach and the tests look for.
            Check(a2.Contains("UIBuilder.Node(\"Header\", Root)") && a2.Contains("UIBuilder.Node(\"Back\", header)"), "WIRING: the back disc keeps its node name Header/Back");
            Check(a2.Contains("UIBuilder.Node(\"Rail\" + index, _a2Tabs)"), "WIRING: the rail tabs keep the names Rail0 and up");
            Check(a2.Contains("UIBuilder.Node(\"Detail\", inner)") && a2.Contains("UIBuilder.Node(\"Cell_\" + key, _a2Grid)"), "WIRING: the card keeps the name Detail and the grid cells Cell_<key>");
            Check(a2.Contains("\"Equip\""), "WIRING: the EQUIP control keeps its node name");

            // The look: painted tiles and badges first, the A2 fonts, the diamonds, no bars, no new art.
            Check(a2.Contains("ItemTile.ForRelic") && a2.Contains("ItemTile.ForArmor"), "LOOK: the grid uses the existing painted item tiles");
            Check(a2.Contains("A2Kit.Emblem"), "LOOK: the aspect strip uses the painted aspect badges");
            Check(a2.Contains("TextureLab.Diamond(48)") && a2.Contains("TierWord"), "LOOK: the tier is diamonds with the word beside them");
            Check(a2.Contains("A2Kit.BodyBold") && a2.Contains("A2Kit.Display") && a2.Contains("A2Kit.Body"), "LOOK: Lilita One for numbers and buttons, Nunito for the body");
            Check(!a2.Contains("StatBar") && !a2.Contains("fillAmount"), "LOOK: the number rows have no bars");
            Check(!a2.Contains("Resources.Load") && !a2.Contains("Sprite.Create") && a2.Contains("A2Icons.Img("), "LOOK: no new art is loaded by the Bag, icons come through A2Icons (painted first)");
            Check(!a2.Contains("RankCard") && !a2.Contains("DustPill"), "LOOK: no rank card and no Dust pill in the A2 Bag");

            // Sizes written in the source.
            int smallest = R61SmallestSize(a2);
            Check(smallest >= 22, "SIZE: the smallest label size written in the A2 Bag is " + smallest + " (floor 22)");
            Check(a2.Contains("A2RailWidth = 112f") && a2.Contains("A2RailTabHeight = 84f") && a2.Contains("A2ButtonHeight = 76f") && a2.Contains("A2MinTile = 140f"),
                  "SIZE: the rail is 112 wide, a tab 84 high, a button 76 high and a tile 140 or more, all above 48");

            // Nothing the Bag does changes a rule: the A2 half reads and words, the actions are the session's.
            string[] banned = { "Random.", "UnityEngine.Random", "RequestSave(", "Profile.Gold +=", "Profile.Shards +=", "SpendGold(", "AddGold(" };
            string hits = "";
            for (int i = 0; i < banned.Length; i++) if (a2.Contains(banned[i])) hits += banned[i] + " ";
            Check(hits.Length == 0, "WIRING: the A2 half reads no random, grants nothing and spends nothing itself" + (hits.Length > 0 ? " (found " + hits.Trim() + ")" : ""));

            string[] files =
            {
                "Assets/Scripts/Core/Session/BagA2Switch.cs", "Assets/Scripts/UI/Screens/InventoryScreenA2.cs", "Assets/Scripts/UI/Screens/InventoryScreen.cs",
                "Tools/DevHarness/R64BagChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R64 files");
        }
    }
}
