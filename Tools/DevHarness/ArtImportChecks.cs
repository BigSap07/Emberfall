using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// ART IMPORT: the approved picks are in the game and every new piece is found by the name the UI asks for. The kit off
    /// answers no name at all, which is what makes each drawing fall back to the look it had. Pure functions run here; the
    /// wiring is read out of the source.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckArtImport(ContentDatabase content, string contentDir)
        {
            Line("");
            Line("ART IMPORT - 24 gear icons by slot and temper, condition, talent and Recollection marks, four dungeon backdrops");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            string kit = Path.Combine(root, "Assets/Resources/Art/UIKit");

            List<string> names = new List<string>();
            List<string> gear = new List<string>();
            foreach (ArmorSlot slot in Enum.GetValues(typeof(ArmorSlot)))
                foreach (ArmorTemper temper in Enum.GetValues(typeof(ArmorTemper)))
                    gear.Add(UiKitMap.GearIconName(slot, temper));
            names.AddRange(gear);
            for (int i = 0; i < content.FloorConditions.Count; i++)
                names.Add(UiKitMap.ConditionIconName(content.FloorConditions[i].Id));
            for (int icon = 0; icon < TalentsPick.IconCount; icon++)
                if (icon != TalentsPick.IconEnergy) names.Add(UiKitMap.TalentIconName(icon));
            names.Add("recollection_tier");

            Check(gear.Count == 24, "GEAR: six slots and four tempers make 24 names (" + gear.Count + ")");
            Check(UiKitMap.GearIconName(ArmorSlot.AccessoryB, ArmorTemper.Radiant) == "gear_accessoryb_radiant",
                  "GEAR: the name is gear_<slot>_<temper>, lower case");

            bool was = UiKitSwitch.Enabled;
            UiKitSwitch.Enabled = true;
            string unresolved = "", badFile = "";
            for (int i = 0; i < names.Count; i++)
            {
                string key = UiKitMap.Icon(names[i]);
                if (key == null) { unresolved += names[i] + " "; continue; }
                string png = Path.Combine(kit, key + ".png");
                if (!File.Exists(png) || !File.Exists(png + ".meta")) badFile += key + " ";
            }
            bool gearFolder = true;
            for (int i = 0; i < gear.Count; i++) if (UiKitMap.Icon(gear[i]) != "items/" + gear[i]) gearFolder = false;
            UiKitSwitch.Enabled = false;
            string answeredOff = "";
            for (int i = 0; i < names.Count; i++) if (UiKitMap.Icon(names[i]) != null) answeredOff += names[i] + " ";
            UiKitSwitch.Enabled = was;

            Check(unresolved.Length == 0, "KEYS: all " + names.Count + " new names resolve with the kit on" + (unresolved.Length > 0 ? " (not: " + unresolved.Trim() + ")" : ""));
            Check(gearFolder, "GEAR: all 24 resolve to UIKit/items/gear_<slot>_<temper>");
            Check(badFile.Length == 0, "FILES: each resolved key has its png and .meta" + (badFile.Length > 0 ? " (missing: " + badFile.Trim() + ")" : ""));
            Check(answeredOff.Length == 0, "ROLLBACK: with the UI kit off none of them resolves, so every drawing keeps its old look" + (answeredOff.Length > 0 ? " (answered: " + answeredOff.Trim() + ")" : ""));

            // The dungeon backdrops: BattleAssets loads Backgrounds/<environment id>, so a file is all the wiring there is.
            string[] backdrops = { "proving", "deep", "tidal", "coast" };
            string badBackdrop = "";
            for (int i = 0; i < backdrops.Length; i++)
            {
                string png = Path.Combine(root, "Assets/Resources/Backgrounds/" + backdrops[i] + ".png");
                if (!File.Exists(png) || !File.Exists(png + ".meta")) { badBackdrop += backdrops[i] + " "; continue; }
                string meta = File.ReadAllText(png + ".meta");
                if (PngDimR76(png, 16) != 1280 || PngDimR76(png, 20) != 720
                    || !Regex.IsMatch(meta, @"buildTarget: Standalone\r?\n(?:    .*\r?\n)*?    textureFormat: 25")
                    || !Regex.IsMatch(meta, @"buildTarget: Android\r?\n(?:    .*\r?\n)*?    textureFormat: 51")
                    || !meta.Contains("enableMipMap: 0"))
                    badBackdrop += backdrops[i] + " ";
            }
            Check(badBackdrop.Length == 0, "BACKDROPS: proving, deep, tidal and coast are 1280x720 with the Backgrounds import settings" + (badBackdrop.Length > 0 ? " (bad: " + badBackdrop.Trim() + ")" : ""));

            // The wiring.
            string tile = Read(root, "Assets/Scripts/UI/ItemTile.cs");
            Check(tile.Contains("UiKitMap.GearIconName(slot, temper)") && tile.Contains("ItemCard.SlotIcon(slot)"),
                  "GEAR: the one item tile asks for the slot and temper icon first and keeps the slot icon as fallback");
            Check(Read(root, "Assets/Scripts/UI/Screens/TalentsScreenA2.cs").Contains("UiKitMap.TalentIconName(icon)"),
                  "TALENTS: A2Glyph asks for the painted mark before composing the old shapes");
            Check(Read(root, "Assets/Scripts/UI/Screens/GuildFloorScreen.cs").Contains("UiKitMap.ConditionIconName(")
                  && Read(root, "Assets/Scripts/UI/Screens/RecitalScreen.cs").Contains("UiKitMap.ConditionIconName("),
                  "CONDITIONS: the guild floor band and the Labyrinth band panel draw the condition's mark");
            Check(Read(root, "Assets/Scripts/UI/Screens/HeroDetailScreenA2.cs").Contains("\"recollection_tier\""),
                  "RECOLLECTION: the Hero Detail note draws the Recollection mark");

            string[] files =
            {
                "Assets/Scripts/Core/Session/UiKitSwitch.cs", "Assets/Scripts/UI/ItemTile.cs", "Tools/DevHarness/ArtImportChecks.cs",
                "Tools/art-import.py"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string text = Read(root, files[i]);
                if (text.IndexOf((char)0x2014) >= 0 || text.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the art import files");
        }
    }
}
