using UnityEngine;
using UnityEngine.UI;
using Emberfall.Battle;
using Emberfall.Core.Telemetry;
using Emberfall.Game.Cloud;
using Emberfall.Game.Notifications;
using Emberfall.Game.Telemetry;
using Emberfall.UI.Summon;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// The settings tab of the player panel: the handful of switches this game actually has, in
    /// one place, instead of one reset dialog hiding behind a "..." button on the map.
    ///
    /// NOTHING HERE IS NEW GAME STATE. Sound is a device setting (AudioPrefs: three volumes and the
    /// mute Sfx.Muted always was, kept in PlayerPrefs and never in the save), drawn by
    /// AudioSettingsCard; the credits line shows Content/credits; the save line reads CloudCoordinator, which the
    /// Account tab already reads; and Reset is the confirm dialog the Hub's old options button
    /// opened, moved rather than rewritten. A settings page that invented options would be a
    /// feature, and this pass is layout and navigation.
    ///
    /// It is a screen rather than a lump of content inside the panel so that it goes through the
    /// same door every other tab does - PanelHost hosts UIScreens, the router owns them, and a
    /// tab that was special-cased would be the one that drifts.
    /// </summary>
    public sealed class SettingsScreen : UIScreen
    {
        public override ScreenId Id { get { return ScreenId.Settings; } }

        private const float CardWidth = 1180f;

        private Text _headerSubtitle;
        private RectTransform _header;
        private Image _ground;
        private ScrollRect _scroll;

        private AudioSettingsCard _audioCard;
        private RemindersCard _remindersCard;
        private RectTransform _deviceLogCard;
        private RectTransform _playtestPage;
        private ScrollRect _playtestScroll;
        private UIButton _fastSummonButton;
        private Text _fastSummonNote;
        private UIButton _screenShakeButton;
        private Text _screenShakeNote;

        /// <summary>The name of the camera shake switch, once, so the label and the harness agree.</summary>
        private const string ScreenShakeName = "Screen shake";
        private UIButton _statsButton;
        private Text _statsNote;
        private Text _saveNote;
        private Text _resetNote;

        protected override void Build()
        {
            _ground = EmberforgeUI.Ground(Root);
            _header = ScreenChrome.ForgedHeader(Root, "SETTINGS", Router, out _headerSubtitle);

            RectTransform content = UIBuilder.ScrollList("Content", Root, out _scroll, 16f,
                                                         new RectOffset(0, 0, 8, 48));
            ApplyContentInset();

            BuildAudioCard(content);
            BuildRemindersCard(content);
            // Summoning and Battle are two short cards, so they share one row: the screen shake
            // switch then sits inside the first screenful instead of under the fold.
            RectTransform pair = UIBuilder.Node("Pair", content);
            UIBuilder.Sized(pair, 0f, 200f);
            HorizontalLayoutGroup pairLayout = UIBuilder.HStack(pair, 16f, null, TextAnchor.UpperLeft);
            pairLayout.childForceExpandWidth = true;
            BuildSummonCard(pair);
            BuildBattleCard(pair);
            if (TelemetrySwitch.Enabled) BuildStatsCard(content);
#if EMBERFALL_PLAYLOG
            BuildPlayLogCard(content);
#endif
            if (Core.Session.DeviceLogSwitch.Enabled) BuildDeviceLogCard(content);
            if (Core.Session.FirstRunPolishSwitch.Enabled) BuildPlaytestCard(content);
            BuildSaveCard(content);
            BuildResetCard(content);
            BuildCreditsCard(content);
            BuildStampLine(content);
            if (Core.Session.FirstRunPolishSwitch.Enabled)
            {
                BuildPlaytestPage();
                ApplyContentInset();
            }
        }

        // ------------------------------------------------------------------ embedding

        /// <summary>
        /// Drops the page header when the panel is already drawing one, and lets the content sit
        /// against the sheet's own edges rather than under a top bar that is not there.
        /// </summary>
        public override void SetEmbedded(bool embedded)
        {
            base.SetEmbedded(embedded);
            if (_header != null) _header.gameObject.SetActive(!embedded);
            // The ground goes with the header. Inside a panel sheet this page is already sitting
            // on the sheet's own framed surface, and a second ground over it would cover that
            // face with a flat rectangle - see EmberforgeUI.Ground.
            if (_ground != null) _ground.enabled = !embedded;
            ApplyContentInset();
        }

        private void ApplyContentInset()
        {
            if (_scroll == null) return;
            UIBuilder.FillParent(_scroll.GetComponent<RectTransform>(),
                                 UITheme.ScreenPadding,
                                 Embedded ? UITheme.Space16 : UITheme.TopBarHeight + 118f,
                                 UITheme.ScreenPadding, 20f);
            if (_playtestPage != null)
                UIBuilder.FillParent(_playtestPage,
                                     UITheme.ScreenPadding,
                                     Embedded ? UITheme.Space16 : UITheme.TopBarHeight + 118f,
                                     UITheme.ScreenPadding, 20f);
        }

        // ------------------------------------------------------------------ cards

        private void BuildAudioCard(RectTransform parent)
        {
            RectTransform card = Card(parent, AudioSettingsCard.Height);
            _audioCard = new AudioSettingsCard(App);
            _audioCard.Build(card, CardWidth);
        }

        /// <summary>
        /// The REMINDERS card (R28), under the sound card in the same panel style: drawn from the notification
        /// settings view alone, so it says "not available on this device yet" while the build has no notification
        /// package and every switch stays off. Its height follows its view, so the page's card starts at a placeholder
        /// and the card sets its own on the first Show.
        /// </summary>
        private void BuildRemindersCard(RectTransform parent)
        {
            RectTransform card = Card(parent, 300f);
            _remindersCard = new RemindersCard(App);
            _remindersCard.Build(card, card.GetComponent<LayoutElement>(), CardWidth);
        }

        /// <summary>
        /// Who made the sounds. The words are Content/credits (credits.txt), read on build, so a
        /// credit changes by editing a text file and not this screen. The card is as tall as the
        /// text needs: this page scrolls, so a longer credit costs nothing but length.
        /// </summary>
        private void BuildCreditsCard(RectTransform parent)
        {
            TextAsset asset = Resources.Load<TextAsset>("Content/credits");
            string text = asset != null ? asset.text.Trim() : "";
            if (text.Length == 0) return;

            const float charsPerLine = 100f;
            int lines = 0;
            string[] paragraphs = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < paragraphs.Length; i++)
                lines += Mathf.Max(1, Mathf.CeilToInt(paragraphs[i].Length / charsPerLine));
            float height = 80f + lines * (UITheme.FontTiny + 8f);

            RectTransform card = Card(parent, height);
            Heading(card, "CREDITS");
            Text body = EmberforgeUI.Body("Credits", card, text, UITheme.FontTiny, Emberforge.TextBody,
                                          TextAnchor.UpperLeft);
            UIBuilder.Box(body.rectTransform, 30f, -60f, CardWidth - 90f, height - 70f, new Vector2(0f, 1f));
        }

        /// <summary>
        /// Fast summon. A player sees the summon buildup hundreds of times, and past the first few
        /// dozen the drama is a wait. This cuts the buildup to a fraction of a second and keeps the
        /// reveal whole, because the reveal is the part that still says something new. The light
        /// still commits to the rolled tier's colour, just sooner.
        ///
        /// Stored per device in PlayerPrefs (SummonSettings), not on the save.
        /// </summary>
        private void BuildSummonCard(RectTransform parent)
        {
            RectTransform card = HalfCard(parent, 200f);
            Heading(card, "SUMMONING");

            _fastSummonButton = EmberforgeUI.Button("FastSummon", card, "", HubStyle.FontButton,
                                                    ForgeButtonKind.Secondary);
            UIBuilder.Box(_fastSummonButton.Root, 30f, -56f, 320f, HubStyle.TouchMin, new Vector2(0f, 1f));
            _fastSummonButton.OnClick(ToggleFastSummon);

            _fastSummonNote = EmberforgeUI.Body("Note", card, "", UITheme.FontTiny, Emberforge.TextBody,
                                                TextAnchor.UpperLeft);
            UIBuilder.Box(_fastSummonNote.rectTransform, 380f, -60f, 440f, 120f, new Vector2(0f, 1f));
        }

        /// <summary>
        /// Screen shake. The camera shakes on a critical hit and on a skill; some players find that
        /// uncomfortable, so it can be turned off. Stored per device in PlayerPrefs
        /// (ScreenShakePrefs), not on the save. BattleStage.Shake is the one place that reads it.
        /// </summary>
        private void BuildBattleCard(RectTransform parent)
        {
            RectTransform card = HalfCard(parent, 200f);
            Heading(card, "BATTLE");

            _screenShakeButton = EmberforgeUI.Button("ScreenShake", card, "", HubStyle.FontButton,
                                                     ForgeButtonKind.Secondary);
            UIBuilder.Box(_screenShakeButton.Root, 30f, -56f, 360f, HubStyle.TouchMin, new Vector2(0f, 1f));
            _screenShakeButton.OnClick(ToggleScreenShake);

            _screenShakeNote = EmberforgeUI.Body("Note", card, "", UITheme.FontTiny, Emberforge.TextBody,
                                                 TextAnchor.UpperLeft);
            UIBuilder.Box(_screenShakeNote.rectTransform, 420f, -60f, 420f, 120f, new Vector2(0f, 1f));
        }

        /// <summary>
        /// Anonymous play stats (Docs/DESIGN-TELEMETRY.md): the same switch the one-time prompt
        /// sets, here so the answer can be changed at any time. Off deletes the random id and
        /// anything not yet sent and sends nothing. Stored on the device, never in the save.
        /// </summary>
        private void BuildStatsCard(RectTransform parent)
        {
            RectTransform card = Card(parent, 230f);
            Heading(card, TelemetryText.SettingsHeading);

            _statsButton = EmberforgeUI.Button("PlayStats", card, "", HubStyle.FontButton,
                                               ForgeButtonKind.Secondary);
            UIBuilder.Box(_statsButton.Root, 30f, -56f, 440f, HubStyle.TouchMin, new Vector2(0f, 1f));
            _statsButton.OnClick(ToggleStats);

            _statsNote = EmberforgeUI.Body("Note", card, "", UITheme.FontTiny, Emberforge.TextBody,
                                           TextAnchor.UpperLeft);
            UIBuilder.Box(_statsNote.rectTransform, 500f, -60f, CardWidth - 560f, 150f, new Vector2(0f, 1f));
            // The longest note is about 150 characters in a 620 wide box: fit it rather than trust a size.
            UIBuilder.BestFit(_statsNote, UITheme.FontTiny - 6, UITheme.FontTiny);
        }

