using System;
using System.Collections.Generic;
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
    /// file is added. F2 Ascension reuses this with its own inputs and result.
    /// </summary>
    public sealed class CeremonyPlayer : MonoBehaviour, IPointerClickHandler
    {
        private const float TileSize = 400f;
        private const float TileY = 120f;
        private const float InputSize = 110f;
        private const float StarSize = 54f;
        private const float StarGapPx = 12f;
        private const int MaxInputs = 12;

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

            _tagWord.text = result.Tag;
            _tagNote.text = result.TagNote ?? "";
            _tagFill.color = result.IsNew ? A2Kit.Good : A2Kit.StarGold;
            _continue.SetText(string.IsNullOrEmpty(result.ContinueLabel) ? "CONTINUE" : result.ContinueLabel);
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
            _starsPinged = _result.Stars;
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
            _flash.color = new Color(1f, 1f, 1f, 0.95f * flash);

            // The reveal.
            bool shown = t >= CeremonyTiming.FlashPeak;
            _tile.gameObject.SetActive(shown);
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

            // The aftermath: the tag and the one Primary. Only then can anything be pressed.
            float after = Ease.InOut((t - CeremonyTiming.AftermathAt) / 0.25f);
            _afterGroup.alpha = after;
            bool live = t >= CeremonyTiming.AftermathAt;
            _afterGroup.interactable = live;
            _afterGroup.blocksRaycasts = live;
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
