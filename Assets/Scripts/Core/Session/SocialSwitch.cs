namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE SOCIAL OFFLINE SWITCHES (R63). Friends and Guild need an online account, and a build with no cloud cannot
    /// reach one, so a tester who taps either door lands on a page that can only say "not here". Two switches settle it.
    ///
    /// HideOffline (EMBERFALL_SOCIAL_HIDE_OFFLINE, ON by default): while the build has no cloud, the doors to Friends
    /// and Guild are not drawn (the Friends rail button, the GUILD nav cell and the FRIENDS tab of the player panel).
    /// The ids in FeatureEntryPoints stay, the screens stay built and reachable by code, and the doors come back on
    /// their own the day a cloud is present. Define EMBERFALL_SOCIAL_HIDE_OFFLINE_OFF to draw the doors as before.
    ///
    /// A2Enabled (EMBERFALL_SOCIAL_A2_OFF gives the old pages back): a Friends or Guild page that is still reached
    /// while the build has no cloud is drawn as the A2 offline face, the slim frame with one cream panel and one line,
    /// instead of the code form with its grey button. With a cloud the old pages are drawn, as they were.
    ///
    /// Both fields are writable so the harness and the capture targets can force them; whatever sets them puts them
    /// back. Neither reads or writes a save, and neither changes a rule, a price or a piece of content.
    /// </summary>
    public static class SocialSwitch
    {
#if EMBERFALL_SOCIAL_HIDE_OFFLINE_OFF
        public static readonly bool HideOfflineShippedDefault = false;
#else
        public static readonly bool HideOfflineShippedDefault = true;
#endif

#if EMBERFALL_SOCIAL_A2_OFF
        public static readonly bool A2ShippedDefault = false;
#else
        public static readonly bool A2ShippedDefault = true;
#endif

        public static bool HideOffline = HideOfflineShippedDefault;
        public static bool A2Enabled = A2ShippedDefault;

        /// <summary>The same condition that prints LOCAL ONLY on the old pages: the build has no cloud at all.</summary>
        public static bool NoCloud(bool hasCloud)
        {
            return !hasCloud;
        }

        /// <summary>Whether the doors to Friends and Guild are left out of the Hub and the player panel.</summary>
        public static bool HidesDoors(bool hasCloud)
        {
            return HideOffline && NoCloud(hasCloud);
        }

        /// <summary>Whether a Friends or Guild page that is shown draws the A2 offline face.</summary>
        public static bool UsesOfflineFace(bool hasCloud)
        {
            return A2Enabled && NoCloud(hasCloud);
        }

        /// <summary>How many cells the Hub's bottom bar carries: five, or four while the GUILD cell is left out.</summary>
        public static int NavCellCount(bool hasCloud)
        {
            return HidesDoors(hasCloud) ? 4 : 5;
        }

        // The one line each offline face says. Plain words, no grey button, nothing to press.
        public const string FriendsTitle = "FRIENDS";
        public const string GuildTitle = "GUILD";
        public const string FriendsLine = "Friends need an online account, and this version cannot connect to one. Everything else in the game works as normal.";
        public const string GuildLine = "Guilds need an online account, and this version cannot connect to one. Everything else in the game works as normal.";
    }
}
