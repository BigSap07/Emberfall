using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 HEROES SCREEN (R57): the collection drawn to the A2 boards. A round back disc and the word HEROES
    /// on the left, the shared top bar slimmed to Gold and Shards on the right, one cream panel under them with
    /// a filter row and a tan well of tiles that takes the whole panel. Built only while HeroesA2Switch is on;
    /// the pre R57 screen is the other half of this partial class and is left untouched.
    ///
    /// A BROWSE SCREEN (R58B): one tap on a tile opens Hero Detail for that hero (an owned hero opens the normal
    /// screen, a hero not yet summoned opens the locked preview). There is no selected tile, no detail card and
    /// so no Primary button here; the real detail is the Hero Detail screen.
    ///
    /// NOTHING HERE DECIDES A RULE. Who the player owns, a hero's level and its power come from PlayerProfile and
    /// StatMath exactly as the old screen read them, and the order, the count and the words come from the pure
    /// HeroesPick helpers. The tile and the crop are the Formation ones (FormationScreen.BuildCrop, RoleGlyph).
    ///
    /// THE SAME NODE NAMES. The onboarding coach finds "Header/Back" and the first owned hero as "Card0"; the
    /// A2 build keeps both.
    /// </summary>
    public sealed partial class HeroesScreen
    {
        // ------------------------------------------------------------------ constants

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2BottomMargin = 32f;
        private const float A2PanelPad = 20f;
        private const float A2FilterRowHeight = 84f;
        private const float A2SortWidth = 270f;
        private const float A2SortHeight = 64f;
        private const float A2MinTile = 190f;
        /// <summary>R58: the tile stars are 22 (they were 16, about 1.4 times larger); the band is tall enough to keep them clear of the level label.</summary>
        private const float A2TileStar = 22f;
        private const float A2BandHeight = 64f;
        /// <summary>R58: the tint on a locked hero's face (tile and card), lifted from (0.45, 0.40, 0.38, 0.55) so the face still reads.</summary>
        private static readonly Color A2LockedFace = new Color(0.78f, 0.74f, 0.72f, 0.9f);
        private const float A2TileGap = 10f;
        private const float A2TileAspect = 148f / 118f;     // tile height over width, as in Formation

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        /// <summary>The aspect filter: -1 for ALL, otherwise the Aspect ordinal.</summary>
        private int _a2Filter = -1;

        /// <summary>One of the HeroesPick sort modes.</summary>
        private int _a2Sort = HeroesPick.SortPower;

        private RectTransform _a2FilterRow;
        private Text _a2Count;
        private UIButton _a2SortButton;
        private ScrollRect _a2Scroll;
        private RectTransform _a2Grid;
        private readonly Image[] _a2FilterFace = new Image[7];
        private readonly List<A2HeroTile> _a2Tiles = new List<A2HeroTile>();

        private sealed class A2HeroTile
        {
            public HeroInstance Hero;
            public HeroDef Def;
            public Button Button;
        }

        private sealed class A2Entry
        {
            public HeroInstance Hero;
            public HeroDef Def;
            public HeroSortKey Key;
        }

        /// <summary>Flags the capture tooling and the harness read: this screen drew the A2 half.</summary>
        public bool IsA2 { get { return _a2; } }

        /// <summary>The shared top bar stays, slimmed to Gold and Shards (HudTopBar.SetSlim), only while this half is on.</summary>
        public override bool SlimTopBar { get { return _a2; } }

        // ------------------------------------------------------------------ build

        private void BuildA2()
        {
            _a2 = true;
            _a2Tiles.Clear();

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
            BuildA2Top(inner);
            BuildA2Body(inner);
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

            Text title = A2Kit.Chunky("Title", header, "HEROES", 56, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            UIBuilder.Box(title.rectTransform, HubStyle.TouchMin + 18f, 0f, 560f, A2HeaderHeight, new Vector2(0f, 0.5f));
        }

        /// <summary>The one top row: the aspect filter on the left, the count and the sort on the right. No second row.</summary>
        private void BuildA2Top(RectTransform inner)
        {
            _a2FilterRow = UIBuilder.Node("Filters", inner);
            _a2FilterRow.anchorMin = new Vector2(0f, 1f);
            _a2FilterRow.anchorMax = new Vector2(1f, 1f);
            _a2FilterRow.pivot = new Vector2(0.5f, 1f);
            _a2FilterRow.offsetMin = new Vector2(0f, -A2FilterRowHeight);
            _a2FilterRow.offsetMax = new Vector2(0f, 0f);

            for (int i = 0; i < 7; i++) BuildA2FilterToggle(_a2FilterRow, i, i - 1);

            _a2SortButton = A2Kit.Button("Sort", _a2FilterRow, "SORT: POWER", 24, A2ButtonKind.Quiet);
            UIBuilder.Box(_a2SortButton.Root, 0f, 0f, A2SortWidth, A2SortHeight, new Vector2(1f, 0.5f));
            _a2SortButton.OnClick(OnSortA2);

            _a2Count = A2Kit.Label("Count", _a2FilterRow, "", 30, A2Kit.Ink, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(_a2Count.rectTransform, -(A2SortWidth + 20f), 0f, 220f, 44f, new Vector2(1f, 0.5f));
        }

        private void BuildA2FilterToggle(RectTransform row, int index, int aspect)
        {
            RectTransform node = UIBuilder.Node(index == 0 ? "FilterAll" : "Filter" + (Aspect)aspect, row);
            UIBuilder.Box(node, index * 84f, 0f, 80f, 80f, new Vector2(0f, 0.5f));

            Image disc = UIBuilder.Img("Disc", node, TextureLab.Circle(96), A2Kit.Card);
            UIBuilder.Box(disc.rectTransform, 0f, 0f, 68f, 68f, new Vector2(0.5f, 0.5f));
            disc.raycastTarget = true;
            Image edge = UIBuilder.Img("Edge", node, TextureLab.Ring(96, 4), A2Kit.Ink);
            UIBuilder.Box(edge.rectTransform, 0f, 0f, 68f, 68f, new Vector2(0.5f, 0.5f));
            _a2FilterFace[index] = disc;

            if (index == 0)
            {
                Text all = A2Kit.Label("All", node, "All", 26, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
                UIBuilder.FillParent(all.rectTransform, 0f);
            }
            else
            {
                RectTransform emblem = A2Kit.Emblem("Emblem", node, (Aspect)aspect, 42f);
                UIBuilder.Box(emblem, 0f, 0f, 42f, 42f, new Vector2(0.5f, 0.5f));
            }

            Button button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = disc;
            button.transition = Selectable.Transition.None;
            UIButton handle = new UIButton();
            handle.Root = node;
            handle.Button = button;
            int captured = aspect;
            handle.OnClick(delegate { OnFilterA2(captured); });
        }

        /// <summary>The tan well of tiles, the full width of the panel, under the top row.</summary>
        private void BuildA2Body(RectTransform inner)
        {
            RectTransform body = UIBuilder.Node("Body", inner);
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = Vector2.zero;
            body.offsetMax = new Vector2(0f, -(A2FilterRowHeight + 12f));

            RectTransform wellHost = UIBuilder.Node("WellHost", body);
            wellHost.anchorMin = Vector2.zero;
            wellHost.anchorMax = Vector2.one;
            wellHost.offsetMin = Vector2.zero;
            wellHost.offsetMax = Vector2.zero;
            Image well = A2Kit.Well("Well", wellHost, 22);
            UIBuilder.FillParent(well.rectTransform, 0f);

            _a2Grid = UIBuilder.ScrollGrid("Grid", wellHost, out _a2Scroll, new Vector2(A2MinTile, A2MinTile * A2TileAspect),
                                           new Vector2(A2TileGap, A2TileGap), HeroesPick.GridColumns,
                                           new RectOffset(10, 10, 12, 12));
            RectTransform scrollRect = _a2Scroll.GetComponent<RectTransform>();
            UIBuilder.FillParent(scrollRect, 10f);
            A2GridFit fit = _a2Grid.gameObject.AddComponent<A2GridFit>();
            fit.Bind(_a2Grid.GetComponent<GridLayoutGroup>(), _a2Scroll.viewport, A2MinTile, A2TileGap, A2TileAspect, 20f);
        }

        // ------------------------------------------------------------------ refresh

        private void OnShowA2()
        {
            RebuildA2Grid();
        }

        /// <summary>
        /// The roster: owned heroes first in the chosen sort, then the heroes not yet summoned, dimmed. The order
        /// never depends on the squad, so a tile does not move when a hero joins or leaves it. The filter hides the rest.
        /// </summary>
        private void RebuildA2Grid()
        {
            for (int i = _a2Grid.childCount - 1; i >= 0; i--) Destroy(_a2Grid.GetChild(i).gameObject);
            _a2Tiles.Clear();

            PlayerProfile profile = App.Session.Profile;
            List<A2Entry> owned = new List<A2Entry>();
            for (int i = 0; i < profile.Heroes.Count; i++)
            {
                HeroInstance h = profile.Heroes[i];
                if (h.Def == null || !SquadPick.PassesFilter(_a2Filter, (int)h.Def.Aspect)) continue;
                A2Entry e = new A2Entry();
                e.Hero = h;
                e.Def = h.Def;
                e.Key = new HeroSortKey { Id = h.Uid, Power = h.Power, Level = h.Level, Stars = h.Def.Stars, Aspect = (int)h.Def.Aspect };
                owned.Add(e);
            }
            int mode = _a2Sort;
            owned.Sort(delegate (A2Entry a, A2Entry b) { return HeroesPick.CompareOwned(mode, a.Key, b.Key); });

            List<A2Entry> locked = new List<A2Entry>();
            List<HeroDef> all = App.Session.Content.Heroes;
            for (int i = 0; i < all.Count; i++)
            {
                if (profile.Owns(all[i].Id)) continue;
                if (!SquadPick.PassesFilter(_a2Filter, (int)all[i].Aspect)) continue;
                A2Entry e = new A2Entry();
                e.Def = all[i];
                e.Key = new HeroSortKey { Id = all[i].Id, Stars = all[i].Stars, Aspect = (int)all[i].Aspect };
                locked.Add(e);
            }
            locked.Sort(delegate (A2Entry a, A2Entry b) { return HeroesPick.CompareLocked(mode, a.Key, b.Key); });

            int index = 0;
            for (int i = 0; i < owned.Count; i++) BuildA2Tile("Card" + index++, owned[i].Hero, owned[i].Def);
            for (int i = 0; i < locked.Count; i++) BuildA2Tile("Card" + index++, null, locked[i].Def);

            _a2Count.text = HeroesPick.CountText(owned.Count, owned.Count + locked.Count);
            _a2SortButton.Label.text = "SORT: " + HeroesPick.SortLabel(_a2Sort);
            _a2Scroll.verticalNormalizedPosition = 1f;

            RefreshA2Filters();
        }

        private void RefreshA2Filters()
        {
            for (int i = 0; i < _a2FilterFace.Length; i++)
                _a2FilterFace[i].color = (i - 1) == _a2Filter ? A2Kit.Teal : A2Kit.Card;
        }

        private void BuildA2Tile(string cellName, HeroInstance hero, HeroDef def)
        {
            bool locked = hero == null;
            A2HeroTile view = new A2HeroTile();
            view.Hero = hero;
            view.Def = def;

            RectTransform cell = UIBuilder.Node(cellName, _a2Grid);
            Image hit = UIBuilder.Panel("Hit", cell, new Color(0f, 0f, 0f, 0f), 0);
            UIBuilder.FillParent(hit.rectTransform, 0f);
            hit.raycastTarget = true;
            Button button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            view.Button = button;
            UIButton handle = new UIButton();
            handle.Root = cell;
            handle.Button = button;
            handle.OnClick(delegate { OnTileTappedA2(hero, def); });

            RectTransform body = UIBuilder.Node("Body", cell);
            UIBuilder.FillParent(body, 0f);

            Color fill = locked ? A2Kit.CreamWellInset : A2Kit.AspectFill(def.Aspect);
            Image tile = UIBuilder.Panel("Tile", body, fill, 12);
            tile.raycastTarget = false;
            UIBuilder.FillParent(tile.rectTransform, 0f);
            UIBuilder.Frame("Edge", tile.rectTransform, A2Kit.Ink, 12, 4);

            RectTransform window = UIBuilder.Node("Window", body);
            window.anchorMin = new Vector2(0f, 0f);
            window.anchorMax = new Vector2(1f, 1f);
            window.offsetMin = new Vector2(7f, 7f + A2BandHeight);
            window.offsetMax = new Vector2(-7f, -7f);
            Image windowFill = UIBuilder.Panel("Fill", window, A2Kit.WithAlpha(A2Kit.InkDeep, 0.25f), 8);
            windowFill.raycastTarget = false;
            UIBuilder.FillParent(windowFill.rectTransform, 0f);
            Mask clip = windowFill.gameObject.AddComponent<Mask>();
            clip.showMaskGraphic = true;
            FormationScreen.BuildCrop(windowFill.rectTransform, def, FormationScreen.A2TileCrop, FormationScreen.A2TileFocus, Color.white);
            if (!locked) SkinArt.Dress(windowFill.rectTransform, App.Session, hero);
            Transform badgeNode = windowFill.rectTransform.Find("Badge");
            Image badge = badgeNode != null ? badgeNode.GetComponent<Image>() : null;
            if (locked && badge != null) badge.color = A2LockedFace;

            // The role badge, top right: a glyph, not a name.
            RectTransform role = UIBuilder.Node("Role", body);
            UIBuilder.Box(role, -10f, -10f, 36f, 36f, new Vector2(1f, 1f));
            Image roleFill = UIBuilder.Panel("Fill", role, A2Kit.Ink, 9);
            roleFill.raycastTarget = false;
            UIBuilder.FillParent(roleFill.rectTransform, 0f);
            Image glyph = FormationScreen.RoleImage("Glyph", role, def.Role, A2Kit.TextOnDark);
            UIBuilder.FillParent(glyph.rectTransform, A2Icons.Size(IconsPick.RoleKey(def.Role), 6f, 2f));
            FormationScreen.DressRoleChip(roleFill, glyph, def.Role);

            // The one state mark: a check when in the squad, a padlock when not yet summoned, nothing otherwise.
            int markKind = HeroesPick.Mark(locked, !locked && App.Session.Profile.IsDeployed(hero.Uid));
            if (markKind != HeroesPick.MarkNone)
            {
                RectTransform mark = UIBuilder.Node("Mark", body);
                UIBuilder.Box(mark, -10f, 66f, 40f, 40f, new Vector2(1f, 0f));
                Image markDisc = UIBuilder.Img("Disc", mark, TextureLab.Circle(64), A2Kit.Ink);
                UIBuilder.FillParent(markDisc.rectTransform, 0f);
                string markKey = markKind == HeroesPick.MarkInSquad ? IconsPick.Check : IconsPick.Lock;
                Image markGlyph = A2Icons.Img("Glyph", mark, markKey,
                                              markKind == HeroesPick.MarkInSquad ? TextureLab.Check(48) : TextureLab.Padlock(48),
                                              A2Kit.TextOnDark);
                UIBuilder.FillParent(markGlyph.rectTransform, A2Icons.Size(markKey, 8f, 5f));
            }

            // The band: stars over the level (a hero not yet summoned has no level to show).
            RectTransform band = UIBuilder.Node("Band", body);
            band.anchorMin = new Vector2(0f, 0f);
            band.anchorMax = new Vector2(1f, 0f);
            band.pivot = new Vector2(0.5f, 0f);
            band.offsetMin = new Vector2(7f, 7f);
            band.offsetMax = new Vector2(-7f, 7f);
            band.sizeDelta = new Vector2(band.sizeDelta.x, A2BandHeight);
            Image bandFill = UIBuilder.Panel("Fill", band, A2Kit.Ink, 8);
            bandFill.raycastTarget = false;
            UIBuilder.FillParent(bandFill.rectTransform, 0f);
            RectTransform stars = A2Kit.Stars("Stars", band, def.Stars, A2TileStar, 2f);
            UIBuilder.Box(stars, 0f, -4f, A2TileStar * 5 + 8f, A2TileStar, new Vector2(0.5f, 1f));
            if (!locked)
            {
                Text level = A2Kit.Label("Level", band, "LV " + hero.Level, 22, A2Kit.TextOnDark, TextAnchor.LowerCenter, A2Kit.BodyBold);
                UIBuilder.Box(level.rectTransform, 0f, 4f, 104f, 26f, new Vector2(0.5f, 0f));
            }

            _a2Tiles.Add(view);
        }

        // ------------------------------------------------------------------ interactions

        /// <summary>One tap opens Hero Detail: the normal screen for an owned hero, the locked preview for one not yet summoned.</summary>
        private void OnTileTappedA2(HeroInstance hero, HeroDef def)
        {
            App.Audio.Tap();
            if (hero == null) Router.HeroDetail.SetLockedHero(def);
            else Router.HeroDetail.SetHero(hero);
            Router.Show(ScreenId.HeroDetail);
        }

        private void OnFilterA2(int aspect)
        {
            App.Audio.Tap();
            _a2Filter = aspect == _a2Filter ? -1 : aspect;
            RebuildA2Grid();
        }

        private void OnSortA2()
        {
            App.Audio.Tap();
            _a2Sort = HeroesPick.NextSort(_a2Sort);
            RebuildA2Grid();
        }

        // ------------------------------------------------------------------ capture hook

        /// <summary>
        /// For the capture tooling only: sets the aspect filter (-1 for ALL) and the sort, then redraws.
        /// <paramref name="select"/> is "locked" to scroll the first hero not yet summoned into view (nothing is
        /// selected, there is no selection on this screen); anything else leaves the roster at the top.
        /// Not called by anything at run time.
        /// </summary>
        public void ApplyCaptureState(int filterAspect, string select)
        {
            if (!_a2) return;
            _a2Filter = filterAspect;
            _a2Sort = HeroesPick.SortPower;
            RebuildA2Grid();
            if (select == "locked") ScrollToFirstLockedA2();
        }

        /// <summary>
        /// For the capture tooling only: presses the first tile of the wanted kind through its Button, the same
        /// click a finger makes, so the capture proves a tap reaches Hero Detail. False when there is no such tile.
        /// </summary>
        public bool TapFirstForCapture(bool locked)
        {
            for (int i = 0; i < _a2Tiles.Count; i++)
            {
                if ((_a2Tiles[i].Hero == null) != locked) continue;
                _a2Tiles[i].Button.onClick.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>For the capture tooling only: brings the first hero not yet summoned into the viewport, one row below the top.</summary>
        private void ScrollToFirstLockedA2()
        {
            Canvas.ForceUpdateCanvases();
            GridLayoutGroup grid = _a2Grid.GetComponent<GridLayoutGroup>();
            int at = -1;
            for (int i = 0; i < _a2Tiles.Count; i++)
                if (_a2Tiles[i].Hero == null) { at = i; break; }
            if (at < 0 || grid == null) return;
            int row = at / Mathf.Max(1, grid.constraintCount);
            float pitch = grid.cellSize.y + grid.spacing.y;
            float range = _a2Grid.rect.height - _a2Scroll.viewport.rect.height;
            if (range <= 1f) return;
            float top = Mathf.Max(0f, (row - 1) * pitch);
            _a2Scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(top / range);
        }

        /// <summary>For the capture tooling only: scrolls the roster of either half (1 is the top, 0 the bottom).</summary>
        public void ScrollForCapture(float normalized)
        {
            ScrollRect scroll = (_a2 ? _a2Grid : _grid).GetComponentInParent<ScrollRect>();
            if (scroll != null) scroll.verticalNormalizedPosition = normalized;
        }

        /// <summary>For the capture tooling only: the uid of the strongest owned hero shown, or empty.</summary>
        public string FirstOwnedUid()
        {
            for (int i = 0; i < _a2Tiles.Count; i++)
                if (_a2Tiles[i].Hero != null) return _a2Tiles[i].Hero.Uid;
            return "";
        }
    }

    /// <summary>
    /// Fits a tile grid to the width it has: as many columns as hold tiles at least MinTile wide, and the tile
    /// width that fills the row exactly, at a fixed height to width ratio. Runs in LateUpdate so it follows the
    /// viewport after layout, whatever the screen shape (six columns at 1920 wide, more on a wider screen).
    /// </summary>
    public sealed class A2GridFit : MonoBehaviour
    {
        private GridLayoutGroup _grid;
        private RectTransform _view;
        private float _minTile;
        private float _gap;
        private float _aspect;
        private float _sidePad;
        private float _lastWidth = -1f;

        public void Bind(GridLayoutGroup grid, RectTransform view, float minTile, float gap, float aspect, float sidePad)
        {
            _grid = grid;
            _view = view;
            _minTile = minTile;
            _gap = gap;
            _aspect = aspect;
            _sidePad = sidePad;
            Apply();
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            if (_grid == null || _view == null) return;
            float width = _view.rect.width - _sidePad;
            if (width < 1f || Mathf.Abs(width - _lastWidth) < 0.5f) return;
            _lastWidth = width;
            int columns = HeroesPick.ColumnsFor(width, _minTile, _gap);
            float cell = Mathf.Floor((width - (columns - 1) * _gap) / columns);
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = columns;
            _grid.cellSize = new Vector2(cell, Mathf.Round(cell * _aspect));
        }
    }
}
