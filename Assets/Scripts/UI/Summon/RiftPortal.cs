using UnityEngine;

namespace Emberfall.UI.Summon
{
    /// <summary>
    /// THE RIFT PORTAL, ONE DEFINITION (N1). The painted portal (a gold rimmed spiral on a clear ground) is drawn in two
    /// places: behind the light in SummonSequence, where it grows and turns with the buildup, and on the idle Rift screen
    /// (SummonScreen, A2 half), where it turns slowly on the backdrop. Both read their sprite, their turn and the size
    /// they give it from here, so the idle screen shows the same portal the reveal does and a change to one is a change
    /// to the other.
    ///
    /// SUMMONSEQUENCE IS UNCHANGED BY THIS. It used to hold the sprite name, the 0.62 size factor and the minus 18 degrees
    /// a second inline; it now calls these, and each returns exactly what the inline code did (the harness reads the
    /// numbers back and checks the call sites). Nothing here plays any part of the reveal.
    /// </summary>
    public static class RiftPortal
    {
        /// <summary>The UiKitMap icon name of the portal sprite.</summary>
        public const string IconKey = "rift_portal";

        /// <summary>The portal's size as a share of the sequence's light, in the sequence.</summary>
        public const float SequenceSizeFactor = 0.62f;

        /// <summary>The turn, in degrees a second. Negative is clockwise.</summary>
        public const float SpinDegreesPerSecond = -18f;

        /// <summary>The kit's portal sprite, or null (kit off, no file).</summary>
        public static Sprite Sprite()
        {
            return UiKit.Icon(IconKey);
        }

        /// <summary>The angle after t seconds.</summary>
        public static float SpinAngle(float t)
        {
            return t * SpinDegreesPerSecond;
        }

        /// <summary>The rotation after t seconds, about the view axis.</summary>
        public static Quaternion Spin(float t)
        {
            return Quaternion.Euler(0f, 0f, SpinAngle(t));
        }
    }
}
