using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Session;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// R63: the A2 face of a Friends or Guild page that is reached while the build has no cloud. The slim frame (back disc and
    /// the title; the shared top bar keeps only Gold and Shards), one cream panel and one line of text. No code form, no rank
    /// card, no Dust pill, and nothing to press but the back disc: a page that can do nothing shows no button.
    ///
    /// Both screens build one of these beside their old content and switch between the two (SocialSwitch.UsesOfflineFace), so
    /// with a cloud, or with EMBERFALL_SOCIAL_A2_OFF, the old page is drawn exactly as before. Inside a player panel the sheet
    /// already draws a title and a close button, so the backdrop and the header go and the panel alone stays.
    /// </summary>
    public sealed class SocialOfflineFace
    {
        public const float HeaderHeight = 108f;
        public const float HeaderTop = 12f;             // puts the header's middle on the pills' middle, as in Heroes
        public const float PanelWidth = 1240f;
        public const float PanelHeight = 300f;
        public const float PanelPad = 56f;
        public const int LineMax = 36;
        public const int LineMin = 22;
        public const int TitleSize = 56;

        public RectTransform Root;
        public Text Line;
        private RectTransform _chrome;

        public static SocialOfflineFace Build(UIScreen screen, string title, string line)
        {
            SocialOfflineFace face = new SocialOfflineFace();

            RectTransform root = UIBuilder.Node("OfflineFace", screen.Root);
            UIBuilder.FillParent(root, 0f);
            face.Root = root;

            // The chrome: the dimmed painting and the header. Hidden when a panel hosts the page.
            RectTransform chrome = UIBuilder.Node("Chrome", root);
            UIBuilder.FillParent(chrome, 0f);
            face._chrome = chrome;
            A2Kit.Backdrop(chrome);
            BuildHeader(screen, chrome, title);

            Image panel = A2Kit.ChunkPanel("Panel", root, 26);
            RectTransform panelRoot = panel.rectTransform.parent as RectTransform;
            UIBuilder.Box(panelRoot, 0f, 0f, PanelWidth, PanelHeight, new Vector2(0.5f, 0.5f));

            face.Line = A2Kit.Label("Line", panelRoot, line, LineMax, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.FillParent(face.Line.rectTransform, PanelPad);
            UIBuilder.BestFit(face.Line, LineMin, LineMax);

            root.gameObject.SetActive(false);
            return face;
        }

        private static void BuildHeader(UIScreen screen, RectTransform parent, string title)
        {
            RectTransform header = UIBuilder.Node("Header", parent);
            UIBuilder.TopStrip(header, HeaderHeight, HeaderTop, UITheme.ScreenPadding);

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
            backHandle.OnClick(delegate { screen.App.Audio.Tap(); screen.Router.Back(); });

            Text text = A2Kit.Chunky("Title", header, title, TitleSize, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(text, A2Kit.InkDeep, 3f);
            UIBuilder.Box(text.rectTransform, HubStyle.TouchMin + 18f, 0f, 560f, HeaderHeight, new Vector2(0f, 0.5f));
        }

        /// <summary>Shows or hides the face. Hosted in a panel, the panel's own frame replaces the backdrop and the header.</summary>
        public void Apply(bool on, bool embedded)
        {
            if (Root == null) return;
            Root.gameObject.SetActive(on);
            if (_chrome != null) _chrome.gameObject.SetActive(!embedded);
        }
    }
}
