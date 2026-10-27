using System;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE SAFE AREA SWITCH (R78): the HUD frame, the Battle screen and the popups keep inside Screen.safeArea, so a
    /// landscape phone's notch, punch hole or gesture bar covers nothing a player has to read or tap (SafeAreaRect in
    /// UI/Hud, and BattleScreen's framing, both read SafeAreaRect.Current). ON by default; define EMBERFALL_SAFEAREA_OFF
    /// to build the game drawn edge to edge over the whole screen, the rollback. The field is writable so the harness can
    /// force it; whatever sets it puts it back.
    ///
    /// The switch is a presentation preference of the build: it reads nothing from a save, writes nothing to one, and
    /// never reaches a fight.
    /// </summary>
    public static class SafeAreaSwitch
    {
#if EMBERFALL_SAFEAREA_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the safe area decides, as plain functions so the harness proves it without an engine. Rects are in pixels with
    /// the origin at the bottom left, exactly like Screen.safeArea.
    /// </summary>
    public static class SafeAreaPolicy
    {
        /// <summary>The environment variable that makes an editor capture session pretend to be a notched landscape phone
        /// (SafeAreaRect.Current reads it in the editor only, never in a player).</summary>
        public const string NotchVariable = "EMBERFALL_CAPTURE_NOTCH";

        /// <summary>The simulated cutout on each short edge, in pixels: 44 points at 3x, a landscape notched phone.</summary>
        public const int NotchSide = 132;

        /// <summary>The simulated gesture bar along the bottom edge, in pixels: 21 points at 3x.</summary>
        public const int NotchBottom = 63;

        /// <summary>
        /// The safe area the game lays out in. With the switch on it is the device's (or the simulated) safe area, clamped to
        /// the screen; a reported rect that is empty, inverted or wholly outside the screen falls back to the whole screen.
        /// With the switch off it is the whole screen, whatever the device reports.
        /// </summary>
        public static void Resolve(bool switchOn, float screenW, float screenH, float x, float y, float w, float h,
                                   out float rx, out float ry, out float rw, out float rh)
        {
            rx = 0f; ry = 0f; rw = screenW; rh = screenH;
            if (!switchOn || screenW <= 0f || screenH <= 0f) return;
            float x0 = Math.Max(0f, Math.Min(screenW, x));
            float y0 = Math.Max(0f, Math.Min(screenH, y));
            float x1 = Math.Max(0f, Math.Min(screenW, x + w));
            float y1 = Math.Max(0f, Math.Min(screenH, y + h));
            if (x1 <= x0 || y1 <= y0) return;
            rx = x0; ry = y0; rw = x1 - x0; rh = y1 - y0;
        }

        /// <summary>The simulated notched phone's safe area on a screen of width by height: the same cutout on both short
        /// edges (a phone is held either way up) and the gesture bar along the bottom. HubVerification's #notch uses the
        /// same numbers.</summary>
        public static void Notch(int width, int height, out int x, out int y, out int w, out int h)
        {
            x = NotchSide;
            y = NotchBottom;
            w = Math.Max(0, width - 2 * NotchSide);
            h = Math.Max(0, height - NotchBottom);
        }

        /// <summary>Whether a capture session asked for the simulated notch: the variable is exactly "1".</summary>
        public static bool NotchRequested(string variableValue)
        {
            return variableValue != null && variableValue.Trim() == "1";
        }
    }
}
