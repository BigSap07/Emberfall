using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Core.Data;
using Emberfall.Core.Progression;
using Emberfall.Core.Session;

namespace Emberfall.UI.Screens
{
    /// <summary>
    /// THE A2 PASS (R68): the Wayfarer's Road in the Store, drawn in Skin A2. A cream header on the left (season, tier,
    /// one explanation line) with two controls on the right and a clear gap between them: UNLOCK PREMIUM above THE
    /// ROAD (Quiet). Five tiers a page, a free tile and a paid tile for each, the tier number above them.
    ///
    /// ONE ORANGE: the first claimable tile on the page takes the Primary and every other CLAIM is a Secondary, so
    /// UNLOCK PREMIUM is the Primary only while nothing on the Pass can be claimed (StorePick.PassUnlockRole). CLAIMED
    /// and NOT YET are status chips, never buttons. A paid tier with no reward is a thin quiet placeholder.
    ///
    /// NOTHING HERE DECIDES A RULE. Tiers, rewards, states and prices are read off WayfarersRoad.Peek and
    /// StoreOffers.View; a claim goes through ClaimFree, ClaimPaid and OpenPaidPicker, a purchase through Buy, the
    /// same handlers the old page uses. The paid track's contents are on the tiles in full before anything is bought,
    /// and what is bought stays Sealed. The old BuildPass in StoreScreen.cs is left as it was for the switch-off path.
    /// </summary>
    public sealed partial class StoreScreen
    {
        private const float A2PassSummaryHeight = 164f;
        private const float A2PassGap = 12f;
        private const float A2PassNumberRow = 38f;
        private const float A2PassPagerHeight = 56f;
        private const float A2PassTileGap = 14f;
        private const float A2PassLabelColumn = 96f;
        private const float A2PassMark = 64f;
        private const float A2PassStateHeight = 56f;
        private const float A2PassThinHeight = 52f;
        private const float A2PassUnlockWidth = 420f;
        private const float A2PassUnlockHeight = 60f;
        private const float A2PassRoadHeight = 54f;

