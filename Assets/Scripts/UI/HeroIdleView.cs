using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Battle;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.UI
{
    /// <summary>
    /// THE HERO IDLE TILE (R71): the hero's battle idle loop, played inside the A2 Hero Detail portrait tile. One RawImage shows
    /// the idle sheet and this writes its uvRect to the frame's cell, so a single texture and no per-frame allocation carry the
    /// whole loop (the same flipbook the battle quad plays, drawn on a uGUI node).
    ///
    /// THE CLIP IS THE BATTLE'S. The loader is BattleAssets.UnitAnimClip(sprite, "idle"), read only. The loop timing is a
    /// read-only copy of SpriteAnimator.Update and ApplyFrame (HeroIdlePick holds the maths): SpriteAnimator writes into a quad
    /// material, so it cannot drive a RawImage without being edited, and that class is not to change. The copy steps the clip time
    /// by fps times the clip's playback speed and wraps the frame at the clip length, as the looping branch there does.
    ///
    /// NEVER AN EMPTY TILE. TryBuild returns null for a missing or failing clip (one warning, naming the hero and the path) and
    /// the screen builds the still portrait it always had. Pending heroes never get here.
    ///
    /// THE FIT (R73). When Tools/hero-idle-fit.py has measured the sprite (HeroIdleFit), the figure's real opaque height, not the
    /// cell's, fills about 85 percent of the tile, the feet stand on the tile foot line, the figure's own centre sits on the tile
    /// centre and a soft dark ellipse lies under the feet with a gentle radial lift behind the figure. A sprite with no entry, or
    /// HeroIdleSwitch.Fit off, keeps the R71 tile exactly.
    ///
    /// MEMORY. Only the hero on screen has its idle sheet referenced by this view; Release drops the texture and the clip when the
    /// screen hides or the node is destroyed. BattleAssets keeps its own clip cache for the battle, which this does not touch.
    /// </summary>
    public sealed class HeroIdleView : MonoBehaviour
    {
        /// <summary>Empty space kept above the figure and under the feet, in canvas units.</summary>
        private const float Margin = 14f;

        private static readonly HashSet<string> Warned = new HashSet<string>();

        private RectTransform _tile;
        private RectTransform _cell;
        private RectTransform _shadow;
        private RectTransform _lift;
        private RectTransform _backdrop;
        private Vector2 _backdropSize;
        private HeroIdleFit.Margins _margins;
        private bool _fit;
        private static bool _fitLoaded;
        private RawImage _raw;
        private SpriteAnimClip _clip;
        private bool _mirror;
        private float _foot;
        private float _frameTime;
        private int _shown = -1;
        private float _laidW = -1f;
        private float _laidH = -1f;

        /// <summary>Seconds this view has been ticked since it was built. Read by the capture probe.</summary>
        public float Age { get; private set; }

        /// <summary>Times the loop has wrapped past its last frame. Read by the capture probe.</summary>
        public int Wraps { get; private set; }

        /// <summary>The frame within the clip now on the RawImage (0 .. FrameCount - 1).</summary>
        public int LocalFrame { get; private set; }

        public int FrameCount { get { return _clip != null ? _clip.FrameCount : 0; } }

        /// <summary>One play-through, in seconds.</summary>
        public float Duration { get { return _clip != null ? HeroIdlePick.Duration(_clip.FrameCount, _clip.Fps, _clip.PlaybackSpeed) : 0f; } }

        /// <summary>The cell the RawImage shows. A mirrored sprite has a negative width.</summary>
        public Rect UvRect { get { return _raw != null ? _raw.uvRect : new Rect(); } }

        public Texture IdleTexture { get { return _raw != null ? _raw.texture : null; } }

        public bool Released { get { return _clip == null; } }

        /// <summary>
        /// Builds the idle tile on tile (the portrait panel) for this look, or returns null and leaves tile untouched when the clip
        /// cannot play. The node covers the tile inside its frame, clips to it, and sits where the caller puts it in the sibling order.
        /// </summary>
        public static HeroIdleView TryBuild(RectTransform tile, string heroId, VisualDef visual, float inset)
        {
            if (tile == null || visual == null) return null;
            string sprite = visual.Sprite;
            string path = "Sprites/Units/" + sprite + "_" + BattleClips.Idle;
            SpriteAnimClip clip = string.IsNullOrEmpty(sprite) ? null : BattleAssets.UnitAnimClip(sprite, BattleClips.Idle);
            if (clip == null || clip.Texture == null || clip.FrameCount <= 0 || clip.Columns <= 0 || clip.Rows <= 0 || clip.Fps <= 0f)
            {
                if (Warned.Add(heroId + "|" + path))
                    Debug.LogWarning("Emberfall: hero " + heroId + " has no playable idle clip at " + path + "; the Hero Detail tile keeps the still portrait.");
                return null;
            }

            RectTransform node = UIBuilder.Node("HeroIdle", tile);
            UIBuilder.FillParent(node, inset);
            node.gameObject.AddComponent<RectMask2D>();
            HeroIdleFit.Margins margins = new HeroIdleFit.Margins();
            bool fit = HeroIdleSwitch.Fit && FitFor(sprite, out margins);
            RectTransform lift = null;
            RectTransform shadow = null;
            if (fit)
            {
                lift = GroundImage("Lift", node, TextureLab.Glow(128, 1.3f), new Color(1f, 1f, 1f, LiftAlpha));
                shadow = GroundImage("Shadow", node, TextureLab.Glow(128, 1.35f), new Color(0f, 0f, 0f, ShadowAlpha));
            }
            RectTransform cell = UIBuilder.Node("IdleCell", node);
            RawImage raw = cell.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.texture = clip.Texture;
            raw.color = string.IsNullOrEmpty(visual.SkinTint) ? Color.white : UITheme.Hex(visual.SkinTint);

            HeroIdleView view = node.gameObject.AddComponent<HeroIdleView>();
            view._tile = node;
            view._cell = cell;
            view._raw = raw;
            view._clip = clip;
            view._fit = fit;
            view._margins = margins;
            view._lift = lift;
            view._shadow = shadow;
            view._mirror = visual.SpriteMirror;
            view._foot = HeroIdlePick.Foot(clip.FootFraction, visual.SpriteFootFraction);
            view.Show(0);
            return view;
        }

        /// <summary>
        /// R76: the painted backdrop of the hero's aspect behind the figure (UIKit/bg), covering the tile and cropped by its mask,
        /// with a black wash over it so the figure keeps standing out. It goes under the lift, the shadow and the cell, so the R73
        /// fit and ground are kept as they were. Does nothing (the flat aspect colour of the tile shows) with the backdrop switch
        /// or the kit off, or when the file is missing.
        /// </summary>
        public void AddBackdrop(Aspect aspect)
        {
            string key = HeroIdlePick.BackdropKey(aspect);
            Sprite sprite = key == null ? null : UiKit.Get(key);
            if (sprite == null || _tile == null) return;
            RectTransform back = GroundImage("Backdrop", _tile, sprite, Color.white);
            back.SetAsFirstSibling();
            RectTransform shade = GroundImage("BackdropShade", _tile, null, new Color(0f, 0f, 0f, HeroIdlePick.ShadeAlpha(aspect)));
            shade.SetSiblingIndex(1);
            UIBuilder.FillParent(shade, 0f);
            _backdrop = back;
            _backdropSize = new Vector2(sprite.rect.width, sprite.rect.height);
            _laidW = -1f;
            Show(_shown);
        }

        private void PlaceBackdrop(float tileW, float tileH)
        {
            float w, h;
            if (_backdrop == null || !HeroIdlePick.CoverSize(tileW, tileH, _backdropSize.x, _backdropSize.y, out w, out h)) return;
            _backdrop.anchorMin = new Vector2(0.5f, 0.5f);
            _backdrop.anchorMax = new Vector2(0.5f, 0.5f);
            _backdrop.pivot = new Vector2(0.5f, 0.5f);
            _backdrop.sizeDelta = new Vector2(w, h);
            _backdrop.anchoredPosition = Vector2.zero;
        }

        /// <summary>Strength of the radial lift at the tile centre (white over the aspect colour) and of the shadow at its core.</summary>
        private const float LiftAlpha = 0.2f;
        private const float ShadowAlpha = 0.55f;

        private static bool FitFor(string sprite, out HeroIdleFit.Margins margins)
        {
            if (!_fitLoaded)
            {
                _fitLoaded = true;
                TextAsset file = Resources.Load<TextAsset>("Sprites/Units/idle-fit");
                HeroIdleFit.Load(file != null ? file.text : null);
            }
            return HeroIdleFit.TryGet(sprite, out margins);
        }

        private static RectTransform GroundImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            RectTransform rt = UIBuilder.Node(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>Steps the loop by dt seconds. Public so the capture probe can drive it to a known time.</summary>
        public void Tick(float dt)
        {
            if (_clip == null || _raw == null) return;
            Age += dt;
            int count = Mathf.Max(1, _clip.FrameCount);
            _frameTime = HeroIdlePick.Advance(_frameTime, dt, _clip.Fps, _clip.PlaybackSpeed);
            if (_frameTime >= count)
            {
                int loops = (int)(_frameTime / count);
                _frameTime -= loops * count;
                Wraps += loops;
            }
            Show(HeroIdlePick.LocalFrame(_frameTime, count));
        }

        private void Show(int local)
        {
            Rect r = _tile.rect;
            if (r.width != _laidW || r.height != _laidH) Lay(r.width, r.height);
            if (local == _shown) return;
            _shown = local;
            LocalFrame = local;
            float x, y, w, h;
            HeroIdlePick.Cell(_clip.StartFrame + local, _clip.Columns, _clip.Rows, _mirror, out x, out y, out w, out h);
            _raw.uvRect = new Rect(x, y, w, h);
        }

        private void Lay(float tileW, float tileH)
        {
            _laidW = tileW;
            _laidH = tileH;
            PlaceBackdrop(tileW, tileH);
            float cw = _clip.FrameWidth > 0 ? _clip.FrameWidth : _clip.Texture.width / (float)_clip.Columns;
            float ch = _clip.FrameHeight > 0 ? _clip.FrameHeight : _clip.Texture.height / (float)_clip.Rows;
            float width, height, bottom;
            if (_fit)
            {
                float offsetX, footY, figureW;
                if (HeroIdlePick.FitLayout(tileW, tileH, cw, ch, _foot, _mirror, _margins, out width, out height, out bottom, out offsetX, out footY, out figureW))
                {
                    PlaceCell(width, height, offsetX, bottom);
                    PlaceGround(figureW, footY);
                    return;
                }
                _lift.gameObject.SetActive(false);
                _shadow.gameObject.SetActive(false);
            }
            if (!HeroIdlePick.Layout(tileW, tileH, Margin, cw, ch, _foot, out width, out height, out bottom)) return;
            PlaceCell(width, height, 0f, bottom);
        }

        private void PlaceCell(float width, float height, float x, float bottom)
        {
            _cell.anchorMin = new Vector2(0.5f, 0f);
            _cell.anchorMax = new Vector2(0.5f, 0f);
            _cell.pivot = new Vector2(0.5f, 0f);
            _cell.sizeDelta = new Vector2(width, height);
            _cell.anchoredPosition = new Vector2(x, bottom);
        }

        /// <summary>The lift covers the tile (a soft ellipse, clear at the edges); the shadow lies under the feet at the tile centre.</summary>
        private void PlaceGround(float figureW, float footY)
        {
            _lift.gameObject.SetActive(true);
            _lift.anchorMin = Vector2.zero;
            _lift.anchorMax = Vector2.one;
            _lift.offsetMin = Vector2.zero;
            _lift.offsetMax = Vector2.zero;
            float w = figureW * 0.9f;
            _shadow.gameObject.SetActive(true);
            _shadow.anchorMin = new Vector2(0.5f, 0f);
            _shadow.anchorMax = new Vector2(0.5f, 0f);
            _shadow.pivot = new Vector2(0.5f, 0.5f);
            _shadow.sizeDelta = new Vector2(w, w * 0.22f);
            _shadow.anchoredPosition = new Vector2(0f, footY);
        }

        /// <summary>Back to the first frame at time zero. The capture probe samples a loop from a known start; nothing at run time calls it.</summary>
        public void Restart()
        {
            if (_clip == null) return;
            _frameTime = 0f;
            Age = 0f;
            Wraps = 0;
            _shown = -1;
            Show(0);
        }

        /// <summary>Lets go of the sheet and the clip. The node stays (the screen clears it on its next build) but draws nothing more.</summary>
        public void Release()
        {
            if (_raw != null) _raw.texture = null;
            _clip = null;
            enabled = false;
        }

        private void OnDestroy()
        {
            Release();
        }
    }
}
