using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Emberfall.Core.Session;

namespace Emberfall.UI.Ceremony
{
    /// <summary>
    /// HOLD TO COMMIT (F1): a ring that fills around a Primary while it is held, and runs the action only when the hold
    /// completes (CeremonyTiming.CommitHold). Releasing early, or sliding off the button, cancels and costs nothing.
    ///
    /// It sits on the button's own GameObject beside the Button, so a press reaches both. The Button's click still fires
    /// on release; the owner asks ConsumeCommitted() in its click handler and ignores the click that ended a completed
    /// hold. Shared by every ceremony, so it knows nothing about what it commits.
    /// </summary>
    public sealed class HoldToCommit : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float Pad = 8f;
        private const int Thickness = 7;
        private const int Radius = 24;

        private static readonly Dictionary<string, Sprite> Outlines = new Dictionary<string, Sprite>();

        private Image _track;
        private Image _ring;
        private Func<bool> _canStart;
        private Action _onCommit;
        private bool _active;
        private bool _down;
        private float _held;
        private bool _committed;

        /// <summary>True while a finger is on the button and the ring is filling.</summary>
        public bool Holding { get { return _down; } }

        /// <summary>The ring's fill, 0 to 1. For the capture harness and the hold beat.</summary>
        public float Fill { get { return _ring != null ? _ring.fillAmount : 0f; } }

        /// <summary>
        /// Puts a hold ring on a button of this size. canStart is asked on every press (the button's own interactable
        /// state is not enough, because a dimmed cell is still pressable on this page); onCommit runs once per completed hold.
        /// </summary>
        public static HoldToCommit Attach(UIButton button, float width, float height, Color color,
                                          Func<bool> canStart, Action onCommit)
        {
            HoldToCommit hold = button.Root.gameObject.AddComponent<HoldToCommit>();
            Sprite outline = Outline(Mathf.RoundToInt(width + Pad * 2f), Mathf.RoundToInt(height + Pad * 2f));

            hold._track = UIBuilder.Img("HoldTrack", button.Root, outline, UITheme.WithAlpha(color, 0f));
            UIBuilder.FillParent(hold._track.rectTransform, -Pad);
            hold._track.raycastTarget = false;

            hold._ring = UIBuilder.Img("HoldRing", button.Root, outline, color);
            UIBuilder.FillParent(hold._ring.rectTransform, -Pad);
            hold._ring.type = Image.Type.Filled;
            hold._ring.fillMethod = Image.FillMethod.Radial360;
            hold._ring.fillClockwise = true;
            hold._ring.fillOrigin = 2;
            hold._ring.fillAmount = 0f;
            hold._ring.raycastTarget = false;

            hold._canStart = canStart;
            hold._onCommit = onCommit;
            hold._active = true;
            return hold;
        }

        /// <summary>Turns the hold on or off. Off, the button is an ordinary button again and no ring ever shows.</summary>
        public void SetActive(bool active)
        {
            _active = active;
            if (!active) Cancel();
        }

        public bool Active { get { return _active; } }

        /// <summary>True once after a hold completed, so the click that ends that hold can be ignored.</summary>
        public bool ConsumeCommitted()
        {
            bool committed = _committed;
            _committed = false;
            return committed;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _committed = false;
            if (!_active || (_canStart != null && !_canStart())) return;
            _down = true;
            _held = 0f;
            _track.color = UITheme.WithAlpha(_ring.color, 0.28f);
        }

        public void OnPointerUp(PointerEventData eventData) { Cancel(); }

        public void OnPointerExit(PointerEventData eventData) { Cancel(); }

        private void OnDisable() { Cancel(); }

        private void Cancel()
        {
            _down = false;
            _held = 0f;
            if (_ring != null) _ring.fillAmount = 0f;
            if (_track != null) _track.color = UITheme.WithAlpha(_track.color, 0f);
        }

        private void Update()
        {
            if (!_down) return;
            _held += Time.unscaledDeltaTime;
            _ring.fillAmount = CeremonyTiming.HoldFill(_held);
            if (!CeremonyTiming.HoldCommits(_held)) return;
            Cancel();
            _committed = true;
            if (_onCommit != null) _onCommit();
        }

        /// <summary>
        /// Shows the ring at a given fill without a finger, for the capture harness. Negative hides it.
        /// </summary>
        public void ShowFill(float fill)
        {
            _down = false;
            bool on = fill >= 0f;
            _ring.fillAmount = on ? Mathf.Clamp01(fill) : 0f;
            _track.color = UITheme.WithAlpha(_ring.color, on ? 0.28f : 0f);
        }

        /// <summary>
        /// A rounded outline drawn at the button's exact size, so a radial fill runs round the edge as a ring. A nine
        /// sliced outline cannot be used: a Filled image ignores the slices and would stretch the corners.
        /// </summary>
        private static Sprite Outline(int w, int h)
        {
            string key = w + "x" + h;
            Sprite cached;
            if (Outlines.TryGetValue(key, out cached)) return cached;

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[w * h];
            float r = Radius + Pad;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - r);
                    float dy = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - r);
                    float ax = Mathf.Max(dx, 0f), ay = Mathf.Max(dy, 0f);
                    float d = Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                    float outer = Mathf.Clamp01(-d + 0.5f);
                    float inner = Mathf.Clamp01(-(d + Thickness) + 0.5f);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.Clamp01(outer - inner) * 255f, 0f, 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            Outlines[key] = sprite;
            return sprite;
        }
    }
}