#if EMBERFALL_PLAYLOG
        /// <summary>
        /// R27 friends build only (EMBERFALL_PLAYLOG): the local play log and the way out for it. The file never leaves
        /// the device by itself; this button hands its text to the share sheet (Android) or opens its folder (Windows).
        /// </summary>
        private void BuildPlayLogCard(RectTransform parent)
        {
            RectTransform card = Card(parent, 190f);
            Heading(card, "PLAY LOG");

            UIButton share = EmberforgeUI.Button("SharePlayLog", card, "SHARE PLAY LOG", HubStyle.FontButton,
                                                 ForgeButtonKind.Secondary);
            UIBuilder.Box(share.Root, 30f, -56f, 440f, HubStyle.TouchMin, new Vector2(0f, 1f));
            share.OnClick(delegate
            {
                App.Audio.Tap();
                Game.PlayLogService service = Game.PlayLogService.Instance;
                App.Notify(service == null ? "The play log is not running." : service.Share());
            });

            Text note = EmberforgeUI.Body("Note", card, "A short list of what you opened and did, kept on this device. The game never "
                + "sends it. Share it by hand if a tester asks.", UITheme.FontTiny, Emberforge.TextBody, TextAnchor.UpperLeft);
            UIBuilder.Box(note.rectTransform, 500f, -60f, CardWidth - 560f, 110f, new Vector2(0f, 1f));
        }
