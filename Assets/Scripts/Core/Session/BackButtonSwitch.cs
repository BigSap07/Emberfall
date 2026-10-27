namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE BACK BUTTON SWITCH (R78): Android's back on the bare Hub sends the game to the background, the way a phone's
    /// home screen app behaves, instead of doing nothing. ON by default; define EMBERFALL_BACKBUTTON_OFF for the R77 back
    /// button exactly, where the bare Hub swallows the press. Everything else back does (close the top layer, step a
    /// screen back, never leave a fight) is the same either way. The field is writable so the harness can force it;
    /// whatever sets it puts it back.
    ///
    /// Back never quits the game from anywhere, with the switch on or off: there is no quit answer in BackRules.
    /// </summary>
    public static class BackButtonSwitch
    {
#if EMBERFALL_BACKBUTTON_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>What one back press does. There is deliberately no Quit.</summary>
    public enum BackAction
    {
        /// <summary>Nothing happens and the press is not consumed (the R77 bare Hub, a fight).</summary>
        Nothing,
        /// <summary>The press is eaten: a forced first session step or the play stats question owns input.</summary>
        Swallow,
        /// <summary>The topmost open layer (a modal, a panel, a popup) closes.</summary>
        CloseLayer,
        /// <summary>The screen takes its own step back (a wave result, a campaign replay).</summary>
        ScreenStep,
        /// <summary>The router goes back one screen in its history.</summary>
        ScreenBack,
        /// <summary>The app goes to the background (Android moveTaskToBack); the game keeps running and nothing is asked.</summary>
        Minimize
    }

    /// <summary>
    /// The order of one back press, as a plain function so the harness proves it without an engine (GameApp.HandleBack
    /// asks it, then acts): what owns input first, then the topmost layer, then the screen's own step, then the screen
    /// history. The bare Hub minimizes with the switch on and does nothing with it off. A fight is never left by back.
    /// </summary>
    public static class BackRules
    {
        public static BackAction Decide(bool switchOn, bool inputOwned, bool layerClosed, bool hasScreen, bool onHub,
                                        bool screenStepped, bool inBattle)
        {
            if (inputOwned) return BackAction.Swallow;
            if (layerClosed) return BackAction.CloseLayer;
            if (!hasScreen) return BackAction.Nothing;
            if (onHub) return switchOn ? BackAction.Minimize : BackAction.Nothing;
            if (screenStepped) return BackAction.ScreenStep;
            if (inBattle) return BackAction.Nothing;
            return BackAction.ScreenBack;
        }

        /// <summary>Whether GameApp.HandleBack reports the press as consumed.</summary>
        public static bool Consumed(BackAction action)
        {
            return action != BackAction.Nothing;
        }
    }
}
