using System;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R76 ART IMPORT: the picked R74 and R75 icons and backdrops are in the game with hand written metas, and the four places
    /// that draw them (the idle tile backdrop, the empty Formation seat, the skin and starter offer marks, the Marksman role mark)
    /// each answer the old look when their switch is off. Pure functions run here; the wiring is read out of the source.
    /// </summary>
    internal static partial class Program
    {
        private static int PngDimR76(string path, int offset)
        {
            byte[] head = new byte[24];
            using (FileStream f = File.OpenRead(path)) f.Read(head, 0, 24);
            return (head[offset] << 24) | (head[offset + 1] << 16) | (head[offset + 2] << 8) | head[offset + 3];
        }

        private static void CheckR76ArtImport(string contentDir)
        {
            Line("");
            Line("R76 ART IMPORT - seven icons and six aspect backdrops imported with explicit BC7 and ASTC 4x4 metas; the idle tile backdrop, the empty seat, the skin and starter marks and the Marksman mark each fall back to the old look with their switch off");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            string kit = Path.Combine(root, "Assets/Resources/Art/UIKit");

            // The files: sizes, metas, and the importer settings the texture policy asks for.
            string[] icons = { "plus_seat", "order_idle", "offer_skin", "offer_starter", "road_banner", "portrait_frame", "role_marksman" };
            string[] aspects = { "ember", "tide", "verdant", "gale", "umbra", "lumen" };
            string badFile = "", badMeta = "";
            for (int i = 0; i < icons.Length + aspects.Length; i++)
            {
                bool backdrop = i >= icons.Length;
                string key = backdrop ? "bg/bg_" + aspects[i - icons.Length] : icons[i];
                string png = Path.Combine(kit, key + ".png");
                if (!File.Exists(png) || !File.Exists(png + ".meta")) { badFile += key + " "; continue; }
                int w = PngDimR76(png, 16), h = PngDimR76(png, 20);
                if (backdrop ? (w != 1024 || h != 576) : (w != 256 || h != 256)) badFile += key + " ";
                string meta = File.ReadAllText(png + ".meta");
                bool ok = System.Text.RegularExpressions.Regex.IsMatch(meta, @"buildTarget: Standalone\r?\n(?:    .*\r?\n)*?    textureFormat: 25")
                          && System.Text.RegularExpressions.Regex.IsMatch(meta, @"buildTarget: Android\r?\n(?:    .*\r?\n)*?    textureFormat: 48")
                          && meta.Contains("enableMipMap: 0") && meta.Contains("spriteMode: 1");
                if (!ok) badMeta += key + " ";
            }
            Check(badFile.Length == 0, "FILES: the seven icons are 256x256 and the six backdrops 1024x576, each with a .meta" + (badFile.Length > 0 ? " (bad: " + badFile.Trim() + ")" : ""));
            Check(badMeta.Length == 0, "META: each import has explicit Standalone BC7 and Android ASTC 4x4 entries, no mipmaps, sprite mode" + (badMeta.Length > 0 ? " (bad: " + badMeta.Trim() + ")" : ""));
            Check(File.Exists(Path.Combine(kit, "bg.meta")), "META: the UIKit/bg folder has its folder meta");

            // The keys: the kit tables list every new file, so the kit's own file check covers them.
            bool kitWas = UiKitSwitch.Enabled;
            UiKitSwitch.Enabled = true;
            System.Collections.Generic.List<string> tableKeys = UiKitMap.AllTableKeys();
            string notInTable = "";
            for (int i = 0; i < icons.Length; i++) if (!tableKeys.Contains(icons[i])) notInTable += icons[i] + " ";
            for (int i = 0; i < aspects.Length; i++) if (!tableKeys.Contains("bg/bg_" + aspects[i])) notInTable += "bg_" + aspects[i] + " ";
            Check(notInTable.Length == 0, "KEYS: UiKitMap lists every imported file" + (notInTable.Length > 0 ? " (not listed: " + notInTable.Trim() + ")" : ""));
            bool backdropKeys = true;
            foreach (Aspect a in Enum.GetValues(typeof(Aspect)))
                if (UiKitMap.IdleBackdrop(a.ToString()) != "bg/bg_" + a.ToString().ToLowerInvariant()) backdropKeys = false;
            Check(backdropKeys && UiKitMap.IdleBackdrop(null) == null, "KEYS: each of the six aspects has its own backdrop key");
            UiKitSwitch.Enabled = false;
            Check(UiKitMap.IdleBackdrop("Ember") == null, "ROLLBACK: with the UI kit off no backdrop key is answered");
            UiKitSwitch.Enabled = kitWas;

            // The idle tile backdrop.
            Check(HeroIdleSwitch.BackdropShippedDefault, "SWITCH: the idle tile backdrop is on in the shipped build");
            bool backdropWas = HeroIdleSwitch.Backdrop;
            HeroIdleSwitch.Backdrop = false;
            bool off = HeroIdlePick.BackdropKey(Aspect.Ember) == null;
            HeroIdleSwitch.Backdrop = true;
            bool on = HeroIdlePick.BackdropKey(Aspect.Ember) == "bg/bg_ember";
            HeroIdleSwitch.Backdrop = backdropWas;
            Check(off && on, "ROLLBACK: the backdrop switch off answers no key (the flat aspect colour tile of R73), on answers the aspect's backdrop");
            int coverBad = 0, coverRuns = 0;
            float[][] tiles = { new float[] { 430f, 285f }, new float[] { 300f, 216f }, new float[] { 860f, 560f }, new float[] { 220f, 216f }, new float[] { 180f, 400f }, new float[] { 1000f, 100f } };
            for (int t = 0; t < tiles.Length; t++)
            {
                float w, h;
                coverRuns++;
                if (!HeroIdlePick.CoverSize(tiles[t][0], tiles[t][1], 1024f, 576f, out w, out h)) { coverBad++; continue; }
                bool covers = w >= tiles[t][0] - 0.01f && h >= tiles[t][1] - 0.01f;
                bool keeps = Math.Abs(w / h - 1024f / 576f) < 0.001f;
                bool tight = Math.Abs(w - tiles[t][0]) < 0.01f || Math.Abs(h - tiles[t][1]) < 0.01f;
                if (!covers || !keeps || !tight) coverBad++;
            }
            float zw, zh;
            Check(coverBad == 0 && !HeroIdlePick.CoverSize(0f, 100f, 1024f, 576f, out zw, out zh), "BACKDROP: it covers every tile size with its own aspect, never stretched (" + coverRuns + " tiles, " + coverBad + " bad)");
            bool shadeOk = true;
            foreach (Aspect a in Enum.GetValues(typeof(Aspect)))
            {
                float s = HeroIdlePick.ShadeAlpha(a);
                if (s < HeroIdlePick.ShadeBase || s > 0.6f) shadeOk = false;
            }
            Check(shadeOk, "BACKDROP: the darkening wash is at least the base and never more than 60 percent for any aspect");

            // The marks and their rollback.
            Check(IconsPaintedSwitch.NewMarksShippedDefault, "SWITCH: the four new marks are on in the shipped build");
            bool marksWas = IconsPaintedSwitch.NewMarks;
            IconsPaintedSwitch.NewMarks = true;
            bool onMarks = IconsPick.SeatKey() == "plus_seat" && IconsPick.OfferKey(StoreOfferKind.Skin) == "offer_skin"
                           && IconsPick.OfferKey(StoreOfferKind.Starter) == "offer_starter" && IconsPick.RoleKey(HeroRole.Marksman) == "role_marksman";
            IconsPaintedSwitch.NewMarks = false;
            bool offMarks = IconsPick.SeatKey() == null && IconsPick.OfferKey(StoreOfferKind.Skin) == null
                            && IconsPick.OfferKey(StoreOfferKind.Starter) == null && IconsPick.RoleKey(HeroRole.Marksman) == null;
            IconsPaintedSwitch.NewMarks = marksWas;
            Check(onMarks, "MARKS: the seat, the skin offer, the starter offer and the Marksman role each ask for their own piece");
            Check(offMarks, "ROLLBACK: with the new marks off the seat, the skin and starter offers and the Marksman role answer no key, so the old code glyph is drawn");
            string[] listed = IconsPick.AllKeys();
            Check(Array.IndexOf(listed, "plus_seat") >= 0 && Array.IndexOf(listed, "offer_skin") >= 0 && Array.IndexOf(listed, "offer_starter") >= 0 && Array.IndexOf(listed, "role_marksman") >= 0,
                  "MARKS: IconsPick.AllKeys lists the four new keys, so the file check covers them");

            // The wiring, read out of the source.
            string formation = Read(root, "Assets/Scripts/UI/Screens/FormationScreenA2.cs");
            Check(formation.Contains("A2Icons.Img(\"Plus\", art, IconsPick.SeatKey(), TextureLab.Plus(96), A2Kit.TealBevel)") && formation.Contains("UIBuilder.Box(plus.rectTransform, 0f, 0f, 84f, 84f, new Vector2(0.5f, 0.5f));"),
                  "WIRING: the empty seat draws the painted plus through A2Icons at its old size, the code plus kept as the fallback");
            string store = Read(root, "Assets/Scripts/UI/Screens/StoreScreenA2.cs");
            Check(store.Contains("IconsPick.OfferKey(o.Kind)") && store.Contains("OfferIcon(o.Kind)"), "WIRING: the Store offer marks still come from IconsPick.OfferKey with the code glyph as the fallback");
            string view = Read(root, "Assets/Scripts/UI/HeroIdleView.cs");
            Check(view.Contains("HeroIdlePick.BackdropKey(aspect)") && view.Contains("SetAsFirstSibling()") && view.Contains("HeroIdlePick.ShadeAlpha(aspect)") && view.Contains("HeroIdlePick.CoverSize("),
                  "WIRING: the backdrop and its wash are the first children of the tile, under the R73 lift, shadow and figure");
            string detail = Read(root, "Assets/Scripts/UI/Screens/HeroDetailScreenA2.cs");
            Check(detail.Contains("view.AddBackdrop(def.Aspect)"), "WIRING: Hero Detail asks for the backdrop of the hero's own aspect");

            // Imported but not wired: nothing in the UI draws these three, and cosmetic tiers stay 2 h idle.
            string[] unwired = { "road_banner", "portrait_frame", "order_idle" };
            string drawn = "";
            string[] uiFiles = Directory.GetFiles(Path.Combine(root, "Assets/Scripts/UI"), "*.cs", SearchOption.AllDirectories);
            for (int u = 0; u < unwired.Length; u++)
                for (int i = 0; i < uiFiles.Length; i++)
                    if (File.ReadAllText(uiFiles[i]).Contains("\"" + unwired[u] + "\"")) drawn += unwired[u] + " ";
            Check(drawn.Length == 0, "NOT WIRED: nothing under Assets/Scripts/UI draws road_banner, portrait_frame or order_idle" + (drawn.Length > 0 ? " (drawn: " + drawn.Trim() + ")" : ""));

            string[] files =
            {
                "Assets/Scripts/Core/Session/HeroIdleSwitch.cs", "Assets/Scripts/Core/Session/IconsPaintedSwitch.cs", "Assets/Scripts/Core/Session/UiKitSwitch.cs",
                "Assets/Scripts/UI/HeroIdleView.cs", "Tools/DevHarness/R76ArtImportChecks.cs", "Tools/r76-art-import.py", "Tools/texture-import-policy.py"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string text = Read(root, files[i]);
                if (text.IndexOf((char)0x2014) >= 0 || text.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R76 files");
        }
    }
}
