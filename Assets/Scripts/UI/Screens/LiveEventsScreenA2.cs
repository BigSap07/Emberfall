using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;
using Emberfall.Game;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 EVENTS (R61): see what is running, what is ready to claim, what comes next. A round back disc and the word
    /// EVENTS on the left, the shared top bar slimmed to Gold and Shards on the right. One cream panel. On its left the
    /// running events as plain rows (name, time left, progress, a READY mark when something waits). On its right the
    /// selected event: its points, ONE next-up card (the next claim with the one Primary CLAIM, or the next reward to
    /// reach), the quests still open, and the two offers (the Event Track and the event pack) with their full fixed
    /// contents, their price and a Secondary BUY. Ended or absent events have no row. Built only while EventsA2Switch is
    /// on; the pre R61 screen is the other half of this partial class and is left untouched.
    ///
    /// NOTHING HERE DECIDES A RULE. Every figure and every sentence is a field of LiveEvents.View, every claim goes through
    /// the same OnClaimQuest, OnClaimFree and OnClaimPaid the old screen uses, and every purchase through the purchase flow
    /// (Buy). The track and the pack are Sealed, their contents are fixed and shown in full with the price before anything
    /// can be bought, and a purchase is a Secondary, never the orange. The words and the order are the pure EventsPick helpers.
    ///
    /// ONE CLAIM CONTROL AT A TIME. The old page drew a CLAIM on every ready quest and tier. Here the first thing that is
    /// ready (EventsPick.NextClaim) owns the one CLAIM, and the rest wait with a READY mark: claiming is one tap each, as
    /// before, and the screen never shows two orange buttons. A control that cannot act is not drawn (no grey BUY).
    ///
    /// THE SAME NODE NAMES as the old page where the thing is the same: Tabs (the event rows, TabWEEKLY and TabMONTHLY),
    /// Body, Quest_(id), Claim, Buy_(offer id), Owned_(offer id), NotForSale, LimitedEvents. The track tiles (Free_n,
    /// Paid_n) are folded into the next-up card and have no node of their own.
    /// </summary>
    public sealed partial class LiveEventsScreen
    {
        // ------------------------------------------------------------------ constants

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2BottomMargin = 32f;
        private const float A2PanelPad = 20f;
        private const float A2ColumnGap = 18f;
        private const float A2DividerWidth = 4f;
        private const float A2RowGap = 12f;
        private const float A2HeadHeight = 120f;
        private const float A2CardHeight = 136f;
        private const float A2SectionGap = 10f;
        private const float A2QuestHeading = 36f;
        private const float A2QuestRow = 60f;
        private const float A2QuestGap = 6f;
        private const float A2OfferHeight = 276f;
        private const float A2OfferInset = 18f;
        private const float A2QuestProgressRight = 256f;      // the progress figure's right edge, measured from the row's right edge
        private const float A2QuestProgressWidthP1 = 210f;    // P1 polish: room for "100,000 / 100,000" at the 22 floor on one line
        private const float A2OfferGap = 16f;
        private const float QuestLineSpacingR82 = 0.85f;   // R82: two lines of 22 inside the 60 high quest row

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        private RectTransform _a2List;
        private RectTransform _a2Detail;

        /// <summary>Flag the capture tooling and the harness read: this screen drew the A2 half.</summary>
        public bool IsA2 { get { return _a2; } }

        /// <summary>The shared top bar stays, slimmed to Gold and Shards (HudTopBar.SetSlim), only while this half is on.</summary>
        public override bool SlimTopBar { get { return _a2; } }

        // ------------------------------------------------------------------ build

        private void BuildA2()
        {
            _a2 = true;

            A2Kit.Backdrop(Root);
            BuildA2Header();

            RectTransform main = UIBuilder.Node("Main", Root);
            main.anchorMin = Vector2.zero;
            main.anchorMax = Vector2.one;
            main.offsetMin = new Vector2(UITheme.ScreenPadding, A2BottomMargin);
            main.offsetMax = new Vector2(-UITheme.ScreenPadding, -UITheme.TopBarHeight);

            Image face = A2Kit.ChunkPanel("Panel", main, 26);
            UIBuilder.FillParent(face.rectTransform.parent as RectTransform, 0f);
            RectTransform inner = UIBuilder.Node("Inner", main);
            UIBuilder.FillParent(inner, A2PanelPad);

            _a2List = UIBuilder.Node("Tabs", inner);
            _a2List.anchorMin = new Vector2(0f, 0f);
            _a2List.anchorMax = new Vector2(0f, 1f);
            _a2List.pivot = new Vector2(0f, 0.5f);
            _a2List.sizeDelta = new Vector2(EventsPick.ListWidth, 0f);
            _a2List.anchoredPosition = Vector2.zero;

            Image divider = UIBuilder.Panel("Divider", inner, A2Kit.CreamWell, 2);
            divider.raycastTarget = false;
            RectTransform dividerRt = divider.rectTransform;
            dividerRt.anchorMin = new Vector2(0f, 0f);
            dividerRt.anchorMax = new Vector2(0f, 1f);
            dividerRt.pivot = new Vector2(0f, 0.5f);
            dividerRt.sizeDelta = new Vector2(A2DividerWidth, 0f);
            dividerRt.anchoredPosition = new Vector2(EventsPick.ListWidth + A2ColumnGap, 0f);

            _a2Detail = UIBuilder.Node("Body", inner);
            _a2Detail.anchorMin = Vector2.zero;
            _a2Detail.anchorMax = Vector2.one;
            _a2Detail.offsetMin = new Vector2(EventsPick.ListWidth + 2f * A2ColumnGap + A2DividerWidth, 0f);
            _a2Detail.offsetMax = Vector2.zero;
        }

        private void BuildA2Header()
        {
            RectTransform header = UIBuilder.Node("Header", Root);
            UIBuilder.TopStrip(header, A2HeaderHeight, A2HeaderTop, UITheme.ScreenPadding);

            // Back: a cream round disc. The disc is smaller than the hit, so the hit stays a full touch target.
            RectTransform back = UIBuilder.Node("Back", header);
            UIBuilder.Box(back, 0f, 0f, HubStyle.TouchMin, HubStyle.TouchMin, new Vector2(0f, 0.5f));
            Image disc = UIBuilder.Img("Disc", back, TextureLab.Circle(128), A2Kit.Cream);
            UIBuilder.FillParent(disc.rectTransform, 8f);
            disc.raycastTarget = true;
            Image edge = UIBuilder.Img("Edge", back, TextureLab.Ring(128, 5), A2Kit.Ink);
            UIBuilder.FillParent(edge.rectTransform, 8f);
            edge.raycastTarget = false;
            Text chevron = A2Kit.Label("Glyph", back, "<", 52, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(chevron.rectTransform, 0f);
            Button button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = disc;
            button.transition = Selectable.Transition.None;
            UIButton backHandle = new UIButton();
            backHandle.Root = back;
            backHandle.Button = button;
            backHandle.Background = disc;
            backHandle.Label = chevron;
            backHandle.OnClick(delegate { App.Audio.Tap(); Router.Back(); });

            Text title = A2Kit.Chunky("Title", header, "EVENTS", 56, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            UIBuilder.Box(title.rectTransform, HubStyle.TouchMin + 18f, 0f, 420f, A2HeaderHeight, new Vector2(0f, 0.5f));
        }

        // ------------------------------------------------------------------ small helpers

        /// <summary>Stretches a node across its parent, at a distance from the top and with a height.</summary>
        private static void A2Top(RectTransform rt, float left, float right, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -(top + height));
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Stretches a node across its parent, at a distance from the bottom and with a height.</summary>
        private static void A2Bottom(RectTransform rt, float left, float right, float bottom, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, bottom + height);
        }

        private static void A2Clear(RectTransform node)
        {
            // Detached first: a destroyed child stays under its parent until the frame ends, and nodes are looked up by name.
            for (int i = node.childCount - 1; i >= 0; i--)
            {
                Transform child = node.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        /// <summary>A text in the kit's fonts at a size, best fit down to the 22 floor.</summary>
        private static Text A2Text(string name, Transform parent, string text, int size, Color color, TextAnchor anchor, Font font)
        {
            Text label = A2Kit.Label(name, parent, text, size, color, anchor, font);
            UIBuilder.BestFit(label, EventsPick.MinTextSize, size);
            return label;
        }

        /// <summary>A thin progress bar: a tan well with a teal fill.</summary>
        private static RectTransform A2Bar(string name, Transform parent, float fill)
        {
            RectTransform root = UIBuilder.Node(name, parent);
            Image back = A2Kit.Well("Back", root, 8);
            UIBuilder.FillParent(back.rectTransform, 0f);
            if (fill > 0f)
            {
                RectTransform part = UIBuilder.Node("Fill", root);
                part.anchorMin = Vector2.zero;
                part.anchorMax = new Vector2(fill, 1f);
                part.offsetMin = new Vector2(3f, 3f);
                part.offsetMax = new Vector2(fill >= 1f ? -3f : 0f, -3f);
                Image face = UIBuilder.Panel("Face", part, A2Kit.Teal, 6);
                face.raycastTarget = false;
                UIBuilder.FillParent(face.rectTransform, 0f);
            }
            return root;
        }

        /// <summary>A small rounded mark with a word in it (READY, a bought offer).</summary>
        private static RectTransform A2Mark(string name, Transform parent, string word, int size)
        {
            RectTransform root = UIBuilder.Node(name, parent);
            Image plate = UIBuilder.Panel("Plate", root, A2Kit.Good, 12);
            plate.raycastTarget = false;
            UIBuilder.FillParent(plate.rectTransform, 0f);
            UIBuilder.Frame("Edge", plate.rectTransform, A2Kit.GoodStroke, 12, 3);
            Text label = A2Text("Text", root, word, size, A2Kit.GoodStroke, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(label.rectTransform, 4f);
            return root;
        }

        // ------------------------------------------------------------------ refresh

        private void RebuildA2()
        {
            long now = TimeUtil.NowUnix();
            A2Clear(_a2List);
            A2Clear(_a2Detail);

            LiveEventView weekly = LiveEvents.View(App.Session, LiveEventSlot.Weekly, now);
            LiveEventView monthly = LiveEvents.View(App.Session, LiveEventSlot.Monthly, now);
            // A slot with nothing running has no row; if the chosen one is such a slot, show the one that runs.
            if (_slot == LiveEventSlot.Weekly && !weekly.Active && monthly.Active) _slot = LiveEventSlot.Monthly;
            else if (_slot == LiveEventSlot.Monthly && !monthly.Active && weekly.Active) _slot = LiveEventSlot.Weekly;
            LiveEventView v = _slot == LiveEventSlot.Weekly ? weekly : monthly;

            BuildA2List(weekly, monthly);

            if (!v.Active)
            {
                Text none = A2Text("None", _a2Detail, "No " + LiveEventsConfig.SlotName(_slot) + " event is running right now.", 30, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.FillParent(none.rectTransform, 0f);
                return;
            }
            BuildA2Detail(v);
        }

        // ------------------------------------------------------------------ the list

        private void BuildA2List(LiveEventView weekly, LiveEventView monthly)
        {
            float y = 0f;
            LiveEventView[] views = { weekly, monthly };
            for (int i = 0; i < views.Length; i++)
            {
                if (!views[i].Active) continue;
                BuildA2Row(views[i], i == 0, y);
                y += EventsPick.RowHeight + A2RowGap;
            }

            string note = StorePick.ModeNote(Mode);
            if (note.Length > 0 && (Mode != StoreMode.Test || TestStoreBanner.Shown(Mode)))
            {
                Text modeNote = A2Text("ModeNote", _a2List, note, 24, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                A2Bottom(modeNote.rectTransform, 4f, 4f, EventsPick.DoorHeight + 10f, 64f);
            }

            UIButton door = A2Kit.Button("LimitedEvents", _a2List, EventsPick.DoorLabel, 26, A2ButtonKind.Quiet);
            A2Bottom(door.Root, 0f, 0f, 0f, EventsPick.DoorHeight);
            door.OnClick(delegate { App.Audio.Tap(); Router.Show(ScreenId.Events); });
        }

        private void BuildA2Row(LiveEventView v, bool weekly, float y)
        {
            LiveEventSlot slot = weekly ? LiveEventSlot.Weekly : LiveEventSlot.Monthly;
            bool selected = slot == _slot;
            RectTransform row = UIBuilder.Node("Tab" + EventsPick.SlotLabel(weekly), _a2List);
            A2Top(row, 0f, 0f, y, EventsPick.RowHeight);

            Image plate = UIBuilder.Panel("Plate", row, selected ? A2Kit.Card : A2Kit.Cream, 16);
            plate.raycastTarget = true;
            UIBuilder.FillParent(plate.rectTransform, 0f);
            UIBuilder.Frame("Edge", plate.rectTransform, selected ? A2Kit.Teal : A2Kit.Ink, 16, selected ? 6 : 3);
            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.transition = Selectable.Transition.None;
            UIButton handle = new UIButton();
            handle.Root = row;
            handle.Button = button;
            handle.OnClick(delegate { SetSlot(slot); });

            bool ready = v.AnythingToClaim;
            Text name = A2Text("Name", row, v.Name.ToUpperInvariant(), 30, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(name.rectTransform, 18f, ready ? 130f : 18f, 10f, 40f);
            if (ready)
            {
                RectTransform mark = A2Mark("Ready", row, EventsPick.ReadyLabel, 22);
                UIBuilder.Box(mark, -14f, -12f, 108f, 36f, new Vector2(1f, 1f));
            }

            Text when = A2Text("TimeLeft", row, EventsPick.SlotLabel(weekly) + ": " + EventsPick.TimeLeft(v.DaysLeft, v.ResetInSeconds), 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            A2Top(when.rectTransform, 18f, 18f, 54f, 32f);
            Text progress = A2Text("Progress", row, EventsPick.ProgressLine(v.Points, v.MaxPoints, v.PointsLabel), 24, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            A2Top(progress.rectTransform, 18f, 18f, 90f, 32f);
            RectTransform bar = A2Bar("Bar", row, EventsPick.Fill(v.Points, v.MaxPoints));
            A2Top(bar, 18f, 18f, 126f, 14f);
        }

        // ------------------------------------------------------------------ the detail

        private void BuildA2Detail(LiveEventView v)
        {
            // ---- the head: the event, its time left, its blurb, its points
            RectTransform head = UIBuilder.Node("Head", _a2Detail);
            A2Top(head, 0f, 0f, 0f, A2HeadHeight);
            RectTransform emblem = A2Kit.Emblem("Aspect", head, v.Aspect, 52f);
            UIBuilder.Box(emblem, 0f, 0f, 52f, 52f, new Vector2(0f, 1f));
            Text title = A2Text("Title", head, v.Name.ToUpperInvariant(), 44, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(title.rectTransform, 66f, 300f, 0f, 52f);
            Text left = A2Text("TimeLeft", head, EventsPick.TimeLeft(v.DaysLeft, v.ResetInSeconds), 26, A2Kit.InkSoft, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(left.rectTransform, 0f, 0f, 290f, 52f, new Vector2(1f, 1f));
            Text blurb = A2Text("Blurb", head, v.Blurb, 24, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Body);
            A2Top(blurb.rectTransform, 0f, 0f, 56f, 32f);
            Text points = A2Text("Points", head, EventsPick.ProgressLine(v.Points, v.MaxPoints, v.PointsLabel), 26, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(points.rectTransform, 0f, -90f, 340f, 30f, new Vector2(0f, 1f));
            RectTransform bar = A2Bar("Bar", head, EventsPick.Fill(v.Points, v.MaxPoints));
            A2Top(bar, 360f, 0f, 96f, 18f);

            // ---- the next-up card: the next claim with the one CLAIM, or the next reward to reach
            float cardTop = A2HeadHeight + A2SectionGap;
            BuildA2Next(v, cardTop);

            // ---- the quests still open; the claimed ones are one count
            float questTop = cardTop + A2CardHeight + A2SectionGap;
            BuildA2Quests(v, questTop);

            // ---- the two offers
            BuildA2Offers(v);
        }

        private void BuildA2Next(LiveEventView v, float top)
        {
            RectTransform card = UIBuilder.Node("Next", _a2Detail);
            A2Top(card, 0f, 0f, top, A2CardHeight);
            Image well = A2Kit.Well("Plate", card, 18);
            UIBuilder.FillParent(well.rectTransform, 0f);

            int index;
            int kind = EventsPick.NextClaim(v.Quests, v.Tiers, out index);
            string text;
            switch (kind)
            {
                case EventsPick.ClaimQuest: text = EventsPick.QuestLine(v.Quests[index]); break;
                case EventsPick.ClaimFree: text = EventsPick.TierReward(v.Tiers[index], false) + "  (" + v.Tiers[index].Points + " PTS)"; break;
                case EventsPick.ClaimPaid: text = EventsPick.TierReward(v.Tiers[index], true) + "  (" + v.Tiers[index].Points + " PTS)"; break;
                default: text = EventsPick.NextRewardLine(v.Tiers, v.Points, v.TrackOwned); break;
            }

            float right = kind != EventsPick.ClaimNone ? EventsPick.ClaimWidth + 40f : 20f;
            Text heading = A2Text("CardTitle", card, EventsPick.CardTitle(kind), 30, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(heading.rectTransform, 20f, right, 10f, 40f);
            Text body = A2Text("CardText", card, text, 28, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.BodyBold);
            A2Top(body.rectTransform, 20f, right, 54f, A2CardHeight - 54f - 10f);

            if (kind == EventsPick.ClaimNone) return;
            bool primaryGiven = false;
            int role = EventsPick.NextRole(true, ref primaryGiven);
            UIButton claim = A2Kit.Button("Claim", card, EventsPick.ClaimLabel, 36, role == EventsPick.RolePrimary ? A2ButtonKind.Primary : A2ButtonKind.Secondary);
            UIBuilder.Box(claim.Root, -18f, 0f, EventsPick.ClaimWidth, EventsPick.ClaimHeight, new Vector2(1f, 0.5f));
            if (kind == EventsPick.ClaimQuest)
            {
                string id = v.Quests[index].Id;
                claim.OnClick(delegate { OnClaimQuest(id); });
            }
            else
            {
                int tier = v.Tiers[index].Index;
                if (kind == EventsPick.ClaimPaid) claim.OnClick(delegate { OnClaimPaid(tier); });
                else claim.OnClick(delegate { OnClaimFree(tier); });
            }
        }

        private void BuildA2Quests(LiveEventView v, float top)
        {
            int claimed = EventsPick.ClaimedQuests(v.Quests);
            Text heading = A2Text("QuestHeading", _a2Detail, "QUESTS", 30, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(heading.rectTransform, 0f, 300f, top, A2QuestHeading);
            Text count = A2Text("QuestsClaimed", _a2Detail, EventsPick.ClaimedWord(claimed, v.Quests.Count), 24, A2Kit.InkSoft, TextAnchor.MiddleRight, A2Kit.BodyBold);
            A2Top(count.rectTransform, 300f, 0f, top, A2QuestHeading);

            List<LiveQuestView> open = new List<LiveQuestView>();
            for (int i = 0; i < v.Quests.Count; i++) if (!v.Quests[i].Claimed) open.Add(v.Quests[i]);
            float listTop = top + A2QuestHeading + 4f;
            if (open.Count == 0)
            {
                Text done = A2Text("QuestsDone", _a2Detail, "Every quest is claimed.", 26, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                A2Top(done.rectTransform, 4f, 0f, listTop + 6f, 40f);
                return;
            }

            // The rows scroll in the room between the heading and the offers: a swipe away rather than under the screen edge.
            ScrollRect scroll;
            RectTransform content = UIBuilder.ScrollList("QuestScroll", _a2Detail, out scroll, 0f, new RectOffset(0, 0, 0, 0));
            UIBuilder.FillParent(scroll.GetComponent<RectTransform>(), 0f, listTop, 0f, A2OfferHeight + A2OfferGap);
            RectTransform host = UIBuilder.Node("QuestRows", content);
            UIBuilder.Sized(host, 0f, open.Count * (A2QuestRow + A2QuestGap));
            for (int i = 0; i < open.Count; i++) BuildA2QuestRow(host, open[i], i * (A2QuestRow + A2QuestGap));

            // P1 polish: whole rows in the viewport, and the room left over spread as even gaps instead of one hole above the offers.
            if (P1PolishSwitch.Enabled)
            {
                EventsGapFit fit = _a2Detail.gameObject.AddComponent<EventsGapFit>();
                fit.Bind(_a2Detail, (RectTransform)_a2Detail.Find("Next"), heading.rectTransform, count.rectTransform,
                         scroll.GetComponent<RectTransform>(), listTop, A2OfferHeight + A2OfferGap, open.Count, A2QuestRow, A2QuestGap);
            }
        }

        private void BuildA2QuestRow(RectTransform host, LiveQuestView q, float y)
        {
            RectTransform row = UIBuilder.Node("Quest_" + q.Id, host);
            A2Top(row, 0f, 0f, y, A2QuestRow);
            Image plate = UIBuilder.Panel("Plate", row, q.CanClaim ? A2Kit.Card : A2Kit.Cream, 14);
            plate.raycastTarget = false;
            UIBuilder.FillParent(plate.rectTransform, 0f);
            UIBuilder.Frame("Edge", plate.rectTransform, q.CanClaim ? A2Kit.GoodStroke : A2Kit.Ink, 14, q.CanClaim ? 4 : 3);

            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            Text line = A2Text("Line", row, q.Line, 26, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            A2Top(line.rectTransform, 16f, P1PolishSwitch.Enabled ? A2QuestProgressRight + A2QuestProgressWidthP1 + 8f : 420f, 0f, A2QuestRow);
            // R82: a long quest line ("Win 15 stages with 3 or more Ember heroes on your team") takes two lines at the floor. Two
            // lines of 22 at the font's own spacing need just over the 60 high row, so the last one could drop; at 0.85 they fit.
            if (R82TextSwitch.Enabled) line.lineSpacing = QuestLineSpacingR82;
            Text progress = A2Text("Progress", row, q.Progress.ToString("N0", inv) + " / " + q.Target.ToString("N0", inv), 24, q.Done ? A2Kit.GoodStroke : A2Kit.InkSoft, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(progress.rectTransform, -A2QuestProgressRight, 0f, P1PolishSwitch.Enabled ? A2QuestProgressWidthP1 : 150f, A2QuestRow, new Vector2(1f, 0.5f));
            if (P1PolishSwitch.Enabled) progress.horizontalOverflow = HorizontalWrapMode.Overflow;   // never a second line
            Text pts = A2Text("Pts", row, "+" + q.Points + " PTS", 24, A2Kit.InkSoft, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(pts.rectTransform, -120f, 0f, 128f, A2QuestRow, new Vector2(1f, 0.5f));
            if (q.CanClaim)
            {
                RectTransform mark = A2Mark("Ready", row, EventsPick.ReadyLabel, 22);
                UIBuilder.Box(mark, -12f, 0f, 100f, 36f, new Vector2(1f, 0.5f));
            }
        }

        // ------------------------------------------------------------------ the offers

        private void BuildA2Offers(LiveEventView v)
        {
            RectTransform offers = UIBuilder.Node("Offers", _a2Detail);
            A2Bottom(offers, 0f, 0f, 0f, A2OfferHeight);

            string trackStop = v.TrackLock.Length > 0 ? v.TrackLock : v.SalesClosed ? "SALES CLOSED  -  THE EVENT ENDS SOON" : "";
            BuildA2Offer(offers, "Track", true, "EVENT TRACK", string.Join("\n", v.TrackLines.ToArray()),
                         v.TrackOfferId, v.TrackPrice, v.TrackOwned, v.TrackCanBuy, "TRACK ACTIVE", trackStop);

            string packStop = v.PackLock.Length > 0 ? v.PackLock : v.SalesClosed ? "SALES CLOSED  -  THE EVENT ENDS SOON" : "";
            bool hasPack = v.PackOfferId.Length > 0;
            BuildA2Offer(offers, "Pack", false, hasPack ? v.PackName.ToUpperInvariant() : "EVENT PACK",
                         hasPack ? string.Join("\n", v.PackLines.ToArray()) : "This event has no pack.",
                         v.PackOfferId, v.PackPrice, v.PackOwned, v.PackCanBuy, "PACK BOUGHT", packStop);
        }

        private void BuildA2Offer(RectTransform offers, string cellName, bool leftCell, string title, string contents, string offerId,
                                  string price, bool owned, bool canBuyOffer, string ownedLabel, string stop)
        {
            RectTransform cell = UIBuilder.Node(cellName, offers);
            cell.anchorMin = new Vector2(leftCell ? 0f : 0.5f, 0f);
            cell.anchorMax = new Vector2(leftCell ? 0.5f : 1f, 1f);
            cell.offsetMin = new Vector2(leftCell ? 0f : A2OfferGap * 0.5f, 0f);
            cell.offsetMax = new Vector2(leftCell ? -A2OfferGap * 0.5f : 0f, 0f);
            Image well = A2Kit.Well("Plate", cell, 18);
            UIBuilder.FillParent(well.rectTransform, 0f);

            bool pending = offerId.Length > 0 && _service != null && _service.Flow != null && _service.Flow.IsPending(offerId);
            bool buy = offerId.Length > 0 && EventsPick.BuyShown(CanBuy, canBuyOffer, owned, stop.Length > 0, pending);
            bool priceInTitle = offerId.Length > 0 && !owned && !buy;

            Text heading = A2Text("OfferTitle", cell, title, 28, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(heading.rectTransform, A2OfferInset, priceInTitle ? 190f : A2OfferInset, 10f, 40f);
            if (priceInTitle)
            {
                Text cost = A2Text("OfferPrice", cell, price, 26, A2Kit.Ink, TextAnchor.MiddleRight, A2Kit.BodyBold);
                UIBuilder.Box(cost.rectTransform, -A2OfferInset, -10f, 170f, 40f, new Vector2(1f, 1f));
            }
            Text body = A2Text("OfferBody", cell, contents, 24, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.Body);
            UIBuilder.FillParent(body.rectTransform, A2OfferInset, 52f, A2OfferInset, 12f + EventsPick.BuyHeight + 8f);

            if (offerId.Length == 0)
            {
                Text none = A2Text("NotForSale", cell, "NOT FOR SALE", 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                A2Bottom(none.rectTransform, A2OfferInset, A2OfferInset, 12f, EventsPick.BuyHeight);
                return;
            }
            if (owned)
            {
                RectTransform mark = A2Mark("Owned_" + offerId, cell, ownedLabel, 26);
                A2Bottom(mark, A2OfferInset, A2OfferInset, 12f, EventsPick.BuyHeight);
                return;
            }
            if (buy)
            {
                // A paid (EUR) action is a Secondary with the price in its label, never orange (R53).
                UIButton b = A2Kit.Button("Buy_" + offerId, cell, EventsPick.BuyLabel(price), 28, A2ButtonKind.Secondary);
                A2Bottom(b.Root, A2OfferInset, A2OfferInset, 12f, EventsPick.BuyHeight);
                string id = offerId;
                b.OnClick(delegate { Buy(id); });
                return;
            }
            Text reason = A2Text("Stop_" + offerId, cell, EventsPick.NoBuyLine(CanBuy, pending, stop, price), 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            A2Bottom(reason.rectTransform, A2OfferInset, A2OfferInset, 12f, EventsPick.BuyHeight);
        }
    }
}
