using UnityEngine;
using UnityEngine.UI;
using Emberfall.Battle;
using Emberfall.Core.Session;

namespace Emberfall.UI
{
    /// <summary>
    /// R84 (MemoryTrimSwitch): the texture memory overlay. OFF by default and never built until the Playtest page's MEMORY
    /// card asks for it; then a small box in the top left corner, on its own canvas above everything, reads MemoryProbe once a
    /// second: every loaded texture and its size, the unit sheets resident, the sheet cache against its cap and the device's
    /// RAM. It takes no touch (no raycast target) and is not saved: a fresh start has it off again.
    /// </summary>
    public sealed class MemoryOverlay : MonoBehaviour
    {
        private const float Interval = 1f;

        private static MemoryOverlay _instance;

        private Text _text;
        private float _next;

        public static bool Shown { get { return _instance != null && _instance.gameObject.activeSelf; } }

        /// <summary>Shows or hides the overlay. Nothing with the switch off, so a Legacy build has no overlay at all.</summary>
        public static void SetShown(bool show)
        {
            if (!MemoryTrimSwitch.Enabled) return;
            if (show && _instance == null) Build();
            if (_instance == null) return;
            _instance.gameObject.SetActive(show);
            if (show) _instance._next = 0f;
        }

        private static void Build()
        {
            GameObject host = new GameObject("MemoryOverlay");
            DontDestroyOnLoad(host);
            Canvas canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            CanvasScaler scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UITheme.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = host.GetComponent<RectTransform>();
            Image box = UIBuilder.Img("Box", root, TextureLab.White, new Color(0f, 0f, 0f, 0.72f));
            UIBuilder.Box(box.rectTransform, 24f, -24f, 760f, 150f, new Vector2(0f, 1f));
            Text text = UIBuilder.Label("Readout", box.rectTransform, "", 24, Color.white, TextAnchor.UpperLeft);
            text.supportRichText = false;
            UIBuilder.Box(text.rectTransform, 16f, -12f, 728f, 126f, new Vector2(0f, 1f));

            _instance = host.AddComponent<MemoryOverlay>();
            _instance._text = text;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Interval;
            _text.text = MemoryProbe.Text(MemoryProbe.Take());
        }
    }
}
