using System;
using System.Globalization;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE ORDERS A2 SWITCH (R59): the Daily Orders screen drawn to the A2 boards (the orders as rows on one cream
    /// panel, the chests and today's login on the cards beside it, one Primary). ON by default; define
    /// EMBERFALL_ORDERS_A2_OFF to build the screen as it was before R59 (the same opt-out shape as
    /// HeroDetailA2Switch). The field is writable so the harness and the capture targets can force it; whatever
    /// sets it puts it back.
    ///
    /// OFF IS THE OLD SCREEN, EXACTLY. OrdersScreen takes its old Build path when this is off, and the shared
    /// top bar keeps all three pills and the rank card. The switch is a presentation preference of the build:
    /// it reads nothing from a save, writes nothing to one, and never reaches a fight.
    /// </summary>
    public static class OrdersA2Switch
    {
#if EMBERFALL_ORDERS_A2_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the A2 Orders screen SAYS and which control leads, as plain functions so the harness can prove it
    /// without an engine. Nothing here decides a game rule: what is claimable, what a claim pays and when the day
    /// turns over are DailyLoop's, and every number is read off the LoopBoard it returns. This words them.
    /// </summary>
    public static class OrdersPick
    {
        /// <summary>The voice of a claim control. None means no control at all: a thing that cannot be claimed gets no button.</summary>
        public const int RoleNone = 0;
        public const int RolePrimary = 1;
        public const int RoleSecondary = 2;

        // Touch and size floors at the 1920x1080 reference, pinned by R59OrdersChecks.
        public const float ClaimButtonWidth = 200f;
        public const float ClaimButtonHeight = 72f;
        public const float ChestButtonWidth = 220f;
        public const float ChestButtonHeight = 80f;
        public const float LoginButtonHeight = 88f;
        public const float LinkWidth = 320f;
        public const float LinkHeight = 64f;
        public const int MinTextSize = 22;

        public const string ClaimLabel = "CLAIM";
        public const string ClaimedLabel = "CLAIMED";
        public const string OpenChestLabel = "OPEN CHEST";
        public const string OpenedLabel = "OPENED";
        public const string NotReadyLabel = "NOT READY";
        public const string RoadLabel = "WAYFARER'S ROAD";

        /// <summary>
        /// The role of the next claim control, in screen order. A claim that cannot be made has no control. The first
        /// one that can takes the Primary and every later one is a Secondary: the game has no claim-all, so the first
        /// thing to collect leads.
        /// </summary>
        public static int NextRole(bool claimable, ref bool primaryGiven)
        {
            if (!claimable) return RoleNone;
            if (primaryGiven) return RoleSecondary;
            primaryGiven = true;
            return RolePrimary;
        }

        /// <summary>"3 / 5": what the player has done of what the order asks.</summary>
        public static string ProgressText(int progress, int target)
        {
            if (progress < 0) progress = 0;
            if (target > 0 && progress > target) progress = target;
            return progress.ToString(CultureInfo.InvariantCulture) + " / " + target.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"2 of 5 claimed".</summary>
        public static string ClaimedCount(int claimed, int total)
        {
            return claimed + " of " + total + " claimed";
        }

        public static string ChestProgress(int have, int need, bool days)
        {
            return have + " of " + need + (days ? " days" : " orders");
        }

        /// <summary>Hours of idle income as a player reads them: 15 MIN, 45 MIN, 1 H, 1.5 H.</summary>
        public static string FormatHours(double hours)
        {
            double minutes = hours * 60.0;
            if (minutes < 59.5) return (int)Math.Round(minutes) + " MIN";
            return hours.ToString("0.##", CultureInfo.InvariantCulture) + " H";
        }

        /// <summary>"6H 12M": the time to the next reward day.</summary>
        public static string Countdown(long seconds)
        {
            if (seconds < 0L) seconds = 0L;
            long minutes = seconds / 60L;
            return (minutes / 60L) + "H " + (minutes % 60L).ToString("00", CultureInfo.InvariantCulture) + "M";
        }

        /// <summary>The label on the login claim: CLAIM DAY 4.</summary>
        public static string ClaimDayLabel(int day)
        {
            return "CLAIM DAY " + day;
        }

        /// <summary>
        /// The calendar day the login card shows: the day to claim when one is waiting, else the day claimed today
        /// (the day before the next one, and day 7 once the cycle has wrapped to day 1).
        /// </summary>
        public static int TodayDay(bool canClaim, int nextDay, int days)
        {
            if (days < 1) days = 1;
            if (nextDay < 1) nextDay = 1;
            if (canClaim) return nextDay;
            return nextDay == 1 ? days : nextDay - 1;
        }

        public static string DayText(int day, int days)
        {
            return "DAY " + day + " OF " + days;
        }

        public static string BackTomorrow(int nextDay)
        {
            return "Claimed. Day " + nextDay + " is tomorrow.";
        }

        /// <summary>
        /// The one hint line under the orders. Something to collect: how many things, plainly. Nothing to collect:
        /// the order that is closest to done (the caller passes it, or an empty line when none is left). Always the
        /// time to the next orders at the end.
        /// </summary>
        public static string Hint(int ready, string closestLine, int closestProgress, int closestTarget, string reset)
        {
            string tail = " New orders in " + reset + ".";
            if (ready > 0) return (ready == 1 ? "1 thing to collect." : ready + " things to collect.") + tail;
            if (!string.IsNullOrEmpty(closestLine))
                return "Closest: " + closestLine + ", " + ProgressText(closestProgress, closestTarget) + "." + tail;
            return "All done for today." + tail;
        }

        /// <summary>
        /// Which unfinished order is closest to done, by the share of its target (ties go to the earlier row). -1 when
        /// every order is finished. Progress and target arrays are the board's, in screen order.
        /// </summary>
        public static int ClosestUnfinished(int[] progress, int[] target)
        {
            int best = -1;
            double bestRatio = -1.0;
            for (int i = 0; i < progress.Length && i < target.Length; i++)
            {
                if (target[i] <= 0 || progress[i] >= target[i]) continue;
                double ratio = progress[i] / (double)target[i];
                if (ratio > bestRatio) { bestRatio = ratio; best = i; }
            }
            return best;
        }

        /// <summary>The Wayfarer's Road link is a Quiet link and is drawn only while the Road is open at all.</summary>
        public static bool RoadLinkShown(bool roadEnabled)
        {
            return roadEnabled;
        }
    }
}
