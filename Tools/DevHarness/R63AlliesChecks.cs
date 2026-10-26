using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R63 ALLIES: the Friends and Guild offline handling proved without Unity. The switch and the door rules are plain
    /// functions in Core (SocialSwitch) and are run here; the screens' wiring is read out of the source, the way
    /// R62TalentsChecks does it (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR63Allies(string contentDir)
        {
            Line("");
            Line("R63 ALLIES - Friends and Guild offline (the doors left out while there is no cloud, the A2 offline face, the switches)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switches: both on by default, each off through one define, writable for the capture twins, and back after.
            string sw = Read(root, "Assets/Scripts/Core/Session/SocialSwitch.cs");
            Check(SocialSwitch.HideOfflineShippedDefault, "ALLIES: the doors are left out by default while there is no cloud");
            Check(SocialSwitch.A2ShippedDefault, "ALLIES: the A2 offline face is the shipped default");
            Check(sw.Contains("#if EMBERFALL_SOCIAL_HIDE_OFFLINE_OFF") && sw.Contains("HideOfflineShippedDefault = false"),
                  "ALLIES: EMBERFALL_SOCIAL_HIDE_OFFLINE_OFF draws the doors as before");
            Check(sw.Contains("#if EMBERFALL_SOCIAL_A2_OFF") && sw.Contains("A2ShippedDefault = false"), "ALLIES: EMBERFALL_SOCIAL_A2_OFF gives the old pages back");

            bool wasHide = SocialSwitch.HideOffline;
            bool wasA2 = SocialSwitch.A2Enabled;

            // The door rule: left out only with the switch on AND no cloud.
            SocialSwitch.HideOffline = true;
            Check(SocialSwitch.HidesDoors(false), "ALLIES: no cloud and the switch on: the doors are left out");
            Check(!SocialSwitch.HidesDoors(true), "ALLIES: a cloud: the doors are drawn");
            SocialSwitch.HideOffline = false;
            Check(!SocialSwitch.HidesDoors(false) && !SocialSwitch.HidesDoors(true), "ALLIES ROLLBACK: the switch off draws the doors with or without a cloud");
            Check(SocialSwitch.NavCellCount(false) == 5 && SocialSwitch.NavCellCount(true) == 5, "ALLIES ROLLBACK: the switch off keeps the five nav cells");
            SocialSwitch.HideOffline = true;
            Check(SocialSwitch.NavCellCount(false) == 4, "ALLIES: with the GUILD cell left out the bar carries four cells");
            Check(SocialSwitch.NavCellCount(true) == 5, "ALLIES: with a cloud the bar carries five cells");

            // The page rule: the offline face only with the switch on AND no cloud.
            SocialSwitch.A2Enabled = true;
            Check(SocialSwitch.UsesOfflineFace(false) && !SocialSwitch.UsesOfflineFace(true), "ALLIES: a page reached without a cloud draws the offline face, with a cloud the old page");
            SocialSwitch.A2Enabled = false;
            Check(!SocialSwitch.UsesOfflineFace(false) && !SocialSwitch.UsesOfflineFace(true), "ALLIES ROLLBACK: the A2 switch off gives the old page back everywhere");
            SocialSwitch.HideOffline = wasHide;
            SocialSwitch.A2Enabled = wasA2;
            Check(SocialSwitch.HideOffline == wasHide && SocialSwitch.A2Enabled == wasA2, "ALLIES: both switches are put back");

            // The words: one plain line each, no button words, no dashes.
            Check(SocialSwitch.FriendsLine.StartsWith("Friends need an online account") && SocialSwitch.GuildLine.StartsWith("Guilds need an online account"),
                  "ALLIES: each offline face says in one line what is missing");
            Check(SocialSwitch.FriendsLine.IndexOf((char)0x2014) < 0 && SocialSwitch.FriendsLine.IndexOf((char)0x2013) < 0
                  && SocialSwitch.GuildLine.IndexOf((char)0x2014) < 0 && SocialSwitch.GuildLine.IndexOf((char)0x2013) < 0, "ALLIES: the lines have no em or en dash");

            // The Hub: the doors are built only while they are wanted, and the ids and node names stay.
            string hub = Read(root, "Assets/Scripts/UI/Screens/MainMenuScreen.cs");
            Check(CountR57(hub, "SocialSwitch.HidesDoors(App.CloudExpected)") == 2, "WIRING: the Hub asks SocialSwitch.HidesDoors for the Friends rail door and the GUILD nav cell");
            Check(hub.Contains("if (guildDoor)") && hub.Contains("NavCell(\"Guild\", nav, \"GUILD\"") && hub.Contains("\"hub.nav.Guild\""),
                  "WIRING: the GUILD cell keeps its node name and entry id, built only while guildDoor holds");
            Check(hub.Contains("RailButton(\"Friends\"") && hub.Contains("Gated(\"hub.rail.Friends\", OpenFriends)"), "WIRING: the Friends rail door keeps its node name, entry id and action");
            Check(hub.Contains("top -= step;"), "WIRING: with the Friends door out the doors below move up one slot, so the rail has no hole");
            Check(hub.Contains("SocialSwitch.NavCellCount(App.CloudExpected)") && CountR57(hub, "HubStyle.NavCellWidth * cells") == 2,
                  "WIRING: the bar and the chest beside it are measured from the same cell count");
            Check(hub.Contains("if (_friendsButton == null) return;"), "WIRING: the Friends badge refresh copes with the door being out");
            string host = Read(root, "Assets/Scripts/UI/Hud/PanelHost.cs");
            Check(host.Contains("if (!SocialSwitch.HidesDoors(_app.CloudExpected)) Add(\"FRIENDS\", _app.Router.Friends);"), "WIRING: the FRIENDS tab of the player panel is left out with the doors");
            string app = Read(root, "Assets/Scripts/Game/GameApp.cs");
            Check(app.Contains("public bool CloudExpected") && app.Contains("Cloud != null || SupabaseConfig.Current.Configured"),
                  "WIRING: the Hub is built before the cloud is, so the doors ask the config that StartCloud reads");
            string gate = Read(root, "Assets/Scripts/Core/Progression/FeatureGate.cs");
            Check(gate.Contains("\"hub.nav.Guild\"") && gate.Contains("\"hub.rail.Friends\"") && gate.Contains("\"panel.profile.FRIENDS\"") && gate.Contains("\"panel.guild\""),
                  "WIRING: the unlock table still names all four doors, so they come back with a cloud and the gate has nothing to miss");

            // The two pages: the old page stays, the face sits beside it.
            string friends = Read(root, "Assets/Scripts/UI/Screens/FriendsScreen.cs");
            string guild = Read(root, "Assets/Scripts/UI/Screens/GuildScreen.cs");
            string face = Read(root, "Assets/Scripts/UI/Screens/SocialOfflineFace.cs");
            string[] pages = { friends, guild };
            string[] titles = { "FriendsTitle", "GuildTitle" };
            string[] lines = { "FriendsLine", "GuildLine" };
            for (int i = 0; i < 2; i++)
            {
                string name = i == 0 ? "FRIENDS" : "GUILD";
                string src = pages[i];
                Check(src.Contains("if (SocialSwitch.A2Enabled) _face = SocialOfflineFace.Build(this, SocialSwitch." + titles[i] + ", SocialSwitch." + lines[i] + ");"),
                      name + " WIRING: the face is built only while the A2 switch is on, with this page's title and line");
                Check(src.Contains("SlimTopBar { get { return _face != null && App != null && SocialSwitch.UsesOfflineFace(App.Cloud != null); } }"),
                      name + " WIRING: the rank card and Dust pill are hidden only while the offline face is the page");
                Check(src.Contains("ApplyFace();") && src.Contains("_face.Apply(on, Embedded)"), name + " WIRING: show and embedding choose between the old page and the face");
                Check(src.Contains("EmberforgeUI.Ground(Root)") && src.Contains("ScreenChrome.ForgedHeader(Root, \"" + name + "\", Router"), name + " WIRING: the old ground and header are still built");
            }
            Check(friends.Contains("Friends need an online account, and this version cannot connect to one, so there is nobody to add.") && friends.Contains("ForgeButtonKind.Primary"),
                  "FRIENDS ROLLBACK: the old offline page, its words and its form are still in the file");
            Check(guild.Contains("Guilds need an online account, and this version cannot connect to one, so there are no guilds to join."),
                  "GUILD ROLLBACK: the old offline page and its words are still in the file");
            Check(friends.Contains("App.Cloud.Social.ListFriends(") && guild.Contains("guild.ListMyRequests(") && friends.Contains("OnCopyCode") && guild.Contains("OnCreate"),
                  "WIRING: the online paths (list, requests, copy, create) are untouched");

            // The face: one cream panel, one line, a back disc, no button of any kind and so no grey one and no Primary.
            Check(face.Contains("A2Kit.ChunkPanel(\"Panel\", root, 26)") && face.Contains("\"Line\"") && face.Contains("\"Back\"") && face.Contains("\"Header\"") && face.Contains("\"Title\""),
                  "WIRING: the face is a header (Back, Title) and one cream Panel with one Line");
            Check(face.Contains("screen.Router.Back()"), "WIRING: Back goes where it went (Router.Back)");
            Check(CountR57(face, "A2Kit.Button(") == 0 && CountR57(face, "A2ButtonKind") == 0 && CountR57(face, "EmberforgeUI.Button(") == 0 && CountR57(face, "ForgeButtonKind") == 0,
                  "BUTTONS: the face draws no button, so no Primary, no Secondary and no grey one");
            Check(CountR57(face, "AddComponent<Button>()") == 1, "BUTTONS: the only control is the back disc");
            Check(face.Contains("A2Kit.Display") && face.Contains("A2Kit.BodyBold") && !face.Contains("CreateDynamicFont") && !face.Contains("GetBuiltinResource") && !face.Contains("Font.CreateDynamic"),
                  "FONTS: the face draws only the kit's Lilita One and Nunito");
            string[] banned = { "Random", "DeterministicRng", ".Gold +=", ".Gold -=", "PurchaseGrant", "GrantItem", "RequestSave", "Session." };
            string hits = "";
            for (int i = 0; i < banned.Length; i++) if (face.Contains(banned[i])) hits += banned[i] + " ";
            Check(hits.Length == 0, "WIRING: the face reads and writes no save, grant, purchase or random call" + (hits.Length > 0 ? " (found " + hits.Trim() + ")" : ""));

            // Sizes: the back disc is a full touch target, the line never shrinks below 22.
            Check(face.Contains("HubStyle.TouchMin, HubStyle.TouchMin"), "SIZE: the back disc's hit box is HubStyle.TouchMin (48 or more)");
            Check(face.Contains("LineMin = 22") && face.Contains("UIBuilder.BestFit(face.Line, LineMin, LineMax)"), "SIZE: the line shrinks no lower than 22");
            int smallest = R61SmallestSize(face);
            Check(smallest >= 22, "SIZE: the smallest label size written in the offline face is " + smallest + " (floor 22)");

            string[] files =
            {
                "Assets/Scripts/Core/Session/SocialSwitch.cs", "Assets/Scripts/UI/Screens/SocialOfflineFace.cs", "Assets/Scripts/UI/Screens/FriendsScreen.cs",
                "Assets/Scripts/UI/Screens/GuildScreen.cs", "Assets/Scripts/UI/Screens/MainMenuScreen.cs", "Assets/Scripts/UI/Hud/PanelHost.cs",
                "Tools/DevHarness/R63AlliesChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R63 files");
        }
    }
}
