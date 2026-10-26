using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Session;
using Emberfall.Core.Progression;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 BAG SCREEN (R64): the Bag drawn to the A2 language. A round back disc and the word BAG on the left, the shared
    /// top bar slimmed to Gold and Shards on the right, one cream panel under them with a lit category rail on the left,
    /// a tan well of item tiles in the middle and one detail card on the right. Built only while BagA2Switch is on; the
    /// pre R64 screen is the other half of this partial class and is left untouched.
    ///
    /// SELECT, THEN READ, THEN ACT (language doc, section 4). A tap on a tile lights it and the card shows the name, one
    /// line of what it is, the number rows, the tier as four diamonds with its word, the aspect when the item has one,
    /// and the one control: a Primary EQUIP for an item nobody wears, and for a worn one UNEQUIP and CHANGE HERO (both
    /// Secondary), so there is never more than one orange button and no orange at all when nothing is selected.
    ///
    /// NOTHING HERE DECIDES A RULE. What the player owns, what a piece rolls, what a relic does and who wears it come from
    /// PlayerProfile, ArmorInfo and RelicDef exactly as the old screen read them; the words and the control come from the
    /// pure BagPick helpers. Equipping is the old hero picker (shared with the old half) and the same GameSession calls.
    /// Selling and destroying are not on this screen today (Salvage and Combine live in the Forge), so none is shown.
    ///
    /// THE SAME NODE NAMES. The category tabs keep "Rail0" to "Rail7", the grid cells "Cell_R:id" and "Cell_A:uid", the
    /// card "Detail", the control "Equip" and the picker its own names; the back disc is "Header/Back" for the coach.
    /// </summary>
    public sealed partial class InventoryScreen
    {
        // ------------------------------------------------------------------ constants

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2BottomMargin = 32f;
        private const float A2PanelPad = 20f;
        private const float A2ColumnGap = 16f;
        private const float A2RailWidth = 112f;             // at least BagPick.RailMinWidth
        private const float A2RailTabHeight = 84f;
        private const float A2RailGap = 6f;
        private const float A2CountHeight = 44f;
        private const float A2MinTile = 140f;
        private const float A2TileGap = 10f;
        private const float A2DetailWidth = 560f;
        private const float A2DetailPad = 24f;
        private const float A2TileInDetail = 124f;
        private const float A2ButtonHeight = 76f;
        private const float A2StatPitch = 52f;

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        private RectTransform _a2Tabs;
        private Text _a2Count;
        private Text _a2Empty;
        private ScrollRect _a2Scroll;
        private RectTransform _a2Grid;
        private RectTransform _a2Card;
        private readonly Image[] _a2TabFace = new Image[8];
        private readonly Text[] _a2TabLabel = new Text[8];
        private readonly Image[] _a2TabIcon = new Image[8];

        /// <summary>The card's controls as last built, for the capture tooling and the harness (all null when nothing is selected).</summary>
        private UIButton _a2Primary;
        private UIButton _a2SecondaryA;
        private UIButton _a2SecondaryB;

        /// <summary>Flags the capture tooling and the harness read: this screen drew the A2 half.</summary>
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
            BuildA2Rail(inner);
            BuildA2Grid(inner);
            BuildA2Detail(inner);
            BuildHeroPicker();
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

            Text title = A2Kit.Chunky("Title", header, "BAG", 56, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            UIBuilder.Box(title.rectTransform, HubStyle.TouchMin + 18f, 0f, 560f, A2HeaderHeight, new Vector2(0f, 0.5f));
        }

        /// <summary>The category rail: eight lit-or-tan tabs, painted mark over a word, down the left edge of the panel.</summary>
        private void BuildA2Rail(RectTransform inner)
        {
            _a2Tabs = UIBuilder.Node("Rail", inner);
            _a2Tabs.anchorMin = new Vector2(0f, 1f);
            _a2Tabs.anchorMax = new Vector2(0f, 1f);
            _a2Tabs.pivot = new Vector2(0f, 1f);
            _a2Tabs.anchoredPosition = Vector2.zero;
            _a2Tabs.sizeDelta = new Vector2(A2RailWidth, 8f * A2RailTabHeight + 7f * A2RailGap);

            BuildA2Tab(0, IconsPick.Chest, TextureLab.Chest(64), "ALL");
            BuildA2Tab(1, "nav_relics", TextureLab.Sigil(13, 64), "RELIC");
            for (int i = 0; i < ArmorInfo.AllSlots.Length; i++)
            {
                ArmorSlot slot = ArmorInfo.AllSlots[i];
                BuildA2Tab(i + 2, SlotKey(slot), ItemCard.SlotIcon(slot), ItemCard.ShortSlotName(slot));
            }
        }

        /// <summary>The painted gear mark for a slot (Resources/Art/UIKit/items), as the role table already uses them.</summary>
        private static string SlotKey(ArmorSlot slot)
        {
            switch (slot)
            {
                case ArmorSlot.Weapon: return "items/weapon";
                case ArmorSlot.Helm: return "items/helm";
                case ArmorSlot.Plate: return "items/plate";
                case ArmorSlot.Boots: return "items/boots";
                default: return "items/accessory";
            }
        }

        private void BuildA2Tab(int index, string paintedKey, Sprite old, string word)
        {
            RectTransform node = UIBuilder.Node("Rail" + index, _a2Tabs);
            UIBuilder.Box(node, 0f, -(index * (A2RailTabHeight + A2RailGap)), A2RailWidth, A2RailTabHeight, new Vector2(0f, 1f));

            Image bevel = UIBuilder.Panel("Bevel", node, A2Kit.CreamWellInset, 16);
            bevel.raycastTarget = false;
            UIBuilder.FillParent(bevel.rectTransform, 0f);
            Image face = UIBuilder.Panel("Face", node, A2Kit.CreamWell, 16);
            UIBuilder.FillParent(face.rectTransform, 0f, 0f, 0f, 5f);
            face.raycastTarget = true;
            UIBuilder.Frame("Edge", face.rectTransform, A2Kit.Ink, 16, 3);
            _a2TabFace[index] = face;

            Image icon = A2Icons.Img("Glyph", node, paintedKey, old, A2Kit.Ink);
            UIBuilder.Box(icon.rectTransform, 0f, -8f, 40f, 40f, new Vector2(0.5f, 1f));
            _a2TabIcon[index] = icon;

            Text label = A2Kit.Label("Tip", node, word, 24, A2Kit.Ink, TextAnchor.LowerCenter, A2Kit.Display);
            UIBuilder.Box(label.rectTransform, 0f, 10f, A2RailWidth - 8f, 30f, new Vector2(0.5f, 0f));
            _a2TabLabel[index] = label;

            Button button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            int captured = index;
            button.onClick.AddListener(delegate { SetFilter(captured); });

            // Relics open at their own row of the unlock table, later than armor and this page.
            if (index == RelicFilter)
                FeatureLockView.Attach(node, "inventory.tab.RELIC", label, new Vector2(24f, 14f), FeatureLockView.TagSide.Right);
        }

        /// <summary>The tan well of tiles under one small count, between the rail and the card.</summary>
        private void BuildA2Grid(RectTransform inner)
        {
            RectTransform column = UIBuilder.Node("GridColumn", inner);
            column.anchorMin = Vector2.zero;
            column.anchorMax = Vector2.one;
            column.offsetMin = new Vector2(A2RailWidth + A2ColumnGap, 0f);
            column.offsetMax = new Vector2(-(A2DetailWidth + A2ColumnGap), 0f);

            _a2Count = A2Kit.Label("Count", column, "", 30, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            _a2Count.rectTransform.anchorMin = new Vector2(0f, 1f);
            _a2Count.rectTransform.anchorMax = new Vector2(1f, 1f);
            _a2Count.rectTransform.pivot = new Vector2(0f, 1f);
            _a2Count.rectTransform.offsetMin = new Vector2(8f, -A2CountHeight);
            _a2Count.rectTransform.offsetMax = new Vector2(0f, 0f);

            RectTransform wellHost = UIBuilder.Node("WellHost", column);
            wellHost.anchorMin = Vector2.zero;
            wellHost.anchorMax = Vector2.one;
            wellHost.offsetMin = Vector2.zero;
            wellHost.offsetMax = new Vector2(0f, -(A2CountHeight + 4f));
            Image well = A2Kit.Well("Well", wellHost, 22);
            UIBuilder.FillParent(well.rectTransform, 0f);

            _a2Grid = UIBuilder.ScrollGrid("Grid", wellHost, out _a2Scroll, new Vector2(A2MinTile, A2MinTile),
                                           new Vector2(A2TileGap, A2TileGap), 6, new RectOffset(10, 10, 12, 12));
            UIBuilder.FillParent(_a2Scroll.GetComponent<RectTransform>(), 10f);
            _a2Grid.GetComponent<GridLayoutGroup>().childAlignment = TextAnchor.UpperLeft;   // few items sit at the left, like many
            _grid = _a2Grid;   // the shared SelectionVisible reads it
            A2GridFit fit = _a2Grid.gameObject.AddComponent<A2GridFit>();
            fit.Bind(_a2Grid.GetComponent<GridLayoutGroup>(), _a2Scroll.viewport, A2MinTile, A2TileGap, 1f, 20f);

            _a2Empty = A2Kit.Label("EmptyHint", wellHost, "", 28, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.FillParent(_a2Empty.rectTransform, 24f);
            _a2Empty.gameObject.SetActive(false);
        }

        private void BuildA2Detail(RectTransform inner)
        {
            _a2Card = UIBuilder.Node("Detail", inner);
            _a2Card.anchorMin = new Vector2(1f, 0f);
            _a2Card.anchorMax = new Vector2(1f, 1f);
            _a2Card.pivot = new Vector2(1f, 0.5f);
            _a2Card.offsetMin = new Vector2(-A2DetailWidth, 0f);
            _a2Card.offsetMax = new Vector2(0f, 0f);
            _detail = _a2Card;

            Image bevel = UIBuilder.Panel("Bevel", _a2Card, A2Kit.CreamWellInset, 22);
            bevel.raycastTarget = false;
            UIBuilder.FillParent(bevel.rectTransform, 0f);
            Image card = UIBuilder.Panel("Face", _a2Card, A2Kit.Card, 22);
            card.raycastTarget = false;
            UIBuilder.FillParent(card.rectTransform, 0f, 0f, 0f, 4f);
            UIBuilder.Frame("Edge", card.rectTransform, A2Kit.Ink, 22, 3);
        }

        // ------------------------------------------------------------------ refresh

        private void OnShowA2()
        {
            ClosePicker();
            if (_filter == RelicFilter && !FeatureGates.Allows(App, "inventory.tab.RELIC")) _filter = 0;
            App.RefreshHud();
            RebuildA2();
            FeatureLockView.RefreshAll(App, Root);
        }

        private void RebuildA2()
        {
            for (int i = 0; i < _a2TabFace.Length; i++)
            {
                bool lit = i == _filter;
                _a2TabFace[i].color = lit ? A2Kit.Teal : A2Kit.CreamWell;
                _a2TabLabel[i].color = lit ? A2Kit.TextOnDark : A2Kit.Ink;
                Shadow shadow = _a2TabLabel[i].GetComponent<Shadow>();
                if (lit && shadow == null) UIBuilder.Shadowed(_a2TabLabel[i], A2Kit.WithAlpha(A2Kit.InkDeep, 0.7f), 2f);
                else if (shadow != null) shadow.enabled = lit;
            }

            RebuildA2Grid();
            RebuildA2Detail();
        }

        private void RebuildA2Grid()
        {
            for (int i = _a2Grid.childCount - 1; i >= 0; i--) Object.Destroy(_a2Grid.GetChild(i).gameObject);

            PlayerProfile profile = App.Session.Profile;
            int count = 0;

            if (ShowRelics)
            {
                List<OwnedRelic> relics = profile.OwnedRelics;
                for (int i = 0; i < relics.Count; i++)
                {
                    RelicDef def = profile.RelicAtOwnedTier(relics[i].RelicId, App.Session.Content);
                    if (def == null) continue;
                    string key = "R:" + relics[i].RelicId;
                    bool worn = profile.HeroHoldingRelic(relics[i].RelicId) != null;
                    RectTransform cell = MakeA2Cell(key);
                    RectTransform tile = ItemTile.ForRelic("Card", cell, A2MinTile, def, relics[i].Tier, App.Session.RelicMaxTier, worn);
                    UIBuilder.FillParent(tile, 0f);
                    FinishA2Cell(cell, key);
                    count++;
                }
            }

            List<ArmorPiece> armor = profile.OwnedArmor;
            for (int i = 0; i < armor.Count; i++)
            {
                if (!ShowsSlot(armor[i].Slot)) continue;
                string key = "A:" + armor[i].Uid;
                bool worn = profile.HeroWearingArmor(armor[i].Uid) != null;
                RectTransform cell = MakeA2Cell(key);
                RectTransform tile = ItemTile.ForArmor("Card", cell, A2MinTile, armor[i], worn);
                UIBuilder.FillParent(tile, 0f);
                FinishA2Cell(cell, key);
                count++;
            }

            _a2Count.text = BagPick.CountText(count);
            _a2Empty.gameObject.SetActive(count == 0);
            if (count == 0) _a2Empty.text = BagPick.EmptyHint(_filter == RelicFilter);

            // Nothing selected, or the selection fell out of the filter: land on the first cell so the card always has a subject.
            if (count > 0 && !SelectionVisible()) SelectFirstVisibleA2();
        }

        private void SelectFirstVisibleA2()
        {
            for (int i = 0; i < _a2Grid.childCount; i++)
            {
                string n = _a2Grid.GetChild(i).name;
                if (!n.StartsWith("Cell_")) continue;
                _selected = n.Substring(5);
                MarkSelectedA2();
                return;
            }
        }

        private RectTransform MakeA2Cell(string key)
        {
            RectTransform cell = UIBuilder.Node("Cell_" + key, _a2Grid);
            Image lit = UIBuilder.Frame("Selected", cell, A2Kit.Teal, 16, 7);
            UIBuilder.FillParent(lit.rectTransform, -5f);
            lit.gameObject.SetActive(key == _selected);
            return cell;
        }

        private void FinishA2Cell(RectTransform cell, string key)
        {
            Image target = cell.gameObject.AddComponent<Image>();
            target.color = new Color(1f, 1f, 1f, 0.003f);   // a Button needs a graphic to be hit
            target.rectTransform.SetAsFirstSibling();

            Button press = cell.gameObject.AddComponent<Button>();
            press.transition = Selectable.Transition.None;
            press.targetGraphic = target;

            string captured = key;
            press.onClick.AddListener(delegate { Select(captured); });

            // The frame draws over the tile.
            Transform lit = cell.Find("Selected");
            if (lit != null) lit.SetAsLastSibling();
        }

        private void MarkSelectedA2()
        {
            for (int i = 0; i < _a2Grid.childCount; i++)
            {
                Transform cell = _a2Grid.GetChild(i);
                Transform lit = cell.Find("Selected");
                if (lit != null) lit.gameObject.SetActive(cell.name == "Cell_" + _selected);
            }
        }

        // ------------------------------------------------------------------ the card

        private void RebuildA2Detail()
        {
            for (int i = _a2Card.childCount - 1; i >= 0; i--)
            {
                Transform child = _a2Card.GetChild(i);
                if (child.name == "Bevel" || child.name == "Face") continue;
                Object.Destroy(child.gameObject);
            }
            _a2Primary = null;
            _a2SecondaryA = null;
            _a2SecondaryB = null;

            if (string.IsNullOrEmpty(_selected))
            {
                Text none = A2Kit.Label("None", _a2Card, "Pick an item", 34, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.Display);
                UIBuilder.FillParent(none.rectTransform, 24f);
                return;
            }

            if (_selected.StartsWith("A:")) DetailForArmorA2(_selected.Substring(2));
            else DetailForRelicA2(_selected.Substring(2));
        }

        private void DetailForArmorA2(string uid)
        {
            PlayerProfile profile = App.Session.Profile;
            ArmorPiece piece = profile.FindArmor(uid);
            if (piece == null) { _selected = ""; RebuildA2Detail(); return; }

            Color tint = UITheme.ArmorTemperColor(piece.Temper);
            string word = BagPick.TierWord(ArmorInfo.TemperLabel(piece.Temper));
            RectTransform tile = ItemTile.ForArmor("Tile", _a2Card, A2TileInDetail, piece, false);
            float y = DetailHeadA2(tile, piece.Name, word, tint, (int)piece.Temper + 1, 4);

            y = DetailLineA2(y, BagPick.ArmorLine(word, ArmorInfo.SlotLabel(piece.Slot)), 40f);

            List<ArmorStatRoll> rolls = piece.AllRolls();
            int rows = BagPick.RowsShown(rolls.Count);
            for (int i = 0; i < rows; i++)
                y = StatRowA2(y, ArmorInfo.StatLabel(rolls[i].Stat), RollText(rolls[i]));
            if (rolls.Count > rows)
            {
                List<string> rest = new List<string>();
                for (int i = rows; i < rolls.Count; i++) rest.Add(ArmorInfo.StatLabel(rolls[i].Stat) + " " + RollText(rolls[i]));
                y = DetailLineA2(y + 4f, BagPick.MoreLine(rest), 36f);
            }

            y = AspectStripA2(y + 12f, piece.Aspect);

            HeroInstance wearer = profile.HeroWearingArmor(uid);
            WearerA2(wearer);
            ArmorPiece captured = piece;
            ControlsA2(wearer != null,
                       delegate { OpenArmorPicker(captured); },
                       delegate { OpenArmorPicker(captured); OnPickerUnassign(); });
        }

        private void DetailForRelicA2(string relicId)
        {
            PlayerProfile profile = App.Session.Profile;
            OwnedRelic owned = null;
            List<OwnedRelic> all = profile.OwnedRelics;
            for (int i = 0; i < all.Count; i++) if (all[i].RelicId == relicId) { owned = all[i]; break; }

            RelicDef def = profile.RelicAtOwnedTier(relicId, App.Session.Content);
            if (owned == null || def == null) { _selected = ""; RebuildA2Detail(); return; }

            Color tint = UITheme.RelicGradeColor(def.Grade);
            string word = BagPick.TierWord(UITheme.RelicGradeLabel(def.Grade));
            RectTransform tile = ItemTile.ForRelic("Tile", _a2Card, A2TileInDetail, def, owned.Tier, App.Session.RelicMaxTier, false);
            float y = DetailHeadA2(tile, def.Name, word, tint, owned.Tier, Mathf.Max(1, App.Session.RelicMaxTier));

            string line = BagPick.RelicLine(def.Rule);
            y = DetailLineA2(y, line, string.IsNullOrEmpty(def.Rule) ? 40f : 112f);

            int rows = BagPick.RowsShown(def.Stats.Count);
            for (int i = 0; i < rows; i++)
            {
                RelicStatBonus bonus = def.Stats[i];
                int pct = Mathf.RoundToInt(bonus.Value * 100f);
                y = StatRowA2(y, RelicDef.StatLabel(bonus.Stat), (pct >= 0 ? "+" : "") + pct + "%");
            }
            // A relic carries no aspect, so the strip is not drawn at all (the old card drew it dark).

            HeroInstance wearer = profile.HeroHoldingRelic(relicId);
            WearerA2(wearer);
            OwnedRelic captured = owned;
            ControlsA2(wearer != null,
                       delegate { OpenPicker(captured); },
                       delegate { OpenPicker(captured); OnPickerUnassign(); });
        }

        /// <summary>The head of the card: the tile, the name, and the tier as diamonds with its word. Returns the y of what follows.</summary>
        private float DetailHeadA2(RectTransform tile, string name, string word, Color tint, int lit, int total)
        {
            float top = A2DetailPad;
            RectTransform host = UIBuilder.Node("TileHost", _a2Card);
            UIBuilder.Box(host, A2DetailPad, -top, A2TileInDetail, A2TileInDetail, new Vector2(0f, 1f));
            tile.SetParent(host, false);
            UIBuilder.FillParent(tile, 0f);

            float textLeft = A2DetailPad + A2TileInDetail + 20f;
            float textWidth = A2DetailWidth - textLeft - A2DetailPad;

            Text nameLabel = A2Kit.Label("Name", _a2Card, name, 38, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.Display);
            nameLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            nameLabel.verticalOverflow = VerticalWrapMode.Truncate;
            nameLabel.resizeTextForBestFit = true;
            nameLabel.resizeTextMinSize = 26;
            nameLabel.resizeTextMaxSize = 38;
            UIBuilder.Box(nameLabel.rectTransform, textLeft, -top, textWidth, 88f, new Vector2(0f, 1f));

            // The tier: four diamonds (an ink rim, the tier colour inside when earned) with its word beside them.
            RectTransform row = UIBuilder.Node("Tier", _a2Card);
            UIBuilder.Box(row, textLeft, -(top + 96f), textWidth, 36f, new Vector2(0f, 1f));
            int shown = Mathf.Max(1, total);
            for (int i = 0; i < shown; i++)
            {
                Image rim = UIBuilder.Img("Rim" + i, row, TextureLab.Diamond(48), A2Kit.Ink);
                UIBuilder.Box(rim.rectTransform, 17f + i * 34f, 0f, 32f, 32f, new Vector2(0f, 0.5f));
                Image fill = UIBuilder.Img("Pip" + i, row, TextureLab.Diamond(48), i < lit ? tint : A2Kit.CreamWell);
                UIBuilder.Box(fill.rectTransform, 17f + i * 34f, 0f, 22f, 22f, new Vector2(0f, 0.5f));
            }
            Text tier = A2Kit.Label("TierWord", row, word, 28, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(tier.rectTransform, 17f + shown * 34f + 10f, 0f, textWidth - (shown * 34f + 20f), 36f, new Vector2(0f, 0.5f));

            return top + A2TileInDetail + 16f;
        }

        /// <summary>One wrapped body line (Nunito, no outline) at y. Returns the y below it.</summary>
        private float DetailLineA2(float y, string text, float height)
        {
            Text line = A2Kit.Label("Line", _a2Card, text, 26, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.Body);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.verticalOverflow = VerticalWrapMode.Truncate;
            line.lineSpacing = 1.05f;
            UIBuilder.Box(line.rectTransform, A2DetailPad, -y, A2DetailWidth - A2DetailPad * 2f, height, new Vector2(0f, 1f));
            return y + height + 8f;
        }

        /// <summary>A number row, as on Hero Detail: the name small on the left, the figure large on the right, a thin rule above.</summary>
        private float StatRowA2(float y, string label, string value)
        {
            RectTransform row = UIBuilder.Node("StatRow" + label, _a2Card);
            UIBuilder.Box(row, 0f, -y, A2DetailWidth - A2DetailPad * 2f, A2StatPitch, new Vector2(0.5f, 1f));

            Image rule = UIBuilder.Panel("Rule", row, A2Kit.WithAlpha(A2Kit.Ink, 0.18f), 0);
            rule.raycastTarget = false;
            rule.rectTransform.anchorMin = new Vector2(0f, 1f);
            rule.rectTransform.anchorMax = new Vector2(1f, 1f);
            rule.rectTransform.pivot = new Vector2(0.5f, 1f);
            rule.rectTransform.anchoredPosition = Vector2.zero;
            rule.rectTransform.sizeDelta = new Vector2(0f, 2f);

            Text name = A2Kit.Label("Name", row, label, 28, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(name.rectTransform, 0f, -2f, 300f, A2StatPitch - 4f, new Vector2(0f, 0.5f));
            Text figure = A2Kit.Label("Value", row, value, 46, A2Kit.Ink, TextAnchor.MiddleRight, A2Kit.Display);
            UIBuilder.Box(figure.rectTransform, 0f, -2f, 180f, A2StatPitch - 4f, new Vector2(1f, 0.5f));
            return y + A2StatPitch;
        }

        /// <summary>The six aspects, labelled, with the item's own lit and the rest dimmed. Armor only.</summary>
        private float AspectStripA2(float y, Aspect own)
        {
            Text caption = A2Kit.Label("AspectCaption", _a2Card, "Aspect: " + AspectChart.DisplayName(own), 26, A2Kit.InkSoft,
                                       TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(caption.rectTransform, A2DetailPad, -y, A2DetailWidth - A2DetailPad * 2f, 34f, new Vector2(0f, 1f));

            RectTransform strip = UIBuilder.Node("Aspects", _a2Card);
            UIBuilder.Box(strip, 0f, -(y + 40f), A2DetailWidth - A2DetailPad * 2f, 56f, new Vector2(0.5f, 1f));
            Image bg = A2Kit.Well("Bg", strip, 14);
            UIBuilder.FillParent(bg.rectTransform, 0f);
            for (int i = 0; i < 6; i++)
            {
                Aspect aspect = (Aspect)i;
                float cx = (i + 0.5f) / 6f;
                RectTransform cell = UIBuilder.Node("A" + i, strip);
                cell.anchorMin = new Vector2(cx, 0.5f);
                cell.anchorMax = new Vector2(cx, 0.5f);
                cell.pivot = new Vector2(0.5f, 0.5f);
                cell.sizeDelta = new Vector2(48f, 48f);
                cell.anchoredPosition = Vector2.zero;
                RectTransform emblem = A2Kit.Emblem("Emblem", cell, aspect, 48f);
                UIBuilder.FillParent(emblem, 0f);
                CanvasGroup group = cell.gameObject.AddComponent<CanvasGroup>();
                group.alpha = aspect == own ? 1f : 0.28f;
            }
            return y + 40f + 56f + 8f;
        }

        /// <summary>Who wears the item, one line just above the control.</summary>
        private void WearerA2(HeroInstance holder)
        {
            string name = holder == null ? "" : (holder.Def != null ? holder.Def.Name : holder.DefId);
            Text label = A2Kit.Label("Wearer", _a2Card, BagPick.WearerLine(name), 28,
                                     holder != null ? A2Kit.GoodStroke : A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.Box(label.rectTransform, 0f, A2DetailPad + A2ButtonHeight + 14f, A2DetailWidth - A2DetailPad * 2f, 38f,
                          new Vector2(0.5f, 0f));
        }

        /// <summary>
        /// The one control of the state: a Primary EQUIP when nobody wears the item, UNEQUIP and CHANGE HERO (both Secondary)
        /// when somebody does. Pressing any of them is the old flow: EQUIP and CHANGE HERO open the hero picker, UNEQUIP
        /// takes the item off its wearer exactly as the picker's own UNEQUIP row does.
        /// </summary>
        private void ControlsA2(bool worn, UnityEngine.Events.UnityAction onEquip, UnityEngine.Events.UnityAction onUnequip)
        {
            float width = A2DetailWidth - A2DetailPad * 2f;
            int state = BagPick.State(true, worn);
            if (BagPick.HasPrimary(state))
            {
                _a2Primary = A2Kit.Button("Equip", _a2Card, BagPick.EquipLabel, 36, A2ButtonKind.Primary);
                UIBuilder.Box(_a2Primary.Root, 0f, A2DetailPad, width, A2ButtonHeight, new Vector2(0.5f, 0f));
                _a2Primary.Button.onClick.AddListener(onEquip);
                return;
            }

            float half = (width - 16f) * 0.5f;
            _a2SecondaryA = A2Kit.Button("Unequip", _a2Card, BagPick.UnequipLabel, 32, A2ButtonKind.Secondary);
            UIBuilder.Box(_a2SecondaryA.Root, A2DetailPad, A2DetailPad, half, A2ButtonHeight, new Vector2(0f, 0f));
            _a2SecondaryA.Button.onClick.AddListener(onUnequip);

            _a2SecondaryB = A2Kit.Button("Equip", _a2Card, BagPick.ChangeLabel, 32, A2ButtonKind.Secondary);
            UIBuilder.Box(_a2SecondaryB.Root, -A2DetailPad, A2DetailPad, half, A2ButtonHeight, new Vector2(1f, 0f));
            _a2SecondaryB.Button.onClick.AddListener(onEquip);
        }

        // ------------------------------------------------------------------ capture hooks

        /// <summary>
        /// For the capture tooling only: shows a category and selects an item, without the tap sound. <paramref name="filter"/>
        /// is the rail index (0 all, 1 relics, 2 to 6 a slot); <paramref name="select"/> is "first" (the screen's own
        /// default), "relic" (the first relic), "worn" (the first item somebody wears) or "" (leave it). Not called by anything
        /// at run time. False when the wanted item does not exist.
        /// </summary>
        public bool ApplyCaptureState(int filter, string select)
        {
            _filter = Mathf.Clamp(filter, 0, 7);
            _selected = "";
            RebuildAll();
            if (_a2 && _a2Scroll != null) _a2Scroll.verticalNormalizedPosition = 1f;
            Transform grid = _a2 ? (Transform)_a2Grid : (Transform)_grid;
            if (grid == null) return false;
            if (string.IsNullOrEmpty(select) || select == "first") return grid.childCount > 0;

            PlayerProfile profile = App.Session.Profile;
            for (int i = 0; i < grid.childCount; i++)
            {
                string n = grid.GetChild(i).name;
                if (!n.StartsWith("Cell_")) continue;
                string key = n.Substring(5);
                bool isRelic = key.StartsWith("R:");
                bool worn = isRelic ? profile.HeroHoldingRelic(key.Substring(2)) != null : profile.HeroWearingArmor(key.Substring(2)) != null;
                bool wanted = select == "relic" ? isRelic : select == "worn" ? worn : select == "armor" ? !isRelic && !worn : false;
                if (!wanted) continue;
                _selected = key;
                if (_a2) { MarkSelectedA2(); RebuildA2Detail(); }
                else RebuildAll();
                return true;
            }
            return false;
        }

        /// <summary>For the capture tooling and the harness: the key of the selected item ("R:id" or "A:uid"), or empty.</summary>
        public string SelectedKeyForCapture { get { return _selected; } }

        /// <summary>For the capture tooling: how many cells the grid shows.</summary>
        public int CellCountForCapture
        {
            get
            {
                int n = 0;
                if (_a2Grid == null) return 0;
                for (int i = 0; i < _a2Grid.childCount; i++) if (_a2Grid.GetChild(i).name.StartsWith("Cell_")) n++;
                return n;
            }
        }

        /// <summary>For the capture tooling and the harness: the card's controls, null when absent.</summary>
        public UIButton PrimaryForCapture { get { return _a2Primary; } }
        public UIButton SecondaryAForCapture { get { return _a2SecondaryA; } }
        public UIButton SecondaryBForCapture { get { return _a2SecondaryB; } }

        /// <summary>For the capture tooling only: the hero picker's panel is open.</summary>
        public bool PickerOpenForCapture { get { return _pickerRoot != null && _pickerRoot.gameObject.activeSelf; } }
    }
}
