using System;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R67 ICONS: the painted icon pass on the A2 screens proved without Unity. The key tables are plain functions in Core
    /// (IconsPick) and are run here against the files under Resources/Art/UIKit; the screens' wiring is read out of the
    /// source, the way R59OrdersChecks does it (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR67Icons(string contentDir)
        {
            Line("");
            Line("R67 ICONS - the painted icons on the A2 screens (switch, keys have files, rollback keeps every old glyph, no art added)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            string kit = Path.Combine(root, "Assets/Resources/Art/UIKit");

            // The switch: on by default, off through the one define, writable for the +oldicons capture twin.
            string sw = Read(root, "Assets/Scripts/Core/Session/IconsPaintedSwitch.cs");
            Check(IconsPaintedSwitch.ShippedDefault, "ICONS: the painted icons are the shipped default");
            Check(sw.Contains("#if EMBERFALL_ICONS_PAINTED_OFF") && sw.Contains("ShippedDefault = false"), "ICONS: EMBERFALL_ICONS_PAINTED_OFF gives the old glyphs back");
            bool was = IconsPaintedSwitch.Enabled;
            IconsPaintedSwitch.Enabled = false;
            Check(!IconsPaintedSwitch.Enabled, "ICONS: the switch can be forced off for the old glyph twin");
            IconsPaintedSwitch.Enabled = was;

            // Every key the tables can answer has a painted file already in the repo (this run adds no art).
            string[] keys = IconsPick.AllKeys();
            string missing = "";
            for (int i = 0; i < keys.Length; i++)
                if (!File.Exists(Path.Combine(kit, keys[i] + ".png"))) missing += keys[i] + " ";
            Check(missing.Length == 0, "ICONS: every key in IconsPick.AllKeys has a png under Resources/Art/UIKit" + (missing.Length > 0 ? " (missing " + missing.Trim() + ")" : ""));
            string notListed = "";
            foreach (OrderKind kind in Enum.GetValues(typeof(OrderKind)))
            {
                string key = IconsPick.OrderKey(kind);
                if (key == null || Array.IndexOf(keys, key) < 0) notListed += kind + " ";
            }
            Check(notListed.Length == 0, "ICONS: every order kind maps to a listed key" + (notListed.Length > 0 ? " (not listed: " + notListed.Trim() + ")" : ""));
            string offerBad = "";
            foreach (StoreOfferKind kind in Enum.GetValues(typeof(StoreOfferKind)))
            {
                string key = IconsPick.OfferKey(kind);
                if (key != null && Array.IndexOf(keys, key) < 0) offerBad += kind + " ";
            }
            Check(offerBad.Length == 0, "ICONS: every offer kind that has a painted mark maps to a listed key" + (offerBad.Length > 0 ? " (not listed: " + offerBad.Trim() + ")" : ""));
            bool newMarks = IconsPaintedSwitch.NewMarks;
            IconsPaintedSwitch.NewMarks = false;
            bool oldOffers = IconsPick.OfferKey(StoreOfferKind.Skin) == null && IconsPick.OfferKey(StoreOfferKind.Starter) == null;
            IconsPaintedSwitch.NewMarks = newMarks;
            Check(oldOffers && IconsPick.OfferKey(StoreOfferKind.Skin) == IconsPick.OfferSkin && IconsPick.OfferKey(StoreOfferKind.Starter) == IconsPick.OfferStarter,
                  "ICONS: a skin and a starter offer have their own painted marks since R76; with the new marks off their old glyph stays");

            // The five order kinds that read differently get five different marks, so two rows never look alike.
            string[] five = { IconsPick.OrderKey(OrderKind.Waves), IconsPick.OrderKey(OrderKind.Stage), IconsPick.OrderKey(OrderKind.Level),
                              IconsPick.OrderKey(OrderKind.Summon), IconsPick.OrderKey(OrderKind.Arena) };
            bool distinct = true;
            for (int i = 0; i < five.Length; i++) for (int j = i + 1; j < five.Length; j++) if (five[i] == five[j]) distinct = false;
            Check(distinct, "ICONS: waves, stage, level, summon and arena orders each have their own mark");

            // The loader: painted only while the switch and the kit are on, else the old glyph in its old tint.
            string loader = Read(root, "Assets/Scripts/UI/A2Icons.cs");
            Check(loader.Contains("IconsPaintedSwitch.Enabled && UiKit.On"), "WIRING: a painted icon is drawn only while the icons switch and the kit are on");
            Check(loader.Contains("UiKit.Get(key)"), "WIRING: the painted sprite comes through the existing UiKit loader (Resources.Load), no new loader");
            Check(loader.Contains("if (painted == null) return UIBuilder.Img(name, parent, old, oldTint);"), "WIRING: with no painted piece the old glyph is drawn in its old tint");
            Check(!loader.Contains("Sprite.Create") && !loader.Contains("Texture2D"), "WIRING: the loader makes no art of its own");
            Check(!loader.Contains("Profile") && !loader.Contains("SaveService"), "WIRING: the loader reads no profile and no save");

            // The screens: every swap goes through A2Icons and the old glyph code is still there for the fallback.
            string orders = Read(root, "Assets/Scripts/UI/Screens/OrdersScreenA2.cs");
            Check(CountR57(orders, "A2Icons.Img(") == 7, "WIRING: Orders draws the row mark, the check, the chest and the gold and shards marks (twice) through A2Icons");
            string[] oldGlyphs = { "TextureLab.CoinIcon(64)", "TextureLab.CrystalIcon(64)", "TextureLab.Chest(96)", "TextureLab.Check(48)", "TextureLab.Swords(64)",
                                   "TextureLab.Crown(64)", "TextureLab.Chevron(64, true)", "TextureLab.SpiralIcon(64)", "TextureLab.Shield(64)" };
            string gone = "";
            for (int i = 0; i < oldGlyphs.Length; i++) if (!orders.Contains(oldGlyphs[i])) gone += oldGlyphs[i] + " ";
            Check(gone.Length == 0, "ROLLBACK: the old Orders glyph code is still in the file" + (gone.Length > 0 ? " (gone: " + gone.Trim() + ")" : ""));
            Check(orders.Contains("IconsPick.OrderKey(o.Kind)") && orders.Contains("IconsPick.Chest") && orders.Contains("IconsPick.Gold") && orders.Contains("IconsPick.Shards"),
                  "WIRING: Orders asks IconsPick for every key");

            string heroes = Read(root, "Assets/Scripts/UI/Screens/HeroesScreenA2.cs");
            string formation = Read(root, "Assets/Scripts/UI/Screens/FormationScreenA2.cs");
            Check(heroes.Contains("A2Icons.Img(\"Glyph\", mark, markKey,") && heroes.Contains("TextureLab.Check(48)") && heroes.Contains("TextureLab.Padlock(48)"),
                  "WIRING: the Heroes tile mark is the painted check or lock, with the old glyphs kept for the fallback");
            Check(formation.Contains("A2Icons.Img(\"Glyph\", mark, markKey,") && formation.Contains("TextureLab.Check(48)") && formation.Contains("TextureLab.Padlock(48)"),
                  "WIRING: the Formation tile mark is the painted check or lock, with the old glyphs kept for the fallback");
            string store = Read(root, "Assets/Scripts/UI/Screens/StoreScreenA2.cs");
            Check(CountR57(store, "A2Icons.Img(") == 3 && store.Contains("TextureLab.Check(48)") && store.Contains("OfferIcon(o.Kind)"),
                  "WIRING: the Store done mark and the two offer marks go through A2Icons, the old glyphs kept for the fallback");

            // The aspect marks: A2Kit.Emblem takes the painted aspect badge, the Cinder Notch drawing stays for the fallback.
            string kitText = Read(root, "Assets/Scripts/UI/A2Kit.cs");
            string aspectMissing = "";
            foreach (Aspect a in Enum.GetValues(typeof(Aspect)))
                if (!File.Exists(Path.Combine(kit, "aspect_" + a.ToString().ToLowerInvariant() + ".png"))) aspectMissing += a + " ";
            Check(aspectMissing.Length == 0, "ICONS: every aspect has a painted badge under Resources/Art/UIKit" + (aspectMissing.Length > 0 ? " (missing " + aspectMissing.Trim() + ")" : ""));
            Check(kitText.Contains("A2Icons.Painted(UiKitMap.AspectBadge(aspect.ToString()))") && kitText.Contains("TextureLab.CinderNotch((int)aspect, px, false)"),
                  "WIRING: the aspect emblem is the painted badge, with the Cinder Notch drawing kept for the fallback");

            // The capture twin rides on the target name.
            string shot = Read(root, "Assets/Editor/PlayModeScreenshot.cs");
            Check(shot.Contains("\"+oldicons\"") && shot.Contains("IconsPaintedSwitch.Enabled = IconsPaintedSwitch.ShippedDefault"),
                  "WIRING: +oldicons forces the switch off for a capture and Stop puts it back to the shipped default");

            string[] files =
            {
                "Assets/Scripts/Core/Session/IconsPaintedSwitch.cs", "Assets/Scripts/UI/A2Icons.cs", "Tools/DevHarness/R67IconsChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R67 files");
        }
    }
}
