using System.Collections.Generic;
using System.Globalization;
using Emberfall.Core.Progression;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE EVENTS A2 SWITCH (R61): the live Events screen drawn to the A2 boards (one cream panel, the running
    /// events as plain rows on the left, the selected event on the right with its next reward, its quests and its
    /// two Sealed offers). ON by default; define EMBERFALL_EVENTS_A2_OFF to build the screen as it was before R61
    /// (the same opt-out shape as StoreA2Switch). The field is writable so the harness and the capture targets can
    /// force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD SCREEN, EXACTLY. LiveEventsScreen takes its old Build path when this is off, and the shared top
    /// bar keeps all three pills and the rank card. The switch is a presentation preference of the build: it reads
    /// nothing from a save, writes nothing to one, and changes no quest, no reward, no price and no purchase flow.
    /// </summary>
    public static class EventsA2Switch
    {
#if EMBERFALL_EVENTS_A2_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the A2 Events screen SAYS and which control leads, as plain functions so the harness can prove it without
    /// an engine. Nothing here decides a game rule: what a quest pays, which tier is reached, what a claim grants and
    /// what a purchase gives are LiveEvents' and the purchase flow's. This reads LiveEvents.View and words it.
    /// </summary>
    public static class EventsPick
    {
        /// <summary>The voice of a control. None means no control at all: a thing that cannot be done gets no button.</summary>
        public const int RoleNone = 0;
        public const int RolePrimary = 1;
        public const int RoleSecondary = 2;

        /// <summary>What the next claim is. The screen shows ONE claim control at a time, for the first thing that is ready.</summary>
        public const int ClaimNone = 0;
        public const int ClaimQuest = 1;
        public const int ClaimFree = 2;
        public const int ClaimPaid = 3;

        // Touch and size floors at the 1920x1080 reference, pinned by R61EventsChecks.
        public const float ListWidth = 520f;
        public const float RowHeight = 150f;
        public const float ClaimWidth = 280f;
        public const float ClaimHeight = 84f;
        public const float BuyHeight = 60f;
        public const float DoorHeight = 64f;
        public const float TouchMin = 48f;
        public const int MinTextSize = 22;

        public const string DoorLabel = "LIMITED-TIME EVENTS";
        public const string ClaimLabel = "CLAIM";
        public const string ReadyLabel = "READY";

        public static string SlotLabel(bool weekly)
        {
            return weekly ? "WEEKLY" : "MONTHLY";
        }

        /// <summary>"3 DAYS LEFT", "1 DAY LEFT", or the hours once the last day is running.</summary>
        public static string TimeLeft(int daysLeft, long resetInSeconds)
        {
            if (daysLeft <= 1 && resetInSeconds > 0L && resetInSeconds < 86400L)
            {
                long hours = (resetInSeconds + 3599L) / 3600L;
                if (hours < 1L) hours = 1L;
                return "ENDS IN " + hours.ToString(CultureInfo.InvariantCulture) + " H";
            }
            return daysLeft.ToString(CultureInfo.InvariantCulture) + (daysLeft == 1 ? " DAY LEFT" : " DAYS LEFT");
        }

        /// <summary>"120 / 600 EVENT POINTS": the figure and the label the view returns.</summary>
        public static string ProgressLine(int points, int maxPoints, string pointsLabel)
        {
            return points.ToString(CultureInfo.InvariantCulture) + " / " + maxPoints.ToString(CultureInfo.InvariantCulture) + " " + (pointsLabel ?? "").ToUpperInvariant();
        }

        /// <summary>The share of the bar that is filled, 0 through 1.</summary>
        public static float Fill(int points, int maxPoints)
        {
            if (maxPoints <= 0) return 0f;
            float f = points / (float)maxPoints;
            return f < 0f ? 0f : f > 1f ? 1f : f;
        }

        /// <summary>
        /// The first thing that is ready to claim, in screen order: the quests (a claim pays the points that open the
        /// tiers), then each tier low to high, the free reward before the paid one. index is the place in the quest
        /// list for a quest, or in the tier list for a tier. ClaimNone when nothing is ready.
        /// </summary>
        public static int NextClaim(List<LiveQuestView> quests, List<LiveTierView> tiers, out int index)
        {
            index = -1;
            for (int i = 0; i < quests.Count; i++)
                if (quests[i].CanClaim) { index = i; return ClaimQuest; }
            for (int i = 0; i < tiers.Count; i++)
            {
                if (tiers[i].FreeCanClaim) { index = i; return ClaimFree; }
                if (tiers[i].PaidCanClaim) { index = i; return ClaimPaid; }
            }
            return ClaimNone;
        }

        /// <summary>The place of the first tier whose points are not reached yet, or -1 when every tier is reached.</summary>
        public static int NextTierToReach(List<LiveTierView> tiers)
        {
            for (int i = 0; i < tiers.Count; i++) if (!tiers[i].Reached) return i;
            return -1;
        }

        /// <summary>How many quests are claimed (they are collapsed into one count on the screen).</summary>
        public static int ClaimedQuests(List<LiveQuestView> quests)
        {
            int n = 0;
            for (int i = 0; i < quests.Count; i++) if (quests[i].Claimed) n++;
            return n;
        }

        public static string ClaimedWord(int claimed, int total)
        {
            return claimed.ToString(CultureInfo.InvariantCulture) + " OF " + total.ToString(CultureInfo.InvariantCulture) + " CLAIMED";
        }

        /// <summary>The title of the next-up card for a kind of claim.</summary>
        public static string CardTitle(int claimKind)
        {
            switch (claimKind)
            {
                case ClaimQuest: return "QUEST DONE";
                case ClaimFree: return "REWARD READY";
                case ClaimPaid: return "PAID REWARD READY";
                default: return "NEXT REWARD";
            }
        }

        /// <summary>A quest as one line: what it asks and what it pays.</summary>
        public static string QuestLine(LiveQuestView q)
        {
            return q.Line + "  +" + q.Points.ToString(CultureInfo.InvariantCulture) + " PTS";
        }

        /// <summary>The reward of a tier in few words, from the view: "FREE: 3 h idle Gold".</summary>
        public static string TierReward(LiveTierView t, bool paid)
        {
            return paid ? "PAID: " + t.PaidShort : "FREE: " + t.FreeShort;
        }

        /// <summary>
        /// The next-up card's text when nothing is ready: the next tier to reach, its reward (the paid one only when the
        /// track is bought) and how far away it is. When every tier is reached it says so.
        /// </summary>
        public static string NextRewardLine(List<LiveTierView> tiers, int points, bool trackOwned)
        {
            int at = NextTierToReach(tiers);
            if (at < 0) return "Every tier is reached.";
            LiveTierView t = tiers[at];
            string text = "At " + t.Points.ToString(CultureInfo.InvariantCulture) + " PTS";
            string reward = "";
            if (t.HasFree) reward = t.FreeShort;
            if (trackOwned && t.HasPaid) reward = reward.Length > 0 ? reward + "  and  " + t.PaidShort : t.PaidShort;
            if (reward.Length > 0) text += ": " + reward;
            int togo = t.Points - points;
            if (togo > 0) text += "  (" + togo.ToString(CultureInfo.InvariantCulture) + " TO GO)";
            return text;
        }

        /// <summary>
        /// The role of the next control that claims, in screen order. A control that cannot act has none. The claim is the
        /// one control that can take the Primary; a purchase is never one (R53), so nothing else asks for it.
        /// </summary>
        public static int NextRole(bool actionable, ref bool primaryGiven)
        {
            if (!actionable) return RoleNone;
            if (primaryGiven) return RoleSecondary;
            primaryGiven = true;
            return RolePrimary;
        }

        /// <summary>Whether an offer gets a BUY control at all: a store that can sell, an offer that can be bought, not owned, not closed.</summary>
        public static bool BuyShown(bool canBuyHere, bool canBuyOffer, bool owned, bool stopped, bool pending)
        {
            return canBuyHere && canBuyOffer && !owned && !stopped && !pending;
        }

        /// <summary>The label on BUY: it reads the price.</summary>
        public static string BuyLabel(string price)
        {
            return "BUY  " + price;
        }

        /// <summary>The plain line that stands where BUY would be when it cannot act, so no dead button is drawn.</summary>
        public static string NoBuyLine(bool canBuyHere, bool pending, string stop, string price)
        {
            if (!string.IsNullOrEmpty(stop)) return stop;
            if (!canBuyHere) return "COMING SOON  " + price;
            if (pending) return "WAITING FOR THE STORE";
            return price;
        }
    }
}
