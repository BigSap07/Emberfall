#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// THE A2 AUDIT (R82): the text floor and the touch floor, read off whatever a capture shows.
    ///
    /// The A2 rules (DESIGN-SCREEN-LANGUAGE.md): no text a player reads below 22 and no live touch target below 48, both in
    /// logical canvas units at the 1920x1080 reference. The per screen probes of the A2 runs (the R60 to R64 FONTS and GRAPHICS
    /// lines in PlayModeScreenshot) each covered one screen; this one runs on every capture, because ButtonHierarchyCheck.Report
    /// calls it, so one batch over the A2 targets is the whole audit. Tools/a2-audit-table.ps1 turns the lines into a table.
    ///
    /// Lines, all keyed by the capture file:
    ///   A2AUDIT &lt;file&gt; texts=N small=K min=S targets=M smalltargets=J mintarget=T truncated=X overlaps=Y
    ///   A2AUDIT-TEXT &lt;file&gt; size=S path 'text'          a shown text whose rendered size is below 22
    ///   A2AUDIT-TARGET &lt;file&gt; size=S path                a live button whose short side is below 48
    ///   A2AUDIT-TRUNC &lt;file&gt; path 'text'                  a text that draws fewer characters than it holds (a lost line)
    ///   A2AUDIT-OVERLAP &lt;file&gt; path under button 'text'    a text whose drawn glyphs fall inside a live button it is not part of and that draws over it
    ///
    /// The rendered size is the best fit size the generator used (or fontSize), times the node's own scale against the root
    /// canvas, so a label scaled by an animation reads at the size it is drawn. Editor only, it changes nothing on screen.
    /// </summary>
    public static class A2AuditCheck
    {
        public const int TextFloor = 22;
        public const int TouchFloor = 48;

        public static void Report(string captureFile)
        {
            Text[] texts = Object.FindObjectsByType<Text>(FindObjectsSortMode.None);
            Button[] buttons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None);
            List<RectTransform> live = new List<RectTransform>();
            int targets = 0, smallTargets = 0, minTarget = int.MaxValue;
            Vector3[] c = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = buttons[i];
                if (b == null || !b.interactable || !Shown(b.transform as RectTransform)) continue;
                RectTransform rt = (RectTransform)b.transform;
                live.Add(rt);
                targets++;
                float scale = RootScale(rt);
                rt.GetWorldCorners(c);
                int small = Mathf.RoundToInt(Mathf.Min(Mathf.Abs(c[2].x - c[0].x), Mathf.Abs(c[2].y - c[0].y)) / scale);
                if (small < minTarget) minTarget = small;
                if (small < TouchFloor)
                {
                    smallTargets++;
                    Debug.Log("A2AUDIT-TARGET " + captureFile + " size=" + small + " " + Path(rt));
                }
            }

            int shown = 0, smallTexts = 0, minText = int.MaxValue, truncated = 0, overlaps = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                Text t = texts[i];
                if (t == null || !t.enabled || string.IsNullOrEmpty(t.text) || t.text.Trim().Length == 0) continue;
                if (t.color.a < 0.05f || !Shown(t.rectTransform)) continue;
                shown++;
                int size = Rendered(t);
                if (size < minText) minText = size;
                if (size < TextFloor)
                {
                    smallTexts++;
                    Debug.Log("A2AUDIT-TEXT " + captureFile + " size=" + size + " " + Path(t.rectTransform) + " '" + Clip(t.text) + "'");
                }
                if (Truncated(t))
                {
                    truncated++;
                    Debug.Log("A2AUDIT-TRUNC " + captureFile + " " + Path(t.rectTransform) + " '" + Clip(t.text) + "'");
                }
                RectTransform under = OverlappedBy(t, live);
                if (under != null)
                {
                    overlaps++;
                    Debug.Log("A2AUDIT-OVERLAP " + captureFile + " " + Path(t.rectTransform) + " under " + Path(under) + " '" + Clip(t.text) + "'");
                }
            }
            if (minText == int.MaxValue) minText = 0;
            if (minTarget == int.MaxValue) minTarget = 0;
            Debug.Log("A2AUDIT " + captureFile + " texts=" + shown + " small=" + smallTexts + " min=" + minText + " targets=" + targets
                      + " smalltargets=" + smallTargets + " mintarget=" + minTarget + " truncated=" + truncated + " overlaps=" + overlaps);
        }

        /// <summary>The size the text is drawn at, in logical units of its root canvas.</summary>
        public static int Rendered(Text t)
        {
            int size = t.fontSize;
            if (t.resizeTextForBestFit)
            {
                int used = t.cachedTextGenerator.fontSizeUsedForBestFit;
                size = used > 0 ? used : t.resizeTextMinSize;
            }
            float own = Mathf.Abs(t.rectTransform.lossyScale.y) / RootScale(t.rectTransform);
            return Mathf.RoundToInt(size * own);
        }

        private static float RootScale(RectTransform rt)
        {
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            float s = root != null ? Mathf.Abs(root.transform.lossyScale.y) : 1f;
            return s > 0f ? s : 1f;
        }

        /// <summary>Active, not faded out by a group, and with its centre on the screen.</summary>
        private static bool Shown(RectTransform rt)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;
            CanvasGroup[] groups = rt.GetComponentsInParent<CanvasGroup>();
            for (int i = 0; i < groups.Length; i++) if (groups[i].alpha < 0.02f) return false;
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            if (canvas == null || !canvas.enabled) return false;
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector3 centre = (c[0] + c[2]) * 0.5f;
            if (centre.x < 0f || centre.x > Screen.width || centre.y < 0f || centre.y > Screen.height) return false;
            // a row scrolled out of its list is not seen: inside a RectMask2D or Mask, the centre has to be inside the mask
            RectMask2D mask = rt.GetComponentInParent<RectMask2D>();
            if (mask != null && !Inside(centre, mask.rectTransform)) return false;
            Mask m = rt.GetComponentInParent<Mask>();
            if (m != null && m.transform != rt && !Inside(centre, (RectTransform)m.transform)) return false;
            return true;
        }

        private static bool Inside(Vector3 p, RectTransform rt)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            return p.x >= c[0].x - 1f && p.x <= c[2].x + 1f && p.y >= c[0].y - 1f && p.y <= c[2].y + 1f;
        }

        /// <summary>The generator drew fewer visible characters than the string has: a line (or a tail) fell off the box, or
        /// all of it did.</summary>
        private static bool Truncated(Text t)
        {
            if (t.verticalOverflow == VerticalWrapMode.Overflow && t.horizontalOverflow == HorizontalWrapMode.Overflow) return false;
            string s = t.text;
            if (t.supportRichText && s.IndexOf('<') >= 0) return false;
            int want = 0;
            for (int i = 0; i < s.Length; i++) if (!char.IsWhiteSpace(s[i])) want++;
            TextGenerator g = t.cachedTextGenerator;
            // a shown text has been through its rebuild, so a generator with no characters drew nothing at all: a box
            // shorter than one line at the best fit minimum (the Store pack rows' limit line was one)
            if (g.characterCount == 0) return want > 0;
            int got = 0;
            int n = Mathf.Min(g.characterCountVisible, s.Length);
            for (int i = 0; i < n; i++) if (!char.IsWhiteSpace(s[i])) got++;
            return got < want;
        }

        /// <summary>The live button whose rect holds part of the text's drawn glyphs, when the text is not that button's own label
        /// and the button draws over it.</summary>
        private static RectTransform OverlappedBy(Text t, List<RectTransform> live)
        {
            TextGenerator g = t.cachedTextGenerator;
            IList<UIVertex> verts = g.verts;
            if (verts == null || verts.Count == 0) return null;
            float ppu = t.pixelsPerUnit > 0f ? t.pixelsPerUnit : 1f;
            float lx = float.MaxValue, ly = float.MaxValue, hx = float.MinValue, hy = float.MinValue;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = verts[i].position;
                lx = Mathf.Min(lx, p.x / ppu); ly = Mathf.Min(ly, p.y / ppu);
                hx = Mathf.Max(hx, p.x / ppu); hy = Mathf.Max(hy, p.y / ppu);
            }
            if (hx <= lx || hy <= ly) return null;
            Vector3 wlo = t.rectTransform.TransformPoint(new Vector3(lx, ly, 0f)), whi = t.rectTransform.TransformPoint(new Vector3(hx, hy, 0f));
            Rect glyphs = Rect.MinMaxRect(Mathf.Min(wlo.x, whi.x), Mathf.Min(wlo.y, whi.y), Mathf.Max(wlo.x, whi.x), Mathf.Max(wlo.y, whi.y));
            Vector3[] c = new Vector3[4];
            for (int i = 0; i < live.Count; i++)
            {
                RectTransform b = live[i];
                if (t.transform.IsChildOf(b) || b.IsChildOf(t.transform)) continue;
                // a text drawn OVER the button (a card or an overlay above a list) is not hidden by it; only a button drawn
                // over the text can cover it
                if (DrawsOver(t.transform, b)) continue;
                b.GetWorldCorners(c);
                Rect r = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
                // a scrim or a whole card that catches taps is not a control a label can collide with
                if (r.width * r.height > 0.2f * Screen.width * Screen.height) continue;
                // a touch of slack so a glyph grazing a rim is not reported
                float slack = 2f * RootScale(b);
                if (glyphs.xMin < r.xMax - slack && glyphs.xMax > r.xMin + slack && glyphs.yMin < r.yMax - slack && glyphs.yMax > r.yMin + slack)
                    return b;
            }
            return null;
        }

        /// <summary>True when `a` draws after `b`: a higher sorting canvas, or later in the hierarchy under their common parent.</summary>
        private static bool DrawsOver(Transform a, Transform b)
        {
            Canvas ca = a.GetComponentInParent<Canvas>(), cb = b.GetComponentInParent<Canvas>();
            if (ca != null && cb != null && ca != cb && ca.sortingOrder != cb.sortingOrder) return ca.sortingOrder > cb.sortingOrder;
            List<Transform> pa = Chain(a), pb = Chain(b);
            int i = 0;
            while (i < pa.Count && i < pb.Count && pa[i] == pb[i]) i++;
            if (i >= pa.Count || i >= pb.Count) return false;
            return pa[i].GetSiblingIndex() > pb[i].GetSiblingIndex();
        }

        /// <summary>The transforms from the scene root down to `t`.</summary>
        private static List<Transform> Chain(Transform t)
        {
            List<Transform> up = new List<Transform>();
            for (Transform x = t; x != null; x = x.parent) up.Insert(0, x);
            return up;
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            Transform up = t.parent;
            for (int i = 0; i < 3 && up != null; i++, up = up.parent) p = up.name + "/" + p;
            return p;
        }

        private static string Clip(string s)
        {
            s = s.Replace("\n", " ");
            return s.Length > 48 ? s.Substring(0, 48) : s;
        }
    }
}
#endif
