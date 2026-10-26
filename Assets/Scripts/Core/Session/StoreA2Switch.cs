using System.Globalization;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE STORE A2 SWITCH (R60): the Store screen drawn to the A2 boards (a text tab row, the packs as plain rows
    /// beside one detail card, one Primary BUY). ON by default; define EMBERFALL_STORE_A2_OFF to build the screen as
    /// it was before R60 (the same opt-out shape as OrdersA2Switch). The field is writable so the harness and the
    /// capture targets can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD SCREEN, EXACTLY. StoreScreen takes its old Build path when this is off, and the shared top
    /// bar keeps all three pills and the rank card. The switch is a presentation preference of the build: it reads
    /// nothing from a save, writes nothing to one, and changes no price, no content and no purchase flow.
    /// </summary>
    public static class StoreA2Switch
    {
#if EMBERFALL_STORE_A2_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the A2 Store screen SAYS and which control leads, as plain functions so the harness can prove it without
    /// an engine. Nothing here decides a game rule: what an offer holds, what it costs, whether it can be bought and
    /// how a purchase is granted are StoreOffers' and the purchase flow's. This words them and orders the controls.
    /// </summary>
    public static class StorePick
    {
        /// <summary>The voice of a control. None means no control at all: a thing that cannot be done gets no button.</summary>
        public const int RoleNone = 0;
        public const int RolePrimary = 1;
        public const int RoleSecondary = 2;

        // Tabs, in screen order. The numbers are StoreScreen.Tab's.
        public const int TabPass = 0;
        public const int TabPacks = 1;
        public const int TabShops = 2;
        public const int TabSkins = 3;
        public const int TabCount = 4;
        public const int StartTab = TabPacks;

        // Touch and size floors at the 1920x1080 reference, pinned by R60StoreChecks.
        public const float TabWidth = 220f;
        public const float TabHeight = 72f;
        public const float ListWidth = 620f;
        public const float RowHeight = 80f;
        public const float BuyWidth = 560f;
        public const float BuyHeight = 84f;
        public const float ChooseWidth = 420f;
        public const float ChooseHeight = 72f;
        public const float LinkWidth = 380f;
        public const float LinkHeight = 56f;
        public const float ArrowSize = 64f;
        public const float TouchMin = 48f;
        public const int MinTextSize = 22;

        public const string RestoreLabel = "RESTORE PURCHASES";
        public const string ContentsLabel = "WHAT YOU GET, IN FULL";

        public static string TabLabel(int tab)
        {
            switch (tab)
            {
                case TabPass: return "PASS";
                case TabPacks: return "PACKS";
                case TabShops: return "SHOPS";
                default: return "SKINS";
            }
        }

        /// <summary>The line the old screen wrote under its title for each tab, kept as the one caption beside the tabs.</summary>
        public static string Caption(int tab)
        {
            switch (tab)
            {
                case TabPass: return "WAYFARER'S ROAD, FREE AND PAID";
                case TabPacks: return "EVERY PACK IS FIXED AND SHOWN IN FULL";
                case TabSkins: return "A NEW LOOK AND A SMALL BONUS, ONE HERO AT A TIME";
                default: return "THE SHOPS YOU SPEND EARNED CURRENCY IN";
            }
        }

        /// <summary>
        /// The one small line that says what kind of store this build is. The test store is free and the line says so;
        /// a release build without a store backend says purchases are not open yet; a live store says nothing.
        /// </summary>
        public static string ModeNote(StoreMode mode)
        {
            switch (mode)
            {
                case StoreMode.Test: return "TEST STORE: FREE, NO REAL MONEY MOVES";
                case StoreMode.ComingSoon: return "COMING SOON: PURCHASES OPEN WITH THE STORE";
                default: return "";
            }
        }

        /// <summary>
        /// Whether the detail card has a BUY control at all. A pack that cannot be bought (sold out, locked, not open
        /// in this build, already owned) gets no button, only the plain reason.
        /// </summary>
        public static bool BuyShown(bool canBuy, bool available, bool ownedForGood)
        {
            return canBuy && available && !ownedForGood;
        }

        /// <summary>
        /// The role of the next control that claims or buys, in screen order. A control that cannot act has none. The
        /// first one that can takes the Primary and every later one is a Secondary, so a card never shows two.
        /// </summary>
        public static int NextRole(bool actionable, ref bool primaryGiven)
        {
            if (!actionable) return RoleNone;
            if (primaryGiven) return RoleSecondary;
            primaryGiven = true;
            return RolePrimary;
        }

        /// <summary>The label on the BUY control: it reads the price, and says when the store has not answered yet.</summary>
        public static string BuyLabel(string priceLabel, bool pending)
        {
            return pending ? "WAITING FOR THE STORE" : "BUY  " + priceLabel;
        }

        /// <summary>The label on the CHOOSE step, which is a Secondary inside the detail card.</summary>
        public static string ChooseLabel(bool relic, bool chosen)
        {
            if (chosen) return relic ? "CHANGE RELIC" : "CHANGE HERO";
            return relic ? "CHOOSE A RELIC" : "CHOOSE A HERO";
        }

        /// <summary>The line above the CHOOSE step: what was picked, or what still has to be.</summary>
        public static string ChosenLine(bool relic, string chosenName)
        {
            if (!string.IsNullOrEmpty(chosenName)) return (relic ? "Your relic: " : "Your hero: ") + chosenName;
            return relic ? "Name the relic before you buy." : "Pick the hero before you buy.";
        }

        /// <summary>
        /// BUY on a pack that needs a pick and has none opens the pick first; with a pick (or on a pack that needs
        /// none) it buys. The pick is the buyer's own and is remembered for that offer only.
        /// </summary>
        public static bool BuyOpensPicker(bool needsChoice, bool hasChoice)
        {
            return needsChoice && !hasChoice;
        }

        /// <summary>True when a pick made for one offer is still this offer's pick.</summary>
        public static bool ChoiceBelongsTo(string choiceOffer, string offerId)
        {
            return !string.IsNullOrEmpty(choiceOffer) && choiceOffer == offerId;
        }

        /// <summary>The price line of the detail card. Prices are placeholders until the store is live, and it says so.</summary>
        public static string PriceCaption(string limitLabel)
        {
            return string.IsNullOrEmpty(limitLabel) ? "placeholder price" : "placeholder price, " + limitLabel.ToLowerInvariant();
        }

        /// <summary>"PAGE 1 OF 3".</summary>
        public static string PageText(int page, int pages)
        {
            return "PAGE " + (page + 1).ToString(CultureInfo.InvariantCulture) + " OF " + pages.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>How many list rows fit: the room less what sits under the rows, clamped to 3 through 8.</summary>
        public static int RowsPerPage(float room, float reserved, float rowHeight, float gap)
        {
            int rows = (int)((room - reserved) / (rowHeight + gap));
            if (rows < 3) rows = 3;
            if (rows > 8) rows = 8;
            return rows;
        }

        /// <summary>The page a selected row lives on, so a pick never leaves the list showing other rows.</summary>
        public static int PageOf(int index, int rowsPerPage)
        {
            if (rowsPerPage < 1) rowsPerPage = 1;
            if (index < 0) index = 0;
            return index / rowsPerPage;
        }

        // ------------------------------------------------------------------ the Pass (R68)

        /// <summary>Tiers on one page of the Pass. Five a page keeps the tile text large (6 pages for 30 tiers).</summary>
        public const int PassPerPage = 5;
        public const string PassNoPaidLabel = "NO PAID REWARD";
        public const string PassClaimedLabel = "CLAIMED";
        public const string PassNotYetLabel = "NOT YET";
        public const string PassLockedLabel = "LOCKED";
        public const string PassSealedLabel = "SEALED";
        public const string PassActiveLabel = "PREMIUM ACTIVE";
        public const string PassRoadLabel = "THE ROAD";

        /// <summary>How many pages the tiers fill.</summary>
        public static int PassPages(int tiers)
        {
            if (tiers < 1) return 1;
            return (tiers + PassPerPage - 1) / PassPerPage;
        }

        /// <summary>"SEASON 3, 12 DAYS LEFT".</summary>
        public static string PassSeasonLine(long season, long daysLeft)
        {
            return "SEASON " + season.ToString(CultureInfo.InvariantCulture) + ", "
                 + daysLeft.ToString(CultureInfo.InvariantCulture) + (daysLeft == 1 ? " DAY" : " DAYS") + " LEFT";
        }

        /// <summary>"TIER 7 OF 30 REACHED".</summary>
        public static string PassTierLine(int reached, int tiers)
        {
            return "TIER " + reached.ToString(CultureInfo.InvariantCulture) + " OF " + tiers.ToString(CultureInfo.InvariantCulture) + " REACHED";
        }

        /// <summary>The one explanation line under the tier line.</summary>
        public static string PassHowLine(bool needsLoop)
        {
            return needsLoop
                ? "Points come from the daily orders, which this build does not run. Nothing can be earned."
                : "Points come from daily orders and chests. The paid track is bought once a season and shown in full.";
        }

        /// <summary>"TIERS 6 TO 10, PAGE 2 OF 6".</summary>
        public static string PassPageText(int page, int tiers)
        {
            int pages = PassPages(tiers);
            int first = page * PassPerPage + 1;
            int last = System.Math.Min(tiers, (page + 1) * PassPerPage);
            return "TIERS " + first.ToString(CultureInfo.InvariantCulture) + " TO " + last.ToString(CultureInfo.InvariantCulture)
                 + ", PAGE " + (page + 1).ToString(CultureInfo.InvariantCulture) + " OF " + pages.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The label on UNLOCK PREMIUM: the price is in it, and it says when the store is not open or has not answered.</summary>
        public static string PassUnlockLabel(string priceLabel, bool canBuy, bool pending)
        {
            if (!canBuy) return "COMING SOON  " + priceLabel;
            return pending ? "WAITING FOR THE STORE" : "UNLOCK PREMIUM  " + priceLabel;
        }

        /// <summary>
        /// The role of UNLOCK PREMIUM: none once owned; a Primary only while nothing on the Pass can be claimed (the claim
        /// is then the thing to do, and it takes the one orange); a Secondary otherwise.
        /// </summary>
        public static int PassUnlockRole(bool owned, bool anythingClaimable)
        {
            if (owned) return RoleNone;
            return anythingClaimable ? RoleSecondary : RolePrimary;
        }

        /// <summary>
        /// The contents line under a paid tile's headline. When the full line only repeats the headline (a cosmetic reads
        /// "Road banner" and then "Road banner (placeholder)") the repeat is dropped and the rest stays, so nothing is hidden
        /// and nothing is said twice.
        /// </summary>
        public static string PassPaidDetail(string headline, string full)
        {
            if (string.IsNullOrEmpty(full)) return "";
            if (!string.IsNullOrEmpty(headline) && full.Length > headline.Length
                && full.StartsWith(headline, System.StringComparison.OrdinalIgnoreCase))
            {
                string rest = full.Substring(headline.Length).Trim();
                if (rest.Length > 0) return rest;
            }
            return full;
        }

        /// <summary>The word on a claim control: a hero pick is CHOOSE, anything else CLAIM.</summary>
        public static string PassClaimLabel(bool selector)
        {
            return selector ? "CHOOSE" : "CLAIM";
        }
    }
}
