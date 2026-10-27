using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Session;
using Emberfall.UI.Summon;

namespace Emberfall.UI.Ceremony
{
    /// <summary>One thing the ceremony consumes: a portrait that lifts off its place on the page and flies to the centre.</summary>
    public struct CeremonyInput
    {
        public UnitDef Def;
        public int Stars;
        /// <summary>Where the portrait starts, in world space (the centre of its cell on the page).</summary>
        public Vector3 WorldFrom;
    }

    /// <summary>What the ceremony reveals. Every field is already decided by the game before Play is called.</summary>
    public sealed class CeremonyReveal
    {
        public HeroDef Hero;
        /// <summary>The look to show (the worn skin's, when the result is a hero already owned and dressed).</summary>
        public VisualDef Visual;
        public int Stars;
        public bool IsNew;
        /// <summary>The tag's word: CeremonyTiming.Tag.</summary>
        public string Tag;
        /// <summary>One short line under the tag's word, inside the tag.</summary>
        public string TagNote;
        /// <summary>The one Primary's label.</summary>
        public string ContinueLabel;
        /// <summary>F2: set for an ascension, null for a fusion. With it the hero is on stage from the first frame and
        /// the reveal is a promotion: a tier star, the before and after figures, and the talent the tier opens.</summary>
        public CeremonyAscension Ascension;
    }

    /// <summary>
    /// F2: what one ascension moved, every figure read by the page off the hero and the ascension preview, before and
    /// after the game took the step. The player only draws these; it works none of them out.
    /// </summary>
    public sealed class CeremonyAscension
    {
        public int FromTier;
        public int ToTier;
        /// <summary>How many tier stars the row draws: the highest tier there is.</summary>
        public int TierStars;
        public int TierLevelBefore;
        public int TierLevelAfter;
        public int TierCapBefore;
        public int TierCapAfter;
        public int PowerBefore;
        public int PowerAfter;
        /// <summary>The talent slot the new tier opens, 1 to 3, or 0 when it opens none.</summary>
        public int TalentSlot;
        public string TalentName;
    }

    /// <summary>
    /// THE CEREMONY PLAYER (F1): a reusable presenter for a result the game has already decided, over the A2 chrome.
    /// Charge (the inputs gather, the room tints to the result's aspect, the music ducks, one beat of near silence),
    /// Reveal (a flash, then the result with its idle loop, name, aspect and stars), Aftermath (one tag and one Primary,
    /// nothing else). The Commit part, the hold, belongs to the page and comes before Play (HoldToCommit).
    ///
    /// IT NEVER DECIDES ANYTHING. Like SummonSequence and the battle screen it is a player: it is handed the inputs and
    /// the result and poses itself from one clock, so a frozen time is an exact frame and a capture can photograph any
    /// beat. A tap after CeremonyTiming.SkipAfter jumps to the aftermath; nothing a tap does changes what was granted.
    ///
    /// Sound goes through ISummonAudio (SfxSummonAudio over the game's Sfx), the summon's existing beats and cues; no
    /// file is added.
    ///
    /// F2 ASCENSION reuses it with CeremonyReveal.Ascension set: the inputs are the spent copies, which dissolve into the
    /// hero; the hero is on stage from the first frame; at the flash a new tier star ignites in the star row with an
    /// aspect pulse (AscensionTiming.IgniteAt); a moment later the tier, the tier level (back to 1), the tier cap and the
    /// power turn from before to after and the talent the tier opens lights up (AscensionTiming.PromoteAt).
    /// </summary>
    public sealed class CeremonyPlayer : MonoBehaviour, IPointerClickHandler
    {
        private const float TileSize = 400f;
        private const float TileY = 120f;
        private const float InputSize = 110f;
        private const float StarSize = 54f;
        private const float StarGapPx = 12f;
        private const int MaxInputs = 12;

        // F2: the ascension's side plates, left and right of the tile, and its tier stars after the five gold ones.
        private const int MaxTierStars = 3;
        private const float TierStarGap = 26f;
        private const float SideWidth = 460f;
        private const float SideX = TileSize * 0.5f + 50f + SideWidth * 0.5f;
        private const float SideHead = 70f;
        private const float PromoRowHeight = 56f;
        private static readonly string[] PromoLabels = { "TIER", "TIER LEVEL", "TIER CAP", "POWER" };

        private RectTransform _root;
        private CanvasGroup _group;
        private Image _dim;
        private Image _tint;
        private Image _glow;
        private Image _core;
        private Image _ring;
        private RectTransform _inputsHost;
        private readonly List<RectTransform> _inputs = new List<RectTransform>();
        private readonly List<Vector2> _inputFrom = new List<Vector2>();

        private RectTransform _reveal;
        private RectTransform _tile;
        private Image _tileBack;
        private RectTransform _tileContent;
        private HeroIdleView _idle;
        private Text _name;
        private RectTransform _aspectRow;
        private RectTransform _aspectEmblem;
        private Text _aspectLabel;
        private readonly Image[] _stars = new Image[5];
        private RectTransform _starRow;

        // F2, ascension only; hidden on a fusion.
        private readonly Image[] _tierStars = new Image[MaxTierStars];
        private Image _pulse;
        private RectTransform _promo;
        private readonly Text[] _promoBefore = new Text[4];
        private readonly Text[] _promoArrow = new Text[4];
        private readonly Text[] _promoAfter = new Text[4];
        private RectTransform _talent;
        private Image _talentGlow;
        private Image _talentNode;
        private Image _talentRing;
        private Text _talentNumeral;
        private Text _talentName;
        private Text _talentState;
        private CeremonyAscension _ascension;
        private int _tierStarCount;

