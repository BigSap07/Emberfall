using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Session;

namespace Emberfall.UI
{
    /// <summary>
    /// THE PAINTED ICONS ON THE A2 SCREENS (R67). One place that turns an IconsPick key into the painted sprite the
    /// game already owns (through UiKit, the existing Resources.Load path) and hands back the Image. No new art.
    ///
    /// Every method falls back to the old code drawn glyph in its old tint: when IconsPaintedSwitch is off, when the
    /// UI kit is off, when the key is null (a meaning with no painted piece) and when the file is missing. So with
    /// EMBERFALL_ICONS_PAINTED_OFF the A2 screens draw exactly what they drew before R67.
    /// </summary>
    public static class A2Icons
    {
        public static bool On
        {
            get { return IconsPaintedSwitch.Enabled && UiKit.On; }
        }

        /// <summary>The painted sprite for a key, or null (switch off, no key, no file).</summary>
        public static Sprite Painted(string key)
        {
            return On && key != null ? UiKit.Get(key) : null;
        }

        /// <summary>The size to use for a key: the painted size when a painted piece will be drawn, else the old size.</summary>
        public static float Size(string key, float oldSize, float paintedSize)
        {
            return Painted(key) != null ? paintedSize : oldSize;
        }

        /// <summary>
        /// An Image named name under parent: the painted piece for key (white, drawn at paintedAlpha, aspect kept)
        /// or the old glyph in its old tint. The caller sizes it.
        /// </summary>
        public static Image Img(string name, Transform parent, string key, Sprite old, Color oldTint, float paintedAlpha)
        {
            Sprite painted = Painted(key);
            if (painted == null) return UIBuilder.Img(name, parent, old, oldTint);
            Image image = UIBuilder.Img(name, parent, painted, new Color(1f, 1f, 1f, paintedAlpha));
            image.preserveAspect = true;
            return image;
        }

        public static Image Img(string name, Transform parent, string key, Sprite old, Color oldTint)
        {
            return Img(name, parent, key, old, oldTint, 1f);
        }
    }
}
