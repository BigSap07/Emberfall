using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// N1 CAMPAIGN: the A2 Campaign screen proved without Unity. The words, the one Primary, the node marks, the painting pick
    /// and the path are plain functions in Core (CampaignPick) and are run here; the screen's wiring is read out of the source,
    /// the way R64BagChecks does it (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckN1Campaign(string contentDir)
        {
            Line("");
            Line("N1 CAMPAIGN - the A2 Campaign screen (one Primary, one mark per stage node, the chapter painting, the path, the switch)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, off through one define, writable for the capture twins, and back after.
            string sw = Read(root, "Assets/Scripts/Core/Session/CampaignA2Switch.cs");
            Check(CampaignA2Switch.ShippedDefault, "CAMPAIGN: the A2 Campaign is the shipped default");
            Check(sw.Contains("#if EMBERFALL_CAMPAIGN_A2_OFF") && sw.Contains("ShippedDefault = false"), "CAMPAIGN ROLLBACK: EMBERFALL_CAMPAIGN_A2_OFF flips ShippedDefault and gives the old screen back");
            bool was = CampaignA2Switch.Enabled;
            CampaignA2Switch.Enabled = false;
            Check(!CampaignA2Switch.Enabled, "CAMPAIGN ROLLBACK: the switch is writable for the capture twins");
            CampaignA2Switch.Enabled = was;
            Check(CampaignA2Switch.Enabled == was, "CAMPAIGN: the switch is put back");

            // One mark per stage node, whatever the stage is.
            bool oneMark = true;
            for (int selected = 0; selected < 3; selected++)
                for (int index = 0; index < 3; index++)
                    for (int u = 0; u < 2; u++)
                        for (int c = 0; c < 2; c++)
                        {
                            int mark = CampaignPick.NodeState(index, selected, u == 1, c == 1);
                            if (mark < CampaignPick.NodeLocked || mark > CampaignPick.NodeCurrent) oneMark = false;
                        }
            Check(oneMark, "CAMPAIGN: every stage node wears exactly one of the four marks");
            Check(CampaignPick.NodeState(2, 2, false, false) == CampaignPick.NodeCurrent && CampaignPick.NodeState(2, 2, true, true) == CampaignPick.NodeCurrent,
                  "CAMPAIGN: the selected stage is the current node");
            Check(CampaignPick.NodeState(0, 3, true, true) == CampaignPick.NodeCleared, "CAMPAIGN: a cleared stage is the cleared node");
            Check(CampaignPick.NodeState(4, 3, true, false) == CampaignPick.NodeOpen, "CAMPAIGN: an open uncleared stage is the open node");
            Check(CampaignPick.NodeState(5, 3, false, false) == CampaignPick.NodeLocked, "CAMPAIGN: a locked stage is the locked node");
            Check(CampaignPick.NodeShowsNumber(true) && !CampaignPick.NodeShowsNumber(false), "CAMPAIGN: a locked node shows a padlock in the number's place");

            // The control rule: exactly one orange Primary, SETUP TEAM a Secondary, the rest Quiet.
            string[] controls = CampaignPick.ControlNames();
            int primaries = 0, secondaries = 0;
            for (int i = 0; i < controls.Length; i++)
            {
                int kind = CampaignPick.ControlKind(controls[i]);
                if (kind == CampaignPick.KindPrimary) primaries++;
                if (kind == CampaignPick.KindSecondary) secondaries++;
            }
            Check(primaries == 1 && CampaignPick.ControlKind(CampaignPick.EnterName) == CampaignPick.KindPrimary, "CAMPAIGN: exactly one Primary and it is ENTER BATTLE");
            Check(secondaries == 1 && CampaignPick.ControlKind(CampaignPick.SetupName) == CampaignPick.KindSecondary, "CAMPAIGN: SETUP TEAM is the one Secondary");
            Check(CampaignPick.EnterName == "EnterBattle" && CampaignPick.SetupName == "SetupTeam" && CampaignPick.HomeName == "Home", "CAMPAIGN: the node names the coach and the tests look for are kept");

            // The words keep the old ones.
            Check(CampaignPick.EnterLabel(false, false) == "LOCKED" && CampaignPick.EnterLabel(true, true) == "SWEEP STAGE" && CampaignPick.EnterLabel(true, false) == "ENTER BATTLE",
                  "CAMPAIGN: the Primary says LOCKED, SWEEP STAGE or ENTER BATTLE as before");
            Check(CampaignPick.StageCode("3-6") == "STAGE 3-6", "CAMPAIGN: the stage code reads STAGE 3-6");
            Check(CampaignPick.StageName("The Gate", false) == "THE GATE" && CampaignPick.StageName("The Gate", true) == "THE GATE   [BOSS]", "CAMPAIGN: the stage name is capitals with the old [BOSS] tag");
            Check(CampaignPick.AspectLine("Verdant") == "VERDANT ENEMIES" && CampaignPick.AspectLine("") == "" && CampaignPick.AspectLine(null) == "", "CAMPAIGN: the aspect line reads VERDANT ENEMIES, empty without one");
            Check(CampaignPick.ClearedText(3, 12) == "3 / 12 CLEARED", "CAMPAIGN: a chip counts 3 / 12 CLEARED");
            Check(CampaignPick.Title == "CAMPAIGN" && CampaignPick.HomeLabel == "HOME" && CampaignPick.SetupLabel == "SETUP TEAM" && CampaignPick.PowerCaption == "YOUR SQUAD POWER" && CampaignPick.EmptyLabel == "EMPTY",
                  "CAMPAIGN: the screen words are the old ones");

            // The chapter painting: the first non boss environment, else the boss one with its tag off, else the shared painting.
            Check(CampaignPick.ChapterPainting(new List<string> { "ashen", "ashen", "ember", "hollow" }) == "ashen", "PAINTING: chapter one shows ashen, its first stage's environment");
            Check(CampaignPick.ChapterPainting(new List<string> { "crossing_boss", "crossing" }) == "crossing", "PAINTING: a boss environment is skipped for the first plain one");
            Check(CampaignPick.ChapterPainting(new List<string> { "city_boss" }) == "city", "PAINTING: a chapter of boss stages only drops the tag");
            Check(CampaignPick.ChapterPainting(null) == "" && CampaignPick.ChapterPainting(new List<string>()) == "" && CampaignPick.ChapterPainting(new List<string> { "", null }) == "", "PAINTING: no environment is no id");
            Check(CampaignPick.PaintingPath("city") == "Backgrounds/city" && CampaignPick.PaintingPath("") == "Backgrounds/campaign" && CampaignPick.PaintingPath(null) == "Backgrounds/campaign"
                  && CampaignPick.FallbackPainting == "campaign", "PAINTING: no id falls back to Backgrounds/campaign");

            // Every chapter of the real campaign picks a painting that exists on disk (no new art, no table).
            string heroes = File.ReadAllText(Path.Combine(contentDir, "heroes.json"));
            string enemies = File.ReadAllText(Path.Combine(contentDir, "enemies.json"));
            string campaign = File.ReadAllText(Path.Combine(contentDir, "campaign.json"));
            string balance = File.ReadAllText(Path.Combine(contentDir, "balance.json"));
            ContentDatabase db = ContentDatabase.Load(heroes, enemies, campaign, balance);
            string missing = "";
            string[] seen = new string[db.Chapters.Count];
            for (int c = 0; c < db.Chapters.Count; c++)
            {
                List<string> ids = new List<string>();
                for (int s = 0; s < db.Chapters[c].Stages.Count; s++) ids.Add(db.Chapters[c].Stages[s].Environment);
                string id = CampaignPick.ChapterPainting(ids);
                seen[c] = id;
                string path = Path.Combine(root, CampaignPick.PaintingPath(id).Replace("Backgrounds/", "Assets/Resources/Backgrounds/").Replace('/', Path.DirectorySeparatorChar) + ".png");
                if (id.Length == 0 || !File.Exists(path)) missing += db.Chapters[c].Id + ":" + id + " ";
            }
            Check(db.Chapters.Count > 0 && missing.Length == 0, "PAINTING: every chapter picks a painting that is in Resources/Backgrounds" + (missing.Length > 0 ? " (missing " + missing.Trim() + ")" : ""));
            Check(File.Exists(Path.Combine(root, "Assets/Resources/Backgrounds/campaign.png".Replace('/', Path.DirectorySeparatorChar))), "PAINTING: the shared fallback painting exists");

            // The chips: the same rule the old row had, as functions.
            float six = CampaignPick.ChipWidth(6, 1780f, 16f, 200f, 300f);
            Check(CampaignPick.ChipWidth(1, 1780f, 16f, 200f, 300f) == 300f && CampaignPick.ChipWidth(4, 1780f, 16f, 200f, 300f) == 300f
                  && Math.Abs(six - 1700f / 6f) < 0.01f && CampaignPick.ChipWidth(12, 1780f, 16f, 200f, 300f) == 200f,
                  "CHIPS: the width is the row shared out, clamped to 200..300 (the old row's rule)");
            Check(!CampaignPick.ChipsScroll(6, six, 1780f, 16f) && CampaignPick.ChipsScroll(12, 200f, 1780f, 16f), "CHIPS: six chapters fit the row, twelve would scroll");
            Check(CampaignPick.ChipContentWidth(6, 300f, 16f) == 1880f, "CHIPS: the content width counts the gaps");

            // The path: first at the left end, last at the right end, in order, inside the wave.
            Check(Math.Abs(CampaignPick.PathX(0, 12, 1400f) + 700f) < 0.01f && Math.Abs(CampaignPick.PathX(11, 12, 1400f) - 700f) < 0.01f && CampaignPick.PathX(0, 1, 1400f) == 0f,
                  "PATH: the first stage is at the left end and the last at the right end");
            bool ordered = true, bounded = true;
            for (int i = 1; i < 12; i++) if (CampaignPick.PathX(i, 12, 1400f) <= CampaignPick.PathX(i - 1, 12, 1400f)) ordered = false;
            for (int i = 0; i < 40; i++) if (Math.Abs(CampaignPick.PathY(i, 34f)) > 34.001f) bounded = false;
            Check(ordered, "PATH: the stages run left to right in order");
            Check(bounded && CampaignPick.PathY(0, 34f) == 0f && Math.Abs(CampaignPick.PathY(2, 34f) - CampaignPick.PathY(1, 34f)) > 1f, "PATH: the road winds inside its amplitude");

            // Sizes the screen must keep.
            Check(CampaignPick.TouchMin >= 48f && CampaignPick.MinTextSize >= 22, "SIZE: touch targets at least 48 and text at least 22");

            // The wiring: the old Build stays, the A2 half sits beside it, the shared selecting and launching are untouched.
            string screen = Read(root, "Assets/Scripts/UI/Screens/CampaignScreen.cs");
            string a2 = Read(root, "Assets/Scripts/UI/Screens/CampaignScreenA2.cs");
            Check(screen.Contains("sealed partial class CampaignScreen") && screen.Contains("if (CampaignA2Switch.Enabled) { BuildA2(); return; }"),
                  "WIRING: Build takes the A2 half only while the switch is on, the old Build follows it unchanged");
            Check(screen.Contains("BuildBackdrop();") && screen.Contains("ScreenChrome.ForgedHeader(Root, \"CAMPAIGN\", Router, true, out _headerSubtitle);") && screen.Contains("BuildChipRow();")
                  && screen.Contains("BuildDiorama();") && screen.Contains("BuildTray();"), "ROLLBACK: the old Build path is still all there");
            Check(screen.Contains("if (_a2) { OnShowA2(); return; }") && screen.Contains("if (_a2) { SelectChapterA2(); return; }") && screen.Contains("if (_a2) { SelectStageA2(); return; }")
                  && screen.Contains("if (_a2) { RefreshAllA2(); return; }"), "WIRING: OnShow, the chapter, the stage and the capture select branch to the A2 half");
            Check(screen.Contains("private void StepStage(int delta)") && screen.Contains("private void ResolveSelection()") && screen.Contains("private void EnterBattle()")
                  && screen.Contains("CampaignFlow.Launch(App, stage)"), "WIRING: stepping, resolving and launching are the shared code, not copied");
            Check(a2.Contains("StepStage(-1)") && a2.Contains("StepStage(1)") && a2.Contains("SelectStage(captured)") && a2.Contains("SelectChapter(captured)") && a2.Contains("EnterBattle();")
                  && a2.Contains("Router.Show(ScreenId.Formation)") && a2.Contains("Router.GoHome()"), "WIRING: the A2 controls call the same stepping, selecting, setup, launch and home");
            Check(a2.Contains("public override bool SlimTopBar") && a2.Contains("SlimTopBar { get { return _a2; } }"), "WIRING: the shared top bar slims to Gold and Shards only while the A2 Campaign is up");

            // Node names the coach and the tests look for.
            Check(a2.Contains("UIBuilder.Node(\"Header\", Root)") && a2.Contains("UIBuilder.Node(CampaignPick.HomeName, header)"), "WIRING: the home disc keeps its node name Header/Home");
            Check(a2.Contains("UIBuilder.Node(\"Tray\", Root)") && a2.Contains("A2Kit.Button(CampaignPick.EnterName, tray,"), "WIRING: the card is Tray and the Primary Tray/EnterBattle (the onboarding coach finds it)");
            Check(a2.Contains("A2Kit.Button(CampaignPick.SetupName, Root,") && a2.Contains("UIBuilder.Node(\"Pip\" + s, strip)") && a2.Contains("A2Chevron(CampaignPick.PrevName") && a2.Contains("A2Chevron(CampaignPick.NextName"),
                  "WIRING: SETUP TEAM, the stage nodes and the step arrows keep their names");

            // The look: one orange Primary, cream and teal, the A2 fonts, the painting under local plates only.
            int primaryCount = 0, at = 0;
            while ((at = a2.IndexOf("A2ButtonKind.Primary", at, StringComparison.Ordinal)) >= 0) { primaryCount++; at += 10; }
            Check(primaryCount == 1, "LOOK: the A2 half builds exactly one Primary button (" + primaryCount + ")");
            Check(a2.Contains("A2Kit.Display") && a2.Contains("A2Kit.BodyBold") && a2.Contains("A2Kit.Body") && a2.Contains("A2Kit.ChunkPanel"), "LOOK: Lilita One for numbers and buttons, Nunito for the body, cream chunk panels");
            Check(a2.Contains("CampaignPick.PaintingPath") && a2.Contains("CampaignPick.ChapterPainting") && a2.Contains("CampaignPick.FallbackPainting"), "LOOK: the painting is the chapter's, with the shared one as the fallback");
            Check(a2.Contains("EnvelopeParent") && !a2.Contains("DarkWash") && !a2.Contains("Dim("), "LOOK: the painting is full bleed with no whole screen wash");
            Check(!a2.Contains("RankCard") && !a2.Contains("DustPill"), "LOOK: no rank card and no Dust pill in the A2 Campaign");
            Check(!a2.Contains("AUTO BEST") && !a2.Contains("AUTO ASCEND"), "LOOK: no new coaching lines");

            // Sizes written in the source.
            int smallest = R61SmallestSize(a2);
            Check(smallest >= 22, "SIZE: the smallest label size written in the A2 Campaign is " + smallest + " (floor 22)");
            Check(a2.Contains("A2ChipHeight = 104f") && a2.Contains("A2NodeSize = 76f") && a2.Contains("A2ChevronSize = 84f") && a2.Contains("A2SetupHeight = 76f") && a2.Contains("A2EnterHeight = 100f"),
                  "SIZE: the chips, the nodes, the arrows and the buttons are all above 48 high");
            Check(a2.Contains("HubStyle.TouchMin"), "SIZE: the home disc hit is the full touch minimum");

            // Nothing the screen does changes a rule: the A2 half reads and words, the actions are the session's.
            string[] banned = { "Random.", "UnityEngine.Random", "RequestSave(", "Profile.Gold +=", "Profile.Shards +=", "SpendGold(", "AddGold(", "GrantBattleResult(" };
            string hits = "";
            for (int i = 0; i < banned.Length; i++) if (a2.Contains(banned[i])) hits += banned[i] + " ";
            Check(hits.Length == 0, "WIRING: the A2 half reads no random, grants nothing and spends nothing itself" + (hits.Length > 0 ? " (found " + hits.Trim() + ")" : ""));

            // The stage path sits in the band between the team row and the tray, so at 20:9 (fewer canvas units of height)
            // the lowest node does not run into the tray, as it did when the path hung from the top edge.
            Check(a2.Contains("_stepper.offsetMin = new Vector2(-width * 0.5f, A2CardBottom + A2CardHeight)")
                  && a2.Contains("_stepper.offsetMax = new Vector2(width * 0.5f, -(A2TeamTop + PortraitSize + 40f))"),
                  "LAYOUT: the stage path stretches between the team row and the tray (no fixed distance from the top edge)");

            string[] files =
            {
                "Assets/Scripts/Core/Session/CampaignA2Switch.cs", "Assets/Scripts/UI/Screens/CampaignScreenA2.cs", "Assets/Scripts/UI/Screens/CampaignScreen.cs",
                "Tools/DevHarness/N1CampaignChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the N1 Campaign files");
        }
    }
}