        private RectTransform _after;
        private CanvasGroup _afterGroup;
        private Image _tagFill;
        private Text _tagWord;
        private Text _tagNote;
        private UIButton _continue;

        private Image _flash;

        private CeremonyReveal _result;
        private ISummonAudio _audio;
        private Action _onContinue;
        private Color _aspect = Color.white;
        private bool _running;
        private bool _frozen;
        private float _time;
        private bool _hushFired;
        private bool _revealFired;
        private int _starsPinged;

        public bool Running { get { return _running; } }
        public float Time { get { return _time; } }
        public CeremonyPhase Phase { get { return CeremonyTiming.PhaseAt(_time); } }
        public bool HasIdleLoop { get { return _idle != null; } }
        public int InputCount { get { return _inputs.Count; } }
        public UIButton ContinueButton { get { return _continue; } }
        /// <summary>F2: whether the ceremony playing is an ascension.</summary>
        public bool IsAscension { get { return _ascension != null; } }
        /// <summary>R85: the aftermath tag the page handed in (NEW, DUPLICATE or ASCENDED), for the capture log.</summary>
        public string Tag { get { return _result != null ? _result.Tag : ""; } }

        // ================================================================ build

        /// <summary>Builds the player, hidden, filling parent. Its own canvas and raycaster, as SummonSequence has.</summary>
        public static CeremonyPlayer Build(RectTransform parent)
        {
            RectTransform root = UIBuilder.Node("Ceremony", parent);
            UIBuilder.FillParent(root, 0f);
            root.gameObject.AddComponent<Canvas>();
            root.gameObject.AddComponent<GraphicRaycaster>();
            CeremonyPlayer player = root.gameObject.AddComponent<CeremonyPlayer>();
            player.BuildParts(root);
            root.gameObject.SetActive(false);
            return player;
        }

        private void BuildParts(RectTransform root)
        {
            _root = root;
            _group = root.gameObject.AddComponent<CanvasGroup>();

            // The dim is the tap surface: it covers everything, so nothing under the ceremony can be pressed.
            _dim = root.gameObject.AddComponent<Image>();
            _dim.sprite = TextureLab.White;
            _dim.color = UITheme.WithAlpha(A2Kit.InkDeep, 0f);

            _tint = UIBuilder.Img("Tint", root, TextureLab.Glow(256, 0.7f), new Color(1f, 1f, 1f, 0f));
            UIBuilder.Box(_tint.rectTransform, 0f, TileY, 2600f, 2000f, new Vector2(0.5f, 0.5f));
            _tint.raycastTarget = false;

            _glow = Decor("Glow", root, TextureLab.Glow(256, 1.4f), 900f);
            _ring = Decor("Ring", root, TextureLab.Ring(256, 6), TileSize * 0.9f);
            _core = Decor("Core", root, TextureLab.Glow(128, 2.6f), 280f);

            _inputsHost = UIBuilder.Node("Inputs", root);
            UIBuilder.FillParent(_inputsHost, 0f);

            BuildReveal(root);
            BuildAftermath(root);

            _flash = UIBuilder.Img("Flash", root, TextureLab.White, new Color(1f, 1f, 1f, 0f));
            UIBuilder.FillParent(_flash.rectTransform, 0f);
            _flash.raycastTarget = false;
        }

        private static Image Decor(string name, Transform parent, Sprite sprite, float size)
        {
            Image image = UIBuilder.Img(name, parent, sprite, new Color(1f, 1f, 1f, 0f));
            UIBuilder.Box(image.rectTransform, 0f, TileY, size, size, new Vector2(0.5f, 0.5f));
            image.raycastTarget = false;
            return image;
        }

