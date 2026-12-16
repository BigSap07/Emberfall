using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// N1 SUMMON: the A2 Rift proved without Unity, and the Arena Shop's valor mark. The words, the one Primary and the
    /// affordability states are plain functions in Core (SummonPick) and are run here; the screen's wiring, the shared
    /// portal and the shop's purse are read out of the source, the way R64BagChecks does it (the UI is not compiled into
    /// the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckN1Summon(string contentDir)
        {
            Line("");
            Line("N1 SUMMON - the A2 Rift (one Primary, the sequence's portal at rest, the old words and numbers, the switch) and the Arena Shop valor mark");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, off through one define, writable for the capture twins, and back after.
            string sw = Read(root, "Assets/Scripts/Core/Session/SummonA2Switch.cs");
            Check(SummonA2Switch.ShippedDefault, "SUMMON: the A2 Rift is the shipped default");
            Check(sw.Contains("#if EMBERFALL_SUMMON_A2_OFF") && sw.Contains("ShippedDefault = false"), "SUMMON ROLLBACK: EMBERFALL_SUMMON_A2_OFF flips ShippedDefault and gives the old screen back");
            bool was = SummonA2Switch.Enabled;
            SummonA2Switch.Enabled = false;
            Check(!SummonA2Switch.Enabled, "SUMMON ROLLBACK: the switch is writable for the capture twins");
            SummonA2Switch.Enabled = was;
            Check(SummonA2Switch.Enabled == was, "SUMMON: the switch is put back");

            // The purse states: exactly one holds, and they follow the price alone.
            Check(SummonPick.State(108, 2000) == SummonPick.StateBoth, "STATES: a purse of ten pulls or more can pay both");
            Check(SummonPick.State(108, 1080) == SummonPick.StateBoth && SummonPick.State(108, 1079) == SummonPick.StateOneOnly, "STATES: ten pulls is exactly ten prices");
            Check(SummonPick.State(108, 108) == SummonPick.StateOneOnly && SummonPick.State(108, 107) == SummonPick.StateNone, "STATES: one pull is exactly one price");
            Check(SummonPick.State(0, 0) == SummonPick.StateBoth, "STATES: a free pull is always affordable");
            Check(SummonPick.TenCount == 10, "STATES: the ten-pull is ten pulls");

            // One Primary in every state: PULL leads, PULL X10 never does.
            bool onePrimary = true;
            int[] states = { SummonPick.StateBoth, SummonPick.StateOneOnly, SummonPick.StateNone };
            for (int i = 0; i < states.Length; i++)
            {
                int primaries = (SummonPick.OneIsPrimary(states[i]) ? 1 : 0) + (SummonPick.TenIsPrimary(states[i]) ? 1 : 0);
                if (primaries != 1 || !SummonPick.OneIsPrimary(states[i])) onePrimary = false;
            }
            Check(onePrimary, "PRIMARY: in every purse state exactly one Primary, and it is PULL");
            Check(SummonPick.OneEnabled(SummonPick.StateBoth) && SummonPick.OneEnabled(SummonPick.StateOneOnly) && !SummonPick.OneEnabled(SummonPick.StateNone),
                  "PRIMARY: PULL can be tapped whenever one pull can be paid");
            Check(SummonPick.TenEnabled(SummonPick.StateBoth) && !SummonPick.TenEnabled(SummonPick.StateOneOnly) && !SummonPick.TenEnabled(SummonPick.StateNone),
                  "PRIMARY: PULL X10 can be tapped only when ten pulls can be paid");
            Check(SummonPick.OneDisabledMix(SummonPick.StateNone) < 0.65f, "PRIMARY: a PULL waiting on Lilies stays orange (a low disabled mix), not a grey button");

            // The words keep the old ones.
            Check(SummonPick.OneLabel == "PULL" && SummonPick.TenLabel == "PULL X10" && SummonPick.TitleWord == "RIFT", "WORDS: PULL, PULL X10 and the title RIFT");
            Check(SummonPick.CostText(108, 500) == "108" && SummonPick.CostText(1080, 0) == "NEED 1080 MORE" && SummonPick.CostText(1080, 1000) == "NEED 80 MORE",
                  "WORDS: a pull shows its price, or NEED n MORE when it cannot be paid (the old words)");
            Check(SummonPick.GuaranteeLeft(0, 3) == 3 && SummonPick.GuaranteeLeft(2, 3) == 1 && SummonPick.GuaranteeLeft(9, 3) == 0, "GUARANTEE: the pulls left count down and never go below zero");
            Check(SummonPick.GuaranteeRatio(0, 3) == 0f && Math.Abs(SummonPick.GuaranteeRatio(1, 3) - 1f / 3f) < 0.0001f && SummonPick.GuaranteeRatio(9, 3) == 1f && SummonPick.GuaranteeRatio(0, 0) == 1f,
                  "GUARANTEE: the bar fills a third a pull and stays full once spent");
            Check(SummonPick.GuaranteeText(3) == "OPENING GUARANTEE  -  3 PULLS LEFT THAT CANNOT DUPLICATE"
                  && SummonPick.GuaranteeText(1) == "OPENING GUARANTEE  -  1 PULL LEFT THAT CANNOT DUPLICATE"
                  && SummonPick.GuaranteeText(0) == "OPENING GUARANTEE SPENT  -  PULLS NOW DRAW FROM THE FULL POOL",
                  "GUARANTEE: the small print is the old line, word for word");
            Check(SummonPick.TouchMin >= 48f && SummonPick.TextMin >= 22, "SIZE: touch targets at least 48 and text at least 22");

            // The old screen's words match SummonPick's, so the two halves say the same thing.
            string screen = Read(root, "Assets/Scripts/UI/Screens/SummonScreen.cs");
            string a2 = Read(root, "Assets/Scripts/UI/Screens/SummonScreenA2.cs");
            Check(screen.Contains("\"NEED \" + (cost - shards) + \" MORE\"") && screen.Contains("PULLS LEFT THAT CANNOT DUPLICATE") && screen.Contains("PULLS NOW DRAW FROM THE FULL POOL"),
                  "WORDS: the old half still says the same NEED n MORE and guarantee lines");

            // The wiring: the old Build stays, the A2 half sits beside it, a pull is the same DoSummon.
            Check(screen.Contains("sealed partial class SummonScreen") && screen.Contains("if (SummonA2Switch.Enabled) { BuildA2(); return; }"),
                  "WIRING: Build takes the A2 half only while the switch is on, the old Build follows it unchanged");
            Check(screen.Contains("EmberforgeUI.Ground(Root);") && screen.Contains("ScreenChrome.ForgedHeader(Root, \"THE RIFT\", Router, out _headerSubtitle);")
                  && screen.Contains("_currencies.Build(Root);") && screen.Contains("BuildStage(top);") && screen.Contains("BuildActions(UITheme.Space16);"),
                  "ROLLBACK: the old Build path is still all there (strip, stage with the two rings, actions)");
            Check(screen.Contains("HidesTopBar { get { return !_a2; } }"), "ROLLBACK: the old half still hides the shared top bar; the A2 half keeps it slimmed");
            Check(screen.Contains("if (_a2) { RefreshPityA2(); return; }") && screen.Contains("if (_a2) DressPullButtonsA2(SummonPick.State(unit, shards));") && screen.Contains("UpdateA2();"),
                  "WIRING: the guarantee, the button dress and the idle turn branch to the A2 half");
            Check(a2.Contains("DoSummon(1)") && a2.Contains("DoSummon(SummonPick.TenCount)") && a2.Contains("SummonSequence.Build(App.OverlayLayer)") && a2.Contains("App.Bag.Open()")
                  && a2.Contains("Router.Back()"), "WIRING: the A2 controls are the same pull, the same sequence, the same bag and the same back");
            Check(a2.Contains("SlimTopBar { get { return _a2; } }"), "WIRING: the shared top bar slims to Gold and Lilies only while the A2 Rift is up");
            Check(a2.Contains("UIBuilder.Node(\"Header\", Root)") && a2.Contains("UIBuilder.Node(\"Back\", header)") && a2.Contains("\"PullOne\"") && a2.Contains("\"PullTen\"")
                  && a2.Contains("\"Cost\"") && a2.Contains("\"Headline\"") && a2.Contains("\"Line\"") && a2.Contains("\"Pity\"") && a2.Contains("\"PityLabel\"") && a2.Contains("\"Chest\""),
                  "WIRING: the node names the coach and the captures look for are kept");

            // The portal: the sequence's own drawing, at rest only.
            string portal = Read(root, "Assets/Scripts/UI/Summon/RiftPortal.cs");
            string sequence = Read(root, "Assets/Scripts/UI/Summon/SummonSequence.cs");
            Check(portal.Contains("IconKey = \"rift_portal\"") && portal.Contains("SequenceSizeFactor = 0.62f") && portal.Contains("SpinDegreesPerSecond = -18f"),
                  "PORTAL: RiftPortal holds the sequence's old sprite, size and turn (rift_portal, 0.62, minus 18 degrees a second)");
            Check(sequence.Contains("RiftPortal.Sprite()") && sequence.Contains("LightSize * RiftPortal.SequenceSizeFactor") && sequence.Contains("RiftPortal.Spin(t)")
                  && !sequence.Contains("UiKit.Icon(\"rift_portal\")"), "PORTAL: the sequence draws its portal through RiftPortal, the same numbers as before");
            Check(a2.Contains("RiftPortal.Sprite()") && a2.Contains("RiftPortal.Spin(_spin)"), "PORTAL: the idle Rift draws the same portal and turns it at the same rate");
            Check(!a2.Contains("TextureLab.Ring(256, 8)") && !a2.Contains("_portalRingOuter =") && !a2.Contains("_portalRingInner =") && !a2.Contains("_portalCore ="),
                  "PORTAL: the two flat rings and the core are not built in the A2 half");
            Check(!a2.Contains("_sequence.Play(") && !a2.Contains("DebugPreview("), "PORTAL: the idle portal plays no part of the reveal");
            Check(File.Exists(Path.Combine(root, "Assets/Resources/Art/UIKit/rift_portal.png".Replace('/', Path.DirectorySeparatorChar))), "PORTAL: the portal art is already in the kit (no new art)");

            // The look: one orange Primary, the A2 fonts and plates.
            Check(a2.Contains("A2Kit.Button(\"PullOne\", plate, SummonPick.OneLabel, 40, A2ButtonKind.Primary)") && a2.Contains("A2Kit.Button(\"PullTen\", plate, SummonPick.TenLabel, 34, A2ButtonKind.Secondary)")
                  && a2.Contains("A2Kit.Button(\"Bag\", Root, \"BAG\", 32, A2ButtonKind.Quiet)"), "LOOK: PULL is built as the Primary, PULL X10 as a Secondary, BAG as a Quiet button");
            int built = 0, at = 0;
            while ((at = a2.IndexOf("A2Kit.Button(", at, StringComparison.Ordinal)) >= 0)
            {
                int end = a2.IndexOf(';', at);
                if (end > at && a2.Substring(at, end - at).Contains("A2ButtonKind.Primary")) built++;
                at += 10;
            }
            Check(built == 1, "LOOK: the A2 half builds exactly one Primary button (" + built + ")");
            Check(a2.Contains("A2Kit.Display") && a2.Contains("A2Kit.BodyBold") && a2.Contains("A2Kit.ChunkPanel"), "LOOK: Lilita One for numbers and buttons, Nunito for the body, a cream chunk plate");
            Check(!a2.Contains("AUTO BEST") && !a2.Contains("AUTO ASCEND"), "LOOK: no new coaching lines");
            int smallest = R61SmallestSize(a2);
            Check(smallest >= 22, "SIZE: the smallest label size written in the A2 Rift is " + smallest + " (floor 22)");
            Check(a2.Contains("A2PullHeight = 88f") && a2.Contains("A2BagHeight = 72f") && a2.Contains("HubStyle.TouchMin"), "SIZE: the pull buttons, BAG and the back disc are all at least 48 high");

            // Nothing the A2 half does changes a rule.
            string[] banned = { "Random.", "UnityEngine.Random", "RequestSave(", "Profile.Shards -=", "Profile.Shards +=", "Session.Summon(", "SummonCost =" };
            string hits = "";
            for (int i = 0; i < banned.Length; i++) if (a2.Contains(banned[i])) hits += banned[i] + " ";
            Check(hits.Length == 0, "WIRING: the A2 half rolls nothing, saves nothing and spends nothing itself" + (hits.Length > 0 ? " (found " + hits.Trim() + ")" : ""));

            // ------------------------------------------------------------------ the Arena Shop valor mark
            Check(IconsPick.Valor == "valor" && Array.IndexOf(IconsPick.AllKeys(), IconsPick.Valor) >= 0, "ARMORY: the valor coin is a listed IconsPick key, so the file check covers it");
            Check(File.Exists(Path.Combine(root, "Assets/Resources/Art/UIKit/valor.png".Replace('/', Path.DirectorySeparatorChar))), "ARMORY: the valor coin is already in the kit (no new art)");
            bool marksWas = IconsPaintedSwitch.NewMarks;
            IconsPaintedSwitch.NewMarks = true;
            bool onKey = IconsPick.ArenaCoinKey() == IconsPick.Valor;
            IconsPaintedSwitch.NewMarks = false;
            bool offKey = IconsPick.ArenaCoinKey() == null;
            IconsPaintedSwitch.NewMarks = marksWas;
            Check(onKey, "ARMORY: with the new marks on the Arena Coins counter asks for the painted valor coin");
            Check(offKey, "ARMORY ROLLBACK: with the new marks off (EMBERFALL_ICONS_NEWMARKS_OFF) it answers no key, so the old square sigil is drawn");
            string shop = Read(root, "Assets/Scripts/UI/Screens/SinkShopScreen.cs");
            string armory = Read(root, "Assets/Scripts/UI/Screens/ArmoryScreen.cs");
            string archive = Read(root, "Assets/Scripts/UI/Screens/ArchiveScreen.cs");
            Check(shop.Contains("protected virtual string PurseKey { get { return null; } }")
                  && shop.Contains("A2Icons.Img(\"Icon\", plate, PurseKey, PurseIcon, PurseTint)") && shop.Contains("A2Icons.Img(\"Icon\", cost, PurseKey, PurseIcon, PurseTint)"),
                  "ARMORY: the purse counter and the price pills draw the shop's painted mark through A2Icons, the old glyph as the fallback");
            Check(armory.Contains("PurseKey { get { return IconsPick.ArenaCoinKey(); } }") && armory.Contains("TextureLab.Sigil(0, 64)"), "ARMORY: the Arena Shop names the valor coin and keeps the sigil as its fallback");
            Check(!archive.Contains("PurseKey"), "ARMORY: the Archive keeps its own mark (no key, the old gem)");

            string[] files =
            {
                "Assets/Scripts/Core/Session/SummonA2Switch.cs", "Assets/Scripts/UI/Screens/SummonScreenA2.cs", "Assets/Scripts/UI/Summon/RiftPortal.cs",
                "Assets/Scripts/UI/Screens/ArmoryScreen.cs", "Tools/DevHarness/N1SummonChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the N1 Summon files");
        }
    }
}