#endif

        /// <summary>
        /// R78 (DeviceLogSwitch): where the on-device log is, and a button that copies the path, so a tester can find the
        /// file and hand it over. The page shows the path only; the file holds the last lines the game printed with the
        /// build id on top, never a key or the save, and nothing sends it.
        /// </summary>
        private void BuildDeviceLogCard(RectTransform parent)
        {
            RectTransform card = Card(parent, 190f);
            _deviceLogCard = card;
            Heading(card, "DEVICE LOG");

            UIButton copy = EmberforgeUI.Button("CopyDeviceLogPath", card, "COPY PATH", HubStyle.FontButton,
                                                ForgeButtonKind.Secondary);
            UIBuilder.Box(copy.Root, 30f, -56f, 440f, HubStyle.TouchMin, new Vector2(0f, 1f));
            copy.OnClick(delegate
            {
                App.Audio.Tap();
                GUIUtility.systemCopyBuffer = Game.DeviceLogService.FilePath;
                App.Notify("The device log path is copied.");
            });

            Text path = EmberforgeUI.Body("Path", card, "The game's last " + Core.Session.DeviceLogRules.MaxLines
                + " lines and any crash, kept on this device:\n" + Game.DeviceLogService.FilePath,
                UITheme.FontTiny, Emberforge.TextBody, TextAnchor.UpperLeft);
            UIBuilder.Box(path.rectTransform, 500f, -60f, CardWidth - 560f, 110f, new Vector2(0f, 1f));
            // A device path can be long: fit it rather than trust a size.
            UIBuilder.BestFit(path, UITheme.FontTiny - 8, UITheme.FontTiny);
        }

        private void BuildSaveCard(RectTransform parent)
        {
            RectTransform card = Card(parent, 190f);
            Heading(card, "YOUR SAVE");

            _saveNote = EmberforgeUI.Body("Note", card, "", UITheme.FontSmall, Emberforge.TextBody,
                                          TextAnchor.UpperLeft);
            UIBuilder.Box(_saveNote.rectTransform, 30f, -56f, CardWidth - 90f, 110f, new Vector2(0f, 1f));
        }

        /// <summary>
        /// The one destructive control in the game, and it keeps every guard it had: a confirm
        /// dialog that says exactly what is lost, with the destructive answer as the secondary
        /// button rather than the primary one.
        /// </summary>
        private void BuildResetCard(RectTransform parent)
        {
            RectTransform card = Card(parent, 230f);
            Heading(card, "START OVER");

            // Filled on show rather than here, because what a reset reaches depends on whether this
            // build has an account service, and the card is built once. See ResetNote.
            _resetNote = EmberforgeUI.Body("Note", card, "", UITheme.FontTiny, Emberforge.TextBody,
                                           TextAnchor.UpperLeft);
            UIBuilder.Box(_resetNote.rectTransform, 30f, -56f, CardWidth - 90f, 70f, new Vector2(0f, 1f));

            // A SECONDARY, and that is the point rather than an oversight. Ember is the thing to
            // press; the one destructive control in the game is deliberately NOT the thing to
            // press, which is the same reasoning that put the destructive answer on the confirm
            // dialog's secondary button.
            UIButton reset = EmberforgeUI.Button("Reset", card, "RESET PROGRESS", HubStyle.FontButton,
                                                 ForgeButtonKind.Secondary);
            EmberforgeUI.Danger(reset);   // the warning tone on the words (R53); the plate stays a Secondary
            UIBuilder.Box(reset.Root, 30f, 24f, 420f, HubStyle.TouchMin, new Vector2(0f, 0f));
            reset.OnClick(ConfirmReset);
        }

        /// <summary>
        /// Which build this is, as the last line of the page rather than a card: the same words
        /// Game.BuildStamp puts in the Hub's corner, here because the settings page is where a
        /// person looks for them when a report asks. A row of the scroll list like the cards above
        /// it, so it can never sit on top of one, and set in the page's quietest text because
        /// nothing on it can be changed.
        /// </summary>
        private static void BuildStampLine(RectTransform parent)
        {
            RectTransform row = UIBuilder.Node("BuildStamp", parent);
            UIBuilder.Sized(row, CardWidth, 32f);
            Text stamp = EmberforgeUI.Label("Label", row, Game.BuildStamp.Label, UITheme.FontTiny - 2,
                                            Emberforge.TextQuiet, TextAnchor.MiddleLeft);
            UIBuilder.FillParent(stamp.rectTransform, 30f, 0f, 30f, 0f);
            stamp.raycastTarget = false;
        }

        private void ConfirmReset()
        {
            App.Audio.Tap();
            ShowResetConfirm(App, ResetReachesCloud(App));
        }

        /// <summary>
        /// Whether a reset on this device also replaces the cloud save. Docs/CLOUD-GAPS.md P11.
        ///
        /// GameApp.ResetProgress deletes the save, writes a starter profile and leaves the base
        /// revision where it was, so the next sync finds the cloud where this device last left it,
        /// reads the starter profile as descending from it, and uploads it. That is true whenever
        /// the account service exists, signed in or not: an offline device uploads the moment it
        /// is back. Only a build with no account service at all resets this device alone.
        /// </summary>
        public static bool ResetReachesCloud(Game.GameApp app)
        {
            return app != null && app.Cloud != null;
        }

        /// <summary>
        /// The RESET PROGRESS confirm, in the words of what it actually does. It used to say only
        /// that it "starts a fresh account", which was wrong twice: the account is the same one,
        /// and the cloud copy a player may have been counting on goes with it. A player resetting
        /// a device expects to reset that device, so the cloud half is stated in the dialog itself,
        /// before the button, rather than left for them to find out.
        ///
        /// Public and static so the capture tools open exactly this dialog, not a copy of its words.
        /// </summary>
        public static void ShowResetConfirm(Game.GameApp app, bool reachesCloud)
        {
            app.Modal.ShowConfirm("RESET PROGRESS", ResetBody(reachesCloud), "RESET", "KEEP PLAYING",
                                  app.ResetProgress, null);
        }

        public static string ResetBody(bool reachesCloud)
        {
            return reachesCloud
                ? "This wipes your heroes, currency and campaign progress on this device AND in your "
                  + "cloud save. At the next sync the fresh start replaces your cloud copy, so no other "
                  + "device can bring your progress back. Your account stays the same."
                : "This wipes your heroes, currency and campaign progress on this device. "
                  + "There is no way back from this.";
        }

        private static string ResetNote(bool reachesCloud)
        {
            return reachesCloud
                ? "Wipes your heroes, currency and campaign progress, on this device and in your cloud "
                  + "save. There is no way back from this."
                : "Wipes your heroes, currency and campaign progress on this device. "
                  + "There is no way back from this.";
        }

        // ------------------------------------------------------------------ behaviour

        private void ToggleFastSummon()
        {
            SummonSettings.FastSummon = !SummonSettings.FastSummon;
            App.Audio.Tap();
            RefreshFastSummon();
        }

        private void ToggleScreenShake()
        {
            ScreenShakePrefs.Enabled = !ScreenShakePrefs.Enabled;
            App.Audio.Tap();
            RefreshScreenShake();
        }

        private void RefreshScreenShake()
        {
            bool on = ScreenShakePrefs.Enabled;
            _screenShakeButton.SetText(ScreenShakeName.ToUpperInvariant() + (on ? ": ON" : ": OFF"));
            _screenShakeNote.text = "Camera shake on critical hits and skills.";
        }

        private void RefreshFastSummon()
        {
            bool fast = SummonSettings.FastSummon;
            _fastSummonButton.SetText(fast ? "FAST SUMMON: ON" : "FAST SUMMON: OFF");
            _fastSummonNote.text = fast
                ? "The build-up before each summon is cut short. The colour still tells you the rarity first."
                : "Each summon builds up in full before the hero is shown. Tap to skip it, or hold to skip them all.";
        }

        private void ToggleStats()
        {
            TelemetryService service = TelemetryService.Instance;
            if (service == null) return;
            service.Answer(!service.IsOn);
            App.Audio.Tap();
            RefreshStats();
        }

        private void RefreshStats()
        {
            if (_statsButton == null) return;
            TelemetryService service = TelemetryService.Instance;
            bool on = service != null && service.IsOn;
            _statsButton.SetText(on ? TelemetryText.SettingsOn : TelemetryText.SettingsOff);
            _statsNote.text = on ? TelemetryText.SettingsNoteOn : TelemetryText.SettingsNoteOff;
        }

        private void RefreshSave()
        {
            CloudCoordinator cloud = App.Cloud;
            string local = "Your progress saves to this device automatically.";
            if (cloud == null)
            {
                _saveNote.text = local + " This version cannot connect to an online account, so it stays here.";
                return;
            }
            if (!cloud.SignedIn)
            {
                _saveNote.text = local + " You are offline right now, so nothing has reached the cloud "
                               + "since your last sync. Open the Account tab to try again.";
                return;
            }
            _saveNote.text = local + " It is also backed up to your account, so a new phone can pick it up.";
        }

        /// <summary>For the capture tool: the page scrolled to its last card, where Credits is.</summary>
        public void ScrollToEndForCapture()
        {
            if (_scroll != null) _scroll.verticalNormalizedPosition = 0f;
        }

        /// <summary>For the capture tool: the page scrolled so the REMINDERS card is at the top of the view.</summary>
        public void ScrollToRemindersForCapture()
        {
            if (_scroll == null || _remindersCard == null) return;
            Canvas.ForceUpdateCanvases();
            RectTransform card = _remindersCard.CardRect;
            if (card == null) return;
            RectTransform content = _scroll.content;
            // The card's pivot is its middle, so its anchored position is the middle of it: its top edge is half a height
            // above that. Scrolled by the middle instead, the page opened at the bottom of the card.
            float cardTop = card.anchoredPosition.y + card.rect.height * (1f - card.pivot.y);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Max(0f, -cardTop - 8f));
        }

        /// <summary>For the capture tool: the page scrolled so the DEVICE LOG card is at the top of the view.</summary>
        public void ScrollToDeviceLogForCapture()
        {
            if (_scroll == null || _deviceLogCard == null) return;
            Canvas.ForceUpdateCanvases();
            RectTransform content = _scroll.content;
            // Measured from the card's top edge, as ScrollToRemindersForCapture does.
            float cardTop = _deviceLogCard.anchoredPosition.y + _deviceLogCard.rect.height * (1f - _deviceLogCard.pivot.y);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Max(0f, -cardTop - 8f));
        }

        /// <summary>For the capture tool: the card's controller, for the two taps a target presses.</summary>
        public NotificationSettingsController RemindersForCapture
        {
            get { return _remindersCard != null ? _remindersCard.ControllerForCapture : null; }
        }

        private void Update()
        {
            if (_remindersCard == null || Root == null || !Root.gameObject.activeInHierarchy) return;
            _remindersCard.Tick(Time.unscaledDeltaTime);
        }

        public override void OnHide()
        {
            ShowPlaytestPage(false);
            if (_remindersCard != null) _remindersCard.Hide();
            // Volumes are stored as the sliders move; this is the one disk write for a drag.
            if (_audioCard != null) _audioCard.Flush();
        }

        public override void OnShow()
        {
            App.RefreshHud();
            ShowPlaytestPage(false);
            _headerSubtitle.text = "";
            _audioCard.Refresh();
            _remindersCard.Show();
            // The page opens at its top, not wherever the last visit left it.
            if (_scroll != null) _scroll.content.anchoredPosition = new Vector2(_scroll.content.anchoredPosition.x, 0f);
            RefreshFastSummon();
            RefreshScreenShake();
            RefreshSave();
            _resetNote.text = ResetNote(ResetReachesCloud(App));
            if (TelemetrySwitch.Enabled) RefreshStats();
        }

        // ------------------------------------------------------------------ R83 playtest page

        /// <summary>
        /// R83 (FirstRunPolishSwitch): the door to the Playtest page, one card on this page. The page itself is drawn in
        /// place of this page's list (BuildPlaytestPage), so a tester finds the build line, the device log and the questions
        /// in one spot. No network: it reads the build stamp and the log's path and sends nothing.
        /// </summary>
        private void BuildPlaytestCard(RectTransform parent)
        {
            RectTransform card = Card(parent, 190f);
            Heading(card, Core.Session.PlaytestPageText.Title);

            UIButton open = EmberforgeUI.Button("OpenPlaytest", card, Core.Session.PlaytestPageText.OpenButton,
                                                HubStyle.FontButton, ForgeButtonKind.Secondary);
            UIBuilder.Box(open.Root, 30f, -56f, 440f, HubStyle.TouchMin, new Vector2(0f, 1f));
            open.OnClick(delegate
            {
                App.Audio.Tap();
                ShowPlaytestPage(true);
            });

            Text note = EmberforgeUI.Body("Note", card, Core.Session.PlaytestPageText.CardNote, UITheme.FontSmall,
                                          Emberforge.TextBody, TextAnchor.UpperLeft);
            UIBuilder.Box(note.rectTransform, 500f, -60f, CardWidth - 560f, 110f, new Vector2(0f, 1f));
        }

        /// <summary>
        /// The Playtest page: a BACK row, then the build line, the device log's COPY LOG PATH and the feedback questions
        /// of Docs/PLAYTEST-FEEDBACK.md (PlaytestPageText), as cards in a list of its own laid where this page's list is.
        /// Every line is at the A2 floor or above, and the one control besides BACK is the copy button.
        /// </summary>
        private void BuildPlaytestPage()
        {
            _playtestPage = UIBuilder.Node("PlaytestPage", Root);
            RectTransform top = UIBuilder.Node("Top", _playtestPage);
            UIBuilder.Box(top, 0f, 0f, CardWidth, HubStyle.TouchMin, new Vector2(0.5f, 1f));

            UIButton back = EmberforgeUI.Button("PlaytestBack", top, "BACK", HubStyle.FontButton, ForgeButtonKind.Secondary);
            UIBuilder.Box(back.Root, 0f, 0f, 260f, HubStyle.TouchMin, new Vector2(0f, 1f));
            back.OnClick(delegate
            {
                App.Audio.Tap();
                ShowPlaytestPage(false);
            });
            EmberforgeUI.Heading("Title", top, Core.Session.PlaytestPageText.Title, 290f, -34f);

            RectTransform list = UIBuilder.ScrollList("PlaytestList", _playtestPage, out _playtestScroll, 16f,
                                                      new RectOffset(0, 0, 8, 48));
            UIBuilder.FillParent(_playtestScroll.GetComponent<RectTransform>(), 0f, HubStyle.TouchMin + 16f, 0f, 0f);

            RectTransform build = TextCard(list, Core.Session.PlaytestPageText.BuildHeading,
                                           Game.BuildStamp.Label + "\n" + Core.Session.PlaytestPageText.BuildNote, 0f);
            build.name = "PlaytestBuild";

            if (Core.Session.DeviceLogSwitch.Enabled)
            {
                RectTransform log = TextCard(list, Core.Session.PlaytestPageText.LogHeading,
                                             Core.Session.PlaytestPageText.LogNote, HubStyle.TouchMin + 16f);
                log.name = "PlaytestLog";
                UIButton copy = EmberforgeUI.Button("CopyLogPath", log, Core.Session.PlaytestPageText.CopyLogButton,
                                                    HubStyle.FontButton, ForgeButtonKind.Secondary);
                UIBuilder.Box(copy.Root, 30f, 24f, 440f, HubStyle.TouchMin, new Vector2(0f, 0f));
                copy.OnClick(delegate
                {
                    App.Audio.Tap();
                    GUIUtility.systemCopyBuffer = Game.DeviceLogService.FilePath;
                    App.Notify(Core.Session.PlaytestPageText.LogCopied);
                });
            }

            // R84 (MemoryTrimSwitch): the texture memory overlay, off until this button shows it.
            if (Core.Session.MemoryTrimSwitch.Enabled) BuildMemoryCard(list);

            TextCard(list, "", Core.Session.PlaytestPageText.Intro, 0f);
            TextCard(list, Core.Session.PlaytestPageText.FirstSessionHeading,
                     Core.Session.PlaytestPageText.Numbered(Core.Session.PlaytestPageText.FirstSession), 0f);
            TextCard(list, Core.Session.PlaytestPageText.DayTwoHeading, Core.Session.PlaytestPageText.DayTwoNote + "\n\n"
                     + Core.Session.PlaytestPageText.Numbered(Core.Session.PlaytestPageText.DayTwo), 0f);
            TextCard(list, Core.Session.PlaytestPageText.BreaksHeading, Core.Session.PlaytestPageText.Breaks, 0f);

            _playtestPage.gameObject.SetActive(false);
        }

        /// <summary>R84: the MEMORY card, a note and one button that shows or hides MemoryOverlay.</summary>
        private void BuildMemoryCard(RectTransform list)
        {
            RectTransform memory = TextCard(list, Core.Session.MemoryOverlayText.CardHeading,
                                            Core.Session.MemoryOverlayText.CardNote, HubStyle.TouchMin + 16f);
            memory.name = "PlaytestMemory";
            UIButton toggle = EmberforgeUI.Button("ToggleMemory", memory, MemoryButtonText(), HubStyle.FontButton,
                                                  ForgeButtonKind.Secondary);
            UIBuilder.Box(toggle.Root, 30f, 24f, 440f, HubStyle.TouchMin, new Vector2(0f, 0f));
            toggle.OnClick(delegate
            {
                App.Audio.Tap();
                MemoryOverlay.SetShown(!MemoryOverlay.Shown);
                if (toggle.Label != null) toggle.Label.text = MemoryButtonText();
            });
        }

        private static string MemoryButtonText()
        {
            return MemoryOverlay.Shown ? Core.Session.MemoryOverlayText.HideButton : Core.Session.MemoryOverlayText.ShowButton;
        }

        /// <summary>A card as tall as its words: a heading (none when empty), the body at the A2 floor's 24, and
        /// <paramref name="extra"/> room under the words for a control.</summary>
        private static RectTransform TextCard(RectTransform parent, string heading, string body, float extra)
        {
            bool headed = !string.IsNullOrEmpty(heading);
            float top = headed ? 64f : 24f;
            RectTransform card = Card(parent, 100f);
            if (headed) Heading(card, heading);
            Text text = EmberforgeUI.Body("Body", card, body, UITheme.FontSmall, Emberforge.TextBody, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            UIBuilder.Box(text.rectTransform, 30f, -top, CardWidth - 90f, 100f, new Vector2(0f, 1f));
            float height = Mathf.Ceil(text.preferredHeight) + 8f;
            UIBuilder.Box(text.rectTransform, 30f, -top, CardWidth - 90f, height, new Vector2(0f, 1f));
            card.GetComponent<LayoutElement>().preferredHeight = top + height + 24f + extra;
            return card;
        }

        /// <summary>Shows the Playtest page in place of this page's list, or puts the list back.</summary>
        private void ShowPlaytestPage(bool open)
        {
            if (_playtestPage == null) return;
            _playtestPage.gameObject.SetActive(open);
            if (_scroll != null) _scroll.gameObject.SetActive(!open);
            if (open && _playtestScroll != null)
                _playtestScroll.content.anchoredPosition = new Vector2(_playtestScroll.content.anchoredPosition.x, 0f);
        }

        /// <summary>For the capture tool: the Playtest page open, at its top or at its foot.</summary>
        public void OpenPlaytestForCapture(bool end)
        {
            ShowPlaytestPage(true);
            if (end && _playtestScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                _playtestScroll.verticalNormalizedPosition = 0f;
            }
        }

        // ------------------------------------------------------------------ shared

        /// <summary>
        /// A section heading, and deliberately not a ribbon: this page is a column of three cards
        /// and a ribbon laid across each of them would be three banners in a stack. See the note
        /// on EmberforgeUI.Heading.
        /// </summary>
        private static void Heading(RectTransform card, string text)
        {
            EmberforgeUI.Heading("Heading", card, text, 30f, -22f);
        }

        /// <summary>A card that shares its row with another: it takes an equal share of the width
        /// instead of the full card width.</summary>
        private static RectTransform HalfCard(RectTransform parent, float height)
        {
            RectTransform card = Card(parent, height);
            LayoutElement element = card.GetComponent<LayoutElement>();
            element.preferredWidth = -1f;
            element.flexibleWidth = 1f;
            return card;
        }

        private static RectTransform Card(RectTransform parent, float height)
        {
            RectTransform card = UIBuilder.Node("Card", parent);
            UIBuilder.Sized(card, CardWidth, height);
            EmberforgeUI.PanelOn(card, false);
            return card;
        }
    }
}