        private void BuildReveal(RectTransform root)
        {
            _reveal = UIBuilder.Node("Reveal", root);
            UIBuilder.FillParent(_reveal, 0f);

            // The result's tile: a square on the aspect colour, framed in ink, the way the A2 hero page draws a portrait.
            _tile = UIBuilder.Node("Tile", _reveal);
            UIBuilder.Box(_tile, 0f, TileY, TileSize, TileSize, new Vector2(0.5f, 0.5f));
            Image bevel = UIBuilder.Panel("Bevel", _tile, A2Kit.InkDeep, 22);
            UIBuilder.FillParent(bevel.rectTransform, 0f, 0f, 0f, -8f);
            bevel.raycastTarget = false;
            _tileBack = UIBuilder.Panel("Back", _tile, A2Kit.Ember, 22);
            UIBuilder.FillParent(_tileBack.rectTransform, 0f);
            _tileBack.raycastTarget = false;
            _tileContent = _tileBack.rectTransform;
            Image edge = UIBuilder.Frame("Edge", _tile, A2Kit.InkDeep, 22, 5);
            edge.raycastTarget = false;

            _name = A2Kit.Chunky("Name", _reveal, "", 78, A2Kit.TextOnDark, TextAnchor.MiddleCenter);
            UIBuilder.Box(_name.rectTransform, 0f, TileY - TileSize * 0.5f - 72f, 1400f, 96f, new Vector2(0.5f, 0.5f));
            _name.raycastTarget = false;

            _aspectRow = UIBuilder.Node("AspectRow", _reveal);
            UIBuilder.Box(_aspectRow, 0f, TileY - TileSize * 0.5f - 140f, 800f, 48f, new Vector2(0.5f, 0.5f));
            _aspectLabel = A2Kit.Label("Aspect", _aspectRow, "", 34, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.FillParent(_aspectLabel.rectTransform, 0f);
            UIBuilder.Shadowed(_aspectLabel, UITheme.WithAlpha(A2Kit.InkDeep, 0.8f), 2f);
            _aspectLabel.raycastTarget = false;

            RectTransform starRow = UIBuilder.Node("Stars", _reveal);
            _starRow = starRow;
            float rowWidth = StarSize * 5f + StarGapPx * 4f;
            UIBuilder.Box(starRow, 0f, TileY - TileSize * 0.5f - 204f, rowWidth, StarSize, new Vector2(0.5f, 0.5f));
            int tex = TextureLab.StarTexSize(StarSize);
            Sprite star = TextureLab.Star(tex);
            for (int i = 0; i < 5; i++)
            {
                _stars[i] = UIBuilder.Img("Star" + i, starRow, star, A2Kit.StarGold);
                UIBuilder.Box(_stars[i].rectTransform, -rowWidth * 0.5f + StarSize * 0.5f + i * (StarSize + StarGapPx), 0f,
                              StarSize, StarSize, new Vector2(0.5f, 0.5f));
                _stars[i].raycastTarget = false;
                UnityEngine.UI.Outline stroke = _stars[i].gameObject.AddComponent<UnityEngine.UI.Outline>();
                stroke.effectColor = A2Kit.InkDeep;
                stroke.effectDistance = new Vector2(2f, -2f);
            }

            // F2: the tier stars, in the aspect's colour after the five gold ones, and the pulse the new one ignites with.
            _pulse = UIBuilder.Img("Pulse", starRow, TextureLab.Ring(256, 10), new Color(1f, 1f, 1f, 0f));
            UIBuilder.Box(_pulse.rectTransform, 0f, 0f, StarSize * 2f, StarSize * 2f, new Vector2(0.5f, 0.5f));
            _pulse.raycastTarget = false;
            for (int j = 0; j < MaxTierStars; j++)
            {
                _tierStars[j] = UIBuilder.Img("TierStar" + j, starRow, star, Color.white);
                UIBuilder.Box(_tierStars[j].rectTransform, 0f, 0f, StarSize, StarSize, new Vector2(0.5f, 0.5f));
                _tierStars[j].raycastTarget = false;
                UnityEngine.UI.Outline stroke = _tierStars[j].gameObject.AddComponent<UnityEngine.UI.Outline>();
                stroke.effectColor = A2Kit.InkDeep;
                stroke.effectDistance = new Vector2(2f, -2f);
                _tierStars[j].gameObject.SetActive(false);
            }

            BuildPromotion(_reveal);
            BuildTalent(_reveal);
        }

        /// <summary>F2: a dark plate with a thin gold edge, the ground both side panels stand on.</summary>
        private static void SidePlate(RectTransform parent)
        {
            Image fill = UIBuilder.Panel("Plate", parent, UITheme.WithAlpha(A2Kit.InkDeep, 0.82f), 18);
            UIBuilder.FillParent(fill.rectTransform, 0f);
            fill.raycastTarget = false;
            Image edge = UIBuilder.Frame("Edge", parent, UITheme.WithAlpha(A2Kit.StarGold, 0.55f), 18, 3);
            edge.raycastTarget = false;
        }

        /// <summary>F2: the promotion plate left of the hero, four rows of before and after: tier, tier level, tier cap and
        /// power. The tier level is the one that goes down, and the power row beside it is what says that is a promotion.</summary>
        private void BuildPromotion(RectTransform parent)
        {
            _promo = UIBuilder.Node("Promotion", parent);
            float height = SideHead + PromoLabels.Length * PromoRowHeight + 22f;
            UIBuilder.Box(_promo, -SideX, TileY, SideWidth, height, new Vector2(0.5f, 0.5f));
            SidePlate(_promo);

            Text head = A2Kit.Chunky("Heading", _promo, "PROMOTION", 34, A2Kit.StarGold, TextAnchor.MiddleCenter);
            UIBuilder.Box(head.rectTransform, 0f, -12f, SideWidth - 40f, 50f, new Vector2(0.5f, 1f));

            for (int i = 0; i < PromoLabels.Length; i++)
            {
                float y = -(SideHead + i * PromoRowHeight);
                Text label = A2Kit.Label("Label" + i, _promo, PromoLabels[i], 26, UITheme.WithAlpha(A2Kit.TextOnDark, 0.72f),
                                         TextAnchor.MiddleLeft, A2Kit.BodyBold);
                UIBuilder.Box(label.rectTransform, 26f, y, 170f, PromoRowHeight, new Vector2(0f, 1f));

                _promoBefore[i] = A2Kit.Label("Before" + i, _promo, "", 32, A2Kit.TextOnDark, TextAnchor.MiddleRight, A2Kit.BodyBold);
                UIBuilder.Box(_promoBefore[i].rectTransform, 192f, y, 112f, PromoRowHeight, new Vector2(0f, 1f));
                UIBuilder.BestFit(_promoBefore[i], 20, 32);

                // The talent page's before and after mark: a hyphen between two numbers reads as a range.
                _promoArrow[i] = A2Kit.Label("Arrow" + i, _promo, "»", 30, UITheme.WithAlpha(A2Kit.TextOnDark, 0.72f),
                                             TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.Box(_promoArrow[i].rectTransform, 306f, y, 36f, PromoRowHeight, new Vector2(0f, 1f));

                _promoAfter[i] = A2Kit.Chunky("After" + i, _promo, "", 40, A2Kit.StarGold, TextAnchor.MiddleLeft);
                UIBuilder.Box(_promoAfter[i].rectTransform, 344f, y, 100f, PromoRowHeight, new Vector2(0f, 1f));
                // Pivot on the left middle, so the landing punch grows out of the mark rather than out of a corner.
                _promoAfter[i].rectTransform.pivot = new Vector2(0f, 0.5f);
                _promoAfter[i].rectTransform.anchoredPosition = new Vector2(344f, y - PromoRowHeight * 0.5f);
                UIBuilder.BestFit(_promoAfter[i], 22, 40);
            }
            SetNoRaycast(_promo);
            _promo.gameObject.SetActive(false);
        }

        /// <summary>F2: the talent plate right of the hero: the node the new tier opens, dark until the promotion lights it.</summary>
        private void BuildTalent(RectTransform parent)
        {
            _talent = UIBuilder.Node("Talent", parent);
            UIBuilder.Box(_talent, SideX, TileY, SideWidth, 220f, new Vector2(0.5f, 0.5f));
            SidePlate(_talent);

            Text head = A2Kit.Chunky("Heading", _talent, "NEW TALENT", 34, A2Kit.StarGold, TextAnchor.MiddleCenter);
            UIBuilder.Box(head.rectTransform, 0f, -12f, SideWidth - 40f, 50f, new Vector2(0.5f, 1f));

            _talentGlow = UIBuilder.Img("Glow", _talent, TextureLab.Glow(128, 1.6f), new Color(1f, 1f, 1f, 0f));
            // Centred on the node: the node is 110 square from (30, -(SideHead + 5)), the glow twice that.
            UIBuilder.Box(_talentGlow.rectTransform, 30f - 55f, -(SideHead + 5f) + 55f, 220f, 220f, new Vector2(0f, 1f));
            _talentNode = UIBuilder.Img("Node", _talent, TextureLab.Circle(128), A2Kit.InkSoft);
            UIBuilder.Box(_talentNode.rectTransform, 30f, -(SideHead + 5f), 110f, 110f, new Vector2(0f, 1f));
            _talentRing = UIBuilder.Img("Ring", _talentNode.rectTransform, TextureLab.Ring(128, 6), A2Kit.StarGold);
            UIBuilder.FillParent(_talentRing.rectTransform, -6f);
            _talentNumeral = A2Kit.Chunky("Numeral", _talentNode.rectTransform, "", 44, A2Kit.TextOnDark, TextAnchor.MiddleCenter);
            UIBuilder.FillParent(_talentNumeral.rectTransform, 0f);

            _talentName = A2Kit.Chunky("Name", _talent, "", 32, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Box(_talentName.rectTransform, 164f, -(SideHead + 2f), SideWidth - 184f, 66f, new Vector2(0f, 1f));
            UIBuilder.BestFit(_talentName, 20, 32);
            _talentState = A2Kit.Label("State", _talent, "", 26, A2Kit.TextOnDark, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(_talentState.rectTransform, 164f, -(SideHead + 70f), SideWidth - 184f, 40f, new Vector2(0f, 1f));

            SetNoRaycast(_talent);
            _talent.gameObject.SetActive(false);
        }

        /// <summary>Places the five gold stars and, for an ascension, the tier stars after them, centred as one row. With
        /// no tier stars the gold ones sit exactly where they always have.</summary>
        private void LayoutStars(int tierStars)
        {
            float gold = StarSize * 5f + StarGapPx * 4f;
            float extra = tierStars > 0 ? TierStarGap + tierStars * StarSize + (tierStars - 1) * StarGapPx : 0f;
            float left = -(gold + extra) * 0.5f;
            for (int i = 0; i < 5; i++)
                _stars[i].rectTransform.anchoredPosition = new Vector2(left + StarSize * 0.5f + i * (StarSize + StarGapPx), 0f);
            for (int j = 0; j < MaxTierStars; j++)
            {
                _tierStars[j].gameObject.SetActive(j < tierStars);
                _tierStars[j].rectTransform.anchoredPosition =
                    new Vector2(left + gold + TierStarGap + StarSize * 0.5f + j * (StarSize + StarGapPx), 0f);
            }
            _tierStarCount = tierStars;
        }

        private void BuildAftermath(RectTransform root)
        {
            _after = UIBuilder.Node("Aftermath", root);
            UIBuilder.FillParent(_after, 0f);
            _afterGroup = _after.gameObject.AddComponent<CanvasGroup>();

            // The tag: a chunky plate over the tile's top edge. NEW in the kit's green, DUPLICATE in star gold.
            RectTransform tag = UIBuilder.Node("Tag", _after);
            UIBuilder.Box(tag, 0f, TileY + TileSize * 0.5f + 66f, 380f, 96f, new Vector2(0.5f, 0.5f));
            Image tagBevel = UIBuilder.Panel("Bevel", tag, A2Kit.InkDeep, 18);
            UIBuilder.FillParent(tagBevel.rectTransform, 0f, 0f, 0f, -6f);
            tagBevel.raycastTarget = false;
            _tagFill = UIBuilder.Panel("Fill", tag, A2Kit.Good, 18);
            UIBuilder.FillParent(_tagFill.rectTransform, 0f);
            _tagFill.raycastTarget = false;
            Image tagEdge = UIBuilder.Frame("Edge", tag, A2Kit.InkDeep, 18, 3);
            tagEdge.raycastTarget = false;
            _tagWord = A2Kit.Chunky("Word", tag, "", 44, A2Kit.TextOnDark, TextAnchor.MiddleCenter);
            UIBuilder.FillParent(_tagWord.rectTransform, 8f, 6f, 8f, 40f);
            _tagWord.raycastTarget = false;
            _tagNote = A2Kit.Label("Note", tag, "", 22, A2Kit.InkDeep, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.FillParent(_tagNote.rectTransform, 8f, 56f, 8f, 10f);
            _tagNote.raycastTarget = false;

            _continue = A2Kit.Button("Continue", _after, "CONTINUE", 44, A2ButtonKind.Primary);
            UIBuilder.Box(_continue.Root, 0f, 36f, 520f, 104f, new Vector2(0.5f, 0f));
            _continue.OnClick(Continue);
        }

        // ================================================================ play

        /// <summary>
        /// Plays a decided result. inputs are the things spent (at most MaxInputs are drawn); audio may be null.
        /// onContinue runs when the player presses the one Primary; the ceremony is hidden first.
        /// </summary>
        public void Play(List<CeremonyInput> inputs, CeremonyReveal result, ISummonAudio audio, Action onContinue)
        {
            _result = result;
            _audio = audio;
            _onContinue = onContinue;
            _aspect = A2Kit.AspectFill(result.Hero.Aspect);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _group.alpha = 1f;
            _frozen = false;
            _time = 0f;
            _hushFired = false;
            _revealFired = false;
            _starsPinged = 0;
            _running = true;

            LoadInputs(inputs);
            LoadResult(result);

            Beat(SummonBeat.Press, 0);
            Beat(SummonBeat.BuildupStart, 0);
            if (App != null && App.Audio != null)
                App.Audio.Duck("ceremony", CeremonyTiming.FlashAt);
            Pose();
        }

        private static Emberfall.Game.GameApp App { get { return Emberfall.Game.GameApp.Instance; } }

        /// <summary>Hides at once without calling back. For the page going away mid-ceremony: the result is already
        /// granted and saved, so nothing is lost by not finishing.</summary>
        public void Abort()
        {
            if (_running) Beat(SummonBeat.Skip, 0);
            _running = false;
            _onContinue = null;
            ReleaseIdle();
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void LoadInputs(List<CeremonyInput> inputs)
        {
            for (int i = _inputsHost.childCount - 1; i >= 0; i--) Destroy(_inputsHost.GetChild(i).gameObject);
            _inputs.Clear();
            _inputFrom.Clear();
            if (inputs == null) return;
            Rect bounds = _root.rect;
            for (int i = 0; i < inputs.Count && i < MaxInputs; i++)
            {
                CeremonyInput input = inputs[i];
                if (input.Def == null) continue;
                RectTransform face = EmberforgeUI.PortraitFrame("Input" + i, _inputsHost, input.Def, input.Stars, InputSize);
                face.anchorMin = face.anchorMax = new Vector2(0.5f, 0.5f);
                face.pivot = new Vector2(0.5f, 0.5f);
                // From the cell on the page, kept on the screen: a cell scrolled out of the well starts at the edge.
                Vector3 local = _root.InverseTransformPoint(input.WorldFrom);
                Vector2 from = new Vector2(
                    Mathf.Clamp(local.x, bounds.xMin + InputSize, bounds.xMax - InputSize),
                    Mathf.Clamp(local.y, bounds.yMin + InputSize, bounds.yMax - InputSize));
                SetNoRaycast(face);
                _inputs.Add(face);
                _inputFrom.Add(from);
            }
        }

        private static void SetNoRaycast(RectTransform rect)
        {
            Graphic[] graphics = rect.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++) graphics[i].raycastTarget = false;
        }

        private void LoadResult(CeremonyReveal result)
        {
            HeroDef def = result.Hero;
            ReleaseIdle();
            for (int i = _tileContent.childCount - 1; i >= 0; i--) Destroy(_tileContent.GetChild(i).gameObject);
            _tileBack.color = _aspect;

            // The idle loop where the hero has one; otherwise the portrait the rest of the game draws, which for a hero
            // with no drawn art is the tinted mannequin. Nothing is said about which it is.
            VisualDef visual = result.Visual ?? def.Visual;
            bool pending = visual == null || visual.SpritePending;
            if (HeroIdlePick.WantsLoop(HeroIdleSwitch.Enabled, pending, false))
            {
                _idle = HeroIdleView.TryBuild(_tileContent, def.Id, visual, 6f);
                if (_idle != null) _idle.AddBackdrop(def.Aspect);
            }
            if (_idle == null)
            {
                RectTransform face = EmberforgeUI.PortraitFrame("Face", _tileContent, def, result.Stars, TileSize - 70f);
                face.anchorMin = face.anchorMax = face.pivot = new Vector2(0.5f, 0.5f);
                face.anchoredPosition = Vector2.zero;
                SetNoRaycast(face);
            }

            _name.text = def.Name;
            _aspectLabel.text = AspectChart.DisplayName(def.Aspect).ToUpperInvariant() + "   -   " + UITheme.RoleName(def.Role);
            if (_aspectEmblem != null) Destroy(_aspectEmblem.gameObject);
            _aspectEmblem = A2Kit.Emblem("Emblem", _aspectRow, def.Aspect, 44f);
            float half = _aspectLabel.preferredWidth * 0.5f;
            _aspectEmblem.anchorMin = _aspectEmblem.anchorMax = _aspectEmblem.pivot = new Vector2(0.5f, 0.5f);
            _aspectEmblem.anchoredPosition = new Vector2(-half - 34f, 0f);

            for (int i = 0; i < 5; i++) _stars[i].gameObject.SetActive(i < result.Stars);
            LoadAscension(result.Ascension);

            _tagWord.text = result.Tag;
            _tagNote.text = result.TagNote ?? "";
            _tagFill.color = result.IsNew ? A2Kit.Good : A2Kit.StarGold;
            _continue.SetText(string.IsNullOrEmpty(result.ContinueLabel) ? "CONTINUE" : result.ContinueLabel);
        }

        /// <summary>F2: fills the tier stars and the two side plates from the figures the page handed in, or hides them all
        /// for a fusion, which is then drawn exactly as before.</summary>
        private void LoadAscension(CeremonyAscension ascension)
        {
            _ascension = ascension;
            bool on = ascension != null;
            // A fusion's inputs gather behind a reveal that is not there yet; an ascension's hero is on stage from the
            // first frame, so its copies are drawn over it, and are seen to sink into it rather than vanish behind it.
            bool inputsOver = _inputsHost.GetSiblingIndex() > _reveal.GetSiblingIndex();
            if (on && !inputsOver) _reveal.SetSiblingIndex(_inputsHost.GetSiblingIndex());
            else if (!on && inputsOver) _inputsHost.SetSiblingIndex(_reveal.GetSiblingIndex());
            LayoutStars(on ? Mathf.Clamp(ascension.TierStars, 0, MaxTierStars) : 0);
            _promo.gameObject.SetActive(on);
            bool talent = on && ascension.TalentSlot > 0 && !string.IsNullOrEmpty(ascension.TalentName);
            _talent.gameObject.SetActive(talent);
            _pulse.color = new Color(1f, 1f, 1f, 0f);
            if (!on) return;

            SetPromoRow(0, ascension.FromTier.ToString(), ascension.ToTier.ToString());
            SetPromoRow(1, ascension.TierLevelBefore.ToString(), ascension.TierLevelAfter.ToString());
            SetPromoRow(2, ascension.TierCapBefore.ToString(), ascension.TierCapAfter.ToString());
            SetPromoRow(3, ascension.PowerBefore.ToString("N0", CultureInfo.InvariantCulture),
                        ascension.PowerAfter.ToString("N0", CultureInfo.InvariantCulture));

            if (talent)
            {
                _talentNumeral.text = Roman(ascension.TalentSlot);
                _talentName.text = ascension.TalentName.ToUpperInvariant();
            }
        }

        private void SetPromoRow(int row, string before, string after)
        {
            _promoBefore[row].text = before;
            _promoAfter[row].text = after;
        }

        private static string Roman(int n)
        {
            switch (n)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
            }
            return n.ToString(CultureInfo.InvariantCulture);
        }

        private void ReleaseIdle()
        {
            if (_idle != null) _idle.Release();
            _idle = null;
        }

        // ================================================================ clock

        private void Update()
        {
            if (!_running) return;
            if (!_frozen)
            {
                _time += UnityEngine.Time.unscaledDeltaTime;
                TickAudio();
            }
            Pose();
        }

        private void TickAudio()
        {
            if (!_hushFired && _time >= CeremonyTiming.HushStart)
            {
                // The charge loop stops here, not at the flash: this is the beat of near silence before the reveal.
                _hushFired = true;
                Beat(SummonBeat.Flash, 0);
            }
            if (!_revealFired && _time >= CeremonyTiming.FlashPeak)
            {
                _revealFired = true;
                Beat(SummonBeat.Reveal, 0);
            }
            // A fusion stamps its stars one by one; an ascension rings once, for the one tier star that ignites.
            if (_ascension != null)
            {
                if (_starsPinged == 0 && AscensionTiming.Ignited(_time))
                {
                    Beat(SummonBeat.StarPing, 4);
                    _starsPinged = 1;
                }
                return;
            }
            int due = CeremonyTiming.StarsShown(_time, _result.Stars);
            while (_starsPinged < due)
            {
                Beat(SummonBeat.StarPing, _starsPinged);
                _starsPinged++;
            }
        }

        private void Beat(SummonBeat beat, int index)
        {
            if (_audio == null || _frozen) return;
            _audio.Play(beat, _result != null ? _result.Stars : 5, index);
        }

        // ================================================================ input

        /// <summary>A tap on the ceremony skips to the aftermath, once CeremonyTiming.CanSkip allows it.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            Skip();
        }

        public void Skip()
        {
            if (!_running || !CeremonyTiming.CanSkip(_time)) return;
            Beat(SummonBeat.Skip, 0);
            _hushFired = true;
            if (!_revealFired)
            {
                _revealFired = true;
                Beat(SummonBeat.Reveal, 0);
            }
            _starsPinged = _ascension != null ? 1 : _result.Stars;
            _time = CeremonyTiming.AftermathAt;
            Pose();
        }

        /// <summary>The one Primary: hides the ceremony and hands back to the page. Only from the aftermath.</summary>
        public void Continue()
        {
            if (!_running || _time < CeremonyTiming.AftermathAt) return;
            Action done = _onContinue;
            _onContinue = null;
            _running = false;
            ReleaseIdle();
            _root.gameObject.SetActive(false);
            if (done != null) done();
        }

        // ================================================================ pose

        private void Pose()
        {
            float t = _time;

            // The room: dark first, then the aspect's colour rising behind the centre.
            _dim.color = UITheme.WithAlpha(A2Kit.InkDeep, 0.93f * Ease.InOut(t / 0.35f));
            float tint = Ease.InOut((t - 0.15f) / (CeremonyTiming.GatherEnd - 0.15f));
            float tintAfter = t >= CeremonyTiming.FlashPeak ? 0.75f : 1f;
            _tint.color = UITheme.WithAlpha(_aspect, 0.55f * tint * tintAfter);

            // The charge: a glow and a ring that gather as the inputs arrive, then breathe once in the hush.
            float gather = Ease.InOut((t - CeremonyTiming.LiftEnd) / (CeremonyTiming.GatherEnd - CeremonyTiming.LiftEnd));
            float hush = CeremonyTiming.InHush(t)
                ? Mathf.Sin((t - CeremonyTiming.HushStart) / (CeremonyTiming.FlashAt - CeremonyTiming.HushStart) * Mathf.PI)
                : 0f;
            bool before = t < CeremonyTiming.FlashPeak;
            float charge = Ease.Out(t / CeremonyTiming.GatherEnd);
            SetImage(_glow, _aspect, before ? 0.85f * charge : 0.6f, before ? 0.35f + 0.65f * charge + 0.06f * hush : 1.15f);
            SetImage(_ring, Color.white, before ? 0.55f * gather * (1f - 0.5f * hush) : 0f, before ? 1.3f - 0.4f * gather - 0.1f * hush : 1f);
            SetImage(_core, Color.white, before ? 0.9f * gather + 0.1f * hush : 0f, before ? 0.5f + 0.6f * gather + 0.25f * hush : 1f);

            PoseInputs(t);

            // The flash: up fast to white, the result already in place behind it, then away.
            float flash = 0f;
            if (t >= CeremonyTiming.FlashAt && t < CeremonyTiming.FlashPeak)
                flash = Ease.Out((t - CeremonyTiming.FlashAt) / (CeremonyTiming.FlashPeak - CeremonyTiming.FlashAt));
            else if (t >= CeremonyTiming.FlashPeak && t < CeremonyTiming.FlashEnd)
                flash = 1f - Ease.InOut((t - CeremonyTiming.FlashPeak) / (CeremonyTiming.FlashEnd - CeremonyTiming.FlashPeak));
            _flash.color = new Color(1f, 1f, 1f, (_ascension != null ? AscensionTiming.FlashAlpha : 0.95f) * flash);

            // The reveal.
            if (_ascension != null) PoseAscension(t);
            else
            {
                bool shown = t >= CeremonyTiming.FlashPeak;
                _tile.gameObject.SetActive(shown);
                // An ascension fades its tile in; a fusion after one on the same player must not inherit that fade.
                if (_tile.GetComponent<CanvasGroup>() != null) SetGroupAlpha(_tile, 1f);
                if (shown)
                {
                    float land = Ease.OutBack((t - CeremonyTiming.FlashPeak) / 0.45f);
                    float s = 0.82f + 0.18f * land;
                    _tile.localScale = new Vector3(s, s, 1f);
                }
                PoseText(_name.rectTransform, t, CeremonyTiming.NameAt, TileY - TileSize * 0.5f - 72f);
                PoseText(_aspectRow, t, CeremonyTiming.AspectAt, TileY - TileSize * 0.5f - 140f);
                int starCount = CeremonyTiming.StarsShown(t, _result != null ? _result.Stars : 0);
                for (int i = 0; i < 5; i++)
                {
                    bool on = i < starCount;
                    float stampAt = CeremonyTiming.StarsAt + i * CeremonyTiming.StarGap;
                    float k = Mathf.Clamp01((t - stampAt) / 0.16f);
                    float scale = on ? 1.45f - 0.45f * Ease.Out(k) : 1f;
                    _stars[i].color = UITheme.WithAlpha(A2Kit.StarGold, on ? 1f : 0f);
                    _stars[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
                }
            }

            // The aftermath: the tag and the one Primary. Only then can anything be pressed.
            float after = Ease.InOut((t - CeremonyTiming.AftermathAt) / 0.25f);
            _afterGroup.alpha = after;
            bool live = t >= CeremonyTiming.AftermathAt;
            _afterGroup.interactable = live;
            _afterGroup.blocksRaycasts = live;
        }

        /// <summary>
        /// F2: the ascension's reveal. The hero is on stage from the first frame, with its name, aspect, five gold stars, the
        /// tier stars it already has and the before figures. The spent copies dissolve into it (PoseInputs). At the flash
        /// the new tier star ignites with an aspect pulse and the tile swells once; a moment later every figure turns to
        /// its after value and the talent the tier opens lights up.
        /// </summary>
        private void PoseAscension(float t)
        {
            CeremonyAscension a = _ascension;
            float stage = Ease.Out(t / AscensionTiming.StageIn);
            float ignite = t - AscensionTiming.IgniteAt;
            float promote = t - AscensionTiming.PromoteAt;

            _tile.gameObject.SetActive(true);
            float swell = ignite >= 0f && ignite < 0.5f ? Mathf.Sin(ignite / 0.5f * Mathf.PI) : 0f;
            float s = 0.9f + 0.1f * stage + 0.07f * swell;
            _tile.localScale = new Vector3(s, s, 1f);
            SetGroupAlpha(_tile, stage);

            PoseText(_name.rectTransform, t, 0.05f, TileY - TileSize * 0.5f - 72f);
            PoseText(_aspectRow, t, 0.12f, TileY - TileSize * 0.5f - 140f);
            for (int i = 0; i < 5; i++)
            {
                _stars[i].color = UITheme.WithAlpha(A2Kit.StarGold, stage);
                _stars[i].rectTransform.localScale = Vector3.one;
            }

            // The tier stars: the ones already held lit from the start, the new one dark until it ignites.
            Color lit = Color.Lerp(_aspect, Color.white, 0.3f);
            int newest = -1;
            for (int j = 0; j < _tierStarCount; j++)
            {
                bool igniting = j >= a.FromTier && j < a.ToTier;
                bool on = j < a.FromTier || (igniting && AscensionTiming.Ignited(t));
                if (igniting) newest = j;
                float k = igniting && on ? Mathf.Clamp01(ignite / 0.3f) : 1f;
                float scale = igniting && on ? 1.9f - 0.9f * Ease.Out(k) : 1f;
                _tierStars[j].color = on ? UITheme.WithAlpha(lit, stage) : UITheme.WithAlpha(Color.white, 0.22f * stage);
                _tierStars[j].rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            // The aspect pulse: a ring that leaves the new star and widens out.
            if (newest >= 0 && ignite >= 0f && ignite < 0.6f)
            {
                float p = ignite / 0.6f;
                _pulse.rectTransform.anchoredPosition = _tierStars[newest].rectTransform.anchoredPosition;
                SetImage(_pulse, lit, 0.9f * (1f - p), 0.6f + 2.4f * Ease.Out(p));
            }
            else _pulse.color = UITheme.WithAlpha(lit, 0f);

            // The figures: before from the start, the mark and the after value land at the promotion with one punch.
            SetGroupAlpha(_promo, Ease.Out((t - 0.15f) / 0.25f));
            float land = promote >= 0f ? Ease.Out(promote / 0.22f) : 0f;
            float punch = promote >= 0f ? 1.35f - 0.35f * Ease.Out(promote / 0.25f) : 1f;
            for (int i = 0; i < _promoAfter.Length; i++)
            {
                _promoArrow[i].color = UITheme.WithAlpha(A2Kit.TextOnDark, 0.72f * land);
                _promoAfter[i].color = UITheme.WithAlpha(A2Kit.StarGold, land);
                _promoAfter[i].rectTransform.localScale = new Vector3(punch, punch, 1f);
            }

            // The talent the tier opens: dark and named before, lit in the aspect's colour at the promotion.
            if (_talent.gameObject.activeSelf)
            {
                SetGroupAlpha(_talent, Ease.Out((t - 0.15f) / 0.25f));
                bool open = AscensionTiming.Promoted(t);
                float glow = open ? 1f - 0.5f * Ease.InOut(promote / 0.6f) : 0f;
                _talentGlow.color = UITheme.WithAlpha(lit, 0.9f * glow);
                _talentNode.color = open ? _aspect : A2Kit.InkSoft;
                float nodeScale = open ? punch : 1f;
                _talentNode.rectTransform.localScale = new Vector3(nodeScale, nodeScale, 1f);
                _talentRing.color = UITheme.WithAlpha(A2Kit.StarGold, open ? 1f : 0.35f);
                _talentNumeral.color = UITheme.WithAlpha(A2Kit.TextOnDark, open ? 1f : 0.45f);
                _talentName.color = UITheme.WithAlpha(A2Kit.TextOnDark, open ? 1f : 0.55f);
                _talentState.text = open ? "UNLOCKED" : "OPENS AT TIER " + a.ToTier;
                _talentState.color = open ? A2Kit.Good : UITheme.WithAlpha(A2Kit.TextOnDark, 0.55f);
            }
        }

        private void PoseInputs(float t)
        {
            Vector2 centre = new Vector2(0f, TileY);
            int n = _inputs.Count;
            for (int i = 0; i < n; i++)
            {
                RectTransform face = _inputs[i];
                // A small stagger, so a pile of bodies leaves as a stream rather than one block.
                float delay = n > 1 ? 0.18f * i / (n - 1) : 0f;
                float lift = Ease.Out((t - delay * 0.5f) / CeremonyTiming.LiftEnd);
                float go = Ease.InOut((t - CeremonyTiming.LiftEnd - delay) / (CeremonyTiming.GatherEnd - CeremonyTiming.LiftEnd - 0.18f));
                Vector2 lifted = _inputFrom[i] + new Vector2(0f, 46f * lift);
                face.anchoredPosition = Vector2.Lerp(lifted, centre, go);
                float scale = Mathf.Lerp(1f + 0.18f * lift, 0.3f, go);
                face.localScale = new Vector3(scale, scale, 1f);
                float alpha = 1f - Mathf.Clamp01((go - 0.7f) / 0.3f);
                SetGroupAlpha(face, t < 0f ? 0f : alpha);
                face.gameObject.SetActive(alpha > 0.001f);
            }
        }

        private static void PoseText(RectTransform rect, float t, float at, float y)
        {
            float k = Ease.Out((t - at) / 0.22f);
            rect.anchoredPosition = new Vector2(0f, y - 24f * (1f - k));
            SetGroupAlpha(rect, k);
        }

        private static void SetImage(Image image, Color color, float alpha, float scale)
        {
            image.color = UITheme.WithAlpha(color, Mathf.Clamp01(alpha));
            image.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        private static void SetGroupAlpha(RectTransform rect, float alpha)
        {
            CanvasGroup group = rect.GetComponent<CanvasGroup>();
            if (group == null) group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = alpha;
        }

        private static class Ease
        {
            public static float Out(float k) { k = Mathf.Clamp01(k); float i = 1f - k; return 1f - i * i * i; }
            public static float InOut(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
            public static float OutBack(float k)
            {
                k = Mathf.Clamp01(k);
                const float c = 1.7f;
                float m = k - 1f;
                return 1f + (c + 1f) * m * m * m + c * m * m;
            }
        }

        // ================================================================ capture

        /// <summary>Holds the ceremony at an exact time on its own clock, for the capture harness. No sound plays while
        /// frozen. Unfreeze with Freeze(false).</summary>
        public void FreezeAt(float time)
        {
            _frozen = true;
            _time = Mathf.Max(0f, time);
            Pose();
        }

        public void Freeze(bool frozen)
        {
            _frozen = frozen;
        }
    }
}
