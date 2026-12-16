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
    /// THE A2 CAMPAIGN SCREEN (N1): the Campaign drawn to the A2 language. A round HOME disc and the word CAMPAIGN on the
    /// left, the shared top bar slimmed to Gold and Shards on the right, and the SELECTED CHAPTER'S OWN PAINTING full bleed
    /// behind everything (it changes with the chapter chip). Over the painting, top to bottom: a row of cream chapter chips
    /// (the lit one teal), the team standing on the scene with SETUP TEAM beside it, the twelve stages as a wavy path of
    /// round nodes between the two step arrows, and one cream stage card with the stage, its enemies, the squad power and
    /// the one orange ENTER BATTLE. Built only while CampaignA2Switch is on; the pre N1 screen is the other half of this
    /// partial class and is left untouched.
    ///
    /// NOTHING HERE DECIDES A RULE. Which stage is open, cleared or locked, what the wall chest holds, what the wall asks and
    /// what the team is worth come from the session, the profile and the same helpers the old half calls (IsStageUnlocked,
    /// HasClearedStage, WallChests.Preview, AnswerWalls.StatusLine, TeamPower); the words, the mark of a node, the painting
    /// id and the path come from the pure CampaignPick helpers. Selecting a chapter or a stage, stepping, SETUP TEAM and
    /// ENTER BATTLE are the old code (SelectChapter, SelectStage, StepStage, EnterBattle, Launch). No game logic in UI.
    ///
    /// THE SAME NODE NAMES. The tray keeps "Tray" and the Primary "Tray/EnterBattle" (the onboarding coach points at it),
    /// SETUP TEAM keeps "SetupTeam", the corner disc is "Header/Home", the step arrows "Prev" and "Next" and the stage nodes
    /// "Pip0" and up.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        // ------------------------------------------------------------------ constants (1920x1080 reference)

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2ChipTop = 132f;
        private const float A2ChipHeight = 104f;
        private const float A2TeamTop = 272f;               // top of the portrait row, from the top edge
        private const float A2SetupWidth = 300f;
        private const float A2SetupHeight = 76f;
        private const float A2SetupGap = 44f;
        private const float A2PathWidth = 1400f;
        private const float A2PathAmplitude = 34f;
        private const float A2NodeSize = 76f;
        private const float A2NodeCurrent = 96f;
        private const float A2ChevronSize = 84f;
        private const float A2ChevronX = 796f;
        private const float A2CardWidth = 1780f;
        private const float A2CardHeight = 232f;
        private const float A2CardBottom = 28f;
        private const float A2EnterWidth = 340f;
        private const float A2EnterHeight = 100f;

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        private Image _a2Art;
        private AspectRatioFitter _a2ArtFit;
        private string _a2PaintingId = "";
        private Text _a2SquadCaption;

        private static readonly Dictionary<string, Sprite> A2Paintings = new Dictionary<string, Sprite>();

        /// <summary>Flags the capture tooling and the harness read: this screen drew the A2 half.</summary>
        public bool IsA2 { get { return _a2; } }

        /// <summary>The shared top bar stays, slimmed to Gold and Shards (HudTopBar.SetSlim), only while this half is on.</summary>
        public override bool SlimTopBar { get { return _a2; } }

        /// <summary>The painting id on screen, for the capture log.</summary>
        public string PaintingIdForCapture { get { return _a2PaintingId; } }

        // ------------------------------------------------------------------ build

        private void BuildA2()
        {
            _a2 = true;

            BuildBackdropA2();
            BuildHeaderA2();
            BuildChipRowA2();
            BuildTeamA2();
            BuildStepperA2();
            BuildCardA2();
        }

        /// <summary>
        /// The painting layer: a flat dark floor under one full bleed picture that RefreshPaintingA2 swaps for the chapter on
        /// show. Fitted the way the old backdrop and the Hub's are (an envelope fitter off the sprite's own shape). There is
        /// no dark wash over it: the text on this screen sits on cream plates, and the title carries its own outline.
        /// </summary>
        private void BuildBackdropA2()
        {
            RectTransform root = UIBuilder.Node("Backdrop", Root);
            UIBuilder.FillParent(root, 0f);

            Image floor = UIBuilder.Panel("Floor", root, A2Kit.Hex(0x2A150A), 0);
            floor.raycastTarget = false;
            UIBuilder.FillParent(floor.rectTransform, 0f);

            RectTransform frame = UIBuilder.Node("Art", root);
            frame.anchorMin = new Vector2(0.5f, 0.5f);
            frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;

            _a2Art = UIBuilder.Img("Painting", frame, null, Color.white);
            _a2Art.raycastTarget = false;
            _a2Art.enabled = false;
            UIBuilder.FillParent(_a2Art.rectTransform, 0f);

            _a2ArtFit = frame.gameObject.AddComponent<AspectRatioFitter>();
            _a2ArtFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            _a2ArtFit.aspectRatio = 16f / 9f;
        }

        private void BuildHeaderA2()
        {
            RectTransform header = UIBuilder.Node("Header", Root);
            UIBuilder.TopStrip(header, A2HeaderHeight, A2HeaderTop, UITheme.ScreenPadding);

            // HOME: a cream round disc, as the Bag draws its back disc, with the word in it. It goes home exactly as the old
            // corner disc did (the back sound, then ScreenRouter.GoHome). The disc is smaller than the hit, so the hit stays a
            // full touch target.
            RectTransform home = UIBuilder.Node(CampaignPick.HomeName, header);
            UIBuilder.Box(home, 0f, 0f, HubStyle.TouchMin, HubStyle.TouchMin, new Vector2(0f, 0.5f));
            Image disc = UIBuilder.Img("Disc", home, TextureLab.Circle(128), A2Kit.Cream);
            UIBuilder.FillParent(disc.rectTransform, 8f);
            disc.raycastTarget = true;
            Image edge = UIBuilder.Img("Edge", home, TextureLab.Ring(128, 5), A2Kit.Ink);
            UIBuilder.FillParent(edge.rectTransform, 8f);
            edge.raycastTarget = false;
            Text word = A2Kit.Label("Glyph", home, CampaignPick.HomeLabel, 30, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(word.rectTransform, 0f);
            Button button = home.gameObject.AddComponent<Button>();
            button.targetGraphic = disc;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(delegate
            {
                App.Audio.Back();
                Router.GoHome();
            });

            Text title = A2Kit.Chunky("Title", header, CampaignPick.Title, 56, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            UIBuilder.Box(title.rectTransform, HubStyle.TouchMin + 18f, 0f, 640f, A2HeaderHeight, new Vector2(0f, 0.5f));
        }

        private void BuildChipRowA2()
        {
            RectTransform frame = UIBuilder.Node("Chapters", Root);
            UIBuilder.Box(frame, 0f, -A2ChipTop, ChipRowWidth, A2ChipHeight, new Vector2(0.5f, 1f));

            _chipRow = UIBuilder.ScrollStrip("Row", frame, out _chipScroll, ChipGap, new RectOffset(0, 0, 0, 0));
            UIBuilder.FillParent((RectTransform)_chipScroll.transform, 0f);
        }

        /// <summary>The team row and SETUP TEAM beside it, centred together on the scene.</summary>
        private void BuildTeamA2()
        {
            float teamWidth = PlayerProfile.TeamSize * PortraitSize + (PlayerProfile.TeamSize - 1) * PortraitGap;
            float group = teamWidth + A2SetupGap + A2SetupWidth;
            float rowHeight = PortraitSize + 40f;

            _diorama = UIBuilder.Node("Diorama", Root);
            UIBuilder.Box(_diorama, -group * 0.5f + teamWidth * 0.5f, -A2TeamTop, teamWidth, rowHeight, new Vector2(0.5f, 1f));
            UIBuilder.HStack(_diorama, PortraitGap, new RectOffset(0, 0, 0, 0), TextAnchor.MiddleCenter);

            UIButton setup = A2Kit.Button(CampaignPick.SetupName, Root, CampaignPick.SetupLabel, 30, A2ButtonKind.Secondary);
            UIBuilder.Box(setup.Root, group * 0.5f - A2SetupWidth * 0.5f, -(A2TeamTop + rowHeight * 0.5f - A2SetupHeight * 0.5f),
                          A2SetupWidth, A2SetupHeight, new Vector2(0.5f, 1f));
            setup.OnClick(delegate
            {
                App.Audio.Tap();
                Router.Show(ScreenId.Formation);
            });
        }

        private void BuildStepperA2()
        {
            _stepper = UIBuilder.Node("Stepper", Root);
            // The path sits in the middle of the band between the team row and the tray, so a wider screen (fewer canvas
            // units of height at 20:9) moves it up with the band instead of pushing the lowest node into the tray.
            float width = A2ChevronX * 2f + A2ChevronSize;
            _stepper.anchorMin = new Vector2(0.5f, 0f);
            _stepper.anchorMax = new Vector2(0.5f, 1f);
            _stepper.pivot = new Vector2(0.5f, 0.5f);
            _stepper.offsetMin = new Vector2(-width * 0.5f, A2CardBottom + A2CardHeight);
            _stepper.offsetMax = new Vector2(width * 0.5f, -(A2TeamTop + PortraitSize + 40f));
        }

        /// <summary>The stage card along the bottom. It is the old "Tray" by name, so the coach still finds Tray/EnterBattle.</summary>
        private void BuildCardA2()
        {
            RectTransform tray = UIBuilder.Node("Tray", Root);
            UIBuilder.Box(tray, 0f, A2CardBottom, A2CardWidth, A2CardHeight, new Vector2(0.5f, 0f));

            Image face = A2Kit.ChunkPanel("Panel", tray, 26);
            UIBuilder.FillParent(face.rectTransform.parent as RectTransform, 0f);

            // Left: the stage, its enemies and the chapter's line.
            _stageCode = A2Kit.Label("Code", tray, "", 30, A2Kit.InkSoft, TextAnchor.UpperLeft, A2Kit.Display);
            UIBuilder.Box(_stageCode.rectTransform, 36f, -16f, 520f, 36f, new Vector2(0f, 1f));

            _stageName = A2Kit.Label("Name", tray, "", 46, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.Display);
            UIBuilder.Box(_stageName.rectTransform, 36f, -50f, 520f, 58f, new Vector2(0f, 1f));
            UIBuilder.BestFit(_stageName, 30, 46);

            _aspectDot = UIBuilder.Img("Dot", tray, TextureLab.Circle(64), UITheme.TextDim);
            UIBuilder.Box(_aspectDot.rectTransform, 40f, -118f, 22f, 22f, new Vector2(0f, 1f));

            _aspectName = A2Kit.Label("Aspect", tray, "", 24, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.BodyBold);
            UIBuilder.Box(_aspectName.rectTransform, 72f, -113f, 480f, 32f, new Vector2(0f, 1f));

            _headerSubtitle = A2Kit.Label("Flavour", tray, "", 22, A2Kit.InkSoft, TextAnchor.UpperLeft, A2Kit.Body);
            UIBuilder.Box(_headerSubtitle.rectTransform, 36f, -150f, 520f, 60f, new Vector2(0f, 1f));
            UIBuilder.BestFit(_headerSubtitle, 22, 22);

            // Middle: what the stage holds and what its wall asks, said before the fight (empty on most stages).
            _chestLine = A2Kit.Label("Chest", tray, "", 22, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.BodyBold);
            UIBuilder.Box(_chestLine.rectTransform, 590f, -20f, 440f, 58f, new Vector2(0f, 1f));
            UIBuilder.BestFit(_chestLine, 22, 22);

            _wallLine = A2Kit.Label("Wall", tray, "", 22, A2Kit.Ink, TextAnchor.UpperLeft, A2Kit.Body);
            UIBuilder.Box(_wallLine.rectTransform, 590f, -84f, 440f, 120f, new Vector2(0f, 1f));
            UIBuilder.BestFit(_wallLine, 22, 22);

            // Right: the squad power, then the one Primary.
            RectTransform power = UIBuilder.Node("SquadPower", tray);
            UIBuilder.Box(power, -(28f + A2EnterWidth + 36f), -62f, 330f, 108f, new Vector2(1f, 1f));
            _a2SquadCaption = A2Kit.Label("Caption", power, CampaignPick.PowerCaption, 22, A2Kit.InkSoft, TextAnchor.UpperRight, A2Kit.BodyBold);
            UIBuilder.Box(_a2SquadCaption.rectTransform, 0f, 0f, 330f, 30f, new Vector2(1f, 1f));
            _squadPower = A2Kit.Label("Power", power, "", 64, A2Kit.Ink, TextAnchor.UpperRight, A2Kit.Display);
            UIBuilder.Box(_squadPower.rectTransform, 0f, -34f, 330f, 74f, new Vector2(1f, 1f));

            _enter = A2Kit.Button(CampaignPick.EnterName, tray, CampaignPick.EnterLabel(true, false), 36, A2ButtonKind.Primary);
            UIBuilder.Box(_enter.Root, -28f, 0f, A2EnterWidth, A2EnterHeight, new Vector2(1f, 0.5f));
            _enter.OnClick(delegate { EnterBattle(); });
        }

        // ------------------------------------------------------------------ refresh

        private void OnShowA2()
        {
            App.RefreshHud();
            ResolveSelection();
            RefreshAllA2();
        }

        private void RefreshAllA2()
        {
            RefreshPaintingA2();
            RefreshChipsA2();
            RefreshTeamA2();
            RefreshStepperA2();
            RefreshCardA2();
        }

        private void SelectChapterA2()
        {
            RefreshPaintingA2();
            RefreshChipsA2();
            RefreshStepperA2();
            RefreshCardA2();
        }

        private void SelectStageA2()
        {
            RefreshStepperA2();
            RefreshCardA2();
        }

        /// <summary>The environment ids a chapter's stages name in campaign.json, in order (what the battle keys its backdrop on).</summary>
        private static List<string> A2StageEnvironments(ChapterDef chapter)
        {
            List<string> ids = new List<string>();
            if (chapter == null) return ids;
            for (int i = 0; i < chapter.Stages.Count; i++) ids.Add(chapter.Stages[i].Environment);
            return ids;
        }

        private static Sprite A2Painting(string path)
        {
            Sprite cached;
            if (A2Paintings.TryGetValue(path, out cached) && cached != null) return cached;
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            A2Paintings[path] = sprite;
            return sprite;
        }

        /// <summary>
        /// The chapter's painting: the first non boss environment its stages already name (the ids the battle loads from
        /// Resources/Backgrounds), else the shared campaign painting the screen had before N1, else the flat floor.
        /// </summary>
        private void RefreshPaintingA2()
        {
            string id = CampaignPick.ChapterPainting(A2StageEnvironments(ActiveChapter));
            Sprite sprite = A2Painting(CampaignPick.PaintingPath(id));
            if (sprite == null)
            {
                id = CampaignPick.FallbackPainting;
                sprite = A2Painting(CampaignPick.PaintingPath(id));
            }
            _a2PaintingId = sprite == null ? "" : id;
            _a2Art.enabled = sprite != null;
            if (sprite == null) return;
            _a2Art.sprite = sprite;
            _a2ArtFit.aspectRatio = sprite.rect.width / sprite.rect.height;
        }

        /// <summary>One cream chip per chapter, the open one teal. The same chips, the same counts and the same scroll rule as the old row.</summary>
        private void RefreshChipsA2()
        {
            for (int i = _chipRow.childCount - 1; i >= 0; i--) Destroy(_chipRow.GetChild(i).gameObject);

            List<ChapterDef> chapters = App.Session.Content.Chapters;
            float chipWidth = CampaignPick.ChipWidth(chapters.Count, ChipRowWidth, ChipGap, ChipWidthMin, ChipWidthMax);
            float contentWidth = CampaignPick.ChipContentWidth(chapters.Count, chipWidth, ChipGap);
            bool scrolls = CampaignPick.ChipsScroll(chapters.Count, chipWidth, ChipRowWidth, ChipGap);

            // Centred when it fits, flush left when it scrolls (the strip anchors its content to the left edge).
            _chipScroll.horizontal = scrolls;
            _chipRow.anchoredPosition = new Vector2(scrolls ? 0f : (ChipRowWidth - contentWidth) * 0.5f, 0f);

            for (int c = 0; c < chapters.Count; c++)
            {
                ChapterDef chapter = chapters[c];
                bool active = c == _chapterIndex;

                Image face = A2Kit.ChunkPanel("Chip" + c, _chipRow, 22);
                RectTransform chip = face.rectTransform.parent as RectTransform;
                UIBuilder.Sized(chip, chipWidth, A2ChipHeight);
                face.color = active ? A2Kit.Teal : A2Kit.Cream;
                face.raycastTarget = true;
                Color nameColor = active ? A2Kit.TextOnDark : A2Kit.Ink;
                Color countColor = active ? A2Kit.TextOnDark : A2Kit.InkSoft;

                int captured = c;
                Button button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(delegate { SelectChapter(captured); });

                float textWidth = chipWidth - 24f;
                Text name = A2Kit.Label("Name", chip, chapter.Name.ToUpperInvariant(), 26, nameColor, TextAnchor.MiddleCenter, A2Kit.Display);
                UIBuilder.Box(name.rectTransform, 0f, -10f, textWidth, 54f, new Vector2(0.5f, 1f));
                UIBuilder.BestFit(name, 22, 26);
                if (active) UIBuilder.Shadowed(name, A2Kit.WithAlpha(A2Kit.InkDeep, 0.8f), 2f);
                name.raycastTarget = false;

                int cleared = 0;
                for (int s = 0; s < chapter.Stages.Count; s++)
                    if (App.Session.Profile.HasClearedStage(chapter.Stages[s].Id)) cleared++;

                Text count = A2Kit.Label("Count", chip, CampaignPick.ClearedText(cleared, chapter.Stages.Count), 22, countColor, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.Box(count.rectTransform, 0f, -64f, textWidth, 28f, new Vector2(0.5f, 1f));
                if (active) UIBuilder.Shadowed(count, A2Kit.WithAlpha(A2Kit.InkDeep, 0.8f), 2f);
                count.raycastTarget = false;
            }
        }

        /// <summary>
        /// The team as it will walk into the fight: PlayerProfile.TeamSize places, always, the five portraits the old screen
        /// drew (the same framed badges, dressed in the skin each hero wears) and a dashed ring with the word EMPTY for a
        /// free place. The free place gets a dark disc behind it so the word reads on any painting.
        /// </summary>
        private void RefreshTeamA2()
        {
            for (int i = _diorama.childCount - 1; i >= 0; i--) Destroy(_diorama.GetChild(i).gameObject);

            List<HeroInstance> team = App.Session.Profile.TeamHeroes();
            for (int slot = 0; slot < PlayerProfile.TeamSize; slot++)
            {
                RectTransform cell = UIBuilder.Node("Slot" + slot, _diorama);
                UIBuilder.Sized(cell, PortraitSize, PortraitSize);

                if (slot < team.Count)
                {
                    Image shadow = UIBuilder.Img("Shadow", cell, TextureLab.Glow(128, 1.6f), new Color(0f, 0f, 0f, 0.55f));
                    shadow.raycastTarget = false;
                    UIBuilder.Box(shadow.rectTransform, 0f, -10f, PortraitSize + 18f, PortraitSize + 18f, new Vector2(0.5f, 0.5f));

                    HeroInstance hero = team[slot];
                    RectTransform portrait = EmberforgeUI.PortraitFrame("P" + slot, cell, hero.Def, hero.Def.Stars, PortraitSize);
                    UIBuilder.Box(portrait, 0f, 0f, PortraitSize, PortraitSize, new Vector2(0.5f, 0.5f));
                    SkinArt.Dress(portrait, App.Session, hero);
                }
                else
                {
                    Image back = UIBuilder.Img("Back", cell, TextureLab.Circle(128), A2Kit.WithAlpha(A2Kit.InkDeep, 0.55f));
                    back.raycastTarget = false;
                    UIBuilder.Box(back.rectTransform, 0f, 0f, PortraitSize, PortraitSize, new Vector2(0.5f, 0.5f));

                    Image dashed = UIBuilder.Img("Empty", cell, DashedRing(160, 6, 14), A2Kit.Cream);
                    dashed.raycastTarget = false;
                    UIBuilder.Box(dashed.rectTransform, 0f, 0f, PortraitSize, PortraitSize, new Vector2(0.5f, 0.5f));

                    Text empty = A2Kit.Label("EmptyLabel", cell, CampaignPick.EmptyLabel, 24, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                    UIBuilder.Box(empty.rectTransform, 0f, 0f, PortraitSize, 30f, new Vector2(0.5f, 0.5f));
                    empty.raycastTarget = false;
                }
            }

            _squadPower.text = App.Session.Profile.TeamPower().ToString();
        }

        /// <summary>
        /// The stage card's words: the stage, its dominant enemy aspect, the chapter's line, the wall chest and the wall's
        /// line, and the Primary's word and state. The same reads the old label did, worded through CampaignPick.
        /// </summary>
        private void RefreshCardA2()
        {
            StageDef stage = SelectedStage;
            ChapterDef chapter = ActiveChapter;
            if (chapter != null) _headerSubtitle.text = chapter.Subtitle;

            if (stage == null)
            {
                _stageCode.text = "";
                _stageName.text = "";
                _aspectName.text = "";
                _chestLine.text = "";
                _wallLine.text = "";
                return;
            }

            _stageCode.text = CampaignPick.StageCode(stage.DisplayCode);
            _stageName.text = CampaignPick.StageName(stage.Name, stage.IsBoss);

            Aspect aspect;
            if (TryDominantAspect(stage, out aspect))
            {
                _aspectDot.color = UITheme.AspectColor(aspect);
                _aspectName.text = CampaignPick.AspectLine(aspect.ToString());
            }
            else
            {
                _aspectDot.color = UITheme.TextDim;
                _aspectName.text = "";
            }

            WallChestView chest = WallChests.Preview(App.Session, stage);
            _chestLine.text = chest.Line;
            _chestLine.color = chest.Opened ? A2Kit.InkSoft : A2Kit.Ink;

            _wallLine.text = AnswerWalls.StatusLine(App.Session.Content, App.Session.Profile, stage);
            _wallLine.color = AnswerWalls.IsAnswered(App.Session.Content, App.Session.Profile, stage) ? A2Kit.GoodStroke : A2Kit.Ink;

            bool unlocked = App.Session.IsStageUnlocked(stage);
            bool cleared = App.Session.Profile.HasClearedStage(stage.Id);
            _enter.SetText(CampaignPick.EnterLabel(unlocked, cleared));
            _enter.Interactable = unlocked;
        }

        // ------------------------------------------------------------------ the stage path

        /// <summary>
        /// The stages as a winding path of round nodes between the two step arrows. One mark per node (CampaignPick.NodeState):
        /// cleared is green, the one you are on is larger and teal, an open stage is cream, a locked one is tan with a padlock
        /// where its number would be. Every node is a button that selects its stage, the arrows step, and the line between
        /// two nodes is green once the first of them is cleared.
        /// </summary>
        private void RefreshStepperA2()
        {
            for (int i = _stepper.childCount - 1; i >= 0; i--) Destroy(_stepper.GetChild(i).gameObject);

            ChapterDef chapter = ActiveChapter;
            if (chapter == null) return;
            int count = chapter.Stages.Count;

            UIButton prev = A2Chevron(CampaignPick.PrevName, "<", -A2ChevronX);
            prev.Interactable = _stageIndex > 0;
            prev.OnClick(delegate { StepStage(-1); });

            UIButton next = A2Chevron(CampaignPick.NextName, ">", A2ChevronX);
            next.Interactable = _stageIndex < count - 1;
            next.OnClick(delegate { StepStage(1); });

            RectTransform path = UIBuilder.Node("Path", _stepper);
            UIBuilder.FillParent(path, 0f);
            for (int s = 0; s + 1 < count; s++)
            {
                float x0 = CampaignPick.PathX(s, count, A2PathWidth), y0 = CampaignPick.PathY(s, A2PathAmplitude);
                float x1 = CampaignPick.PathX(s + 1, count, A2PathWidth), y1 = CampaignPick.PathY(s + 1, A2PathAmplitude);
                bool walked = App.Session.Profile.HasClearedStage(chapter.Stages[s].Id);
                A2Segment(path, "Line" + s, x0, y0, x1, y1, 18f, A2Kit.WithAlpha(A2Kit.InkDeep, 0.85f));
                A2Segment(path, "Core" + s, x0, y0, x1, y1, 9f, walked ? A2Kit.Good : A2Kit.Cream);
            }

            RectTransform strip = UIBuilder.Node("Pips", _stepper);
            UIBuilder.FillParent(strip, 0f);
            for (int s = 0; s < count; s++) BuildNodeA2(strip, s, count, chapter.Stages[s]);
        }

        /// <summary>One piece of the road: a flat bar between two node centres.</summary>
        private static void A2Segment(RectTransform parent, string name, float x0, float y0, float x1, float y1, float thickness, Color color)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            Image bar = UIBuilder.Img(name, parent, TextureLab.White, color);
            bar.raycastTarget = false;
            UIBuilder.Box(bar.rectTransform, (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, length, thickness, new Vector2(0.5f, 0.5f));
            bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        }

        private void BuildNodeA2(RectTransform strip, int s, int count, StageDef stage)
        {
            bool unlocked = App.Session.IsStageUnlocked(stage);
            bool cleared = App.Session.Profile.HasClearedStage(stage.Id);
            int state = CampaignPick.NodeState(s, _stageIndex, unlocked, cleared);
            float size = state == CampaignPick.NodeCurrent ? A2NodeCurrent : A2NodeSize;

            RectTransform pip = UIBuilder.Node("Pip" + s, strip);
            UIBuilder.Box(pip, CampaignPick.PathX(s, count, A2PathWidth), CampaignPick.PathY(s, A2PathAmplitude),
                          size, size, new Vector2(0.5f, 0.5f));

            Image bevel = UIBuilder.Img("Bevel", pip, TextureLab.Circle(128), A2Kit.InkDeep);
            UIBuilder.FillParent(bevel.rectTransform, 0f);

            Color fill = state == CampaignPick.NodeCurrent ? A2Kit.Teal
                       : state == CampaignPick.NodeCleared ? A2Kit.Good
                       : state == CampaignPick.NodeOpen ? A2Kit.Cream : A2Kit.CreamWell;
            Image face = UIBuilder.Img("Face", pip, TextureLab.Circle(128), fill);
            UIBuilder.FillParent(face.rectTransform, 3f, 3f, 3f, 8f);
            face.raycastTarget = true;

            if (CampaignPick.NodeShowsNumber(unlocked))
            {
                bool lit = state == CampaignPick.NodeCurrent;
                Text number = A2Kit.Label("N", face.rectTransform, (s + 1).ToString(), lit ? 40 : 34,
                                          lit ? A2Kit.TextOnDark : (state == CampaignPick.NodeCleared ? A2Kit.InkDeep : A2Kit.Ink),
                                          TextAnchor.MiddleCenter, A2Kit.Display);
                UIBuilder.FillParent(number.rectTransform, 0f);
                if (lit) UIBuilder.Shadowed(number, A2Kit.WithAlpha(A2Kit.InkDeep, 0.8f), 2f);
                number.raycastTarget = false;
            }
            else
            {
                Image padlock = UIBuilder.Img("Lock", face.rectTransform, Padlock(64), A2Kit.InkSoft);
                padlock.raycastTarget = false;
                UIBuilder.Box(padlock.rectTransform, 0f, 0f, size * 0.55f, size * 0.55f, new Vector2(0.5f, 0.5f));
            }

            Button button = pip.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            int captured = s;
            button.onClick.AddListener(delegate { SelectStage(captured); });
        }

        /// <summary>One step arrow: a cream round disc with a Lilita glyph, a full size hit, dimmed when there is no stage that way.</summary>
        private UIButton A2Chevron(string name, string glyph, float x)
        {
            UIButton handle = new UIButton();
            handle.Root = UIBuilder.Node(name, _stepper);
            UIBuilder.Box(handle.Root, x, 0f, A2ChevronSize, A2ChevronSize, new Vector2(0.5f, 0.5f));
            handle.Group = handle.Root.gameObject.AddComponent<CanvasGroup>();

            Image bevel = UIBuilder.Img("Bevel", handle.Root, TextureLab.Circle(128), A2Kit.InkDeep);
            UIBuilder.FillParent(bevel.rectTransform, 0f);
            Image face = UIBuilder.Img("Face", handle.Root, TextureLab.Circle(128), A2Kit.Cream);
            UIBuilder.FillParent(face.rectTransform, 3f, 3f, 3f, 8f);
            face.raycastTarget = true;

            handle.Label = A2Kit.Label("Glyph", face.rectTransform, glyph, 44, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.FillParent(handle.Label.rectTransform, 0f);
            handle.Label.raycastTarget = false;

            handle.Button = handle.Root.gameObject.AddComponent<Button>();
            handle.Button.targetGraphic = face;
            handle.Button.transition = Selectable.Transition.None;
            handle.Background = face;
            return handle;
        }
    }
}