        private void BuildA2Pass(StoreView view, long now)
        {
            _passPrimaryGiven = false;
            if (!view.PassOpen)
            {
                Text none = A2Kit.Label("None", _body, "No season is running.", 28, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.FillParent(none.rectTransform, 0f);
                return;
            }
            PassView road = WayfarersRoad.Peek(App.Session, now);   // read only: opening the tab writes nothing; a claim or a purchase rolls the season itself
            StoreOfferView premium = Find(view, StoreOffers.PassOfferId);
            int tiers = WayfarersRoadConfig.TierCount;
            _page = Mathf.Clamp(_page, 0, StorePick.PassPages(tiers) - 1);

            bool anyClaimable = false;
            for (int i = 0; i < road.Tiers.Count; i++) if (road.Tiers[i].CanClaim) anyClaimable = true;
            for (int i = 0; i < view.Paid.Count; i++) if (view.Paid[i].CanClaim) anyClaimable = true;

            BuildA2PassSummary(view, premium, anyClaimable, tiers);

            // The rows: the room left after the header, the number row and the pager is shared by the two tracks.
            float room = A2ContentHeight - (A2PassSummaryHeight + A2PassGap + A2PassNumberRow + 10f + A2PassGap + A2PassPagerHeight);
            float freeHeight = Mathf.Clamp(room * 0.5f, 220f, 300f);
            float paidHeight = Mathf.Clamp(room - freeHeight, 230f, 280f);

            float numberTop = A2PassSummaryHeight + A2PassGap;
            float freeTop = numberTop + A2PassNumberRow;
            float paidTop = freeTop + freeHeight + 10f;
            float firstX = A2PassLabelColumn + A2PassTileGap;
            float tileWidth = Mathf.Floor((ContentWidth - firstX - (StorePick.PassPerPage - 1) * A2PassTileGap) / StorePick.PassPerPage);

            Text freeLabel = A2Kit.Chunky("FreeLabel", _body, "FREE", 30, A2Kit.StarOn, TextAnchor.MiddleCenter);
            UIBuilder.Box(freeLabel.rectTransform, 0f, -(freeTop + freeHeight * 0.5f - 22f), A2PassLabelColumn, 44f, new Vector2(0f, 1f));
            Text paidLabel = A2Kit.Chunky("PaidLabel", _body, "PAID", 30, view.PassOwned ? A2Kit.StarOn : A2Kit.WithAlpha(A2Kit.TextOnDark, 0.75f), TextAnchor.MiddleCenter);
            UIBuilder.Box(paidLabel.rectTransform, 0f, -(paidTop + paidHeight * 0.5f - 22f), A2PassLabelColumn, 44f, new Vector2(0f, 1f));

            for (int c = 0; c < StorePick.PassPerPage; c++)
            {
                int tier = _page * StorePick.PassPerPage + c + 1;
                if (tier > tiers) break;
                float x = firstX + c * (tileWidth + A2PassTileGap);
                PassTierView freeTier = tier - 1 < road.Tiers.Count ? road.Tiers[tier - 1] : null;
                StorePaidTierView paidTier = null;
                for (int p = 0; p < view.Paid.Count; p++) if (view.Paid[p].Tier == tier) paidTier = view.Paid[p];

                Text num = A2Kit.Chunky("Num" + tier, _body, tier.ToString(), 30, road.Reached >= tier ? A2Kit.StarOn : A2Kit.WithAlpha(A2Kit.TextOnDark, 0.75f), TextAnchor.MiddleCenter);
                UIBuilder.Box(num.rectTransform, x, -numberTop, tileWidth, A2PassNumberRow, new Vector2(0f, 1f));

                if (freeTier != null) BuildA2FreeTile(freeTier, x, freeTop, tileWidth, freeHeight);
                BuildA2PaidTile(paidTier, tier, view.PassOwned, x, paidTop, tileWidth, paidHeight);
            }

            // the pages: arrows either side of the page label
            int pages = StorePick.PassPages(tiers);
            float navY = paidTop + paidHeight + A2PassGap;
            UIButton prev = A2Kit.Button("Prev", _body, "<", 34, A2ButtonKind.Quiet);
            UIBuilder.Box(prev.Root, -330f, -navY, StorePick.ArrowSize, A2PassPagerHeight, new Vector2(0.5f, 1f));
            prev.Interactable = _page > 0;
            prev.OnClick(delegate { _page--; App.Audio.Tap(); Rebuild(); });
            UIButton next = A2Kit.Button("Next", _body, ">", 34, A2ButtonKind.Quiet);
            UIBuilder.Box(next.Root, 330f, -navY, StorePick.ArrowSize, A2PassPagerHeight, new Vector2(0.5f, 1f));
            next.Interactable = _page < pages - 1;
            next.OnClick(delegate { _page++; App.Audio.Tap(); Rebuild(); });
            Text label = A2Kit.Label("Page", _body, StorePick.PassPageText(_page, tiers), 26, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.Box(label.rectTransform, 0f, -navY, 560f, A2PassPagerHeight, new Vector2(0.5f, 1f));
            UIBuilder.BestFit(label, StorePick.MinTextSize, 26);
        }

        private void BuildA2PassSummary(StoreView view, StoreOfferView premium, bool anyClaimable, int tiers)
        {
            RectTransform summary = UIBuilder.Node("Summary", _body);
            UIBuilder.Box(summary, 0f, 0f, ContentWidth, A2PassSummaryHeight, new Vector2(0.5f, 1f));
            Image panel = A2Kit.ChunkPanel("Panel", summary, 26);
            UIBuilder.FillParent(panel.rectTransform.parent as RectTransform, 0f);

            float left = 32f;
            float textWidth = ContentWidth - A2PassUnlockWidth - 2f * left - 24f;
            Text title = A2Kit.Chunky("Title", summary, StorePick.PassSeasonLine(view.PassSeason, view.PassDaysLeft), 40, A2Kit.StarGold, TextAnchor.MiddleLeft);
            UIBuilder.Box(title.rectTransform, left, -14f, textWidth, 46f, new Vector2(0f, 1f));
            Text sub = A2Kit.Label("Sub", summary, StorePick.PassTierLine(view.PassReached, tiers), 28, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(sub.rectTransform, left, -62f, textWidth, 36f, new Vector2(0f, 1f));
            Text track = A2Kit.Label("Track", summary, StorePick.PassHowLine(view.PassNeedsLoop), 24, view.PassNeedsLoop ? A2Kit.EmberBevel : A2Kit.InkSoft, TextAnchor.UpperLeft, A2Kit.BodyBold);
            UIBuilder.Box(track.rectTransform, left, -100f, textWidth, 48f, new Vector2(0f, 1f));
            UIBuilder.BestFit(track, StorePick.MinTextSize, 24);

            // right side: UNLOCK PREMIUM (or the active chip) above THE ROAD, a clear gap between
            if (view.PassOwned)
            {
                RectTransform chip = UIBuilder.Node("Owned", summary);
                UIBuilder.Box(chip, -left, -14f, A2PassUnlockWidth, A2PassUnlockHeight, new Vector2(1f, 1f));
                Image plate = UIBuilder.Panel("Plate", chip, A2Kit.WithAlpha(A2Kit.Good, 0.3f), 18);
                plate.raycastTarget = false;
                UIBuilder.FillParent(plate.rectTransform, 0f);
                UIBuilder.Frame("Edge", plate.rectTransform, A2Kit.GoodStroke, 18, 3);
                Text word = A2Kit.Label("Text", chip, StorePick.PassActiveLabel, 28, A2Kit.GoodStroke, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.FillParent(word.rectTransform, 10f, 0f, 10f, 0f);
                UIBuilder.BestFit(word, StorePick.MinTextSize, 28);
            }
            else if (premium != null)
            {
                bool pending = _service != null && _service.Flow != null && _service.Flow.IsPending(premium.Id);
                int role = StorePick.PassUnlockRole(false, anyClaimable);
                UIButton unlock = A2Kit.Button("Buy" + premium.Id, summary, StorePick.PassUnlockLabel(premium.PriceLabel, CanBuy, pending), 30,
                                               role == StorePick.RolePrimary ? A2ButtonKind.Primary : A2ButtonKind.Secondary);
                UIBuilder.Box(unlock.Root, -left, -14f, A2PassUnlockWidth, A2PassUnlockHeight, new Vector2(1f, 1f));
                UIBuilder.BestFit(unlock.Label, StorePick.MinTextSize, 30);
                unlock.Interactable = CanBuy && premium.Available && !pending;
                string id = premium.Id;
                unlock.OnClick(delegate { Buy(id, ""); });
            }

            UIButton openRoad = A2Kit.Button("OpenRoad", summary, StorePick.PassRoadLabel, 30, A2ButtonKind.Quiet);
            UIBuilder.Box(openRoad.Root, -left, -(14f + A2PassUnlockHeight + 22f), A2PassUnlockWidth, A2PassRoadHeight, new Vector2(1f, 1f));
            openRoad.Interactable = Router.WayfarersRoad != null;
            openRoad.OnClick(delegate { App.Audio.Tap(); Router.Show(ScreenId.WayfarersRoad); });
        }

        // ------------------------------------------------------------------ the tiles

        /// <summary>A tile's face: claimed sits back on plain cream, locked in the darker well, the rest bright; a hero pick has a teal rim.</summary>
        private RectTransform A2PassTile(string name, float x, float y, float width, float height, bool claimed, bool locked, bool selector)
        {
            Color face = claimed ? A2Kit.Cream : locked ? A2Kit.CreamWell : A2Kit.Card;
            Image tile = UIBuilder.Panel(name, _body, face, 18);
            UIBuilder.Box(tile.rectTransform, x, -y, width, height, new Vector2(0f, 1f));
            UIBuilder.Frame("Edge", tile.rectTransform, selector ? A2Kit.Teal : A2Kit.Ink, 18, 3);
            return tile.rectTransform;
        }

        private void BuildA2FreeTile(PassTierView t, float x, float y, float width, float height)
        {
            RectTransform tile = A2PassTile("Free" + t.Tier, x, y, width, height, t.Claimed, false, t.Kind == PassRewardKind.Selector);
            A2PassFace(tile, t.Kind, t.Line, t.Detail, t.Claimed ? 0.55f : 1f, width, height);
            int tier = t.Tier;
            bool selector = t.Kind == PassRewardKind.Selector;
            if (t.Claimed) A2PassChip(tile, StorePick.PassClaimedLabel, A2Kit.GoodStroke, width);
            else if (t.CanClaim)
            {
                A2PassClaim(tile, StorePick.PassClaimLabel(selector), width, delegate
                {
                    if (selector) { App.Audio.Tap(); Router.Show(ScreenId.WayfarersRoad); return; }
                    ClaimFree(tier);
                });
            }
            else A2PassChip(tile, StorePick.PassNotYetLabel, A2Kit.InkSoft, width);
        }

        private void BuildA2PaidTile(StorePaidTierView t, int tier, bool owned, float x, float y, float width, float height)
        {
            if (t == null)
            {
                // nothing is paid at this tier: a thin quiet strip, not a tile
                Image thin = UIBuilder.Panel("Paid" + tier, _body, A2Kit.WithAlpha(A2Kit.CreamWell, 0.45f), 14);
                UIBuilder.Box(thin.rectTransform, x, -y, width, A2PassThinHeight, new Vector2(0f, 1f));
                thin.raycastTarget = false;
                Text word = A2Kit.Label("Text", thin.rectTransform, StorePick.PassNoPaidLabel, 22, A2Kit.TextOnDark, TextAnchor.MiddleCenter, A2Kit.BodyBold);
                UIBuilder.FillParent(word.rectTransform, 8f, 0f, 8f, 0f);
                word.color = A2Kit.WithAlpha(A2Kit.TextOnDark, 0.8f);
                return;
            }
            RectTransform tile = A2PassTile("Paid" + tier, x, y, width, height, t.Claimed, !owned, t.Kind == PassRewardKind.Selector);
            // the contents in full, with the headline above them: nothing about a paid tier is hidden before buying
            A2PassFace(tile, t.Kind, t.Short, StorePick.PassPaidDetail(t.Short, t.Line), owned ? (t.Claimed ? 0.55f : 1f) : 0.7f, width, height);
            if (!owned) { A2PassChip(tile, StorePick.PassLockedLabel, A2Kit.InkSoft, width); return; }
            if (t.Claimed) { A2PassChip(tile, StorePick.PassClaimedLabel, A2Kit.GoodStroke, width); return; }
            if (!t.CanClaim) { A2PassChip(tile, StorePick.PassNotYetLabel, A2Kit.InkSoft, width); return; }
            int number = t.Tier;
            PassRewardKind kind = t.Kind;
            int stars = t.Stars;
            A2PassClaim(tile, StorePick.PassClaimLabel(kind == PassRewardKind.Selector), width, delegate
            {
                if (kind != PassRewardKind.Selector) { ClaimPaid(number, null); return; }
                OpenPaidPicker(number, stars);
            });
        }

        /// <summary>The reward's mark top left, the short line beside it, the full contents under them.</summary>
        private void A2PassFace(RectTransform tile, PassRewardKind kind, string line, string detail, float alpha, float width, float height)
        {
            Color tint = kind == PassRewardKind.Selector ? UITheme.Mythic
                       : kind == PassRewardKind.Dust ? UITheme.Dust
                       : kind == PassRewardKind.Slag ? UITheme.Slag
                       : kind == PassRewardKind.Cosmetic ? A2Kit.StarGold : UITheme.Gold;
            Sprite kitMark = KitIconFor(kind);
            // the road's own dust and slag marks are dark, so on this tile they sit on the same light plate the road uses
            Color plateTone = kind == PassRewardKind.Dust && UiKit.Icon("road_dust") != null ? WayfarersRoadScreen.DustPlate
                            : kind == PassRewardKind.Slag && UiKit.Icon("road_slag") != null ? WayfarersRoadScreen.SlagPlate : Color.clear;
            if (plateTone.a > 0f)
            {
                Image plate = UIBuilder.Img("Plate", tile, TextureLab.Circle(128), UITheme.WithAlpha(plateTone, alpha * 0.92f));
                plate.raycastTarget = false;
                UIBuilder.Box(plate.rectTransform, 14f, -14f, A2PassMark, A2PassMark, new Vector2(0f, 1f));
            }
            Image mark = UIBuilder.Img("Mark", tile, kitMark != null ? kitMark : IconFor(kind),
                                       kitMark != null ? UITheme.WithAlpha(Color.white, alpha) : UITheme.WithAlpha(tint, alpha));
            mark.raycastTarget = false;
            UIBuilder.Box(mark.rectTransform, 14f, -14f, A2PassMark, A2PassMark, new Vector2(0f, 1f));

            float textLeft = 14f + A2PassMark + 10f;
            Text text = A2Kit.Label("Line", tile, line, 26, A2Kit.Ink, TextAnchor.MiddleLeft, A2Kit.BodyBold);
            UIBuilder.Box(text.rectTransform, textLeft, -12f, width - textLeft - 12f, A2PassMark + 4f, new Vector2(0f, 1f));
            UIBuilder.BestFit(text, StorePick.MinTextSize, 26);
            if (!string.IsNullOrEmpty(detail))
            {
                float detailTop = 14f + A2PassMark + 10f;
                float detailRoom = height - detailTop - A2PassStateHeight - 24f;
                Text d = A2Kit.Label("Detail", tile, detail, 24, A2Kit.InkSoft, TextAnchor.UpperLeft, A2Kit.BodyBold);
                UIBuilder.Box(d.rectTransform, 14f, -detailTop, width - 28f, Mathf.Max(StorePick.MinTextSize * 2f, detailRoom), new Vector2(0f, 1f));
                UIBuilder.BestFit(d, StorePick.MinTextSize, 24);
            }
        }

        /// <summary>A status chip at the foot of a tile: a word, not a button.</summary>
        private static void A2PassChip(RectTransform tile, string word, Color ink, float width)
        {
            RectTransform chip = UIBuilder.Node("State", tile);
            UIBuilder.Box(chip, 0f, 12f, width - 28f, A2PassStateHeight, new Vector2(0.5f, 0f));
            Image plate = UIBuilder.Panel("Plate", chip, A2Kit.WithAlpha(ink, 0.12f), 16);
            plate.raycastTarget = false;
            UIBuilder.FillParent(plate.rectTransform, 0f);
            UIBuilder.Frame("Edge", plate.rectTransform, A2Kit.WithAlpha(ink, 0.7f), 16, 2);
            Text text = A2Kit.Label("Text", chip, word, 24, ink, TextAnchor.MiddleCenter, A2Kit.BodyBold);
            UIBuilder.FillParent(text.rectTransform, 8f, 0f, 8f, 0f);
            UIBuilder.BestFit(text, StorePick.MinTextSize, 24);
        }

        /// <summary>CLAIM or CHOOSE at the foot of a tile: the first on the page is the Primary, the rest are Secondary.</summary>
        private void A2PassClaim(RectTransform tile, string word, float width, System.Action action)
        {
            int role = StorePick.NextRole(true, ref _passPrimaryGiven);
            UIButton b = A2Kit.Button("Claim", tile, word, 30, role == StorePick.RolePrimary ? A2ButtonKind.Primary : A2ButtonKind.Secondary);
            UIBuilder.Box(b.Root, 0f, 12f, width - 28f, A2PassStateHeight, new Vector2(0.5f, 0f));
            UIBuilder.BestFit(b.Label, StorePick.MinTextSize, 30);
            b.OnClick(delegate { action(); });
        }
    }
}
