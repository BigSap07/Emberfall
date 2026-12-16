using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 TALENTS (R62): the hero as a large round portrait with the three talents as round nodes around it, and on the
    /// right the ONE selected talent: its name, what it changes, its figures with an icon each, the measured reading, and the
    /// one control that fits its state. A round back disc, the word TALENTS and a one line subtitle on top, the shared top bar
    /// slimmed to Gold and Shards. Built only while TalentsA2Switch is on; the pre R62 screen is the other half of this partial
    /// class (TalentsScreen.cs) and is left as it was.
    ///
    /// SELECT, THEN READ, THEN ACT (DESIGN-SCREEN-LANGUAGE section 4). Tapping a node only lights it and shows it on the right;
    /// nothing is picked until the control on the right is pressed. A talent that can be run has the one orange RUN THIS TALENT;
    /// the running talent has a teal RUNNING chip and no button at all; a locked talent has a Secondary ASCEND TO TIER n that
    /// opens the fusion page, as the old locked card did. A Quiet "Run no talent" link clears the pick.
    ///
    /// NOTHING HERE DECIDES A RULE. The pick is GameSession.SelectTalent and is saved at once, as before. The figures are
    /// TalentText, TalentMath and AbilityMath's; the reading is TalentTrial's, worded by the same ReadingLine the old card uses;
    /// the cost sentence is TalentAudit's; what unlocks a talent is HeroInstance's. The words and the order of the controls are
    /// the pure TalentsPick helpers. The old card's "?" text (audit note, the authored sentence, the two figure notes) and the
    /// page's rules are both behind the one "?" on the right, so no explanation was removed, only moved behind a tap.
    ///
    /// THE ICONS. A node wears the painted icon of the ability its talent changes (UiKit.Ability) and falls back to the first
    /// figure's glyph. Each figure wears a glyph from TalentsPick.IconFor. Where the painted kit has no piece (Energy has one)
    /// the glyph is composed here from the shapes TextureLab already draws, as a flagged placeholder for the art pass.
    /// </summary>
    public sealed partial class TalentsScreen
    {
        // ------------------------------------------------------------------ constants

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2BottomMargin = 32f;
        private const float A2PanelPad = 20f;
        private const float A2ColumnGap = 18f;
        private const float A2DetailPad = 28f;

        // Left well, measured from the top of the stage (the bottom node and its numeral hang from the bottom).
        private const float A2StripHeight = 104f;
        private const float A2PortraitTop = 124f;
        private const float A2NameTop = 436f;
        private const float A2NameHeight = 56f;
        private const float A2SideNodeY = 520f;             // the centre of the left and right nodes, from the stage's top
        private const float A2ChipWidth = 76f;
        private const float A2ChipHeight = 48f;
        private const float A2SideNodeX = 0.17f;            // as a share of the stage's width; the right node mirrors it
        private const float A2BottomChipRise = 24f;         // the bottom numeral's lower edge, from the stage's bottom

        // Right panel.
        private const float A2HeadRow = 72f;
        private const float A2HelpSize = 56f;
        private const float A2ChangesTop = 80f;
        private const float A2WellTop = 130f;
        private const float A2LinkWidth = 360f;
        private const float A2ChipRunWidth = 360f;
        private const float A2RunningHeight = 80f;
        private const float A2HintHeight = 60f;
        private const float A2ReadingHeight = 44f;
        private const float A2CostHeight = 150f;
        private const float A2HeadingRow = 40f;
        private const float A2GlyphSize = 48f;

        // The aspect colours of the screen language, for the glyphs.
        private static readonly Color A2Red = new Color32(0xD6, 0x45, 0x2B, 255);
        private static readonly Color A2Blue = new Color32(0x3C, 0x8F, 0xD6, 255);
        private static readonly Color A2Green = new Color32(0x4F, 0xA3, 0x5A, 255);
        private static readonly Color A2Purple = new Color32(0x8A, 0x5C, 0xC2, 255);
        private static readonly Color A2Gold = new Color32(0xE5, 0xC1, 0x4A, 255);
        private static readonly Color A2Loses = new Color32(0x9B, 0x2A, 0x1B, 255);

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        /// <summary>Flag the capture tooling and the harness read: this screen drew the A2 half.</summary>
        public bool IsA2 { get { return _a2; } }

        /// <summary>The shared top bar stays, slimmed to Gold and Shards (HudTopBar.SetSlim), only while this half is on.</summary>
        public override bool SlimTopBar { get { return _a2; } }

        private Text _a2Subtitle;
        private RectTransform _a2StripHost;
        private RectTransform _a2StripContent;
        private readonly List<Image> _a2StripLit = new List<Image>();
        private RectTransform _a2Ring;
        private RectTransform _a2Detail;

        /// <summary>The talent shown on the right, 1 to 3. Selecting only reads; the pick is made by the control.</summary>
        private int _a2Selected = 1;

        private Text _a2Reading;
        private ScrollRect _a2Scroll;
        private RectTransform _a2ScrollContent;
        private Text _a2More;

        /// <summary>The selected talent's own "?" text, set when the right side is built.</summary>
        private string _a2HelpBody = "";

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

            RectTransform left = UIBuilder.Node("Left", main);
            left.anchorMin = new Vector2(0f, 0f);
            left.anchorMax = new Vector2(0.5f, 1f);
            left.offsetMin = Vector2.zero;
            left.offsetMax = new Vector2(-A2ColumnGap * 0.5f, 0f);
            Image leftFace = A2Kit.ChunkPanel("Panel", left, 26);
            UIBuilder.FillParent(leftFace.rectTransform.parent as RectTransform, 0f);
            Image stage = A2Kit.Well("Stage", left, 22);
            UIBuilder.FillParent(stage.rectTransform, A2PanelPad);

            _a2StripHost = UIBuilder.Node("Strip", stage.rectTransform);
            A2Top(_a2StripHost, 8f, 8f, 6f, A2StripHeight);
            ScrollRect strip;
            _a2StripContent = UIBuilder.ScrollStrip("Heroes", _a2StripHost, out strip, 10f, new RectOffset(6, 6, 4, 4));
            UIBuilder.FillParent(strip.GetComponent<RectTransform>(), 0f);

            _a2Ring = UIBuilder.Node("Ring", stage.rectTransform);
            UIBuilder.FillParent(_a2Ring, 0f);

            RectTransform right = UIBuilder.Node("Right", main);
            right.anchorMin = new Vector2(0.5f, 0f);
            right.anchorMax = new Vector2(1f, 1f);
            right.offsetMin = new Vector2(A2ColumnGap * 0.5f, 0f);
            right.offsetMax = Vector2.zero;
            Image rightFace = A2Kit.ChunkPanel("Panel", right, 26);
            UIBuilder.FillParent(rightFace.rectTransform.parent as RectTransform, 0f);
            _a2Detail = UIBuilder.Node("Body", right);
            UIBuilder.FillParent(_a2Detail, A2DetailPad);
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

            // The title is centred over the screen with the subtitle under it, as the board has it.
            Text title = A2Kit.Chunky("Title", header, "TALENTS", 56, A2Kit.TextOnDark, TextAnchor.MiddleCenter);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            A2Top(title.rectTransform, 160f, 160f, 0f, 68f);

            _a2Subtitle = A2Kit.Label("Subtitle", header, "", 26, A2Kit.StarGold, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.Shadowed(_a2Subtitle, A2Kit.WithAlpha(A2Kit.InkDeep, 0.8f), 2f);
            A2Top(_a2Subtitle.rectTransform, 160f, 160f, 68f, 36f);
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

        /// <summary>Places a node by its CENTRE at an offset from an anchor point (UIBuilder.Box pivots on the anchor instead).</summary>
        private static void A2At(RectTransform rt, Vector2 anchor, float x, float y, float width, float height)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x, y);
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
            UIBuilder.BestFit(label, TalentsPick.MinTextSize, size);
            return label;
        }

        private static Image A2Circle(string name, Transform parent, Color color)
        {
            return UIBuilder.Img(name, parent, TextureLab.Circle(128), color);
        }

        /// <summary>A node that takes a tap: the graphic is the hit, and the handler is a plain click.</summary>
        private static void A2Tap(RectTransform root, Graphic hit, UnityEngine.Events.UnityAction action)
        {
            hit.raycastTarget = true;
            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
        }

        private int A2LockedSlots()
        {
            int locked = 0;
            for (int i = 1; i <= _hero.Def.Talents.Count; i++)
                if (_hero.Def.TalentAt(i) != null && !_hero.TalentSlotUnlocked(i)) locked++;
            return locked;
        }

        // ------------------------------------------------------------------ show

        private void OnShowA2()
        {
            App.RefreshHud();
            List<HeroInstance> owned = App.Session.Profile.Heroes;
            if (_hero == null || App.Session.Profile.FindHeroByUid(_hero.Uid) != _hero)
            {
                _hero = null;
                for (int i = 0; i < owned.Count && _hero == null; i++)
                    if (owned[i].Def != null && owned[i].Def.Talents.Count > 0) _hero = owned[i];
                if (_hero == null && owned.Count > 0) _hero = owned[0];
            }
            RebuildStripA2();
            ShowHeroA2(_hero);
        }

        private void ShowHeroA2(HeroInstance hero)
        {
            _hero = hero;
            _trial = TalentTrial.Create(App.Session, hero);
            _trialFrames = 0;
            _trialLogged = false;

            bool has = hero != null && hero.Def != null && hero.Def.Talents.Count > 0;
            _a2Selected = has ? TalentsPick.InitialSelection(hero.SelectedTalent, hero.Def.Talents.Count) : 1;
            if (hero == null || hero.Def == null)
            {
                _a2Subtitle.text = "";
            }
            else
            {
                bool deployed = App.Session.Profile.TeamSlotOf(hero.Uid) >= 0;
                _a2Subtitle.text = TalentsPick.Subtitle(hero.Def.Name, hero.Def.Stars, has, deployed);
            }
            RefreshStripLitA2();
            RefreshA2();
            RefreshReadingsA2();
        }

        /// <summary>The hero's own heroes with talents, as round discs. The lit one is ringed teal. No caption: the hero's pick is
        /// the numeral on the right, and which of the line it is, is the subtitle.</summary>
        private void RebuildStripA2()
        {
            A2Clear(_a2StripContent);
            _a2StripLit.Clear();
            CollectStripHeroes();

            for (int i = 0; i < _stripHeroes.Count; i++)
            {
                HeroInstance hero = _stripHeroes[i];
                RectTransform item = UIBuilder.Node("Hero" + i, _a2StripContent);
                UIBuilder.Sized(item, TalentsPick.HeroDisc, TalentsPick.HeroDisc);

                Image rim = A2Circle("Rim", item, A2Kit.AspectFill(hero.Def.Aspect));
                UIBuilder.FillParent(rim.rectTransform, 0f);
                Image window = A2Circle("Face", item, A2Kit.Ink);
                UIBuilder.FillParent(window.rectTransform, 6f);
                Mask mask = window.gameObject.AddComponent<Mask>();
                mask.showMaskGraphic = true;
                FormationScreen.BuildCrop(window.rectTransform, hero.Def, FormationScreen.A2SlotCrop, FormationScreen.A2SlotFocus, Color.white);
                SkinArt.Dress(window.rectTransform, App.Session, hero);
                Image edge = UIBuilder.Img("Edge", item, TextureLab.Ring(128, 5), A2Kit.Ink);
                UIBuilder.FillParent(edge.rectTransform, 0f);
                Image lit = UIBuilder.Img("Lit", item, TextureLab.Ring(128, 11), A2Kit.Teal);
                UIBuilder.FillParent(lit.rectTransform, 0f);
                lit.gameObject.SetActive(false);
                _a2StripLit.Add(lit);

                A2Tap(item, rim, delegate
                {
                    App.Audio.Tap();
                    ShowHeroA2(hero);
                });
            }
        }

        private void RefreshStripLitA2()
        {
            for (int i = 0; i < _a2StripLit.Count && i < _stripHeroes.Count; i++)
                _a2StripLit[i].gameObject.SetActive(_stripHeroes[i] == _hero);
        }

        // ------------------------------------------------------------------ the ring (left)

        private void RefreshA2()
        {
            A2Clear(_a2Ring);
            A2Clear(_a2Detail);
            _a2Reading = null;
            _a2Scroll = null;
            _a2ScrollContent = null;
            _a2More = null;
            _a2HelpBody = "";

            if (_hero == null || _hero.Def == null)
            {
                BuildA2Nothing();
                return;
            }

            bool has = _hero.Def.Talents.Count > 0;
            BuildA2Portrait(_hero);
            if (has)
            {
                UnitStats stats = A2Stats(_hero);
                for (int i = 1; i <= HeroDef.MaxTalents; i++)
                {
                    PassiveDef talent = _hero.Def.TalentAt(i);
                    if (talent != null) BuildA2Node(i, talent, stats);
                }
                BuildA2Detail(stats);
            }
            else
            {
                BuildA2Empty();
            }
        }

        private UnitStats A2Stats(HeroInstance hero)
        {
            RelicDef relic = App.Session.Profile.EquippedRelicOf(hero, App.Session.Content);
            return StatMath.ForHero(hero.Def, hero.Level, StatMath.RecollectionTierOf(hero, App.Session.Balance), App.Session.Balance,
                                    relic, App.Session.Profile.EquippedArmorOf(hero),
                                    App.Session.Content.Armor);
        }

        private void BuildA2Portrait(HeroInstance hero)
        {
            HeroDef def = hero.Def;
            RectTransform node = UIBuilder.Node("Portrait", _a2Ring);
            A2At(node, new Vector2(0.5f, 1f), 0f, -(A2PortraitTop + TalentsPick.PortraitSize * 0.5f),
                 TalentsPick.PortraitSize, TalentsPick.PortraitSize);

            Image shadow = A2Circle("Bevel", node, A2Kit.InkDeep);
            UIBuilder.FillParent(shadow.rectTransform, 0f, 8f, 0f, -8f);
            Image rim = A2Circle("Rim", node, A2Kit.AspectFill(def.Aspect));
            UIBuilder.FillParent(rim.rectTransform, 0f);
            Image window = A2Circle("Face", node, A2Kit.Ink);
            UIBuilder.FillParent(window.rectTransform, 12f);
            Mask mask = window.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            FormationScreen.BuildCrop(window.rectTransform, def, FormationScreen.A2SlotCrop, FormationScreen.A2SlotFocus, Color.white);
            SkinArt.Dress(window.rectTransform, App.Session, hero);
            Image edge = UIBuilder.Img("Edge", node, TextureLab.Ring(256, 8), A2Kit.Ink);
            UIBuilder.FillParent(edge.rectTransform, 0f);

            Text name = A2Text("Name", _a2Ring, def.Name.ToUpperInvariant(), 44, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
            A2Top(name.rectTransform, 200f, 200f, A2NameTop, A2NameHeight);
        }

        private void BuildA2Nothing()
        {
            Text none = A2Text("None", _a2Detail, "You do not have a hero yet.", 30, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.FillParent(none.rectTransform, 0f);
        }

        /// <summary>One round node. Face: cream (a talent), teal (the lit one), grey tan (a locked one, with a lock and nothing else).</summary>
        private void BuildA2Node(int selection, PassiveDef talent, UnitStats stats)
        {
            bool locked = !_hero.TalentSlotUnlocked(selection);
            bool running = !locked && _hero.SelectedTalent == selection;
            bool lit = selection == _a2Selected;

            Vector2 anchor;
            float x, y;
            float chipX, chipY;
            if (selection == 2)
            {
                // The bottom node: hung from the stage's bottom, with its numeral under it.
                anchor = new Vector2(0.5f, 0f);
                x = 0f;
                y = A2BottomChipRise + A2ChipHeight + 8f + TalentsPick.NodeSize * 0.5f;
                chipX = 0f;
                chipY = A2BottomChipRise + A2ChipHeight * 0.5f;
            }
            else
            {
                anchor = new Vector2(selection == 1 ? A2SideNodeX : 1f - A2SideNodeX, 1f);
                x = 0f;
                y = -A2SideNodeY;
                chipX = 0f;
                chipY = -(A2SideNodeY + TalentsPick.NodeSize * 0.5f + 10f + A2ChipHeight * 0.5f);
            }

            RectTransform root = UIBuilder.Node("Talent" + selection, _a2Ring);
            A2At(root, anchor, x, y, TalentsPick.NodeSize, TalentsPick.NodeSize);

            if (lit)
            {
                Image glow = UIBuilder.Img("Glow", root, TextureLab.Glow(128, 2f), A2Kit.WithAlpha(A2Kit.Teal, 0.55f));
                UIBuilder.FillParent(glow.rectTransform, -26f);
            }
            Image shadow = A2Circle("Bevel", root, A2Kit.InkDeep);
            UIBuilder.FillParent(shadow.rectTransform, 0f, 7f, 0f, -7f);
            Color faceColor = locked ? A2Kit.CreamWellInset : lit ? A2Kit.Teal : A2Kit.Card;
            Image face = A2Circle("Face", root, faceColor);
            UIBuilder.FillParent(face.rectTransform, 0f);
            Image edge = UIBuilder.Img("Edge", root, TextureLab.Ring(128, 6), lit ? A2Kit.TealBevel : A2Kit.Ink);
            UIBuilder.FillParent(edge.rectTransform, 0f);

            RectTransform icon = UIBuilder.Node("Icon", root);
            A2At(icon, new Vector2(0.5f, 0.5f), 0f, 0f, 92f, 92f);
            if (locked)
            {
                Color tint = A2Kit.Ink;
                Sprite padlock = UiKit.Glyph("lock", TextureLab.Padlock(96), ref tint);
                Image lockImage = UIBuilder.Img("Lock", icon, padlock, tint);
                lockImage.preserveAspect = true;
                UIBuilder.FillParent(lockImage.rectTransform, 0f);
            }
            else
            {
                BuildA2NodeIcon(icon, talent, stats);
            }

            if (running)
            {
                RectTransform badge = UIBuilder.Node("Running", root);
                UIBuilder.Box(badge, 6f, 6f, 52f, 52f, new Vector2(1f, 1f));
                Image plate = A2Circle("Plate", badge, A2Kit.Good);
                UIBuilder.FillParent(plate.rectTransform, 0f);
                Image ring = UIBuilder.Img("Edge", badge, TextureLab.Ring(64, 4), A2Kit.GoodStroke);
                UIBuilder.FillParent(ring.rectTransform, 0f);
                Color checkTint = A2Kit.GoodStroke;
                Sprite tick = UiKit.Check(48, ref checkTint);
                Image tickImage = UIBuilder.Img("Check", badge, tick, checkTint);
                tickImage.preserveAspect = true;
                UIBuilder.FillParent(tickImage.rectTransform, 11f);
            }

            int captured = selection;
            A2Tap(root, face, delegate { SelectA2(captured); });

            RectTransform chip = UIBuilder.Node("Numeral" + selection, _a2Ring);
            A2At(chip, new Vector2(anchor.x, selection == 2 ? 0f : 1f), chipX, chipY, A2ChipWidth, A2ChipHeight);
            Image plateImage = UIBuilder.Panel("Plate", chip, locked ? A2Kit.InkSoft : A2Kit.Ink, 12);
            plateImage.raycastTarget = false;
            UIBuilder.FillParent(plateImage.rectTransform, 0f);
            Text numeral = A2Kit.Label("Text", chip, Roman(selection), 32, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(numeral.rectTransform, 0f);
        }

        /// <summary>The ability the talent changes, painted; else the glyph of its first figure; else the neutral dot.</summary>
        private void BuildA2NodeIcon(RectTransform icon, PassiveDef talent, UnitStats stats)
        {
            HeroDef def = _hero.Def;
            int dropped;
            List<TalentChange> changes = TalentMath.Changes(def, talent, out dropped);
            Sprite painted = null;
            for (int i = 0; i < changes.Count && painted == null; i++)
            {
                string id = TalentsPick.AbilityIdByName(def, changes[i].AbilityName);
                if (id.Length > 0) painted = UiKit.Ability(def.Id, id);
            }
            if (painted != null)
            {
                Image art = UIBuilder.Img("Painted", icon, painted, Color.white);
                art.preserveAspect = true;
                UIBuilder.FillParent(art.rectTransform, 0f);
                return;
            }
            List<TalentNumber> numbers = TalentText.Numbers(def, talent, stats, App.Session.Balance);
            int glyph = numbers.Count > 0 ? numbers[0].Icon : TalentsPick.IconDot;
            RectTransform node = A2Glyph(icon, glyph, 84f);
            UIBuilder.FillParent(node, 4f);
        }

        // ------------------------------------------------------------------ glyphs (placeholders on existing shapes)

        /// <summary>
        /// The glyph for a figure, in a node of this size. With the kit on it is the painted mark (Energy: road_energy);
        /// without it, the shapes composed from TextureLab.
        /// </summary>
        private static RectTransform A2Glyph(Transform parent, int icon, float size)
        {
            RectTransform node = UIBuilder.Node("Glyph", parent);
            node.sizeDelta = new Vector2(size, size);
            Sprite painted = UiKit.Icon(UiKitMap.TalentIconName(icon));
            if (painted != null)
            {
                A2Shape(node, "Painted", painted, Color.white, 0f);
                return node;
            }
            switch (icon)
            {
                case TalentsPick.IconDamage:
                    A2Shape(node, "Sword", TextureLab.Sword(64), A2Red, 0f);
                    break;
                case TalentsPick.IconHeal:
                    A2Shape(node, "Heart", TextureLab.Heart(64), A2Green, 0f);
                    break;
                case TalentsPick.IconWard:
                    A2Shape(node, "Shield", TextureLab.Shield(64), A2Blue, 0f);
                    break;
                case TalentsPick.IconBuff:
                    A2Shape(node, "Up", TextureLab.Chevron(64, true), A2Green, 0f);
                    break;
                case TalentsPick.IconDebuff:
                    A2Shape(node, "Down", TextureLab.Chevron(64, false), A2Red, 0f);
                    break;
                case TalentsPick.IconMark:
                    A2Shape(node, "Ring", TextureLab.Ring(64, 6), A2Red, 0f);
                    A2Shape(node, "Cross", TextureLab.Plus(64), A2Red, 2f);
                    A2Shape(node, "Dot", TextureLab.Circle(64), A2Red, size * 0.34f);
                    break;
                case TalentsPick.IconVulnerable:
                    A2Shape(node, "Shield", TextureLab.Shield(64), A2Purple, 0f);
                    A2Shape(node, "Spark", TextureLab.Spark(64), A2Kit.Card, size * 0.26f);
                    break;
                case TalentsPick.IconResistDown:
                    A2Shape(node, "Shield", TextureLab.Shield(64), A2Blue, 0f);
                    A2Shape(node, "Down", TextureLab.Chevron(64, false), A2Kit.Card, size * 0.26f);
                    break;
                case TalentsPick.IconStack:
                    A2Shape(node, "Low", TextureLab.Chevron(64, true), A2Gold, size * 0.08f, -size * 0.16f);
                    A2Shape(node, "High", TextureLab.Chevron(64, true), A2Gold, size * 0.08f, size * 0.12f);
                    break;
                case TalentsPick.IconEnergy:
                {
                    Color tint = A2Gold;
                    Sprite sprite = UiKit.Glyph("road_energy", TextureLab.Spark(64), ref tint);
                    A2Shape(node, "Energy", sprite, tint, 0f);
                    break;
                }
                default:
                    A2Shape(node, "Dot", TextureLab.Circle(32), A2Kit.InkSoft, size * 0.34f);
                    break;
            }
            return node;
        }

        private static void A2Shape(RectTransform node, string name, Sprite sprite, Color color, float inset)
        {
            A2Shape(node, name, sprite, color, inset, 0f);
        }

        private static void A2Shape(RectTransform node, string name, Sprite sprite, Color color, float inset, float rise)
        {
            Image image = UIBuilder.Img(name, node, sprite, color);
            image.preserveAspect = true;
            UIBuilder.FillParent(image.rectTransform, inset);
            if (rise != 0f) image.rectTransform.anchoredPosition = new Vector2(0f, rise);
        }

        // ------------------------------------------------------------------ the detail (right)

        private void BuildA2Detail(UnitStats stats)
        {
            HeroDef def = _hero.Def;
            PassiveDef talent = def.TalentAt(_a2Selected);
            if (talent == null)
            {
                _a2Selected = 1;
                talent = def.TalentAt(1);
                if (talent == null) { BuildA2Empty(); return; }
            }
            int selection = _a2Selected;
            bool locked = !_hero.TalentSlotUnlocked(selection);
            bool running = _hero.SelectedTalent == selection;
            int state = TalentsPick.StateOf(locked, running);
            int running0 = _hero.SelectedTalent;

            AuditedTalent audit = TalentAudit.For(def.Id, selection);
            List<TalentNumber> numbers = TalentText.Numbers(def, talent, stats, App.Session.Balance);
            string prose = TalentText.Prose(talent);
            bool hasProse = prose != TalentText.NoProse;

            // BEHIND THE "?": what the old card kept behind its own, then the page's rules.
            string help = "";
            if (audit != null) help = Join(help, audit.Note);
            if (numbers.Count > 0 && hasProse) help = Join(help, prose);
            if (TalentText.Any(numbers, TalentFigureBasis.Floor)) help = Join(help, TalentText.FloorNote);
            if (TalentText.Any(numbers, TalentFigureBasis.Clause)) help = Join(help, TalentText.ClauseNote);
            BuildPageHelp(running0, A2LockedSlots());
            _a2HelpBody = Join(help, _pageHelp);

            // Row 1: the numeral, the name, the "?".
            RectTransform numeral = UIBuilder.Node("Numeral", _a2Detail);
            UIBuilder.Box(numeral, 0f, -4f, 84f, 64f, new Vector2(0f, 1f));
            Image plate = UIBuilder.Panel("Plate", numeral, A2Kit.Ink, 14);
            plate.raycastTarget = false;
            UIBuilder.FillParent(plate.rectTransform, 0f);
            Text roman = A2Kit.Label("Text", numeral, Roman(selection), 36, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(roman.rectTransform, 0f);

            Text name = A2Text("Name", _a2Detail, talent.Name.ToUpperInvariant(), 46, A2Kit.EmberBevel, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(name.rectTransform, 100f, A2HelpSize + 16f, 0f, A2HeadRow);
            BuildA2Help();

            // Row 2: what it changes.
            List<string> changed = new List<string>();
            int dropped;
            List<TalentChange> changes = TalentMath.Changes(def, talent, out dropped);
            for (int i = 0; i < changes.Count; i++) changed.Add(changes[i].AbilityName);
            string changesLine = TalentsPick.ChangesLine(changed);
            if (changesLine.Length > 0)
            {
                Text line = A2Text("Changes", _a2Detail, changesLine, 28, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
                A2Top(line.rectTransform, 0f, 0f, A2ChangesTop, 40f);
            }

            // From the bottom up: the quiet link, the control, the hint, the reading, the cost.
            float y = 0f;
            BuildA2RunNone(running0, ref y);
            BuildA2Control(state, selection, ref y);
            if (state == TalentsPick.StateLocked)
            {
                Text hint = A2Text("Hint", _a2Detail, TalentsPick.LockedHint(def.Name, HeroInstance.TierUnlockingTalent(selection)),
                                   24, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                A2Bottom(hint.rectTransform, 0f, 0f, y, A2HintHeight);
                y += A2HintHeight + 8f;
            }
            _a2Reading = A2Text("Reading", _a2Detail, "", 28, A2Kit.InkSoft, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            A2Bottom(_a2Reading.rectTransform, 0f, 0f, y, A2ReadingHeight);
            y += A2ReadingHeight + 8f;
            if (audit != null)
            {
                BuildA2Cost(audit, y);
                y += A2CostHeight + 8f;
            }

            // The figures, in a tan well between the changes line and the bottom block.
            Image well = A2Kit.Well("Effects", _a2Detail, 18);
            RectTransform wellRt = well.rectTransform;
            wellRt.anchorMin = new Vector2(0f, 0f);
            wellRt.anchorMax = new Vector2(1f, 1f);
            wellRt.offsetMin = new Vector2(0f, y);
            wellRt.offsetMax = new Vector2(0f, -(changesLine.Length > 0 ? A2WellTop : A2ChangesTop));
            BuildA2Effects(wellRt, numbers, prose, hasProse);

            RefreshReadingsA2();
        }

        private void BuildA2Help()
        {
            RectTransform help = UIBuilder.Node("Help", _a2Detail);
            UIBuilder.Box(help, 0f, -4f, A2HelpSize, A2HelpSize, new Vector2(1f, 1f));
            Image disc = A2Circle("Disc", help, A2Kit.CreamWell);
            UIBuilder.FillParent(disc.rectTransform, 0f);
            Image edge = UIBuilder.Img("Edge", help, TextureLab.Ring(64, 5), A2Kit.Ink);
            UIBuilder.FillParent(edge.rectTransform, 0f);
            Text mark = A2Kit.Label("Mark", help, "?", 34, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(mark.rectTransform, 0f);
            A2Tap(help, disc, delegate
            {
                App.Audio.Tap();
                App.Modal.ShowNotice("TALENTS", _a2HelpBody, "OK", null);
            });
        }

        /// <summary>The quiet door that clears the pick, or the plain line that says nothing is picked. It sits last on the panel.</summary>
        private void BuildA2RunNone(int running, ref float y)
        {
            if (TalentsPick.RunNoneShown(running))
            {
                UIButton none = A2Kit.Button("RunNone", _a2Detail, TalentsPick.RunNoneLabel, 30, A2ButtonKind.Quiet);
                UIBuilder.Box(none.Root, 0f, y, A2LinkWidth, TalentsPick.QuietHeight, new Vector2(0.5f, 0f));
                none.OnClick(delegate { PickA2(0); });
            }
            else
            {
                Text line = A2Text("NoneRunning", _a2Detail, TalentsPick.NoneRunningLine, 28, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                A2Bottom(line.rectTransform, 0f, 0f, y, TalentsPick.QuietHeight);
            }
            y += TalentsPick.QuietHeight + 10f;
        }

        private void BuildA2Control(int state, int selection, ref float y)
        {
            switch (TalentsPick.RoleOf(state))
            {
                case TalentsPick.RolePrimary:
                {
                    UIButton run = A2Kit.Button("Run", _a2Detail, TalentsPick.RunLabel, 40, A2ButtonKind.Primary);
                    A2Bottom(run.Root, 0f, 0f, y, TalentsPick.PrimaryHeight);
                    int captured = selection;
                    run.OnClick(delegate { PickA2(captured); });
                    y += TalentsPick.PrimaryHeight + 10f;
                    break;
                }
                case TalentsPick.RoleSecondary:
                {
                    UIButton ascend = A2Kit.Button("Ascend", _a2Detail,
                                                   TalentsPick.AscendLabel(HeroInstance.TierUnlockingTalent(selection)), 36,
                                                   A2ButtonKind.Secondary);
                    A2Bottom(ascend.Root, 0f, 0f, y, TalentsPick.PrimaryHeight);
                    ascend.OnClick(OpenFusion);
                    y += TalentsPick.PrimaryHeight + 10f;
                    break;
                }
                default:
                {
                    // Running: a status chip, not a button. There is nothing to press.
                    RectTransform chip = UIBuilder.Node("RunningChip", _a2Detail);
                    UIBuilder.Box(chip, 0f, y + 8f, A2ChipRunWidth, A2RunningHeight, new Vector2(0.5f, 0f));
                    Image face = UIBuilder.Panel("Face", chip, A2Kit.Teal, 18);
                    face.raycastTarget = false;
                    UIBuilder.FillParent(face.rectTransform, 0f);
                    UIBuilder.Frame("Edge", face.rectTransform, A2Kit.WithAlpha(A2Kit.InkDeep, 0.85f), 18, 3);
                    Text label = A2Kit.Label("Text", chip, TalentsPick.RunningLabel, 38, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.Display);
                    UIBuilder.FillParent(label.rectTransform, 0f);
                    UIBuilder.Shadowed(label, A2Kit.WithAlpha(A2Kit.InkDeep, 0.7f), 2f);
                    y += TalentsPick.PrimaryHeight + 10f;
                    break;
                }
            }
        }

        /// <summary>The cost plate of a talent TalentAudit names: the chip's words and the audit's own sentence, always visible.</summary>
        private void BuildA2Cost(AuditedTalent audit, float bottom)
        {
            RectTransform plate = UIBuilder.Node("Cost", _a2Detail);
            A2Bottom(plate, 0f, 0f, bottom, A2CostHeight);
            Image face = UIBuilder.Panel("Face", plate, audit.Trap ? new Color32(0xF2, 0xB5, 0xA5, 255) : new Color32(0xF4, 0xD5, 0x8A, 255), 16);
            face.raycastTarget = false;
            UIBuilder.FillParent(face.rectTransform, 0f);
            UIBuilder.Frame("Edge", face.rectTransform, A2Kit.Ink, 16, 3);
            Text title = A2Kit.Label("Title", plate, "COSTS OUTPUT", 28, A2Kit.EmberBevel, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(title.rectTransform, 18f, 18f, 8f, 36f);
            Text note = A2Text("Note", plate, audit.Note, 24, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.BodyBold);
            A2Top(note.rectTransform, 18f, 18f, 46f, A2CostHeight - 54f);
        }

        private void BuildA2Effects(RectTransform well, List<TalentNumber> numbers, string prose, bool hasProse)
        {
            ScrollRect scroll;
            RectTransform list = UIBuilder.ScrollList("List", well, out scroll, 4f, new RectOffset(14, 14, 8, 8));
            UIBuilder.FillParent(scroll.GetComponent<RectTransform>(), 4f);
            _a2Scroll = scroll;
            _a2ScrollContent = list;

            if (numbers.Count == 0)
            {
                // No number of its own: the sentence is what you get.
                RectTransform row = UIBuilder.Node("Outcome", list);
                UIBuilder.Sized(row, 0f, 200f);
                Text text = A2Text("Text", row, hasProse ? prose : TalentText.NoProse, 30, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.BodyBold);
                UIBuilder.FillParent(text.rectTransform, 0f);
            }
            else
            {
                // Ability headings only when the figures belong to more than one place.
                bool headings = false;
                for (int i = 1; i < numbers.Count; i++)
                    if (numbers[i].Where != numbers[0].Where) headings = true;
                string where = null;
                for (int i = 0; i < numbers.Count; i++)
                {
                    if (headings && numbers[i].Where != where)
                    {
                        where = numbers[i].Where;
                        RectTransform head = UIBuilder.Node("Where", list);
                        UIBuilder.Sized(head, 0f, A2HeadingRow);
                        Text caption = A2Text("Text", head, TalentsPick.WhereHeading(where), 24, A2Kit.InkSoft, TextAnchor.LowerLeft, A2Kit.BodyBold);
                        UIBuilder.FillParent(caption.rectTransform, 6f, 0f, 0f, 4f);
                    }
                    BuildA2Effect(list, numbers[i]);
                }
            }

            _a2More = A2Kit.Label("More", well, "MORE BELOW", TalentsPick.MinTextSize, A2Kit.InkSoft, TextAnchor.LowerRight, A2Kit.BodyBold);
            UIBuilder.Box(_a2More.rectTransform, -18f, 10f, 220f, 30f, new Vector2(1f, 0f));
            _a2More.gameObject.SetActive(false);
        }

        private static void BuildA2Effect(RectTransform list, TalentNumber number)
        {
            RectTransform row = UIBuilder.Node("Effect", list);
            UIBuilder.Sized(row, 0f, TalentsPick.EffectRow);
            RectTransform glyph = A2Glyph(row, number.Icon, A2GlyphSize);
            A2At(glyph, new Vector2(0f, 0.5f), 12f + A2GlyphSize * 0.5f, 0f, A2GlyphSize, A2GlyphSize);
            Text text = A2Text("Figure", row, number.Figure, TalentsPick.EffectTextSize, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            text.resizeTextMinSize = TalentsPick.EffectTextMin;
            UIBuilder.FillParent(text.rectTransform, 76f, 0f, 6f, 0f);
        }

        /// <summary>The state of the page when the hero has no talents: say so, and where to go from here.</summary>
        private void BuildA2Empty()
        {
            string title, body, help;
            NoTalentsText(_hero, out title, out body, out help);
            _pageHelp = help;
            _a2HelpBody = help;
            bool rift = _stripHeroes.Count == 0;

            Text head = A2Text("Title", _a2Detail, title, 46, A2Kit.EmberBevel, TextAnchor.MiddleLeft, A2Kit.Display);
            A2Top(head.rectTransform, 0f, A2HelpSize + 16f, 0f, 110f);
            BuildA2Help();
            Text text = A2Text("Body", _a2Detail, body, 32, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.BodyBold);
            A2Top(text.rectTransform, 0f, 0f, 130f, 200f);
            if (!rift) return;

            UIButton open = A2Kit.Button("Rift", _a2Detail, "OPEN THE RIFT", 40, A2ButtonKind.Primary);
            A2Bottom(open.Root, 0f, 0f, 0f, TalentsPick.PrimaryHeight);
            open.OnClick(delegate { App.Audio.Tap(); Router.Show(ScreenId.Summon); });
        }

        // ------------------------------------------------------------------ taps

        private void SelectA2(int selection)
        {
            if (_hero == null || selection == _a2Selected) return;
            App.Audio.Tap();
            _a2Selected = selection;
            RefreshA2();
        }

        /// <summary>Makes a pick, saved at once (it is what a friend's duel reads). 0 runs no talent.</summary>
        private void PickA2(int selection)
        {
            if (_hero == null) return;
            if (!App.Session.SelectTalent(_hero, selection)) return;
            App.Audio.Tap();
            App.RequestSave();
            RefreshA2();
        }

        /// <summary>The node lit for reading (1 to 3). Read by the capture tooling's log line.</summary>
        public int SelectedForCapture { get { return _a2Selected; } }

        /// <summary>Lights a node without the tap sound, so a capture can show the Runnable and Locked states. A tap does the same.</summary>
        public void SelectForCapture(int selection)
        {
            if (!_a2 || _hero == null || _hero.Def == null || _hero.Def.TalentAt(selection) == null) return;
            _a2Selected = selection;
            RefreshA2();
        }

        // ------------------------------------------------------------------ the measurement

        private void UpdateA2()
        {
            if (Root == null || !Root.gameObject.activeInHierarchy) return;
            if (_trial == null || _trial.Finished) return;
            _trial.Step(TrialBudgetMs);
            _trialFrames++;
            RefreshReadingsA2();
        }

        /// <summary>The MORE BELOW hint under a figures list that outruns its room.</summary>
        private void LateUpdateA2()
        {
            if (Root == null || !Root.gameObject.activeInHierarchy) return;
            if (_a2Scroll == null || _a2More == null || _a2ScrollContent == null) return;
            RectTransform viewport = _a2Scroll.viewport != null ? _a2Scroll.viewport : _a2Scroll.GetComponent<RectTransform>();
            bool more = _a2ScrollContent.rect.height > viewport.rect.height + 1f && _a2Scroll.verticalNormalizedPosition > 0.01f;
            if (_a2More.gameObject.activeSelf != more) _a2More.gameObject.SetActive(more);
        }

        private void RefreshReadingsA2()
        {
            if (_a2Reading != null)
            {
                if (_trial == null || _hero == null || _hero.Def == null || _a2Selected >= _trial.Readings.Length)
                {
                    _a2Reading.text = "";
                }
                else
                {
                    int tone;
                    _a2Reading.text = ReadingLine(_trial.Readings[_a2Selected], _trial.Readings[0], out tone);
                    _a2Reading.color = tone == ReadingGains ? A2Kit.GoodStroke : tone == ReadingLoses ? A2Loses : A2Kit.InkSoft;
                }
            }
            LogTrialDone();
        }
    }
}
