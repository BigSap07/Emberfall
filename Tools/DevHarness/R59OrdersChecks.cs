using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R59 ORDERS: the A2 Daily Orders screen proved without Unity. The words and the order of the controls are plain
    /// functions in Core (OrdersPick) and are run here; the screen's wiring is read out of the source, the way
    /// R58HeroDetailChecks does it (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR59Orders(string contentDir)
        {
            Line("");
            Line("R59 ORDERS - the A2 Daily Orders screen (switch, the one Primary, the words, the claim paths, the node names, size floors)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, off through the one define, writable for the capture twins.
            string sw = Read(root, "Assets/Scripts/Core/Session/OrdersA2Switch.cs");
            Check(OrdersA2Switch.ShippedDefault, "ORDERS: the A2 screen is the shipped default");
            Check(sw.Contains("#if EMBERFALL_ORDERS_A2_OFF") && sw.Contains("ShippedDefault = false"), "ORDERS: EMBERFALL_ORDERS_A2_OFF gives the old screen back");
            bool was = OrdersA2Switch.Enabled;
            OrdersA2Switch.Enabled = false;
            Check(!OrdersA2Switch.Enabled, "ORDERS: the switch can be forced off for the legacy twin");
            OrdersA2Switch.Enabled = was;

            // The one Primary: the first claimable thing in screen order leads, every later claim is a Secondary, nothing claimable gives no control.
            bool given = false;
            int r1 = OrdersPick.NextRole(false, ref given);
            Check(r1 == OrdersPick.RoleNone && !given, "ORDERS: a thing that cannot be claimed gets no control and does not use the Primary");
            int r2 = OrdersPick.NextRole(true, ref given);
            int r3 = OrdersPick.NextRole(true, ref given);
            int r4 = OrdersPick.NextRole(false, ref given);
            Check(r2 == OrdersPick.RolePrimary && r3 == OrdersPick.RoleSecondary && r4 == OrdersPick.RoleNone,
                  "ORDERS: the first claimable thing is the one Primary, the next is a Secondary, a closed one stays without a control");
            bool g2 = false;
            int primaries = 0;
            for (int i = 0; i < 8; i++) if (OrdersPick.NextRole(i % 2 == 0, ref g2) == OrdersPick.RolePrimary) primaries++;
            Check(primaries == 1, "ORDERS: eight rows with four claimable make exactly one Primary");

            // Words.
            Check(OrdersPick.ProgressText(3, 5) == "3 / 5" && OrdersPick.ProgressText(9, 5) == "5 / 5" && OrdersPick.ProgressText(-1, 5) == "0 / 5",
                  "ORDERS: progress reads '3 / 5' and never runs past its target");
            Check(OrdersPick.ClaimedCount(2, 5) == "2 of 5 claimed", "ORDERS: the head reads '2 of 5 claimed'");
            Check(OrdersPick.ChestProgress(3, 5, false) == "3 of 5 orders" && OrdersPick.ChestProgress(4, 5, true) == "4 of 5 days", "ORDERS: the chests count orders and days");
            Check(OrdersPick.FormatHours(0.25) == "15 MIN" && OrdersPick.FormatHours(0.75) == "45 MIN" && OrdersPick.FormatHours(1.0) == "1 H" && OrdersPick.FormatHours(1.5) == "1.5 H",
                  "ORDERS: rewards read in minutes below an hour and in hours above");
            Check(OrdersPick.Countdown(6 * 3600 + 12 * 60 + 5) == "6H 12M" && OrdersPick.Countdown(-5) == "0H 00M", "ORDERS: the countdown reads 6H 12M and never goes negative");
            Check(OrdersPick.ClaimDayLabel(4) == "CLAIM DAY 4" && OrdersPick.DayText(4, 7) == "DAY 4 OF 7", "ORDERS: the login card names its day");
            Check(OrdersPick.TodayDay(true, 4, 7) == 4 && OrdersPick.TodayDay(false, 5, 7) == 4 && OrdersPick.TodayDay(false, 1, 7) == 7 && OrdersPick.TodayDay(true, 1, 7) == 1,
                  "ORDERS: the login card shows the day to claim, else the day already taken (day 7 after a wrap)");
            Check(OrdersPick.BackTomorrow(5) == "Claimed. Day 5 is tomorrow.", "ORDERS: a taken login says when the next one is");
            Check(OrdersPick.Hint(2, "", 0, 0, "6H 12M") == "2 things to collect. New orders in 6H 12M."
                  && OrdersPick.Hint(1, "", 0, 0, "1H 00M") == "1 thing to collect. New orders in 1H 00M.",
                  "ORDERS: with something ready the hint says how many things, plainly");
            Check(OrdersPick.Hint(0, "Fight 5 times", 3, 5, "2H 00M") == "Closest: Fight 5 times, 3 / 5. New orders in 2H 00M.",
                  "ORDERS: with nothing claimable the hint names the closest order");
            Check(OrdersPick.Hint(0, "", 0, 0, "2H 00M") == "All done for today. New orders in 2H 00M.", "ORDERS: with everything done the hint says so");
            Check(OrdersPick.ClosestUnfinished(new[] { 5, 1, 4, 2 }, new[] { 5, 5, 5, 5 }) == 2, "ORDERS: the closest order is the unfinished one with the largest share");
            Check(OrdersPick.ClosestUnfinished(new[] { 5, 5 }, new[] { 5, 5 }) == -1 && OrdersPick.ClosestUnfinished(new int[0], new int[0]) == -1,
                  "ORDERS: no unfinished order means no closest one");
            Check(OrdersPick.RoadLinkShown(true) && !OrdersPick.RoadLinkShown(false), "ORDERS: the Wayfarer's Road link is drawn only while the Road is open");
            Check(OrdersPick.ClaimLabel == "CLAIM" && OrdersPick.OpenChestLabel == "OPEN CHEST" && OrdersPick.RoadLabel == "WAYFARER'S ROAD",
                  "ORDERS: the labels are CLAIM, OPEN CHEST and WAYFARER'S ROAD");

            // The screen source.
            string src = Read(root, "Assets/Scripts/UI/Screens/OrdersScreenA2.cs");
            string old = Read(root, "Assets/Scripts/UI/Screens/OrdersScreen.cs");
            Check(old.Contains("if (OrdersA2Switch.Enabled) { BuildA2(); return; }"), "WIRING: Build takes the A2 half only while the switch is on, the old build stays below it");
            Check(old.Contains("sealed partial class OrdersScreen"), "WIRING: the screen is one partial class, the old half untouched");
            Check(old.Contains("if (_a2) { RebuildA2(); return; }"), "WIRING: Rebuild routes to the A2 half only while it is built");
            Check(src.Contains("SlimTopBar { get { return _a2; } }"), "WIRING: the rank card and Dust pill are hidden only while the A2 half is on");
            Check(src.Contains("\"Header\"") && src.Contains("\"Back\"") && src.Contains("Router.Back()"), "WIRING: Header/Back goes where it went (Router.Back)");
            Check(src.Contains("\"WayfarersRoad\"") && src.Contains("ScreenId.WayfarersRoad") && src.Contains("OrdersPick.RoadLinkShown(WayfarersRoadSwitch.Enabled)"),
                  "WIRING: the Wayfarer's Road entry keeps its node name and its target, behind the Road's own switch");
            string[] names = { "\"Order_\"", "\"Claim\"", "\"DailyChest\"", "\"WeeklyChest\"", "\"Open\"", "\"Calendar\"", "\"ClaimDay\"" };
            string missing = "";
            for (int i = 0; i < names.Length; i++) if (!src.Contains(names[i])) missing += names[i] + " ";
            Check(missing.Length == 0, "WIRING: the node names the old page had are all kept" + (missing.Length > 0 ? " (missing " + missing.Trim() + ")" : ""));
            Check(src.Contains("OnClaimOrder(id)") && src.Contains("OnClaimDaily") && src.Contains("OnClaimWeekly") && src.Contains("OnClaimCalendar"),
                  "WIRING: all four claims go through the handlers the old page used (order, daily chest, weekly chest, login day)");
            Check(!src.Contains("DailyLoop.Claim") && !src.Contains(".Profile") && !src.Contains("Content.Orders") && !src.Contains("Balance"),
                  "WIRING: the A2 half calls no claim itself and touches no profile, no content and no balance, so it decides nothing");
            Check(src.Contains("DailyLoop.Board(App.Session"), "WIRING: every figure is read off DailyLoop.Board");

            // One Primary: the kind of a claim control is only ever chosen by OrdersPick.NextRole through KindOf.
            Check(CountR57(src, "A2ButtonKind.Primary") == 1, "WIRING: Primary is named once, in KindOf, so no control is a Primary by hand");
            Check(CountR57(src, "OrdersPick.NextRole(") == 3, "WIRING: the order rows, the chests and the login day each ask OrdersPick.NextRole once");
            Check(CountR57(src, "A2Kit.Button(") == 4 && CountR57(src, "KindOf(role)") == 3 && CountR57(src, "A2ButtonKind.Quiet") == 1,
                  "WIRING: four buttons exist, three are claim controls typed by NextRole and the Road link is the one Quiet");
            Check(!src.Contains("Interactable = false") && !src.Contains("SetDisabledMix"), "WIRING: no button is ever drawn disabled, a closed claim has no button at all");

            // Touch targets (48 is the floor) and text (22 is the floor), from the values in the code.
            Check(OrdersPick.ClaimButtonWidth >= 48f && OrdersPick.ClaimButtonHeight >= 48f, "SIZE: CLAIM is " + OrdersPick.ClaimButtonWidth + " x " + OrdersPick.ClaimButtonHeight + " (floor 48)");
            Check(OrdersPick.ChestButtonWidth >= 48f && OrdersPick.ChestButtonHeight >= 48f, "SIZE: OPEN CHEST is " + OrdersPick.ChestButtonWidth + " x " + OrdersPick.ChestButtonHeight + " (floor 48)");
            Check(OrdersPick.LoginButtonHeight >= 48f, "SIZE: CLAIM DAY is " + OrdersPick.LoginButtonHeight + " high (floor 48)");
            Check(OrdersPick.LinkWidth >= 48f && OrdersPick.LinkHeight >= 48f, "SIZE: the Road link is " + OrdersPick.LinkWidth + " x " + OrdersPick.LinkHeight + " (floor 48)");
            Check(src.Contains("HubStyle.TouchMin, HubStyle.TouchMin"), "SIZE: the back disc's hit box is HubStyle.TouchMin");
            Check(OrdersPick.MinTextSize >= 22, "SIZE: the smallest text the screen may shrink to is " + OrdersPick.MinTextSize + " (floor 22)");
            Check(!src.Contains("UITheme.FontTiny"), "SIZE: no 20 point tiny text is used on the screen");
            int smallest = SmallestLabelSize(src);
            Check(smallest >= 22, "SIZE: the smallest label size written in the A2 Orders screen is " + smallest + " (floor 22)");

            string[] files =
            {
                "Assets/Scripts/Core/Session/OrdersA2Switch.cs", "Assets/Scripts/UI/Screens/OrdersScreenA2.cs",
                "Assets/Scripts/UI/Screens/OrdersScreen.cs", "Tools/DevHarness/R59OrdersChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R59 files");
        }
    }
}
