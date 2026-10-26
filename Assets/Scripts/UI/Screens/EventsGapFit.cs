using UnityEngine;
using Emberfall.Core.Session;

namespace Emberfall.UI
{
    /// <summary>
    /// P1 polish, Events detail pane: the quest list is cut to whole rows and the room that leaves is spread as three equal
    /// extra gaps (under the head, under the next-up card, and between the last quest row and the offers), so a pane with
    /// one open quest has no hole between the list and the offers and a pane with many never shows half a row.
    ///
    /// The pane is laid out by anchors, so its height is only known after the canvas has been laid out and changes with the
    /// window's aspect. This reads the height each frame it changes and rewrites four offsets from the offsets the screen
    /// built them with; nothing is ever added to the pane, no row is made smaller, and with the polish switch off the
    /// screen never attaches this at all.
    /// </summary>
    public sealed class EventsGapFit : MonoBehaviour
    {
        private RectTransform _detail;
        private RectTransform _card;
        private RectTransform _heading;
        private RectTransform _count;
        private RectTransform _scroll;
        private float _listTop;
        private float _bottomReserve;
        private int _open;
        private float _rowStep;
        private float _rowGap;

        private Vector2 _cardMin, _cardMax, _headMin, _headMax, _countMin, _countMax;
        private float _lastHeight = -1f;

        public void Bind(RectTransform detail, RectTransform card, RectTransform heading, RectTransform count,
                         RectTransform scroll, float listTop, float bottomReserve, int openQuests, float rowHeight, float rowGap)
        {
            _detail = detail;
            _card = card;
            _heading = heading;
            _count = count;
            _scroll = scroll;
            _listTop = listTop;
            _bottomReserve = bottomReserve;
            _open = openQuests;
            _rowStep = rowHeight + rowGap;
            _rowGap = rowGap;
            _cardMin = card.offsetMin; _cardMax = card.offsetMax;
            _headMin = heading.offsetMin; _headMax = heading.offsetMax;
            _countMin = count.offsetMin; _countMax = count.offsetMax;
        }

        private void LateUpdate()
        {
            if (_detail == null) return;
            float height = _detail.rect.height;
            if (height <= 0f || Mathf.Approximately(height, _lastHeight)) return;
            _lastHeight = height;
            Fit(height);
        }

        private void Fit(float height)
        {
            float g = P1Layout.ExtraGap(height - _listTop - _bottomReserve, _open, _rowStep - _rowGap, _rowGap);
            Shift(_card, _cardMin, _cardMax, g);
            Shift(_heading, _headMin, _headMax, 2f * g);
            Shift(_count, _countMin, _countMax, 2f * g);
            _scroll.offsetMax = new Vector2(_scroll.offsetMax.x, -(_listTop + 2f * g));
            _scroll.offsetMin = new Vector2(_scroll.offsetMin.x, _bottomReserve + g);
        }

        private static void Shift(RectTransform rt, Vector2 baseMin, Vector2 baseMax, float down)
        {
            rt.offsetMin = new Vector2(baseMin.x, baseMin.y - down);
            rt.offsetMax = new Vector2(baseMax.x, baseMax.y - down);
        }
    }
}
