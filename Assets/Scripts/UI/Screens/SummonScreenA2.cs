using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Session;
using Emberfall.UI.Summon;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 RIFT (N1): the Rift drawn to the A2 language. A round back disc and the word RIFT on the left, the shared
    /// top bar slimmed to Gold and Lilies on the right, the painted rift portal turning slowly on the backdrop, and one
    /// cream plate under it that says what the next pull does, the odds, the two pull buttons and the opening
    /// guarantee. Built only while SummonA2Switch is on; the pre N1 screen is the other half of this partial class and
    /// is left untouched.
    ///
    /// THE PORTAL IS THE SEQUENCE'S PORTAL. The two flat rings the old idle screen drew (and the halo and core behind
    /// them) are replaced by the painted portal the summon sequence grows behind its light. Both take the sprite and the
    /// turn from RiftPortal, so the screen at rest shows the thing the reveal opens. At rest it only turns and breathes:
    /// the reveal (the light, the tell, the flash, the hero) is SummonSequence's and is not played here. The old fields
    /// _portalRingOuter, _portalRingInner and _portalCore are not built in this half and stay null.
    ///
    /// ONE ORANGE BUTTON. PULL is the Primary, enabled or waiting. When the purse cannot pay for it, it stays orange but
    /// dressed as waiting (the language doc's rule for a Primary that waits on a currency) and its cost line becomes the
    /// shortfall, the same words as before. PULL X10 is a Secondary in every state, as it was subordinated before.
    ///
    /// NOTHING HERE DECIDES A RULE. A pull is DoSummon, the loop over GameSession.Summon, charged against free Lilies and
    /// saved as before; the guarantee is GameSession.PityGuaranteedSummons; the words and the control come from the pure
    /// SummonPick. The headline and the odds line are the shared RefreshStage and OddsLine, read off the session.
    ///
    /// THE SAME NODE NAMES where there is the same thing: "Header/Back" for the coach, "PullOne", "PullTen" (each with a
    /// "Cost" line), "Headline", "Line", "Pity", "Track", "Chest", "PityLabel".
    /// </summary>
    public sealed partial class SummonScreen
    {
        // ------------------------------------------------------------------ constants

        private const float A2HeaderHeight = 108f;
        private const float A2HeaderTop = 12f;              // puts the header's middle on the pills' middle (TopBarHeight / 2)
        private const float A2BottomMargin = 32f;
        private const float A2PlateWidth = 1500f;
        private const float A2PlateHeight = 326f;
        private const float A2StageGap = 8f;
        private const float A2PortalSize = 440f;
        private const float A2HaloSize = 760f;
        private const float A2PullHeight = 88f;
        private const float A2PullOneWidth = 560f;
        private const float A2PullTenWidth = 460f;
        private const float A2PullGap = 24f;
        private const float A2BagWidth = 200f;
        private const float A2BagHeight = 72f;
        private const float A2PityWidth = 1000f;
        private const float A2PityHeight = 34f;
        private const float A2ChestSize = 40f;

        // ------------------------------------------------------------------ state

        /// <summary>Which half of this partial class built the screen (decided once, at Build).</summary>
        private bool _a2;

        private Image _a2Portal;
        private Image _a2Halo;

        /// <summary>Flags the capture tooling and the harness read: this screen drew the A2 half.</summary>
        public bool IsA2 { get { return _a2; } }

        /// <summary>The shared top bar stays, slimmed to Gold and Lilies (HudTopBar.SetSlim), only while this half is on.</summary>
        public override bool SlimTopBar { get { return _a2; } }

        /// <summary>The pull buttons, for the capture tooling and the harness (null until built).</summary>
        public UIButton A2PullOne { get { return _pullOne; } }
        public UIButton A2PullTen { get { return _pullTen; } }

        // ------------------------------------------------------------------ build

        private void BuildA2()
        {
            _a2 = true;

            A2Kit.Backdrop(Root);
            BuildA2Stage();
            BuildA2Plate();
            BuildA2Bag();
            BuildA2Header();

            _sequence = SummonSequence.Build(App.OverlayLayer);
            // Keeps the synthesised tones this screen already played, until real SFX replace it.
            if (SummonAudio.Hook == null) SummonAudio.Hook = new SfxSummonAudio(App.Audio);
        }

        private void BuildA2Header()
        {
            RectTransform header = UIBuilder.Node("Header", Root);
            UIBuilder.TopStrip(header, A2HeaderHeight, A2HeaderTop, UITheme.ScreenPadding);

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
            backHandle.OnClick(delegate { App.Audio.Tap(); Router.Back(); });

            Text title = A2Kit.Chunky("Title", header, SummonPick.TitleWord, 56, A2Kit.TextOnDark, TextAnchor.MiddleLeft);
            UIBuilder.Outlined(title, A2Kit.InkDeep, 3f);
            UIBuilder.Box(title.rectTransform, HubStyle.TouchMin + 18f, 0f, 560f, A2HeaderHeight, new Vector2(0f, 0.5f));
        }

        /// <summary>
        /// The stage: the painted rift portal on the backdrop, centred in the room between the header and the plate. It
        /// stretches between them, so a shorter canvas gives it a shorter stage and the fixed size portal still fits
        /// (966 canvas - 120 header - 366 plate and gap = 480, against a 440 portal).
        /// </summary>
        private void BuildA2Stage()
        {
            RectTransform stage = UIBuilder.Node("Stage", Root);
            stage.anchorMin = Vector2.zero;
            stage.anchorMax = Vector2.one;
            stage.offsetMin = new Vector2(0f, A2BottomMargin + A2PlateHeight + A2StageGap);
            stage.offsetMax = new Vector2(0f, -(A2HeaderTop + A2HeaderHeight));

            RectTransform portal = UIBuilder.Node("Portal", stage);
            UIBuilder.Box(portal, 0f, 0f, A2PortalSize, A2PortalSize, new Vector2(0.5f, 0.5f));

            // A soft warm light behind the portal so it sits in the room rather than on a flat painting.
            _a2Halo = UIBuilder.Img("Halo", portal, TextureLab.Glow(256, 1.6f), A2Kit.WithAlpha(A2Kit.StarOn, 0.28f));
            UIBuilder.Box(_a2Halo.rectTransform, 0f, 0f, A2HaloSize, A2HaloSize, new Vector2(0.5f, 0.5f));
            _a2Halo.raycastTarget = false;

            // The sequence's own sprite. With no kit art there is no sprite: one plain ring stands in so the screen
            // is never an empty stage.
            Sprite painted = RiftPortal.Sprite();
            _a2Portal = UIBuilder.Img("Rift", portal, painted != null ? painted : TextureLab.Ring(256, 12),
                                      painted != null ? Color.white : A2Kit.WithAlpha(A2Kit.Teal, 0.8f));
            _a2Portal.preserveAspect = true;
            _a2Portal.raycastTarget = false;
            UIBuilder.FillParent(_a2Portal.rectTransform, 0f);
        }

        /// <summary>The cream plate: what the next pull does, the odds, the two buttons and the opening guarantee.</summary>
        private void BuildA2Plate()
        {
            RectTransform plate = UIBuilder.Node("Plate", Root);
            UIBuilder.Box(plate, 0f, A2BottomMargin, A2PlateWidth, A2PlateHeight, new Vector2(0.5f, 0f));
            Image face = A2Kit.ChunkPanel("Panel", plate, 26);
            UIBuilder.FillParent(face.rectTransform.parent as RectTransform, 0f);

            // Rows are measured up from the plate's bottom edge, so the block stays on screen at any canvas height.
            _pityLabel = A2Kit.Label("PityLabel", plate, "", 22, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.Box(_pityLabel.rectTransform, 0f, 20f, 1200f, 30f, new Vector2(0.5f, 0f));

            BuildA2Pity(plate, 58f);
            BuildA2Pulls(plate, 108f);

            _stageLine = A2Kit.Label("Line", plate, "", 24, A2Kit.InkSoft, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.Box(_stageLine.rectTransform, 0f, 208f, 1380f, 32f, new Vector2(0.5f, 0f));

            _stageHeadline = A2Kit.Label("Headline", plate, "", 40, A2Kit.Ink, TextAnchor.MiddleCenter, A2Kit.Display);
            UIBuilder.Box(_stageHeadline.rectTransform, 0f, 254f, 1380f, 54f, new Vector2(0.5f, 0f));
        }

        private void BuildA2Pulls(RectTransform plate, float y)
        {
            float total = A2PullOneWidth + A2PullGap + A2PullTenWidth;
            float oneX = -total * 0.5f + A2PullOneWidth * 0.5f;
            float tenX = total * 0.5f - A2PullTenWidth * 0.5f;

            // PULL: the Primary. Lily mark and the word on the left, the cost on the right, each on its own edge so the
            // cost can grow to "NEED 1122 MORE" without reaching the word.
            _pullOne = A2Kit.Button("PullOne", plate, SummonPick.OneLabel, 40, A2ButtonKind.Primary);
            UIBuilder.Box(_pullOne.Root, oneX, y, A2PullOneWidth, A2PullHeight, new Vector2(0.5f, 0f));
            Image lily = A2Icons.Img("Lily", _pullOne.Background.rectTransform, IconsPick.Shards, TextureLab.CrystalIcon(64), UITheme.Shard);
            UIBuilder.Box(lily.rectTransform, 34f, 0f, 40f, 40f, new Vector2(0f, 0.5f));
            lily.raycastTarget = false;
            _pullOne.Label.alignment = TextAnchor.MiddleLeft;
            UIBuilder.Box(_pullOne.Label.rectTransform, 92f, 0f, 200f, 60f, new Vector2(0f, 0.5f));
            _pullOne.SubLabel = A2Kit.Label("Cost", _pullOne.Background.rectTransform, "", 28, A2Kit.TextOnDark, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(_pullOne.SubLabel.rectTransform, -28f, 0f, 260f, 40f, new Vector2(1f, 0.5f));
            UIBuilder.Shadowed(_pullOne.SubLabel, A2Kit.LabelShadowOf(A2ButtonKind.Primary), 2f);
            _pullOne.OnClick(delegate { DoSummon(1); });

            // PULL X10: a Secondary in every state.
            _pullTen = A2Kit.Button("PullTen", plate, SummonPick.TenLabel, 34, A2ButtonKind.Secondary);
            UIBuilder.Box(_pullTen.Root, tenX, y, A2PullTenWidth, A2PullHeight, new Vector2(0.5f, 0f));
            _pullTen.Label.alignment = TextAnchor.MiddleLeft;
            UIBuilder.Box(_pullTen.Label.rectTransform, 28f, 0f, 200f, 60f, new Vector2(0f, 0.5f));
            _pullTen.SubLabel = A2Kit.Label("Cost", _pullTen.Background.rectTransform, "", 24, A2Kit.TextOnDark, TextAnchor.MiddleRight, A2Kit.BodyBold);
            UIBuilder.Box(_pullTen.SubLabel.rectTransform, -24f, 0f, 220f, 40f, new Vector2(1f, 0.5f));
            UIBuilder.Shadowed(_pullTen.SubLabel, A2Kit.LabelShadowOf(A2ButtonKind.Secondary), 2f);
            _pullTen.OnClick(delegate { DoSummon(SummonPick.TenCount); });
        }

        /// <summary>The opening guarantee as a slim track with a tick at each pull and the chest at its end.</summary>
        private void BuildA2Pity(RectTransform plate, float y)
        {
            RectTransform row = UIBuilder.Node("Pity", plate);
            UIBuilder.Box(row, 0f, y, A2PityWidth, A2PityHeight, new Vector2(0.5f, 0f));

            Image trackFace = A2Kit.Well("Track", row, 14);
            RectTransform track = trackFace.rectTransform;
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.pivot = new Vector2(0.5f, 0.5f);
            track.offsetMin = new Vector2(0f, -A2PityHeight * 0.5f);
            track.offsetMax = new Vector2(-(A2ChestSize + 12f), A2PityHeight * 0.5f);

            _pityFill = UIBuilder.Panel("Fill", track, A2Kit.StarGold, 10);
            _pityFill.raycastTarget = false;
            RectTransform fill = _pityFill.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.pivot = new Vector2(0f, 0.5f);
            fill.offsetMin = new Vector2(4f, 4f);
            fill.offsetMax = new Vector2(-4f, -4f);

            // A tick at each pull boundary inside the guarantee: with a three pull guarantee the segments ARE the pulls.
            for (int i = 1; i < GameSession.PityGuaranteedSummons; i++)
            {
                float t = i / (float)GameSession.PityGuaranteedSummons;
                Image tick = UIBuilder.Img("Tick" + i, track, TextureLab.Diamond(32), A2Kit.Ink);
                tick.raycastTarget = false;
                RectTransform tickRect = tick.rectTransform;
                tickRect.anchorMin = new Vector2(t, 0.5f);
                tickRect.anchorMax = new Vector2(t, 0.5f);
                tickRect.pivot = new Vector2(0.5f, 0.5f);
                tickRect.sizeDelta = new Vector2(16f, 16f);
                tickRect.anchoredPosition = Vector2.zero;
            }

            _pityKitChest = A2Icons.Painted(IconsPick.Chest) != null;
            _pityChest = A2Icons.Img("Chest", row, IconsPick.Chest, TextureLab.Chest(64), A2Kit.StarGold);
            _pityChest.raycastTarget = false;
            UIBuilder.Box(_pityChest.rectTransform, 0f, 0f, A2ChestSize, A2ChestSize, new Vector2(1f, 0.5f));
        }

        /// <summary>
        /// BAG, a Quiet button over the stage's lower left. The old screen's currency strip carried a BAG chip beside the
        /// purse; the slim top bar has only two pills, so the way to the bag lives here instead of being a third pill.
        /// </summary>
        private void BuildA2Bag()
        {
            UIButton bag = A2Kit.Button("Bag", Root, "BAG", 32, A2ButtonKind.Quiet);
            UIBuilder.Box(bag.Root, UITheme.ScreenPadding, A2BottomMargin + A2PlateHeight + 16f, A2BagWidth, A2BagHeight, new Vector2(0f, 0f));
            bag.OnClick(delegate
            {
                if (App.Bag == null) return;
                App.Audio.Tap();
                App.Bag.Open();
            });
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>
        /// The portal turns at the sequence's own rate and the halo breathes. Time is the screen's own _spin, so a hidden
        /// screen does not advance it. Nothing of the reveal plays here.
        /// </summary>
        private void UpdateA2()
        {
            if (!_a2) return;
            if (_a2Portal != null) _a2Portal.rectTransform.localRotation = RiftPortal.Spin(_spin);
            if (_a2Halo != null)
            {
                float pulse = 1f + Mathf.Sin(_spin * 2.2f) * 0.05f;
                _a2Halo.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        /// <summary>Dresses the two pull buttons for what the purse can pay: PULL stays the orange Primary (waiting when poor), PULL X10 stays a Secondary.</summary>
        private void DressPullButtonsA2(int state)
        {
            A2Kit.SetKind(_pullOne, SummonPick.OneIsPrimary(state) ? A2ButtonKind.Primary : A2ButtonKind.Secondary);
            A2Kit.SetKind(_pullTen, SummonPick.TenIsPrimary(state) ? A2ButtonKind.Primary : A2ButtonKind.Secondary);
            A2Kit.SetDisabledMix(_pullOne, SummonPick.OneDisabledMix(state));
        }

        /// <summary>The opening guarantee. Once TotalSummons passes it the bar reads as SPENT and stays there (see the class note on the old half).</summary>
        private void RefreshPityA2()
        {
            int cap = GameSession.PityGuaranteedSummons;
            int total = App.Session.Profile.TotalSummons;
            int left = SummonPick.GuaranteeLeft(total, cap);

            EmberforgeUI.SetProgress(_pityFill, SummonPick.GuaranteeRatio(total, cap));
            _pityFill.color = left > 0 ? A2Kit.StarGold : A2Kit.StarDim;
            _pityChest.color = PityChestTint(left > 0);
            _pityLabel.color = left > 0 ? A2Kit.Ink : A2Kit.InkSoft;
            _pityLabel.text = SummonPick.GuaranteeText(left);
        }
    }
}
