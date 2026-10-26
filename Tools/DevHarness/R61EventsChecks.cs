using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R61 EVENTS: the A2 Events screen proved without Unity. The words and the order of the controls are plain functions in
    /// Core (EventsPick) and are run here; the screen's wiring is read out of the source, the way R60StoreChecks does it
    /// (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static LiveQuestView R61Quest(string id, bool claimed, bool canClaim)
        {
            LiveQuestView q = new LiveQuestView();
            q.Id = id;
            q.Line = "Win 3 stages";
            q.Points = 20;
            q.Claimed = claimed;
            q.CanClaim = canClaim;
            q.Done = claimed || canClaim;
            return q;
        }

        private static LiveTierView R61Tier(int index, int points, bool freeReady, bool paidReady, bool reached)
        {
            LiveTierView t = new LiveTierView();
            t.Index = index;
            t.Points = points;
            t.HasFree = true;
            t.FreeShort = "3 h idle Gold";
            t.HasPaid = true;
            t.PaidShort = "5 Slag";
            t.FreeCanClaim = freeReady;
            t.PaidCanClaim = paidReady;
            t.Reached = reached;
            return t;
        }

        private static void CheckR61Events(string contentDir)
        {
            Line("");
            Line("R61 EVENTS - the A2 Events screen (switch, the one Primary CLAIM, the words, the claim and buy paths, the node names, size floors)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, off through the one define, writable for the capture twins, and back on after.
            string sw = Read(root, "Assets/Scripts/Core/Session/EventsA2Switch.cs");
            Check(EventsA2Switch.ShippedDefault, "EVENTS: the A2 screen is the shipped default");
            Check(sw.Contains("#if EMBERFALL_EVENTS_A2_OFF") && sw.Contains("ShippedDefault = false"), "EVENTS: EMBERFALL_EVENTS_A2_OFF gives the old screen back");
            bool was = EventsA2Switch.Enabled;
            EventsA2Switch.Enabled = false;
            Check(!EventsA2Switch.Enabled, "EVENTS ROLLBACK: the switch can be forced off, and that is the old screen's path");
            EventsA2Switch.Enabled = true;
            Check(EventsA2Switch.Enabled, "EVENTS ROLLBACK: and back on");
            EventsA2Switch.Enabled = was;

            // The next claim: quests first, then each tier low to high, the free reward before the paid one.
            int index;
            List<LiveQuestView> noQuests = new List<LiveQuestView>();
            List<LiveTierView> noTiers = new List<LiveTierView>();
            Check(EventsPick.NextClaim(noQuests, noTiers, out index) == EventsPick.ClaimNone && index == -1, "EVENTS: with nothing ready there is no claim");
            List<LiveQuestView> quests = new List<LiveQuestView>();
            quests.Add(R61Quest("a", true, false));
            quests.Add(R61Quest("b", false, false));
            quests.Add(R61Quest("c", false, true));
            quests.Add(R61Quest("d", false, true));
            List<LiveTierView> tiers = new List<LiveTierView>();
            tiers.Add(R61Tier(1, 20, false, true, true));
            tiers.Add(R61Tier(2, 40, true, false, true));
            tiers.Add(R61Tier(3, 80, false, false, false));
            Check(EventsPick.NextClaim(quests, tiers, out index) == EventsPick.ClaimQuest && index == 2, "EVENTS: a ready quest leads, the first one in screen order");
            quests[2].CanClaim = false;
            quests[3].CanClaim = false;
            Check(EventsPick.NextClaim(quests, tiers, out index) == EventsPick.ClaimPaid && index == 0, "EVENTS: with no quest ready the lowest ready tier leads");
            tiers[0].PaidCanClaim = false;
            Check(EventsPick.NextClaim(quests, tiers, out index) == EventsPick.ClaimFree && index == 1, "EVENTS: a ready free reward leads the paid one of a higher tier");
            tiers[1].FreeCanClaim = false;
            Check(EventsPick.NextClaim(quests, tiers, out index) == EventsPick.ClaimNone, "EVENTS: when everything is claimed the claim is none");

            // The next reward line, the counts and the words.
            Check(EventsPick.NextTierToReach(tiers) == 2 && EventsPick.ClaimedQuests(quests) == 1, "EVENTS: the next tier to reach is the first one not reached; claimed quests are counted");
            Check(EventsPick.NextRewardLine(tiers, 60, false) == "At 80 PTS: 3 h idle Gold  (20 TO GO)",
                  "EVENTS: the next reward names its points, its free reward and the points still to go");
            Check(EventsPick.NextRewardLine(tiers, 60, true) == "At 80 PTS: 3 h idle Gold  and  5 Slag  (20 TO GO)",
                  "EVENTS: the paid reward is added only when the Event Track is bought");
            tiers[2].Reached = true;
            Check(EventsPick.NextRewardLine(tiers, 99, true) == "Every tier is reached.", "EVENTS: with every tier reached the card says so");
            Check(EventsPick.ClaimedWord(2, 6) == "2 OF 6 CLAIMED", "EVENTS: claimed quests are one count (2 OF 6 CLAIMED)");
            Check(EventsPick.CardTitle(EventsPick.ClaimQuest) == "QUEST DONE" && EventsPick.CardTitle(EventsPick.ClaimFree) == "REWARD READY"
                  && EventsPick.CardTitle(EventsPick.ClaimPaid) == "PAID REWARD READY" && EventsPick.CardTitle(EventsPick.ClaimNone) == "NEXT REWARD",
                  "EVENTS: the next-up card is titled for what it holds");
            Check(EventsPick.TimeLeft(3, 259200L) == "3 DAYS LEFT" && EventsPick.TimeLeft(1, 90000L) == "1 DAY LEFT" && EventsPick.TimeLeft(1, 7000L) == "ENDS IN 2 H",
                  "EVENTS: days left read in days, the last day reads in hours");
            Check(EventsPick.ProgressLine(120, 600, "Event Points") == "120 / 600 EVENT POINTS" && EventsPick.Fill(300, 600) == 0.5f && EventsPick.Fill(5, 0) == 0f && EventsPick.Fill(900, 600) == 1f,
                  "EVENTS: the progress line and the bar fill read the view (0 to 1)");
            Check(EventsPick.SlotLabel(true) == "WEEKLY" && EventsPick.SlotLabel(false) == "MONTHLY", "EVENTS: the rows read WEEKLY and MONTHLY");

            // The one Primary: the claim is it; a later claim would be a Secondary; a thing that cannot act has no control.
            bool given = false;
            Check(EventsPick.NextRole(false, ref given) == EventsPick.RoleNone && !given, "EVENTS: a thing that cannot be done gets no control and does not use the Primary");
            Check(EventsPick.NextRole(true, ref given) == EventsPick.RolePrimary && EventsPick.NextRole(true, ref given) == EventsPick.RoleSecondary,
                  "EVENTS: the first control that can act is the one Primary, the next is a Secondary");

            // BUY: shown only when it can act; a paid action is never orange; a control that cannot act is a line, not a button.
            Check(EventsPick.BuyShown(true, true, false, false, false), "EVENTS: an offer on sale in a store that can sell shows BUY");
            Check(!EventsPick.BuyShown(false, true, false, false, false) && !EventsPick.BuyShown(true, false, false, false, false) && !EventsPick.BuyShown(true, true, true, false, false)
                  && !EventsPick.BuyShown(true, true, false, true, false) && !EventsPick.BuyShown(true, true, false, false, true),
                  "EVENTS: coming soon, locked, owned, sales closed and a purchase in flight all show no BUY");
            Check(EventsPick.BuyLabel("EUR 4.99") == "BUY  EUR 4.99", "EVENTS: BUY reads the price");
            Check(EventsPick.NoBuyLine(true, false, "SALES CLOSED", "EUR 4.99") == "SALES CLOSED" && EventsPick.NoBuyLine(false, false, "", "EUR 4.99") == "COMING SOON  EUR 4.99"
                  && EventsPick.NoBuyLine(true, true, "", "EUR 4.99") == "WAITING FOR THE STORE" && EventsPick.NoBuyLine(true, false, "", "EUR 4.99") == "EUR 4.99",
                  "EVENTS: where BUY cannot act a plain line stands in its place (the reason, or the price)");

            // The screen source.
            string src = Read(root, "Assets/Scripts/UI/Screens/LiveEventsScreenA2.cs");
            string old = Read(root, "Assets/Scripts/UI/Screens/LiveEventsScreen.cs");
            Check(old.Contains("if (EventsA2Switch.Enabled) { BuildA2(); return; }"), "WIRING: Build takes the A2 half only while the switch is on, the old build stays below it");
            Check(old.Contains("sealed partial class LiveEventsScreen"), "WIRING: the screen is one partial class, the old half untouched");
            Check(old.Contains("if (_a2) { RebuildA2(); return; }"), "WIRING: Rebuild routes to the A2 half only while it is built");
            Check(src.Contains("SlimTopBar { get { return _a2; } }"), "WIRING: the rank card and Dust pill are hidden only while the A2 half is on");
            Check(src.Contains("\"Header\"") && src.Contains("\"Back\"") && src.Contains("Router.Back()"), "WIRING: Header/Back goes where it went (Router.Back)");
            Check(src.Contains("\"EVENTS\""), "WIRING: the title reads EVENTS");
            string[] names = { "\"Tabs\"", "\"Tab\" +", "\"Body\"", "\"LimitedEvents\"", "\"Claim\"", "\"Quest_\"", "\"Buy_\"", "\"Owned_\"", "\"NotForSale\"" };
            string missing = "";
            for (int i = 0; i < names.Length; i++) if (!src.Contains(names[i])) missing += names[i] + " ";
            Check(missing.Length == 0, "WIRING: the node names the old page had are all kept" + (missing.Length > 0 ? " (missing " + missing.Trim() + ")" : ""));
            Check(src.Contains("Router.Show(ScreenId.Events)"), "WIRING: the door to the limited-time events page is kept");

            // Every claim and every purchase goes through the handlers the old page used; the A2 half decides nothing.
            Check(src.Contains("OnClaimQuest(id)") && src.Contains("OnClaimFree(tier)") && src.Contains("OnClaimPaid(tier)") && src.Contains("Buy(id)") && src.Contains("SetSlot(slot)"),
                  "WIRING: a claim goes through OnClaimQuest, OnClaimFree or OnClaimPaid, a purchase through Buy, a row through SetSlot");
            Check(src.Contains("LiveEvents.View(App.Session"), "WIRING: every figure and sentence is read off LiveEvents.View");
            Check(src.Contains(".Index;") && src.Contains("v.Tiers[index]"), "WIRING: a tier claim passes the tier's own Index, not its place in the list");
            string[] banned = { "PurchaseGrants", "SealedGrants", "PurchaseGrant ", "GrantItem", "StoreOffers.Fulfil", ".Gold +=", ".Gold -=", ".RelicDust +=", "Random", "DeterministicRng", ".Summon(", "GrantHeroDirect",
                                ".Profile", "Balance", "SetDisabledMix" };
            string hits = "";
            for (int i = 0; i < banned.Length; i++) if (src.Contains(banned[i])) hits += banned[i] + " ";
            Check(hits.Length == 0, "WIRING: the A2 half names no grant, no purchase, no purse, no profile and no random call" + (hits.Length > 0 ? " (found " + hits.Trim() + ")" : ""));

            // One Primary: CLAIM is the only control that can be one, and its kind comes from EventsPick.NextRole.
            Check(CountR57(src, "A2ButtonKind.Primary") == 1 && CountR57(src, "EventsPick.NextRole(") == 1, "WIRING: Primary is named once, on the one CLAIM, and its role comes from EventsPick.NextRole");
            Check(CountR57(src, "A2Kit.Button(") == 3 && CountR57(src, "A2ButtonKind.Quiet") == 1 && CountR57(src, "A2ButtonKind.Secondary") == 2,
                  "WIRING: three buttons exist: CLAIM (Primary or Secondary), BUY (Secondary) and the door (Quiet); BUY is built once per offer, two offers at most");
            Check(src.Contains("A2ButtonKind.Secondary);") && src.Contains("EventsPick.BuyLabel(price)"), "WIRING: a paid (EUR) action is a Secondary with the price in its label, never orange");
            Check(src.Contains("EventsPick.NoBuyLine(") && src.Contains("\"NOT FOR SALE\""), "WIRING: a control that cannot act is a plain line, not a grey button");

            // The Sealed offers: the full fixed contents and the price are drawn before anything can be bought.
            Check(src.Contains("v.TrackLines") && src.Contains("v.PackLines") && src.Contains("v.TrackPrice") && src.Contains("v.PackPrice"),
                  "WIRING: the full fixed contents and the price of the Event Track and the event pack are drawn from the view");

            // Touch targets (48 is the floor) and text (22 is the floor), from the values in the code.
            Check(EventsPick.ListWidth >= 48f && EventsPick.RowHeight >= 48f, "SIZE: an event row is " + EventsPick.ListWidth + " x " + EventsPick.RowHeight + " (floor 48)");
            Check(EventsPick.ClaimWidth >= 48f && EventsPick.ClaimHeight >= 48f, "SIZE: CLAIM is " + EventsPick.ClaimWidth + " x " + EventsPick.ClaimHeight + " (floor 48)");
            Check(EventsPick.BuyHeight >= 48f, "SIZE: BUY is " + EventsPick.BuyHeight + " high (floor 48)");
            Check(EventsPick.DoorHeight >= 48f, "SIZE: the door is " + EventsPick.DoorHeight + " high (floor 48)");
            Check(src.Contains("HubStyle.TouchMin, HubStyle.TouchMin"), "SIZE: the back disc's hit box is HubStyle.TouchMin");
            Check(EventsPick.MinTextSize >= 22, "SIZE: the smallest text the screen may shrink to is " + EventsPick.MinTextSize + " (floor 22)");
            Check(src.Contains("UIBuilder.BestFit(label, EventsPick.MinTextSize, size)"), "SIZE: every text shrinks no lower than EventsPick.MinTextSize");
            Check(!src.Contains("UITheme.FontTiny"), "SIZE: no 20 point tiny text is used on the screen");
            int smallest = R61SmallestSize(src);
            Check(smallest >= 22, "SIZE: the smallest label size written in the A2 Events screen is " + smallest + " (floor 22)");

            string[] files =
            {
                "Assets/Scripts/Core/Session/EventsA2Switch.cs", "Assets/Scripts/UI/Screens/LiveEventsScreenA2.cs",
                "Assets/Scripts/UI/Screens/LiveEventsScreen.cs", "Tools/DevHarness/R61EventsChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R61 files");
        }

        /// <summary>The smallest integer font size written after the third argument of A2Text, A2Kit.Label, A2Kit.Button or A2Kit.Chunky in the source.</summary>
        private static int R61SmallestSize(string src)
        {
            int smallest = int.MaxValue;
            string[] lines = src.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.IndexOf("A2Text(", StringComparison.Ordinal) < 0 && line.IndexOf("A2Kit.Label(", StringComparison.Ordinal) < 0
                    && line.IndexOf("A2Kit.Button(", StringComparison.Ordinal) < 0 && line.IndexOf("A2Kit.Chunky(", StringComparison.Ordinal) < 0
                    && line.IndexOf("A2Mark(", StringComparison.Ordinal) < 0) continue;
                if (line.IndexOf("static ", StringComparison.Ordinal) >= 0) continue;   // a declaration, not a call
                int comma = -1, depth = 0, seen = 0;
                bool inString = false;
                for (int k = 0; k < line.Length; k++)
                {
                    char ch = line[k];
                    if (ch == '"') { inString = !inString; continue; }
                    if (inString) continue;
                    if (ch == '(') depth++;
                    else if (ch == ')') depth--;
                    else if (ch == ',' && depth == 1) { seen++; if (seen == 3) { comma = k; break; } }
                }
                if (comma < 0) continue;
                int p = comma + 1;
                while (p < line.Length && line[p] == ' ') p++;
                int q = p;
                while (q < line.Length && char.IsDigit(line[q])) q++;
                int size;
                if (q > p && int.TryParse(line.Substring(p, q - p), out size) && size < smallest) smallest = size;
            }
            return smallest == int.MaxValue ? 0 : smallest;
        }
    }
}
