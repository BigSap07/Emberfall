using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R60 STORE: the A2 Store screen proved without Unity. The words and the order of the controls are plain functions
    /// in Core (StorePick) and are run here; the screen's wiring is read out of the source, the way R59OrdersChecks
    /// does it (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR60Store(string contentDir)
        {
            Line("");
            Line("R60 STORE - the A2 Store screen (switch, the one Primary BUY, the words, the purchase paths, the node names, size floors)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, off through the one define, writable for the capture twins.
            string sw = Read(root, "Assets/Scripts/Core/Session/StoreA2Switch.cs");
            Check(StoreA2Switch.ShippedDefault, "STORE: the A2 screen is the shipped default");
            Check(sw.Contains("#if EMBERFALL_STORE_A2_OFF") && sw.Contains("ShippedDefault = false"), "STORE: EMBERFALL_STORE_A2_OFF gives the old screen back");
            bool was = StoreA2Switch.Enabled;
            StoreA2Switch.Enabled = false;
            Check(!StoreA2Switch.Enabled, "STORE: the switch can be forced off for the legacy twin");
            StoreA2Switch.Enabled = was;

            // The tabs, in order, and the start tab.
            Check(StorePick.TabLabel(StorePick.TabPass) == "PASS" && StorePick.TabLabel(StorePick.TabPacks) == "PACKS"
                  && StorePick.TabLabel(StorePick.TabShops) == "SHOPS" && StorePick.TabLabel(StorePick.TabSkins) == "SKINS" && StorePick.TabCount == 4,
                  "STORE: the tabs read PASS, PACKS, SHOPS, SKINS");
            Check(StorePick.StartTab == StorePick.TabPacks, "STORE: the Store opens on PACKS");

            // The one Primary: BUY leads, every later claim is a Secondary, a thing that cannot act has no control.
            bool given = false;
            int r1 = StorePick.NextRole(false, ref given);
            Check(r1 == StorePick.RoleNone && !given, "STORE: a thing that cannot be done gets no control and does not use the Primary");
            int r2 = StorePick.NextRole(true, ref given);
            int r3 = StorePick.NextRole(true, ref given);
            Check(r2 == StorePick.RolePrimary && r3 == StorePick.RoleSecondary, "STORE: the first control that can act is the one Primary, the next is a Secondary");

            // BUY is shown only when it can act.
            Check(StorePick.BuyShown(true, true, false), "STORE: a pack on sale in a store that can sell shows BUY");
            Check(!StorePick.BuyShown(false, true, false) && !StorePick.BuyShown(true, false, false) && !StorePick.BuyShown(true, true, true),
                  "STORE: coming soon, sold out or locked, and already owned all show no BUY");

            // Words.
            Check(StorePick.BuyLabel("EUR 4.99", false) == "BUY  EUR 4.99", "STORE: the Primary reads the price (BUY  EUR 4.99)");
            Check(StorePick.BuyLabel("EUR 4.99", true) == "WAITING FOR THE STORE", "STORE: a purchase in flight says it is waiting for the store");
            Check(StorePick.ChooseLabel(false, false) == "CHOOSE A HERO" && StorePick.ChooseLabel(false, true) == "CHANGE HERO"
                  && StorePick.ChooseLabel(true, false) == "CHOOSE A RELIC" && StorePick.ChooseLabel(true, true) == "CHANGE RELIC",
                  "STORE: the pick step reads CHOOSE A HERO, then CHANGE HERO (and the relic twins)");
            Check(StorePick.ChosenLine(false, "ARDEN") == "Your hero: ARDEN" && StorePick.ChosenLine(false, "") == "Pick the hero before you buy.",
                  "STORE: the line above the pick says who was picked, or that a pick is needed");
            Check(StorePick.BuyOpensPicker(true, false) && !StorePick.BuyOpensPicker(true, true) && !StorePick.BuyOpensPicker(false, false),
                  "STORE: BUY on a pack that needs a pick and has none opens the pick; with a pick, or on a pack that needs none, it buys");
            Check(StorePick.ChoiceBelongsTo("starter_pact", "starter_pact") && !StorePick.ChoiceBelongsTo("starter_pact", "other") && !StorePick.ChoiceBelongsTo("", "other"),
                  "STORE: a pick belongs to the one pack it was made for");
            Check(StorePick.ModeNote(StoreMode.Test) == "TEST STORE: FREE, NO REAL MONEY MOVES" && StorePick.ModeNote(StoreMode.Live).Length == 0
                  && StorePick.ModeNote(StoreMode.ComingSoon).StartsWith("COMING SOON"),
                  "STORE: the test store says it is free in one line, a live store says nothing, an unopened store says coming soon");
            Check(StorePick.RestoreLabel == "RESTORE PURCHASES", "STORE: the restore link reads RESTORE PURCHASES");
            Check(StorePick.PageText(0, 3) == "PAGE 1 OF 3", "STORE: the pager reads PAGE 1 OF 3");
            Check(StorePick.RowsPerPage(900f, 200f, 80f, 6f) == 8 && StorePick.RowsPerPage(100f, 200f, 80f, 6f) == 3 && StorePick.PageOf(9, 4) == 2 && StorePick.PageOf(-1, 4) == 0,
                  "STORE: the list shows 3 to 8 rows a page and a selected row is always on the shown page");

            // The screen source.
            string src = Read(root, "Assets/Scripts/UI/Screens/StoreScreenA2.cs");
            string old = Read(root, "Assets/Scripts/UI/Screens/StoreScreen.cs");
            Check(old.Contains("if (StoreA2Switch.Enabled) { BuildA2(); return; }"), "WIRING: Build takes the A2 half only while the switch is on, the old build stays below it");
            Check(old.Contains("sealed partial class StoreScreen"), "WIRING: the screen is one partial class, the old half untouched");
            Check(old.Contains("if (_a2) { RebuildA2(); return; }"), "WIRING: Rebuild routes to the A2 half only while it is built");
            Check(src.Contains("SlimTopBar { get { return _a2; } }"), "WIRING: the rank card and Dust pill are hidden only while the A2 half is on");
            Check(src.Contains("\"Header\"") && src.Contains("\"Back\"") && src.Contains("Router.Back()"), "WIRING: Header/Back goes where it went (Router.Back)");
            Check(old.Contains("Tab _tab = Tab.Packs"), "WIRING: the screen opens on PACKS");
            string[] names = { "\"Tabs\"", "\"Offer_\"", "\"Detail\"", "\"Buy\"", "\"Restore\"", "\"PrevList\"", "\"NextList\"", "\"ListPage\"", "\"Waiting\"" };
            string missing = "";
            for (int i = 0; i < names.Length; i++) if (!src.Contains(names[i])) missing += names[i] + " ";
            Check(missing.Length == 0, "WIRING: the node names the old page had are all kept" + (missing.Length > 0 ? " (missing " + missing.Trim() + ")" : ""));

            // Every purchase and every claim goes through the handlers the old page used.
            Check(CountR57(src, "Buy(captured.Id, pick)") == 1 && src.Contains("_service.Flow.Restore(") && src.Contains("OpenWaitingPicker(entry, isRestore)")
                  && src.Contains("ClaimLedger()") && src.Contains("ClaimGrowth(index)"),
                  "WIRING: BUY goes through Buy, RESTORE through the flow's Restore, a waiting pick through OpenWaitingPicker, the claims through ClaimLedger and ClaimGrowth");
            Check(!src.Contains("PurchaseGrants") && !src.Contains("FinishPurchase(") && !src.Contains("FinishRestore(") && !src.Contains(".Profile") && !src.Contains("Balance"),
                  "WIRING: the A2 half grants nothing itself and touches no profile and no balance, so it decides nothing");
            Check(src.Contains("StoreOffers.View(App.Session"), "WIRING: every offer, price and content line is read off StoreOffers.View");
            Check(src.Contains("o.Lines.Count") && src.Contains("StorePick.ContentsLabel"), "WIRING: the full fixed contents are drawn on the detail card under their label");
            Check(src.Contains("o.PriceLabel"), "WIRING: the price is drawn on the card and in the BUY label");

            // One Primary: BUY is the only control that is a Primary by name; later claims take their kind from NextRole through KindOf.
            Check(CountR57(src, "A2ButtonKind.Primary") == 2, "WIRING: Primary is named twice, in KindOf and on BUY, so no other control is a Primary by hand");
            Check(CountR57(src, "StorePick.NextRole(") == 3, "WIRING: the BUY, the growth claims and the ledger claim each ask StorePick.NextRole");
            Check(CountR57(src, "A2Kit.Button(") == 8 && CountR57(src, "A2ButtonKind.Quiet") == 3 && CountR57(src, "A2ButtonKind.Secondary") == 3,
                  "WIRING: eight buttons exist: BUY (Primary), CHOOSE and the waiting pick (Secondary), the pager arrows and RESTORE (Quiet), two claims typed by NextRole");
            Check(!src.Contains("SetDisabledMix"), "WIRING: no button is drawn through the disabled mix; a thing that cannot be done has no button");

            // Touch targets (48 is the floor) and text (22 is the floor), from the values in the code.
            Check(StorePick.TabWidth >= 48f && StorePick.TabHeight >= 48f, "SIZE: a tab is " + StorePick.TabWidth + " x " + StorePick.TabHeight + " (floor 48)");
            Check(StorePick.RowHeight >= 48f && StorePick.ListWidth >= 48f, "SIZE: a pack row is " + StorePick.ListWidth + " x " + StorePick.RowHeight + " (floor 48)");
            Check(StorePick.BuyWidth >= 48f && StorePick.BuyHeight >= 48f, "SIZE: BUY is " + StorePick.BuyWidth + " x " + StorePick.BuyHeight + " (floor 48)");
            Check(StorePick.ChooseWidth >= 48f && StorePick.ChooseHeight >= 48f, "SIZE: CHOOSE A HERO is " + StorePick.ChooseWidth + " x " + StorePick.ChooseHeight + " (floor 48)");
            Check(StorePick.LinkWidth >= 48f && StorePick.LinkHeight >= 48f, "SIZE: RESTORE and the waiting pick are " + StorePick.LinkWidth + " x " + StorePick.LinkHeight + " (floor 48)");
            Check(StorePick.ArrowSize >= 48f, "SIZE: a pager arrow is " + StorePick.ArrowSize + " wide (floor 48)");
            Check(src.Contains("HubStyle.TouchMin, HubStyle.TouchMin"), "SIZE: the back disc's hit box is HubStyle.TouchMin");
            Check(StorePick.MinTextSize >= 22, "SIZE: the smallest text the screen may shrink to is " + StorePick.MinTextSize + " (floor 22)");
            Check(!src.Contains("UITheme.FontTiny"), "SIZE: no 20 point tiny text is used on the screen");
            int smallest = SmallestLabelSize(src);
            Check(smallest >= 22, "SIZE: the smallest label size written in the A2 Store screen is " + smallest + " (floor 22)");
            Check(src.Contains("A2Polish(_body)"), "SIZE: the old PASS, SHOPS, SKINS and picker builders are raised to the floors inside the A2 frame");

            // R68: the Pass is five tiers a page, one Primary, status chips for the states, a thin strip for an empty paid tier.
            Check(StorePick.PassPerPage == 5 && StorePick.PassPages(30) == 6 && StorePick.PassPages(31) == 7 && StorePick.PassPages(0) == 1,
                  "PASS: five tiers a page, 30 tiers are 6 pages");
            Check(StorePick.PassSeasonLine(3, 12) == "SEASON 3, 12 DAYS LEFT" && StorePick.PassSeasonLine(3, 1) == "SEASON 3, 1 DAY LEFT",
                  "PASS: the season line reads SEASON n, d DAYS LEFT");
            Check(StorePick.PassTierLine(7, 30) == "TIER 7 OF 30 REACHED", "PASS: the tier line reads TIER r OF 30 REACHED");
            Check(StorePick.PassPageText(0, 30) == "TIERS 1 TO 5, PAGE 1 OF 6" && StorePick.PassPageText(5, 30) == "TIERS 26 TO 30, PAGE 6 OF 6",
                  "PASS: the page label names its tiers and its page");
            Check(StorePick.PassHowLine(false).Length > 0 && StorePick.PassHowLine(true) != StorePick.PassHowLine(false), "PASS: one explanation line, another when the loop is off");
            Check(StorePick.PassUnlockLabel("EUR 4.99", true, false) == "UNLOCK PREMIUM  EUR 4.99" && StorePick.PassUnlockLabel("EUR 4.99", false, false) == "COMING SOON  EUR 4.99"
                  && StorePick.PassUnlockLabel("EUR 4.99", true, true) == "WAITING FOR THE STORE",
                  "PASS: UNLOCK PREMIUM carries its price, and says when the store is closed or has not answered");
            Check(StorePick.PassUnlockRole(true, false) == StorePick.RoleNone && StorePick.PassUnlockRole(true, true) == StorePick.RoleNone,
                  "PASS: an owned pass has no UNLOCK control");
            Check(StorePick.PassUnlockRole(false, false) == StorePick.RolePrimary && StorePick.PassUnlockRole(false, true) == StorePick.RoleSecondary,
                  "PASS: UNLOCK PREMIUM is the Primary only while nothing can be claimed, else a Secondary");
            Check(StorePick.PassClaimLabel(false) == "CLAIM" && StorePick.PassClaimLabel(true) == "CHOOSE", "PASS: a claim reads CLAIM, a hero pick CHOOSE");
            Check(StorePick.PassPaidDetail("Road banner", "Road banner (placeholder)") == "(placeholder)"
                  && StorePick.PassPaidDetail("2 h idle Gold", "2 hours of idle Gold (Sealed)") == "2 hours of idle Gold (Sealed)"
                  && StorePick.PassPaidDetail("A", "") == "" && StorePick.PassPaidDetail("20 Slag", "20 Slag") == "20 Slag",
                  "PASS: a paid line that only repeats its headline drops the repeat, a different line is kept whole");
            string pass = Read(root, "Assets/Scripts/UI/Screens/StoreScreenA2Pass.cs");
            Check(src.Contains("BuildA2Pass(view, now)") && !src.Contains("A2FixPass"), "WIRING: the Pass tab is drawn by the A2 Pass builder, the old fitting pass is gone");
            Check(pass.Contains("StorePick.PassUnlockRole(") && pass.Contains("StorePick.NextRole(true, ref _passPrimaryGiven)"),
                  "WIRING: the Pass asks StorePick for the UNLOCK role and for the one orange CLAIM");
            Check(CountR57(pass, "A2ButtonKind.Primary") == 2 && CountR57(pass, "StorePick.NextRole(") == 1,
                  "WIRING: the Pass names Primary only on UNLOCK PREMIUM and on the one claim role, both from StorePick");
            Check(pass.Contains("ClaimFree(tier)") && pass.Contains("ClaimPaid(number, null)") && pass.Contains("OpenPaidPicker(number, stars)") && pass.Contains("Buy(id, \"\")"),
                  "WIRING: the Pass claims and buys through the handlers the old page uses");
            Check(pass.Contains("\"Free\" + t.Tier") && pass.Contains("\"Paid\" + tier") && pass.Contains("\"OpenRoad\"") && pass.Contains("\"Buy\" + premium.Id") && pass.Contains("\"Claim\""),
                  "WIRING: the Pass keeps the node names the old page had");
            Check(pass.Contains("StorePick.PassClaimedLabel") && pass.Contains("StorePick.PassNotYetLabel") && pass.Contains("StorePick.PassNoPaidLabel") && !pass.Contains("\"Dash\""),
                  "WIRING: CLAIMED and NOT YET are chips, an empty paid tier is the NO PAID REWARD strip, no dash tile");
            Check(pass.Contains("t.Short, StorePick.PassPaidDetail(t.Short, t.Line)") && pass.Contains("A2PassFace(tile, t.Kind, t.Line, t.Detail"), "WIRING: a paid tile shows its headline and its contents in full, a free tile its line and its detail");
            Check(!pass.Contains("PurchaseGrants") && !pass.Contains(".Profile") && !pass.Contains("Balance") && !pass.Contains("SetDisabledMix") && !pass.Contains("UITheme.FontTiny"),
                  "WIRING: the Pass decides nothing, grants nothing and uses no tiny text");
            Check(!pass.Contains("A2Icons.Img("), "WIRING: the Pass reuses the road's own marks, no new painted icon");
            int passSmallest = SmallestLabelSize(pass);
            Check(passSmallest >= 22, "SIZE: the smallest label size written in the A2 Pass is " + passSmallest + " (floor 22)");

            string[] files =
            {
                "Assets/Scripts/Core/Session/StoreA2Switch.cs", "Assets/Scripts/UI/Screens/StoreScreenA2.cs", "Assets/Scripts/UI/Screens/StoreScreenA2Pass.cs",
                "Assets/Scripts/UI/Screens/StoreScreen.cs", "Tools/DevHarness/R60StoreChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R60 files");
        }
    }
}
