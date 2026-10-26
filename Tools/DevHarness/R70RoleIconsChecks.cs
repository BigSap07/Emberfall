using System;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R70 ROLE ICONS: the ten roles drawn from painted pieces the game already owns, proved without Unity. The role table is a
    /// plain function in Core (IconsPick.RoleKey) and is run here against the files under Resources/Art/UIKit; the screens'
    /// wiring is read out of the source, the way R67IconsChecks does it (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR70RoleIcons(string contentDir)
        {
            Line("");
            Line("R70 ROLE ICONS - every role resolves to a painted piece or an explicit code fallback (distinct, files exist, rollback keeps the old glyphs, no art added)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            string kit = Path.Combine(root, "Assets/Resources/Art/UIKit");
            string[] keys = IconsPick.AllKeys();

            string missingFile = "";
            string notListed = "";
            int painted = 0;
            int fallback = 0;
            string fallbackRoles = "";
            string[] seen = new string[16];
            int seenCount = 0;
            bool distinct = true;
            foreach (HeroRole role in Enum.GetValues(typeof(HeroRole)))
            {
                string key = IconsPick.RoleKey(role);
                if (key == null)
                {
                    fallback++;
                    fallbackRoles += role + " ";
                    continue;
                }
                painted++;
                if (!File.Exists(Path.Combine(kit, key + ".png"))) missingFile += role + " ";
                if (Array.IndexOf(keys, key) < 0) notListed += role + " ";
                for (int i = 0; i < seenCount; i++) if (seen[i] == key) distinct = false;
                seen[seenCount++] = key;
            }
            Check(painted + fallback == Enum.GetValues(typeof(HeroRole)).Length, "ROLES: every one of the ten roles either has a painted key or an explicit code fallback");
            Check(missingFile.Length == 0, "ROLES: every painted role key has a png under Resources/Art/UIKit" + (missingFile.Length > 0 ? " (missing " + missingFile.Trim() + ")" : ""));
            Check(notListed.Length == 0, "ROLES: every painted role key is listed in IconsPick.AllKeys" + (notListed.Length > 0 ? " (not listed: " + notListed.Trim() + ")" : ""));
            Check(distinct, "ROLES: no two roles share a painted piece");
            Check(painted == 10 && fallback == 0, "ROLES: all ten roles are painted since R76 gave Marksman its bow (" + painted + " painted, fallback: " + fallbackRoles.Trim() + ")");
            bool marks = IconsPaintedSwitch.NewMarks;
            IconsPaintedSwitch.NewMarks = false;
            string marksmanOff = IconsPick.RoleKey(HeroRole.Marksman);
            string otherOff = IconsPick.RoleKey(HeroRole.Bulwark);
            IconsPaintedSwitch.NewMarks = marks;
            Check(marksmanOff == null && otherOff == "items/plate", "ROLES: with the R76 new marks off only Marksman goes back to its code glyph and the nine other roles are untouched");

            // The screens: one helper draws the role mark through A2Icons, the old glyph code is still there for the fallback.
            string formation = Read(root, "Assets/Scripts/UI/Screens/FormationScreenA2.cs");
            string heroes = Read(root, "Assets/Scripts/UI/Screens/HeroesScreenA2.cs");
            string detail = Read(root, "Assets/Scripts/UI/Screens/HeroDetailScreenA2.cs");
            Check(formation.Contains("A2Icons.Img(name, parent, IconsPick.RoleKey(role), RoleGlyph(role, 48), oldTint)"), "WIRING: the role mark goes through A2Icons with the old code glyph as the fallback");
            Check(formation.Contains("TextureLab.Shield(size)") && formation.Contains("TextureLab.Arrow(size)") && formation.Contains("TextureLab.HourglassIcon(size)"), "ROLLBACK: the old role glyph code is still in the file");
            Check(CountR57(formation, "RoleImage(\"") == 2 && CountR57(heroes, "FormationScreen.RoleImage(\"") == 1 && CountR57(detail, "FormationScreen.RoleImage(\"") == 1,
                  "WIRING: Formation (tile, card), Heroes (tile only, R58B removed the card) and Hero Detail (role line) all draw the role through RoleImage");
            Check(!formation.Contains("UIBuilder.Img(\"Glyph\", role, RoleGlyph") && !heroes.Contains("UIBuilder.Img(\"Glyph\", role, FormationScreen.RoleGlyph") && !detail.Contains("UIBuilder.Img(\"RoleGlyph\""),
                  "WIRING: no screen draws a role glyph around the painted table any more");
            Check(heroes.Contains("A2Icons.Size(IconsPick.RoleKey(def.Role), 6f, 2f)") && formation.Contains("A2Icons.Size(IconsPick.RoleKey(def.Role), 6f, 2f)"),
                  "WIRING: the tile badge keeps its 36 px box and its old inset when the old glyph is drawn");
            Check(formation.Contains("UIBuilder.Box(role, -10f, -10f, 36f, 36f, new Vector2(1f, 1f));") && detail.Contains("30f, 30f, new Vector2(0.5f, 0.5f)"), "WIRING: sizes and node names of the role marks are unchanged");

            // The switch stays the one R67 switch, and rolling it back is the old glyph for every role.
            string loader = Read(root, "Assets/Scripts/UI/A2Icons.cs");
            Check(loader.Contains("IconsPaintedSwitch.Enabled && UiKit.On") && loader.Contains("if (painted == null) return UIBuilder.Img(name, parent, old, oldTint);"), "ROLLBACK: with the icons switch off every role is the old code glyph in its old tint");

            string[] files = { "Assets/Scripts/Core/Session/IconsPaintedSwitch.cs", "Tools/DevHarness/R70RoleIconsChecks.cs" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R70 files");
        }
    }
}
