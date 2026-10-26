using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 STORE (R60): see what a pack gives, see the price, buy or leave. A round back disc and the word STORE
    /// on the left, the shared top bar slimmed to Gold and Shards on the right. Four text tabs (PASS, PACKS, SHOPS,
    /// SKINS), one lit teal. PACKS is the packs as plain rows (name, state or price) on one cream panel and one
    /// detail card beside it: the art, the full fixed contents, the price and one Primary BUY. A pack that needs a
    /// pick has a Secondary CHOOSE A HERO step inside the card; the pick is remembered for that pack and BUY then
    /// buys with it. RESTORE PURCHASES is a Quiet link under the list. Built only while StoreA2Switch is on; the pre
    /// R60 screen is the other half of this partial class and is left untouched.
    ///
    /// NOTHING HERE DECIDES A RULE. Every offer, price, content line and state is read off StoreOffers.View, every
    /// purchase goes through the purchase flow (Flow.Buy, FinishPurchase, Restore) and every claim through the same
    /// handlers the old screen uses. A pack is Sealed, its contents are fixed and shown in full with the price before
    /// anything can be bought, and nothing bought ever enters a random mechanic. The words and the order of the
    /// controls are the pure StorePick helpers.
    ///
    /// PASS, SHOPS and SKINS and the hero pickers keep their content: they are the old builders, drawn inside this
    /// frame, with the text and the touch targets raised to the floors (A2Polish). The picker still reads CHOOSE A
    /// HERO; here it only records the pick.
    ///
    /// THE SAME NODE NAMES as the old page where the thing is the same: Tabs, Offer_(id), Detail, Buy, Restore,
    /// PrevList, NextList, ListPage, Waiting(n).
    /// </summary>
    public sealed partial class StoreScreen
    {
        // ------------------------------------------------------------------ constants

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2BottomMargin = 32f;
        private const float A2TabGap = 12f;
        private const float A2PanelPad = 20f;
        private const float A2ColumnGap = 16f;
        private const float A2RowGap = 6f;
        private const float A2CaptionWidth = 760f;
        private const float A2FooterRoom = 150f;            // the buy row, the note above it
        private const float A2LineMin = 30f;
        private const float A2LineMax = 38f;

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        private RectTransform _a2Packs;
        private RectTransform _a2Content;
        private Text _a2ModeNote;
        private readonly RectTransform[] _a2TabRoot = new RectTransform[StorePick.TabCount];
        private readonly Image[] _a2TabFace = new Image[StorePick.TabCount];
        private readonly Text[] _a2TabText = new Text[StorePick.TabCount];

        /// <summary>The pick made on the CHOOSE step, and the offer it was made for. A pick belongs to one offer.</summary>
        private string _a2ChoiceOffer = "";
        private string _a2ChoiceId = "";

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

            // The tab row, top left, and the one caption (what this tab is, what kind of store this is) top right.
            RectTransform tabRow = UIBuilder.Node("Tabs", main);
            float tabsWidth = StorePick.TabWidth * StorePick.TabCount + A2TabGap * (StorePick.TabCount - 1);
            UIBuilder.Box(tabRow, 0f, 0f, tabsWidth, StorePick.TabHeight, new Vector2(0f, 1f));
            for (int i = 0; i < StorePick.TabCount; i++) BuildA2Tab(tabRow, i);

            _headerSubtitle = A2Kit.Label("Caption", main, "", 24, A2Kit.TextOnDark, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(_headerSubtitle.rectTransform, 0f, 0f, A2CaptionWidth, StorePick.TabHeight * 0.5f, new Vector2(1f, 1f));
            UIBuilder.BestFit(_headerSubtitle, StorePick.MinTextSize, 24);
            _a2ModeNote = A2Kit.Label("ModeNote", main, "", 24, A2Kit.StarOn, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(_a2ModeNote.rectTransform, 0f, -StorePick.TabHeight * 0.5f, A2CaptionWidth, StorePick.TabHeight * 0.5f, new Vector2(1f, 1f));
            UIBuilder.BestFit(_a2ModeNote, StorePick.MinTextSize, 24);

            _a2Content = UIBuilder.Node("Content", main);
            _a2Content.anchorMin = Vector2.zero;
            _a2Content.anchorMax = Vector2.one;
            _a2Content.offsetMin = Vector2.zero;
            _a2Content.offsetMax = new Vector2(0f, -(StorePick.TabHeight + A2TabGap));

            _a2Packs = UIBuilder.Node("Packs", _a2Content);
            UIBuilder.FillParent(_a2Packs, 0f);

            // The old body, kept for PASS, SHOPS, SKINS and the pickers: top centre pivot, the old content width.
            _bodyTop = UITheme.TopBarHeight + StorePick.TabHeight + A2TabGap + (BodyBottomMargin - A2BottomMargin);
            _body = UIBuilder.Node("Body", _a2Content);
            _body.anchorMin = new Vector2(0.5f, 0f);
            _body.anchorMax = new Vector2(0.5f, 1f);
            _body.pivot = new Vector2(0.5f, 1f);
            _body.sizeDelta = new Vector2(ContentWidth, 0f);
            _body.anchoredPosition = Vector2.zero;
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

            Text title = A2Kit.Chunky("Title", header, "STORE", 56, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            UIBuilder.Box(title.rectTransform, HubStyle.TouchMin + 18f, 0f, 420f, A2HeaderHeight, new Vector2(0f, 0.5f));
        }

        private void BuildA2Tab(RectTransform row, int tab)
        {
            RectTransform node = UIBuilder.Node("Tab_" + StorePick.TabLabel(tab), row);
            UIBuilder.Box(node, tab * (StorePick.TabWidth + A2TabGap), 0f, StorePick.TabWidth, StorePick.TabHeight, new Vector2(0f, 1f));
            Image face = UIBuilder.Panel("Face", node, A2Kit.Card, 16);
            face.raycastTarget = true;
            UIBuilder.FillParent(face.rectTransform, 0f);
            UIBuilder.Frame("Edge", face.rectTransform, A2Kit.Ink, 16, 3);
            Text label = A2Kit.Label("Text", node, StorePick.TabLabel(tab), 32, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(label.rectTransform, 4f);
            Button button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            UIButton handle = new UIButton();
            handle.Root = node;
            handle.Button = button;
            Tab which = (Tab)tab;
            handle.OnClick(delegate { SetTab(which); });
            _a2TabRoot[tab] = node;
            _a2TabFace[tab] = face;
            _a2TabText[tab] = label;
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

        // ------------------------------------------------------------------ refresh

        /// <summary>The room the content has now: the canvas height less the top bar, the tab row and the bottom margin.</summary>
        private float A2ContentHeight
        {
            get
            {
                float canvas = Root.rect.height > 200f ? Root.rect.height : UITheme.ReferenceResolution.y;
                return canvas - UITheme.TopBarHeight - A2BottomMargin - StorePick.TabHeight - A2TabGap;
            }
        }

        private void RebuildA2()
        {
            long now = TimeUtil.NowUnix();
            A2Clear(_body);
            A2Clear(_a2Packs);

            StoreView view = StoreOffers.View(App.Session, now);
            _a2ModeNote.text = StorePick.ModeNote(Mode);

            // R24: the SKINS tab exists only while some skin is on sale in this build (zero skins is a working Store).
            bool anySkin = false;
            for (int i = 0; i < view.Offers.Count; i++) if (view.Offers[i].Kind == StoreOfferKind.Skin) anySkin = true;
            _a2TabRoot[(int)Tab.Skins].gameObject.SetActive(anySkin);
            if (_tab == Tab.Skins && !anySkin) _tab = Tab.Packs;
            for (int i = 0; i < StorePick.TabCount; i++)
            {
                bool lit = (int)_tab == i;
                _a2TabFace[i].color = lit ? A2Kit.Teal : A2Kit.Card;
                _a2TabText[i].color = lit ? A2Kit.TextOnDark : A2Kit.Ink;
            }

            if (!view.Active)
            {
                _headerSubtitle.text = "CLOSED";
                _a2Packs.gameObject.SetActive(false);
                _body.gameObject.SetActive(true);
                Text closed = A2Kit.Label("Closed", _body, "The Store is not open.", 28, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.FillParent(closed.rectTransform, 0f);
                return;
            }

            if (!_picking) _pickingRelic = false;
            bool packs = !_picking && _tab == Tab.Packs;
            _a2Packs.gameObject.SetActive(packs);
            _body.gameObject.SetActive(!packs);

            if (_picking)
            {
                _headerSubtitle.text = _pickingRelic ? "CHOOSE A RELIC" : "CHOOSE A HERO";
                if (_pickingRelic) BuildRelicPicker(); else BuildPicker();
                A2Polish(_body);
                A2FixPicker();
                return;
            }

            _headerSubtitle.text = StorePick.Caption((int)_tab);
            switch (_tab)
            {
                case Tab.Pass: BuildPass(view, now); A2Polish(_body); A2FixPass(); break;
                case Tab.Packs: BuildA2Packs(view, now); break;
                case Tab.Skins: BuildSkins(view, now); A2Polish(_body); A2FixSkins(); break;
                default: BuildShops(); A2Polish(_body); break;
            }
        }

        private static void A2Clear(RectTransform node)
        {
            // Detached first: a destroyed child stays under its parent until the frame ends, and the fitting passes below look nodes up by name.
            for (int i = node.childCount - 1; i >= 0; i--)
            {
                Transform child = node.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        /// <summary>
        /// The old builders size their small text and their small buttons for the old look. Inside the A2 frame every
        /// text is at least 22 and every fixed size control at least 48 on both sides. Nothing else about them moves.
        /// </summary>
        private static void A2Polish(RectTransform root)
        {
            Text[] texts = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                Text t = texts[i];
                if (t.fontSize < StorePick.MinTextSize) t.fontSize = StorePick.MinTextSize;
                if (t.resizeTextForBestFit)
                {
                    if (t.resizeTextMinSize < StorePick.MinTextSize) t.resizeTextMinSize = StorePick.MinTextSize;
                    if (t.resizeTextMaxSize < t.resizeTextMinSize) t.resizeTextMaxSize = t.resizeTextMinSize;
                }
            }
            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                RectTransform r = buttons[i].transform as RectTransform;
                if (r == null || r.anchorMin != r.anchorMax) continue;
                Vector2 size = r.sizeDelta;
                if (size.x < StorePick.TouchMin) size.x = StorePick.TouchMin;
                if (size.y < StorePick.TouchMin) size.y = StorePick.TouchMin;
                r.sizeDelta = size;
            }
        }

        // ------------------------------------------------------------------ the old tabs, fitted to the floors

        private static void A2Wrap(Text t)
        {
            if (t == null) return;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static bool A2IsTile(string name, string prefix)
        {
            return name.StartsWith(prefix) && name.Length > prefix.Length && char.IsDigit(name[prefix.Length]);
        }

        private static Text A2TextOf(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            return t != null ? t.GetComponent<Text>() : null;
        }

        /// <summary>
        /// The Pass page at the 22 point floor. The old tiles were drawn for 14 point detail lines, so with the text
        /// raised the free tiles get more height (the paid ones a little), the detail lines wrap, the summary's three
        /// lines are spaced for their new size and the page label sits between wider spaced arrows. No tier, reward or
        /// state changes; the same controls call the same claims.
        /// </summary>
        private void A2FixPass()
        {
            Transform summary = _body.Find("Summary");
            if (summary != null)
            {
                Text title = A2TextOf(summary, "Title");
                Text sub = A2TextOf(summary, "Sub");
                Text track = A2TextOf(summary, "Track");
                if (title != null) UIBuilder.Box(title.rectTransform, 28f, -8f, 900f, 36f, new Vector2(0f, 1f));
                if (sub != null) UIBuilder.Box(sub.rectTransform, 28f, -44f, 1000f, 30f, new Vector2(0f, 1f));
                if (track != null) UIBuilder.Box(track.rectTransform, 28f, -76f, 1100f, 30f, new Vector2(0f, 1f));
            }

            List<RectTransform> frees = new List<RectTransform>();
            List<RectTransform> paids = new List<RectTransform>();
            for (int i = 0; i < _body.childCount; i++)
            {
                RectTransform child = _body.GetChild(i) as RectTransform;
                if (child == null) continue;
                if (A2IsTile(child.name, "Free")) frees.Add(child);
                else if (A2IsTile(child.name, "Paid")) paids.Add(child);
            }
            if (frees.Count == 0 || paids.Count == 0) return;

            float freeTop = -frees[0].anchoredPosition.y;
            float freeH = frees[0].sizeDelta.y;
            float paidTop = -paids[0].anchoredPosition.y;
            float paidH = paids[0].sizeDelta.y;
            float newPaidH = Mathf.Max(paidH, 196f);
            float newFreeH = Mathf.Max(freeH, 236f);
            float room = A2ContentHeight - (freeTop + 10f + 14f + 52f);
            if (room < newFreeH + newPaidH) newFreeH = Mathf.Max(212f, room - newPaidH);
            float newPaidTop = freeTop + newFreeH + 10f;

            for (int i = 0; i < frees.Count; i++)
            {
                frees[i].sizeDelta = new Vector2(frees[i].sizeDelta.x, newFreeH);
                A2FixTile(frees[i], newFreeH, true);
            }
            for (int i = 0; i < paids.Count; i++)
            {
                paids[i].sizeDelta = new Vector2(paids[i].sizeDelta.x, newPaidH);
                paids[i].anchoredPosition = new Vector2(paids[i].anchoredPosition.x, -newPaidTop);
                A2FixTile(paids[i], newPaidH, false);
            }

            RectTransform freeLabel = _body.Find("FreeLabel") as RectTransform;
            RectTransform paidLabel = _body.Find("PaidLabel") as RectTransform;
            if (freeLabel != null) freeLabel.anchoredPosition += new Vector2(0f, -(newFreeH - freeH) * 0.5f);
            if (paidLabel != null) paidLabel.anchoredPosition += new Vector2(0f, -(newPaidTop - paidTop) - (newPaidH - paidH) * 0.5f);

            float navY = newPaidTop + newPaidH + 14f;
            RectTransform prev = _body.Find("Prev") as RectTransform;
            RectTransform next = _body.Find("Next") as RectTransform;
            RectTransform page = _body.Find("Page") as RectTransform;
            if (prev != null) prev.anchoredPosition = new Vector2(-290f, -navY);
            if (next != null) next.anchoredPosition = new Vector2(290f, -navY);
            if (page != null)
            {
                UIBuilder.Box(page, 0f, -navY, 380f, 52f, new Vector2(0.5f, 1f));
                Text pageText = page.GetComponent<Text>();
                A2Wrap(pageText);
                if (pageText != null) pageText.color = A2Kit.TextOnDark;   // it sits on the scenery, not on a panel
            }
        }

        private static void A2FixTile(RectTransform tile, float height, bool free)
        {
            // a smaller mark so two wrapped lines of 22 point text and a two line detail fit above the button
            const float markSize = 44f;
            const float lineTop = 56f;
            RectTransform mark = tile.Find("Mark") as RectTransform;
            RectTransform plate = tile.Find("Plate") as RectTransform;
            if (mark != null) UIBuilder.Box(mark, 0f, -8f, markSize, markSize, new Vector2(0.5f, 1f));
            if (plate != null) UIBuilder.Box(plate, 0f, -6f, markSize + 4f, markSize + 4f, new Vector2(0.5f, 1f));
            Text line = A2TextOf(tile, "Line");
            Text detail = A2TextOf(tile, "Detail");
            if (line != null)
            {
                A2Wrap(line);
                UIBuilder.Box(line.rectTransform, 0f, -lineTop, TileWidth - 12f, 60f, new Vector2(0.5f, 1f));
            }
            if (detail != null)
            {
                A2Wrap(detail);
                if (free) UIBuilder.Box(detail.rectTransform, 0f, -(lineTop + 62f), TileWidth - 8f, 62f, new Vector2(0.5f, 1f));
                else UIBuilder.Box(detail.rectTransform, 0f, -(height - 80f), TileWidth - 8f, 30f, new Vector2(0.5f, 1f));
            }
        }

        /// <summary>The skin cards' state chips at the floor: the long YOURS line wraps into a taller chip.</summary>
        private void A2FixSkins()
        {
            RectTransform[] all = _body.GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                RectTransform r = all[i];
                if (r.name == "Note" && r.parent != null && r.parent.parent != null && r.parent.parent.name.StartsWith("Skin_"))
                {
                    // two lines of 22 point text measure just over the old 60 high box at some sizes, and a text that does not fit loses its last line
                    r.sizeDelta = new Vector2(r.sizeDelta.x, 68f);
                    A2Wrap(r.GetComponent<Text>());
                    continue;
                }
                if (r.name != "Owned" && r.name != "State") continue;
                bool inSkin = false;
                for (Transform up = r.parent; up != null && up != _body; up = up.parent) if (up.name.StartsWith("Skin_")) inSkin = true;
                if (!inSkin) continue;
                r.sizeDelta = new Vector2(r.sizeDelta.x, 64f);
                A2Wrap(r.GetComponentInChildren<Text>(true));
            }
        }

        /// <summary>
        /// The hero and relic pickers at the floor: a dark panel behind them so the gold and white lettering keeps its
        /// contrast, the cards no taller than their contents, the role line wrapped, and the buttons right under the
        /// cards. The picker's own pick, page and confirm logic is untouched.
        /// </summary>
        private void A2FixPicker()
        {
            Transform grid = _body.Find("Grid");
            float bottom = 120f;
            if (grid != null)
            {
                const float cardH = 252f;
                int rows = 0;
                for (int i = 0; i < grid.childCount; i++)
                {
                    Transform row = grid.GetChild(i);
                    if (!row.name.StartsWith("Row")) continue;
                    rows++;
                    RectTransform rowRect = row as RectTransform;
                    rowRect.sizeDelta = new Vector2(rowRect.sizeDelta.x, cardH);
                    LayoutElement rowLe = row.GetComponent<LayoutElement>();
                    if (rowLe == null) rowLe = row.gameObject.AddComponent<LayoutElement>();
                    rowLe.preferredHeight = cardH;
                    rowLe.minHeight = cardH;
                    for (int c = 0; c < row.childCount; c++)
                    {
                        Transform card = row.GetChild(c);
                        if (!card.name.StartsWith("Pick_")) continue;
                        RectTransform cardRect = card as RectTransform;
                        cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x, cardH);
                        LayoutElement le = card.GetComponent<LayoutElement>();
                        if (le == null) le = card.gameObject.AddComponent<LayoutElement>();
                        le.preferredHeight = cardH;
                        le.minHeight = cardH;
                        Text[] texts = card.GetComponentsInChildren<Text>(true);
                        for (int t = 0; t < texts.Length; t++)
                        {
                            if (texts[t].name == "Name") UIBuilder.Box(texts[t].rectTransform, 0f, -112f, 138f, 30f, new Vector2(0.5f, 1f));
                            if (texts[t].name == "Role")
                            {
                                A2Wrap(texts[t]);
                                UIBuilder.Box(texts[t].rectTransform, 0f, -142f, 142f, 56f, new Vector2(0.5f, 1f));
                            }
                        }
                    }
                }
                RectTransform gridRect = grid as RectTransform;
                gridRect.sizeDelta = new Vector2(gridRect.sizeDelta.x, rows * cardH + Mathf.Max(0, rows - 1) * 12f);
                bottom = 92f + gridRect.sizeDelta.y + 20f;
                string[] names = { "Back", "PrevPick", "NextPick", "Confirm" };
                for (int n = 0; n < names.Length; n++)
                {
                    RectTransform b = _body.Find(names[n]) as RectTransform;
                    if (b != null) b.anchoredPosition = new Vector2(b.anchoredPosition.x, -bottom);
                }
                bottom += 56f + 20f;
            }
            RectTransform scrim = UIBuilder.Node("Scrim", _body);
            Image fill = UIBuilder.Img("Fill", scrim, TextureLab.White, new Color(0.05f, 0.03f, 0.02f, 0.72f));
            fill.raycastTarget = false;
            UIBuilder.FillParent(fill.rectTransform, 0f);
            UIBuilder.Box(scrim, 0f, 0f, ContentWidth, bottom, new Vector2(0.5f, 1f));
            scrim.SetAsFirstSibling();
        }

        /// <summary>CAPTURE ONLY: the CHOOSE step of a pack, opened the way a tap on CHOOSE A HERO opens it, with a hero already picked in it.</summary>
        public void ChooseForCapture(string offerId, string heroId)
        {
            _tab = Tab.Packs;
            _selected = offerId;
            StoreView view = StoreOffers.View(App.Session, TimeUtil.NowUnix());
            StoreOfferView offer = Find(view, offerId);
            if (offer != null) OpenChoiceA2(offer);
            _chosen = heroId;
            Rebuild();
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
            return role == StorePick.RolePrimary ? A2ButtonKind.Primary : A2ButtonKind.Secondary;
        }

        /// <summary>The check mark and a word, for a bought pack or a claim already taken.</summary>
        private static RectTransform DoneMarkA2(string name, Transform parent, string word, int size)
        {
            RectTransform mark = UIBuilder.Node(name, parent);
            Image check = A2Icons.Img("Check", mark, IconsPick.Check, TextureLab.Check(48), A2Kit.GoodStroke);
            check.raycastTarget = false;
            float checkSize = A2Icons.Size(IconsPick.Check, 30f, 32f);
            UIBuilder.Box(check.rectTransform, 0f, 0f, checkSize, checkSize, new Vector2(0f, 0.5f));
            Text text = A2Kit.Label("Word", mark, word, size, A2Kit.GoodStroke, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.FillParent(text.rectTransform, 38f, 0f, 0f, 0f);
            UIBuilder.BestFit(text, StorePick.MinTextSize, size);
            return mark;
        }

        // ------------------------------------------------------------------ the packs tab

        private void BuildA2Packs(StoreView view, long now)
        {
            // Skins have their own tab; every other offer is a pack. More offers than the list holds go on pages.
            List<StoreOfferView> shown = new List<StoreOfferView>();
            for (int i = 0; i < view.Offers.Count; i++) if (view.Offers[i].Kind != StoreOfferKind.Skin) shown.Add(view.Offers[i]);
            if (shown.Count == 0) return;
            int selectedIndex = -1;
            for (int i = 0; i < shown.Count; i++) if (shown[i].Id == _selected) selectedIndex = i;
            if (selectedIndex < 0) { _selected = shown[0].Id; selectedIndex = 0; }

            float room = A2ContentHeight - 2f * A2PanelPad;
            bool canRestore = _service != null && _service.Flow != null && _service.Flow.CanBuy;
            List<string[]> waiting = new List<string[]>();
            List<bool> waitingRestore = new List<bool>();
            if (_service != null && _service.Flow != null)
            {
                for (int i = 0; i < _service.Flow.PurchaseWaiting.Count; i++) { waiting.Add(_service.Flow.PurchaseWaiting[i]); waitingRestore.Add(false); }
                for (int i = 0; i < _service.Flow.RestoreWaiting.Count; i++) { waiting.Add(_service.Flow.RestoreWaiting[i]); waitingRestore.Add(true); }
            }
            int waitingShown = Mathf.Min(2, waiting.Count);

            // What sits under the rows, from the bottom: the restore link, the pager, the paid purchases waiting for a pick.
            float restoreRoom = canRestore ? StorePick.LinkHeight + 8f : 0f;
            float pagerRoom = StorePick.LinkHeight + 8f;
            float waitingRoom = waitingShown * (StorePick.LinkHeight + 8f);
            int rowsPerPage = StorePick.RowsPerPage(room, restoreRoom + pagerRoom + waitingRoom, StorePick.RowHeight, A2RowGap);
            int pages = Mathf.Max(1, (shown.Count + rowsPerPage - 1) / rowsPerPage);
            if (_listPage * rowsPerPage > selectedIndex || (_listPage + 1) * rowsPerPage <= selectedIndex) _listPage = StorePick.PageOf(selectedIndex, rowsPerPage);
            _listPage = Mathf.Clamp(_listPage, 0, pages - 1);

            RectTransform listHost = UIBuilder.Node("ListHost", _a2Packs);
            listHost.anchorMin = new Vector2(0f, 0f);
            listHost.anchorMax = new Vector2(0f, 1f);
            listHost.pivot = new Vector2(0f, 0.5f);
            listHost.sizeDelta = new Vector2(StorePick.ListWidth, 0f);
            listHost.anchoredPosition = Vector2.zero;
            RectTransform list = CardA2(listHost, "List");

            int first = _listPage * rowsPerPage;
            for (int i = first; i < first + rowsPerPage && i < shown.Count; i++) BuildA2Row(list, shown[i], i - first);

            float y = 0f;
            if (canRestore)
            {
                UIButton restore = A2Kit.Button("Restore", list, StorePick.RestoreLabel, 26, A2ButtonKind.Quiet);
                UIBuilder.Box(restore.Root, 0f, y, StorePick.LinkWidth, StorePick.LinkHeight, new Vector2(0f, 0f));
                restore.OnClick(delegate { App.Audio.Tap(); _service.Flow.Restore(delegate (string offerId) { return ""; }); App.Notify("Asking the store for earlier purchases."); Rebuild(); });
                y += restoreRoom;
            }
            if (pages > 1)
            {
                UIButton prev = A2Kit.Button("PrevList", list, "<", 34, A2ButtonKind.Quiet);
                UIBuilder.Box(prev.Root, 0f, y, StorePick.ArrowSize, StorePick.LinkHeight, new Vector2(0f, 0f));
                prev.Interactable = _listPage > 0;
                prev.OnClick(delegate { _listPage--; App.Audio.Tap(); _selected = shown[Mathf.Max(0, _listPage * rowsPerPage)].Id; Rebuild(); });
                Text pageLabel = A2Kit.Label("ListPage", list, StorePick.PageText(_listPage, pages), 26, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                StripBottom(pageLabel.rectTransform, StorePick.ArrowSize + 8f, StorePick.ArrowSize + 8f, y, StorePick.LinkHeight);
                UIButton next = A2Kit.Button("NextList", list, ">", 34, A2ButtonKind.Quiet);
                UIBuilder.Box(next.Root, 0f, y, StorePick.ArrowSize, StorePick.LinkHeight, new Vector2(1f, 0f));
                next.Interactable = _listPage < pages - 1;
                next.OnClick(delegate { _listPage++; App.Audio.Tap(); _selected = shown[Mathf.Min(shown.Count - 1, _listPage * rowsPerPage)].Id; Rebuild(); });
                y += pagerRoom;
            }
            // A paid purchase the store delivered with no pick waits in the flow, granted nothing: one control per waiting
            // entry asks for the hero and finishes it. The screen decides nothing; FinishPurchase and FinishRestore grant.
            for (int i = 0; i < waitingShown; i++)
            {
                string[] entry = waiting[i];
                bool isRestore = waitingRestore[i];
                StoreOffer offer = StoreRules.Shared.FindByProduct(entry[0]);
                StoreOfferDef def = offer == null ? null : App.Session.Content.Store.Offer(offer.Id);
                string name = def != null ? def.Name.ToUpperInvariant() : offer != null ? offer.Id.ToUpperInvariant() : "PURCHASE";
                UIButton pick = A2Kit.Button("Waiting" + i, list, (isRestore ? "RESTORED: " : "PAID: ") + name + ", CHOOSE YOUR HERO", 24, A2ButtonKind.Secondary);
                UIBuilder.Box(pick.Root, 0f, y, StorePick.ListWidth - 2f * A2PanelPad, StorePick.LinkHeight, new Vector2(0f, 0f));
                UIBuilder.BestFit(pick.Label, StorePick.MinTextSize, 24);
                pick.OnClick(delegate { OpenWaitingPicker(entry, isRestore); });
                y += StorePick.LinkHeight + 8f;
            }

            RectTransform rightHost = UIBuilder.Node("DetailHost", _a2Packs);
            rightHost.anchorMin = Vector2.zero;
            rightHost.anchorMax = Vector2.one;
            rightHost.offsetMin = new Vector2(StorePick.ListWidth + A2ColumnGap, 0f);
            rightHost.offsetMax = Vector2.zero;
            RectTransform pane = CardA2(rightHost, "Detail");
            BuildA2Detail(pane, Find(view, _selected), room);
        }

        private void BuildA2Row(RectTransform list, StoreOfferView o, int index)
        {
            bool selected = o.Id == _selected;
            string id = o.Id;
            RectTransform row = UIBuilder.Node("Offer_" + id, list);
            StripTop(row, 0f, 0f, index * (StorePick.RowHeight + A2RowGap), StorePick.RowHeight);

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
            handle.OnClick(delegate { App.Audio.Tap(); _selected = id; Rebuild(); });

            // The kit's card for this offer, small; the flat glyph when the kit has none.
            Sprite kitCard = UiKit.OfferCard(o.Id);
            string offerKey = IconsPick.OfferKey(o.Kind);
            Image icon = kitCard != null ? UIBuilder.Img("Icon", row, kitCard, Color.white)
                                         : A2Icons.Img("Icon", row, offerKey, OfferIcon(o.Kind), A2Kit.WithAlpha(A2Kit.InkSoft, 0.95f));
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            if (kitCard != null) UIBuilder.Box(icon.rectTransform, 12f, 0f, 50f, 66f, new Vector2(0f, 0.5f));
            else UIBuilder.Box(icon.rectTransform, 14f, 0f, 48f, 48f, new Vector2(0f, 0.5f));

            string stateText;
            Color tint;
            if (_service != null && _service.Flow != null && _service.Flow.IsPending(o.Id)) { stateText = "WAITING"; tint = A2Kit.InkSoft; }
            else if (o.Owned && o.Kind == StoreOfferKind.Ledger) { stateText = o.DaysLeft + (o.DaysLeft == 1 ? " DAY LEFT" : " DAYS LEFT"); tint = A2Kit.GoodStroke; }
            else if (o.Owned) { stateText = "BOUGHT"; tint = A2Kit.GoodStroke; }
            else if (!o.Available) { stateText = o.Reason == StoreRefusal.Locked && o.LockLine.Length > 0 ? o.LockLine : StateWord(o.Reason); tint = A2Kit.InkSoft; }
            else { stateText = o.PriceLabel; tint = A2Kit.Ink; }
            const float stateWidth = 190f;
            Text state = A2Kit.Label("State", row, stateText, 26, tint, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(state.rectTransform, -14f, 0f, stateWidth, StorePick.RowHeight - 10f, new Vector2(1f, 0.5f));
            UIBuilder.BestFit(state, StorePick.MinTextSize, 26);

            float textLeft = 76f;
            float textRight = stateWidth + 22f;
            Text name = A2Kit.Label("Name", row, o.Name.ToUpperInvariant(), 30, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            StripTop(name.rectTransform, textLeft, textRight, 6f, 38f);
            UIBuilder.BestFit(name, StorePick.MinTextSize, 30);
            Text limit = A2Kit.Label("Limit", row, o.LimitLabel, StorePick.MinTextSize, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            StripTop(limit.rectTransform, textLeft, textRight, 44f, 28f);
            UIBuilder.BestFit(limit, StorePick.MinTextSize, StorePick.MinTextSize);
        }

        // ------------------------------------------------------------------ the detail card

        private void BuildA2Detail(RectTransform pane, StoreOfferView o, float room)
        {
            if (o == null) return;
            bool canBuy = CanBuy;
            bool pending = _service != null && _service.Flow != null && _service.Flow.IsPending(o.Id);
            bool ownedForGood = o.Owned && (o.Kind == StoreOfferKind.Growth || o.Kind == StoreOfferKind.Pass || o.Kind == StoreOfferKind.Skin);
            bool ledgerRunning = o.Kind == StoreOfferKind.Ledger && o.Owned;
            bool buyShown = StorePick.BuyShown(canBuy, o.Available, ownedForGood) && !ledgerRunning;
            bool primaryGiven = false;
            StorePick.NextRole(buyShown, ref primaryGiven);

            // The art, top right. The kit's offer card when there is one, else the flat glyph.
            Sprite kitCard = UiKit.OfferCard(o.Id);
            float artWidth;
            if (kitCard != null)
            {
                float artHeight = o.Kind == StoreOfferKind.Growth ? 190f : Mathf.Min(420f, room * 0.5f);
                artWidth = artHeight * 0.75f;
                Image art = UIBuilder.Img("KitCard", pane, kitCard, Color.white);
                UIBuilder.Box(art.rectTransform, 0f, 0f, artWidth, artHeight, new Vector2(1f, 1f));
                art.preserveAspect = true;
                art.raycastTarget = false;
            }
            else
            {
                artWidth = 140f;
                Image glyph = A2Icons.Img("Icon", pane, IconsPick.OfferKey(o.Kind), OfferIcon(o.Kind), A2Kit.WithAlpha(A2Kit.InkSoft, 0.9f));
                UIBuilder.Box(glyph.rectTransform, 0f, 0f, artWidth, artWidth, new Vector2(1f, 1f));
                glyph.raycastTarget = false;
            }
            float right = artWidth + 28f;

            Text name = A2Kit.Label("Name", pane, o.Name.ToUpperInvariant(), 46, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            StripTop(name.rectTransform, 0f, right, 0f, 56f);
            UIBuilder.BestFit(name, 30, 46);

            Text price = A2Kit.Label("Price", pane, o.PriceLabel, 40, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.Display);
            UIBuilder.Box(price.rectTransform, 0f, -62f, 230f, 48f, new Vector2(0f, 1f));
            UIBuilder.BestFit(price, 30, 40);
            Text priceNote = A2Kit.Label("PriceNote", pane, StorePick.PriceCaption(o.LimitLabel), 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            StripTop(priceNote.rectTransform, 240f, right, 62f, 48f);
            UIBuilder.BestFit(priceNote, StorePick.MinTextSize, 24);

            Text blurb = A2Kit.Label("Blurb", pane, o.Blurb, 26, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.Body);
            StripTop(blurb.rectTransform, 0f, right, 118f, 70f);
            UIBuilder.BestFit(blurb, StorePick.MinTextSize, 26);

            Text contents = A2Kit.Label("ContentsLabel", pane, StorePick.ContentsLabel, 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.Display);
            StripTop(contents.rectTransform, 0f, right, 198f, 32f);

            bool receipt = _receiptOffer == o.Id && _receiptLine.Length > 0;
            float footer = A2FooterRoom + (receipt ? 64f : 0f);
            float yStart = 238f;
            float y = yStart;
            float rightMilestone = right;

            if (o.Kind == StoreOfferKind.Growth && o.Milestones.Count > 0)
            {
                for (int i = 0; i < o.Milestones.Count; i++)
                {
                    StoreMilestoneView m = o.Milestones[i];
                    Text line = A2Kit.Label("M" + i, pane, m.Line, 26, m.Reached ? A2Kit.Ink : A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                    StripTop(line.rectTransform, 0f, rightMilestone + 220f, y, 56f);
                    UIBuilder.BestFit(line, StorePick.MinTextSize, 26);
                    int index = m.Index;
                    if (m.Claimed)
                    {
                        RectTransform mark = DoneMarkA2("C" + i, pane, "CLAIMED", 24);
                        UIBuilder.Box(mark, -rightMilestone, -y - 6f, 210f, 44f, new Vector2(1f, 1f));
                    }
                    else if (m.CanClaim)
                    {
                        int role = StorePick.NextRole(true, ref primaryGiven);
                        UIButton claim = A2Kit.Button("Claim" + i, pane, "CLAIM", 28, KindOf(role));
                        UIBuilder.Box(claim.Root, -rightMilestone, -y, 200f, 56f, new Vector2(1f, 1f));
                        claim.OnClick(delegate { ClaimGrowth(index); });
                    }
                    else
                    {
                        Text chip = A2Kit.Label("C" + i, pane, m.Reached ? "BUY FIRST" : "NOT YET", 24, A2Kit.InkSoft, TextAnchor.MiddleRight, A2Kit.BodyBold);
                        UIBuilder.Box(chip.rectTransform, -rightMilestone, -y - 6f, 210f, 44f, new Vector2(1f, 1f));
                    }
                    y += 62f;
                }
                Text fixedNote = A2Kit.Label("FixedNote", pane, "Each reward is priced at its own stage, whenever you claim it.", 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                StripTop(fixedNote.rectTransform, 0f, right, y + 4f, 36f);
                UIBuilder.BestFit(fixedNote, StorePick.MinTextSize, 24);
                y += 44f;
            }
            else
            {
                float pitch = Mathf.Clamp((room - footer - yStart) / Mathf.Max(1, o.Lines.Count), A2LineMin, A2LineMax);
                int size = pitch >= 36f ? 28 : 24;
                for (int i = 0; i < o.Lines.Count; i++)
                {
                    Text line = A2Kit.Label("L" + i, pane, o.Lines[i], size, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                    StripTop(line.rectTransform, 0f, right, y, pitch);
                    UIBuilder.BestFit(line, StorePick.MinTextSize, size);
                    y += pitch;
                }
            }

            if (ledgerRunning)
            {
                Text left = A2Kit.Label("Left", pane, "RUNNING: " + o.DaysLeft + (o.DaysLeft == 1 ? " DAY" : " DAYS") + " LEFT", 30, A2Kit.GoodStroke, TextAnchor.MiddleLeft, A2Kit.Display);
                StripTop(left.rectTransform, 0f, right, y + 8f, 40f);
                UIBuilder.BestFit(left, StorePick.MinTextSize, 30);
            }

            // ---- the foot of the card, from the bottom: the buy row, the note or the pick above it, the delivery line
            if (receipt)
            {
                Text got = A2Kit.Label("Delivered", pane, "JUST DELIVERED: " + _receiptLine, 24, A2Kit.GoodStroke, TextAnchor.LowerLeft, A2Kit.BodyBold);
                StripBottom(got.rectTransform, 0f, 0f, A2FooterRoom - 10f, 60f);
                UIBuilder.BestFit(got, StorePick.MinTextSize, 24);
            }

            if (ledgerRunning)
            {
                int role = StorePick.NextRole(o.CanClaim, ref primaryGiven);
                if (role != StorePick.RoleNone)
                {
                    UIButton claim = A2Kit.Button("ClaimLedger", pane, "CLAIM TODAY", 36, KindOf(role));
                    UIBuilder.Box(claim.Root, 0f, 0f, StorePick.BuyWidth, StorePick.BuyHeight, new Vector2(1f, 0f));
                    claim.OnClick(delegate { ClaimLedger(); });
                }
                else
                {
                    RectTransform mark = DoneMarkA2("ClaimedToday", pane, "CLAIMED TODAY", 30);
                    UIBuilder.Box(mark, 0f, 0f, StorePick.BuyWidth, StorePick.BuyHeight, new Vector2(1f, 0f));
                }
            }

            if (ownedForGood)
            {
                string word = o.Kind == StoreOfferKind.Pass ? "PREMIUM ACTIVE THIS SEASON" : o.Kind == StoreOfferKind.Skin ? "YOURS" : "BOUGHT";
                RectTransform mark = DoneMarkA2("Bought", pane, word, 32);
                UIBuilder.Box(mark, 0f, 0f, 700f, StorePick.BuyHeight, new Vector2(0f, 0f));
                return;
            }

            string note = "";
            if (!o.Available && !ledgerRunning)
            {
                note = StoreOffers.ReasonText(o.Reason);
                if (o.Reason == StoreRefusal.Locked && o.LockLine.Length > 0) note += " " + o.LockLine + ".";
                if ((o.Reason == StoreRefusal.SoldOut || o.Reason == StoreRefusal.AccountCap) && o.ResetInSeconds > 0) note += " Back in " + Span(o.ResetInSeconds) + ".";
            }
            else if (ledgerRunning) note = "A card is running. Buy another when it ends.";
            else if (!canBuy) note = "Coming soon. Purchases open with the store; nothing is charged in this build.";

            if (!buyShown)
            {
                if (note.Length > 0)
                {
                    Text n = A2Kit.Label("Note", pane, note, 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                    StripBottom(n.rectTransform, 0f, StorePick.BuyWidth + 16f, 0f, StorePick.BuyHeight);
                    UIBuilder.BestFit(n, StorePick.MinTextSize, 24);
                }
                if (!canBuy && !ledgerRunning)
                {
                    Image well = A2Kit.Well("Soon", pane, 18);
                    UIBuilder.Box(well.rectTransform, 0f, 0f, StorePick.BuyWidth, StorePick.BuyHeight, new Vector2(1f, 0f));
                    Text soon = A2Kit.Label("Text", well.rectTransform, "COMING SOON  " + o.PriceLabel, 30, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.Display);
                    UIBuilder.FillParent(soon.rectTransform, 8f);
                    UIBuilder.BestFit(soon, StorePick.MinTextSize, 30);
                }
                return;
            }

            // BUY is the Primary. A pack that needs a pick has the CHOOSE step beside it, a Secondary.
            StoreOfferView captured = o;
            bool hasChoice = StorePick.ChoiceBelongsTo(_a2ChoiceOffer, o.Id) && _a2ChoiceId.Length > 0;
            UIButton buy = A2Kit.Button("Buy", pane, StorePick.BuyLabel(o.PriceLabel, pending), 36, A2ButtonKind.Primary);
            UIBuilder.Box(buy.Root, 0f, 0f, StorePick.BuyWidth, StorePick.BuyHeight, new Vector2(1f, 0f));
            UIBuilder.BestFit(buy.Label, 26, 36);
            buy.Interactable = !pending;
            buy.OnClick(delegate
            {
                bool chosen = StorePick.ChoiceBelongsTo(_a2ChoiceOffer, captured.Id) && _a2ChoiceId.Length > 0;
                if (StorePick.BuyOpensPicker(captured.NeedsChoice, chosen)) { OpenChoiceA2(captured); return; }
                string pick = chosen ? _a2ChoiceId : "";
                _a2ChoiceOffer = "";
                _a2ChoiceId = "";
                Buy(captured.Id, pick);
            });

            if (o.NeedsChoice)
            {
                bool relic = o.Kind == StoreOfferKind.RelicChoice;
                UIButton choose = A2Kit.Button("Choose", pane, StorePick.ChooseLabel(relic, hasChoice), 30, A2ButtonKind.Secondary);
                UIBuilder.Box(choose.Root, 0f, 6f, StorePick.ChooseWidth, StorePick.ChooseHeight, new Vector2(0f, 0f));
                UIBuilder.BestFit(choose.Label, StorePick.MinTextSize, 30);
                choose.Interactable = !pending;
                choose.OnClick(delegate { OpenChoiceA2(captured); });
                Text line = A2Kit.Label("Chosen", pane, StorePick.ChosenLine(relic, hasChoice ? A2ChoiceName(o, _a2ChoiceId) : ""), 24, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                StripBottom(line.rectTransform, 0f, 0f, StorePick.BuyHeight + 8f, 40f);
                UIBuilder.BestFit(line, StorePick.MinTextSize, 24);
            }
            else if (note.Length > 0)
            {
                Text n = A2Kit.Label("Note", pane, note, 24, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                StripBottom(n.rectTransform, 0f, StorePick.BuyWidth + 16f, 0f, StorePick.BuyHeight);
                UIBuilder.BestFit(n, StorePick.MinTextSize, 24);
            }
        }

        /// <summary>The name of the hero or relic picked on the CHOOSE step, from the offer's own list.</summary>
        private string A2ChoiceName(StoreOfferView o, string id)
        {
            if (o.Kind == StoreOfferKind.RelicChoice)
            {
                for (int i = 0; i < o.Choices.Count; i++) if (o.Choices[i].HeroId == id) return o.Choices[i].Name.ToUpperInvariant();
                return "";
            }
            HeroDef def = App.Session.Content.GetHero(id);
            return def != null ? def.Name.ToUpperInvariant() : "";
        }

        /// <summary>
        /// The CHOOSE step: the old picker, opened for this pack, whose confirm only records the pick for it and goes
        /// back to the card. Nothing is bought here; the price and the contents are on the card and in the picker's
        /// own note, and BUY stays the one control that buys.
        /// </summary>
        private void OpenChoiceA2(StoreOfferView o)
        {
            OpenOfferPicker(o);
            string offerId = o.Id;
            _pickConfirmLabel = "CHOOSE ";
            _pickConfirm = delegate (string id)
            {
                _a2ChoiceOffer = offerId;
                _a2ChoiceId = id ?? "";
                _picking = false;
                _pickingRelic = false;
                _chosen = null;
                Rebuild();
            };
            Rebuild();
        }
    }
}
