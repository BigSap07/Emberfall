using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 DAILY ORDERS SCREEN (R59): collect what is ready, see what is close. A round back disc and the words
    /// DAILY ORDERS on the left, the shared top bar slimmed to Gold and Shards on the right. One cream panel on the
    /// left holds the five orders as rows (icon, one line, progress, reward, and a CLAIM only when there is
    /// something to claim). Two cards on the right: the daily and weekly chest, and today's login reward. Built only
    /// while OrdersA2Switch is on; the pre R59 screen is the other half of this partial class and is left untouched.
    ///
    /// NOTHING HERE DECIDES A RULE. Every figure and every state is read off the LoopBoard that DailyLoop.Board
    /// returns and every control calls one of DailyLoop's four claims through the handlers in OrdersScreen.cs, which
    /// repaint from what the rules answer. The words and the order of the controls are the pure OrdersPick helpers.
    ///
    /// ONE PRIMARY. The game has no claim-all, so the first thing that can be claimed, in screen order (the orders
    /// top to bottom, the daily chest, the weekly chest, the login day), takes the one orange Primary and every
    /// later claim is a Secondary. A thing that cannot be claimed has no button at all.
    ///
    /// THE SAME NODE NAMES as the old page: Header/Back, WayfarersRoad, Order_(id) with Claim, DailyChest and
    /// WeeklyChest with Open, Calendar with ClaimDay.
    /// </summary>
    public sealed partial class OrdersScreen
    {
        // ------------------------------------------------------------------ constants

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2BottomMargin = 32f;
        private const float A2PanelPad = 20f;
        private const float A2ColumnGap = 16f;
        private const float A2LeftShare = 0.6f;
        private const float A2ChestShare = 0.54f;           // of the right column's height; the login card takes the rest
        private const float A2HeadHeight = 56f;
        private const float A2HintHeight = 60f;
        private const float A2RowGap = 8f;
        private const float A2RowPad = 14f;
        private const float A2IconSize = 72f;
        private const float A2RewardWidth = 150f;
        private const float A2ProgressWidth = 220f;
        private const float A2ChestIcon = 92f;
        private const float A2RewardHeight = 108f;          // three lines of 34: the hours, the gold, the shards

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        private RectTransform _a2OrdersBody;
        private RectTransform _a2ChestBody;
        private RectTransform _a2LoginBody;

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

            RectTransform leftHost = UIBuilder.Node("OrdersHost", main);
            leftHost.anchorMin = new Vector2(0f, 0f);
            leftHost.anchorMax = new Vector2(A2LeftShare, 1f);
            leftHost.offsetMin = Vector2.zero;
            leftHost.offsetMax = new Vector2(-A2ColumnGap * 0.5f, 0f);
            _a2OrdersBody = CardA2(leftHost, "Orders");

            RectTransform side = UIBuilder.Node("SideHost", main);
            side.anchorMin = new Vector2(A2LeftShare, 0f);
            side.anchorMax = new Vector2(1f, 1f);
            side.offsetMin = new Vector2(A2ColumnGap * 0.5f, 0f);
            side.offsetMax = Vector2.zero;

            RectTransform chestHost = UIBuilder.Node("ChestsHost", side);
            chestHost.anchorMin = new Vector2(0f, 1f - A2ChestShare);
            chestHost.anchorMax = new Vector2(1f, 1f);
            chestHost.offsetMin = new Vector2(0f, A2ColumnGap * 0.5f);
            chestHost.offsetMax = Vector2.zero;
            _a2ChestBody = CardA2(chestHost, "Chests");

            RectTransform loginHost = UIBuilder.Node("LoginHost", side);
            loginHost.anchorMin = new Vector2(0f, 0f);
            loginHost.anchorMax = new Vector2(1f, 1f - A2ChestShare);
            loginHost.offsetMin = Vector2.zero;
            loginHost.offsetMax = new Vector2(0f, -A2ColumnGap * 0.5f);
            _a2LoginBody = CardA2(loginHost, "Calendar");
        }

        /// <summary>A cream chunk panel filling its host, and the inner node a repaint fills.</summary>
        private static RectTransform CardA2(RectTransform host, string innerName)
        {
            Image face = A2Kit.ChunkPanel("Panel", host, 26);
            UIBuilder.FillParent(face.rectTransform.parent as RectTransform, 0f);
            RectTransform inner = UIBuilder.Node(innerName, host);
            UIBuilder.FillParent(inner, A2PanelPad);
            return inner;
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

            Text title = A2Kit.Chunky("Title", header, "DAILY ORDERS", 56, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            UIBuilder.Box(title.rectTransform, HubStyle.TouchMin + 18f, 0f, 420f, A2HeaderHeight, new Vector2(0f, 0.5f));

            // WAYFARER'S ROAD is a Quiet link beside the title, drawn only while the Road is open at all.
            if (OrdersPick.RoadLinkShown(WayfarersRoadSwitch.Enabled))
            {
                UIButton door = A2Kit.Button("WayfarersRoad", header, OrdersPick.RoadLabel, 26, A2ButtonKind.Quiet);
                UIBuilder.Box(door.Root, HubStyle.TouchMin + 18f + 440f, 0f, OrdersPick.LinkWidth, OrdersPick.LinkHeight, new Vector2(0f, 0.5f));
                door.OnClick(delegate
                {
                    App.Audio.Tap();
                    Router.Show(ScreenId.WayfarersRoad);
                });
            }
        }

        // ------------------------------------------------------------------ refresh

        private void RebuildA2()
        {
            long now = TimeUtil.NowUnix();
            LoopBoard board = DailyLoop.Board(App.Session, now);
            bool primaryGiven = false;

            Clear(_a2OrdersBody);
            Clear(_a2ChestBody);
            Clear(_a2LoginBody);

            if (!board.Active)
            {
                Text closed = A2Kit.Label("Closed", _a2OrdersBody, "Daily orders are not open in this build.", 28, A2Kit.InkSoft,
                                          TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.FillParent(closed.rectTransform, 0f);
                return;
            }

            BuildA2Orders(board, ref primaryGiven);
            BuildA2Chests(board, ref primaryGiven);
            BuildA2Login(board, ref primaryGiven);
        }

        // ------------------------------------------------------------------ small layout helpers

        /// <summary>A full width strip pinned to the top of its parent, inset left and right.</summary>
        private static RectTransform StripTop(RectTransform rt, float left, float right, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(0f, height);
            rt.anchoredPosition = new Vector2(0f, -top);
            rt.offsetMin = new Vector2(left, rt.offsetMin.y);
            rt.offsetMax = new Vector2(-right, rt.offsetMax.y);
            return rt;
        }

        /// <summary>A full width strip pinned to the bottom of its parent, inset left and right.</summary>
        private static RectTransform StripBottom(RectTransform rt, float left, float right, float bottom, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(0f, height);
            rt.anchoredPosition = new Vector2(0f, bottom);
            rt.offsetMin = new Vector2(left, rt.offsetMin.y);
            rt.offsetMax = new Vector2(-right, rt.offsetMax.y);
            return rt;
        }

        private static A2ButtonKind KindOf(int role)
        {
            return role == OrdersPick.RolePrimary ? A2ButtonKind.Primary : A2ButtonKind.Secondary;
        }

        /// <summary>
        /// Hours of idle income, then the gold and shards they are worth with their purse icons, on one line: "45 MIN
        /// (coin) 1.2K (crystal) 80". The caller places it and gives it room for about 330 points.
        /// </summary>
        private static RectTransform RewardLineA2(string name, Transform parent, double hours, int gold, int shards,
                                                  int hoursSize, float hoursWidth, bool dim)
        {
            RectTransform line = UIBuilder.Node(name, parent);
            Color ink = dim ? A2Kit.InkSoft : A2Kit.Ink;
            Text h = A2Kit.Label("Hours", line, OrdersPick.FormatHours(hours), hoursSize, ink, TextAnchor.MiddleLeft, A2Kit.Display);
            UIBuilder.Box(h.rectTransform, 0f, 0f, hoursWidth, hoursSize + 16f, new Vector2(0f, 0.5f));
            float x = hoursWidth + 12f;
            Image coin = A2Icons.Img("Coin", line, IconsPick.Gold, TextureLab.CoinIcon(64), Color.white);
            float markSize = A2Icons.Size(IconsPick.Gold, 28f, 30f);
            UIBuilder.Box(coin.rectTransform, x, 0f, markSize, markSize, new Vector2(0f, 0.5f));
            coin.raycastTarget = false;
            Text g = A2Kit.Label("Gold", line, HudTopBar.Format(gold), 26, ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(g.rectTransform, x + markSize + 6f, 0f, 70f, 36f, new Vector2(0f, 0.5f));
            float x2 = x + markSize + 6f + 70f + 10f;
            Image crystal = A2Icons.Img("Crystal", line, IconsPick.Shards, TextureLab.CrystalIcon(64), Color.white);
            UIBuilder.Box(crystal.rectTransform, x2, 0f, markSize, markSize, new Vector2(0f, 0.5f));
            crystal.raycastTarget = false;
            Text s = A2Kit.Label("Shards", line, HudTopBar.Format(shards), 26, ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(s.rectTransform, x2 + markSize + 6f, 0f, 70f, 36f, new Vector2(0f, 0.5f));
            if (dim)
            {
                coin.color = A2Kit.WithAlpha(Color.white, 0.55f);
                crystal.color = A2Kit.WithAlpha(Color.white, 0.55f);
            }
            return line;
        }

        /// <summary>The check mark and a word, for a claimed order, an opened chest or a taken login.</summary>
        private static RectTransform DoneMarkA2(string name, Transform parent, string word, int size)
        {
            RectTransform mark = UIBuilder.Node(name, parent);
            Image check = A2Icons.Img("Check", mark, IconsPick.Check, TextureLab.Check(48), A2Kit.GoodStroke);
            check.raycastTarget = false;
            float checkSize = A2Icons.Size(IconsPick.Check, 30f, 32f);
            UIBuilder.Box(check.rectTransform, 0f, 0f, checkSize, checkSize, new Vector2(0f, 0.5f));
            Text text = A2Kit.Label("Word", mark, word, size, A2Kit.GoodStroke, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(text.rectTransform, 38f, 0f, 220f, 36f, new Vector2(0f, 0.5f));
            return mark;
        }

        // ------------------------------------------------------------------ the orders

        private void BuildA2Orders(LoopBoard board, ref bool primaryGiven)
        {
            int claimed = 0;
            int ready = 0;
            int count = board.Orders.Count;
            int[] progress = new int[count];
            int[] target = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (board.Orders[i].Claimed) claimed++;
                if (board.Orders[i].CanClaim) ready++;
                progress[i] = board.Orders[i].Progress;
                target[i] = board.Orders[i].Target;
            }
            if (board.ChestCanClaim) ready++;
            if (board.WeeklyCanClaim) ready++;
            if (board.CalendarCanClaim) ready++;

            RectTransform head = UIBuilder.Node("Head", _a2OrdersBody);
            StripTop(head, 0f, 0f, 0f, A2HeadHeight);
            Text title = A2Kit.Label("Title", head, "TODAY'S ORDERS", 40, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            UIBuilder.FillParent(title.rectTransform, 4f, 0f, 320f, 0f);
            Text counted = A2Kit.Label("Count", head, OrdersPick.ClaimedCount(claimed, count), 28, A2Kit.InkSoft, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(counted.rectTransform, 0f, 0f, 320f, 40f, new Vector2(1f, 0.5f));

            RectTransform list = UIBuilder.Node("List", _a2OrdersBody);
            UIBuilder.FillParent(list, 0f, A2HeadHeight + 8f, 0f, A2HintHeight + 8f);
            int rows = Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                RectTransform row = UIBuilder.Node("Order_" + board.Orders[i].Id, list);
                row.anchorMin = new Vector2(0f, 1f - (i + 1) / (float)rows);
                row.anchorMax = new Vector2(1f, 1f - i / (float)rows);
                row.offsetMin = new Vector2(0f, A2RowGap * 0.5f);
                row.offsetMax = new Vector2(0f, -A2RowGap * 0.5f);
                BuildA2OrderRow(board.Orders[i], row, ref primaryGiven);
            }

            int closest = OrdersPick.ClosestUnfinished(progress, target);
            RectTransform hintNode = UIBuilder.Node("Hint", _a2OrdersBody);
            StripBottom(hintNode, 4f, 4f, 0f, A2HintHeight);
            string hint = OrdersPick.Hint(ready, closest >= 0 ? board.Orders[closest].Line : "",
                                          closest >= 0 ? progress[closest] : 0, closest >= 0 ? target[closest] : 0,
                                          OrdersPick.Countdown(board.ResetInSeconds));
            Text hintText = A2Kit.Label("Text", hintNode, hint, 26, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.FillParent(hintText.rectTransform, 0f);
            UIBuilder.BestFit(hintText, OrdersPick.MinTextSize, 26);
        }

        private static Sprite OrderIcon(OrderKind kind)
        {
            switch (kind)
            {
                case OrderKind.Waves: return TextureLab.Swords(64);
                case OrderKind.Stage: return TextureLab.Crown(64);
                case OrderKind.Level: return TextureLab.Chevron(64, true);
                case OrderKind.Summon: return TextureLab.SpiralIcon(64);
                case OrderKind.Arena: return TextureLab.Shield(64);
                default: return TextureLab.CoinIcon(64);
            }
        }

        private void BuildA2OrderRow(OrderView o, RectTransform row, ref bool primaryGiven)
        {
            bool claimed = o.Claimed;
            bool ready = o.CanClaim;

            Image plate = UIBuilder.Panel("Plate", row, claimed ? A2Kit.Cream : A2Kit.Card, 16);
            plate.raycastTarget = false;
            UIBuilder.FillParent(plate.rectTransform, 0f);
            UIBuilder.Frame("Edge", plate.rectTransform, A2Kit.Ink, 16, 3);

            // Icon: lit teal when there is something to collect, a quiet cream disc otherwise.
            RectTransform iconNode = UIBuilder.Node("Icon", row);
            UIBuilder.Box(iconNode, A2RowPad, 0f, A2IconSize, A2IconSize, new Vector2(0f, 0.5f));
            Image disc = UIBuilder.Img("Disc", iconNode, TextureLab.Circle(96), ready ? A2Kit.Teal : (claimed ? A2Kit.CreamWellInset : A2Kit.CreamWell));
            UIBuilder.FillParent(disc.rectTransform, 0f);
            disc.raycastTarget = false;
            string orderKey = IconsPick.OrderKey(o.Kind);
            Image glyph = A2Icons.Img("Glyph", iconNode, orderKey, OrderIcon(o.Kind),
                                      ready ? A2Kit.TextOnDark : (claimed ? A2Kit.InkSoft : A2Kit.Ink), claimed ? 0.6f : 1f);
            UIBuilder.FillParent(glyph.rectTransform, A2Icons.Size(orderKey, 16f, 8f));
            glyph.raycastTarget = false;

            // The right hand blocks, laid from the edge: the action slot, the reward, the progress.
            float actionRight = A2RowPad;
            float rewardRight = actionRight + OrdersPick.ClaimButtonWidth + 16f;
            float progressRight = rewardRight + A2RewardWidth + 24f;
            float textRight = progressRight + A2ProgressWidth + 16f;

            Text line = A2Kit.Label("Line", row, o.Line, 26, claimed ? A2Kit.InkSoft : A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.FillParent(line.rectTransform, A2RowPad + A2IconSize + 14f, 6f, textRight, 6f);
            UIBuilder.BestFit(line, OrdersPick.MinTextSize, 28);

            RectTransform prog = UIBuilder.Node("Progress", row);
            UIBuilder.Box(prog, -progressRight, 0f, A2ProgressWidth, A2IconSize + 16f, new Vector2(1f, 0.5f));
            Text figure = A2Kit.Label("Figure", prog, OrdersPick.ProgressText(o.Progress, o.Target), 34,
                                      o.Done && !claimed ? A2Kit.GoodStroke : (claimed ? A2Kit.InkSoft : A2Kit.Ink),
                                      TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.Box(figure.rectTransform, 0f, -4f, A2ProgressWidth, 44f, new Vector2(0.5f, 1f));
            UIBuilder.BestFit(figure, OrdersPick.MinTextSize + 4, 34);
            Image bar = UIBuilder.Bar("Bar", prog, A2Kit.CreamWellInset, o.Done ? A2Kit.Good : A2Kit.Teal);
            UIBuilder.Box(bar.rectTransform.parent as RectTransform, 0f, 8f, A2ProgressWidth - 20f, 16f, new Vector2(0.5f, 0f));
            UIBuilder.SetBar(bar, o.Target > 0 ? o.Progress / (float)o.Target : 0f);

            RectTransform reward = RewardStackA2("Reward", row, o.Hours, o.Gold, o.Shards, claimed);
            UIBuilder.Box(reward, -rewardRight, 0f, A2RewardWidth, A2RewardHeight, new Vector2(1f, 0.5f));

            // The action slot. A claimed order says so; an order that is ready has its one CLAIM; anything else has no control.
            string id = o.Id;
            if (claimed)
            {
                RectTransform mark = DoneMarkA2("Claimed", row, OrdersPick.ClaimedLabel, 24);
                UIBuilder.Box(mark, -actionRight, 0f, OrdersPick.ClaimButtonWidth, 44f, new Vector2(1f, 0.5f));
            }
            else if (ready)
            {
                int role = OrdersPick.NextRole(true, ref primaryGiven);
                UIButton claim = A2Kit.Button("Claim", row, OrdersPick.ClaimLabel, 30, KindOf(role));
                UIBuilder.Box(claim.Root, -actionRight, 0f, OrdersPick.ClaimButtonWidth, OrdersPick.ClaimButtonHeight, new Vector2(1f, 0.5f));
                claim.OnClick(delegate { OnClaimOrder(id); });
            }
        }

        /// <summary>The reward of an order as one column of three lines: the hours, then the gold, then the shards, each with its painted mark.</summary>
        private static RectTransform RewardStackA2(string name, Transform parent, double hours, int gold, int shards, bool dim)
        {
            RectTransform stack = UIBuilder.Node(name, parent);
            Color ink = dim ? A2Kit.InkSoft : A2Kit.Ink;
            float markSize = A2Icons.Size(IconsPick.Gold, 28f, 30f);
            Text h = A2Kit.Label("Hours", stack, OrdersPick.FormatHours(hours), 30, ink, TextAnchor.MiddleLeft, A2Kit.Display);
            UIBuilder.Box(h.rectTransform, 0f, 34f, A2RewardWidth, 36f, new Vector2(0f, 0.5f));
            Image coin = A2Icons.Img("Coin", stack, IconsPick.Gold, TextureLab.CoinIcon(64), dim ? A2Kit.WithAlpha(Color.white, 0.55f) : Color.white,
                                     dim ? 0.55f : 1f);
            UIBuilder.Box(coin.rectTransform, 0f, 0f, markSize, markSize, new Vector2(0f, 0.5f));
            coin.raycastTarget = false;
            Text g = A2Kit.Label("Gold", stack, HudTopBar.Format(gold), 26, ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(g.rectTransform, markSize + 8f, 0f, A2RewardWidth - markSize - 8f, 34f, new Vector2(0f, 0.5f));
            Image crystal = A2Icons.Img("Crystal", stack, IconsPick.Shards, TextureLab.CrystalIcon(64), dim ? A2Kit.WithAlpha(Color.white, 0.55f) : Color.white,
                                        dim ? 0.55f : 1f);
            UIBuilder.Box(crystal.rectTransform, 0f, -34f, markSize, markSize, new Vector2(0f, 0.5f));
            crystal.raycastTarget = false;
            Text s = A2Kit.Label("Shards", stack, HudTopBar.Format(shards), 26, ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(s.rectTransform, markSize + 8f, -34f, A2RewardWidth - markSize - 8f, 34f, new Vector2(0f, 0.5f));
            return stack;
        }

        // ------------------------------------------------------------------ the chests

        private void BuildA2Chests(LoopBoard board, ref bool primaryGiven)
        {
            int claimed = 0;
            for (int i = 0; i < board.Orders.Count; i++) if (board.Orders[i].Claimed) claimed++;
            int orders = board.Orders.Count;

            RectTransform daily = UIBuilder.Node("DailyChest", _a2ChestBody);
            daily.anchorMin = new Vector2(0f, 0.5f);
            daily.anchorMax = new Vector2(1f, 1f);
            daily.offsetMin = new Vector2(0f, 6f);
            daily.offsetMax = Vector2.zero;
            ChestA2(daily, "DAILY CHEST", OrdersPick.ChestProgress(claimed, orders, false),
                    orders > 0 ? claimed / (float)orders : 0f,
                    board.ChestHours, board.ChestGold, board.ChestShards,
                    board.ChestClaimed, board.ChestCanClaim, OnClaimDaily, ref primaryGiven);

            RectTransform weekly = UIBuilder.Node("WeeklyChest", _a2ChestBody);
            weekly.anchorMin = new Vector2(0f, 0f);
            weekly.anchorMax = new Vector2(1f, 0.5f);
            weekly.offsetMin = Vector2.zero;
            weekly.offsetMax = new Vector2(0f, -6f);
            ChestA2(weekly, "WEEKLY CHEST", OrdersPick.ChestProgress(board.WeekDays, board.WeekRequired, true),
                    board.WeekRequired > 0 ? Mathf.Min(1f, board.WeekDays / (float)board.WeekRequired) : 0f,
                    board.WeeklyHours, board.WeeklyGold, board.WeeklyShards,
                    board.WeeklyClaimed, board.WeeklyCanClaim, OnClaimWeekly, ref primaryGiven);

            Image rule = UIBuilder.Panel("Rule", _a2ChestBody, A2Kit.WithAlpha(A2Kit.InkSoft, 0.45f), 0);
            rule.raycastTarget = false;
            rule.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            rule.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            rule.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rule.rectTransform.sizeDelta = new Vector2(0f, 3f);
            rule.rectTransform.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// One chest card, the same for the daily and the weekly chest: the chest and the name with the reward beside
        /// it, the state on the right (the one OPEN CHEST while it can be opened, OPENED once it is, a NOT READY chip
        /// before), and the count with its bar across the full width at the foot.
        /// </summary>
        private void ChestA2(RectTransform section, string title, string counted, float ratio, double hours, int gold,
                             int shards, bool opened, bool canOpen, System.Action action, ref bool primaryGiven)
        {
            Image icon = A2Icons.Img("Icon", section, IconsPick.Chest, TextureLab.Chest(96), opened ? A2Kit.InkSoft : A2Kit.Ink, opened ? 0.6f : 1f);
            icon.raycastTarget = false;
            UIBuilder.Box(icon.rectTransform, 4f, -8f, A2ChestIcon, A2ChestIcon, new Vector2(0f, 1f));

            float left = A2ChestIcon + 24f;
            float right = OrdersPick.ChestButtonWidth + 16f;

            RectTransform nameNode = UIBuilder.Node("Name", section);
            StripTop(nameNode, left, right, 6f, 48f);
            Text name = A2Kit.Label("Text", nameNode, title, 36, opened ? A2Kit.InkSoft : A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            UIBuilder.FillParent(name.rectTransform, 0f);

            RectTransform reward = RewardLineA2("Reward", section, hours, gold, shards, 30, 100f, opened);
            UIBuilder.Box(reward, left, -58f, 340f, 42f, new Vector2(0f, 1f));

            // The foot: the count on the left, the bar under it across the whole card.
            RectTransform progressNode = UIBuilder.Node("Progress", section);
            StripBottom(progressNode, 0f, 0f, 6f, 62f);
            Text line = A2Kit.Label("Counted", progressNode, counted, 28, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(line.rectTransform, 4f, 0f, 320f, 34f, new Vector2(0f, 1f));
            Image bar = UIBuilder.Bar("Bar", progressNode, A2Kit.CreamWellInset, ratio >= 1f ? A2Kit.Good : A2Kit.Teal);
            RectTransform barRoot = bar.rectTransform.parent as RectTransform;
            barRoot.anchorMin = new Vector2(0f, 0f);
            barRoot.anchorMax = new Vector2(1f, 0f);
            barRoot.pivot = new Vector2(0.5f, 0f);
            barRoot.sizeDelta = new Vector2(0f, 18f);
            barRoot.anchoredPosition = new Vector2(0f, 2f);
            barRoot.offsetMin = new Vector2(4f, barRoot.offsetMin.y);
            barRoot.offsetMax = new Vector2(-4f, barRoot.offsetMax.y);
            UIBuilder.SetBar(bar, ratio);

            if (opened)
            {
                RectTransform mark = DoneMarkA2("Opened", section, OrdersPick.OpenedLabel, 26);
                UIBuilder.Box(mark, -4f, -52f, OrdersPick.ChestButtonWidth, 44f, new Vector2(1f, 1f));
                return;
            }
            if (!canOpen)
            {
                // A state chip instead of an empty corner. It is a label, not a control: no button, no click.
                RectTransform chip = UIBuilder.Node("State", section);
                UIBuilder.Box(chip, -4f, -46f, OrdersPick.ChestButtonWidth, 56f, new Vector2(1f, 1f));
                Image plate = UIBuilder.Panel("Plate", chip, A2Kit.CreamWell, 14);
                plate.raycastTarget = false;
                UIBuilder.FillParent(plate.rectTransform, 0f);
                UIBuilder.Frame("Edge", plate.rectTransform, A2Kit.Ink, 14, 3);
                Text chipText = A2Kit.Label("Text", chip, OrdersPick.NotReadyLabel, 26, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.FillParent(chipText.rectTransform, 0f);
                return;
            }
            int role = OrdersPick.NextRole(true, ref primaryGiven);
            UIButton open = A2Kit.Button("Open", section, OrdersPick.OpenChestLabel, 30, KindOf(role));
            UIBuilder.Box(open.Root, -4f, -40f, OrdersPick.ChestButtonWidth, OrdersPick.ChestButtonHeight, new Vector2(1f, 1f));
            open.OnClick(action);
        }

        // ------------------------------------------------------------------ today's login

        private void BuildA2Login(LoopBoard board, ref bool primaryGiven)
        {
            int days = Mathf.Max(1, board.Calendar.Count);
            int next = 1;
            for (int i = 0; i < board.Calendar.Count; i++) if (board.Calendar[i].Next) next = board.Calendar[i].Day;
            int day = OrdersPick.TodayDay(board.CalendarCanClaim, next, days);
            CalendarView today = board.Calendar.Count >= day ? board.Calendar[day - 1] : null;
            if (today == null) return;

            RectTransform head = UIBuilder.Node("Head", _a2LoginBody);
            StripTop(head, 0f, 0f, 0f, 48f);
            Text title = A2Kit.Label("Title", head, "TODAY'S LOGIN", 36, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            UIBuilder.FillParent(title.rectTransform, 4f, 0f, 220f, 0f);
            Text dayText = A2Kit.Label("Day", head, OrdersPick.DayText(day, days), 28, A2Kit.InkSoft, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(dayText.rectTransform, 0f, 0f, 220f, 40f, new Vector2(1f, 0.5f));

            RectTransform reward = RewardLineA2("Reward", _a2LoginBody, today.Hours, today.Gold, today.Shards, 52, 230f, false);
            UIBuilder.Box(reward, 4f, 44f, 560f, 68f, new Vector2(0f, 0.5f));

            string note = today.Label.Length > 0 ? today.Label + ". " : "";
            RectTransform noteNode = UIBuilder.Node("Note", _a2LoginBody);
            noteNode.anchorMin = new Vector2(0f, 0.5f);
            noteNode.anchorMax = new Vector2(1f, 0.5f);
            noteNode.pivot = new Vector2(0f, 0.5f);
            noteNode.sizeDelta = new Vector2(0f, 36f);
            noteNode.anchoredPosition = new Vector2(0f, -22f);
            noteNode.offsetMin = new Vector2(4f, noteNode.offsetMin.y);
            noteNode.offsetMax = new Vector2(-4f, noteNode.offsetMax.y);
            Text caption = A2Kit.Label("Text", noteNode, note + "One reward a day. Repeats after day " + days + ".", 24, A2Kit.InkSoft,
                                       TextAnchor.MiddleLeft, A2Kit.Body);
            UIBuilder.FillParent(caption.rectTransform, 0f);
            UIBuilder.BestFit(caption, OrdersPick.MinTextSize, 24);

            RectTransform control = UIBuilder.Node("Control", _a2LoginBody);
            StripBottom(control, 0f, 0f, 0f, OrdersPick.LoginButtonHeight);
            if (board.CalendarCanClaim)
            {
                int role = OrdersPick.NextRole(true, ref primaryGiven);
                UIButton claim = A2Kit.Button("ClaimDay", control, OrdersPick.ClaimDayLabel(day), 34, KindOf(role));
                UIBuilder.FillParent(claim.Root, 0f);
                claim.OnClick(OnClaimCalendar);
            }
            else
            {
                RectTransform mark = DoneMarkA2("Taken", control, OrdersPick.BackTomorrow(next), 28);
                UIBuilder.Box(mark, 4f, 0f, 560f, 44f, new Vector2(0f, 0.5f));
            }
        }
    }
}
