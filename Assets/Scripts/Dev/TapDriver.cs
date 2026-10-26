#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Emberfall.Game;
using Emberfall.UI;

namespace Emberfall.Dev
{
    /// <summary>What a tap was expected to do, checked against a before and after look at the screen.</summary>
    public enum TapExpect
    {
        /// <summary>The tap must land on its button. Nothing else is checked.</summary>
        Any,
        /// <summary>Something visible must change: the screen, a layer, a text or a graphic.</summary>
        Change,
        /// <summary>The router must show the screen named by the step.</summary>
        Screen,
        /// <summary>A layer (a notice, a panel, a sheet) must open.</summary>
        Layer,
        /// <summary>Nothing visible may change.</summary>
        NoChange,
    }

    /// <summary>A look at what is on screen: the screen, the open layers and a signature of the visible text and graphics.</summary>
    public sealed class TapSnap
    {
        public ScreenId Screen;
        public int Layers;
        public string Top = "";
        public int TextHash;
        public int GfxHash;
        public int Buttons;
        public List<string> Texts = new List<string>();
    }

    /// <summary>What a finger did at one screen point: whether anything took the click, whether the button wanted was what took it, and what was under it.</summary>
    public sealed class TapPress
    {
        public bool Handled;
        public bool Landed;
        public string Hit = "nothing";
    }

    /// <summary>
    /// The two things a tap needs from the editor: where a rect is on the screen, and a press at a point. They are installed
    /// by Assets/Editor/TapTests.cs, so this file uses nothing but what the build-check shim of Unity already offers and
    /// the pointer-event plumbing stays editor-only.
    /// </summary>
    public static class TapHost
    {
        /// <summary>Screen centre (index 0) and pixel size (index 1) of a rect.</summary>
        public static Func<RectTransform, Vector2[]> Measure;
        /// <summary>Presses at a screen point as a finger does and says what happened; the GameObject is the button the tap is meant for.</summary>
        public static Func<GameObject, Vector2, TapPress> Press;
    }

    /// <summary>One button the driver can see, with the screen point a finger would press.</summary>
    public sealed class TapCandidate
    {
        public Button Button;
        public string Path = "";
        public string Label = "";
        public Vector2 Point;
        public bool OnScreen;
        public Vector2 Size;
    }

    /// <summary>
    /// A TAP DRIVER FOR THE EDITOR (P2-TAPTESTS). It presses buttons the way a finger does, not the way a script does:
    /// the screen point of the button's centre is raycast through the EventSystem, and pointer enter, down, up and click
    /// go to whatever the raycast hit first. A button that is covered, scrolled out of its mask or has no graphic under
    /// its centre therefore fails here as it fails for a player, where Button.onClick.Invoke would have passed.
    ///
    /// A script is an iterator that yields one tick at a time; the editor host pumps it once per frame and the driver
    /// writes one row per tap into Tools/Screenshots/p2_&lt;tag&gt;_taps.tsv and one capture per tap through the ShotOnDemand
    /// trigger file. Nothing here changes a rule: it only reads the screen and sends pointer events.
    ///
    /// Not in a release player: this file, like every file under Assets/Scripts/Dev, is wrapped in the development guard.
    /// </summary>
    public sealed class TapRunner
    {
        public readonly GameApp App;
        public readonly string Scenario;
        public readonly string Tag;
        public bool Done { get; private set; }
        public int Taps { get; private set; }
        public int Problems { get; private set; }
        /// <summary>Name (no extension) of the last capture the script took.</summary>
        public string LastShot { get { return _lastShot; } }

        private readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        private int _wait;
        private int _number;
        private string _lastShot = "";

        private const int SettleTicks = 24;
        private const int FindTicks = 90;
        private const int ShotTicks = 400;

        public TapRunner(GameApp app, string scenario, string tag)
        {
            App = app;
            Scenario = scenario;
            Tag = tag;
        }

        /// <summary>Hands the runner its script. A script needs the runner to exist, so this is a second step.</summary>
        public void Start(IEnumerator script)
        {
            _stack.Push(script);
        }

        // ------------------------------------------------------------------ the pump

        /// <summary>Advances the script by one tick. Called once per editor frame.</summary>
        public void Pump()
        {
            if (Done) return;
            if (_wait > 0) { _wait--; return; }
            int guard = 0;
            while (_stack.Count > 0 && guard++ < 64)
            {
                IEnumerator top = _stack.Peek();
                bool more;
                try { more = top.MoveNext(); }
                catch (Exception ex)
                {
                    Debug.LogError("TAPTEST " + Scenario + " script failed: " + ex);
                    Problems++;
                    Row("script", "", "", "", "the script ran to its end", "exception " + ex.GetType().Name + ": " + ex.Message, "SCRIPT-ERROR", "", "");
                    _stack.Clear();
                    break;
                }
                if (!more) { _stack.Pop(); continue; }
                object current = top.Current;
                IEnumerator nested = current as IEnumerator;
                if (nested != null) { _stack.Push(nested); continue; }
                if (current is int) _wait = Math.Max(0, (int)current - 1);
                return;
            }
            if (_stack.Count == 0) Done = true;
        }

        // ------------------------------------------------------------------ steps a script can yield

        public IEnumerator Wait(int ticks)
        {
            for (int i = 0; i < ticks; i++) yield return null;
        }

        /// <summary>Back to the Hub in one step with no layer left open, the way a returning player starts.</summary>
        public IEnumerator Home()
        {
            if (App.Layers != null) App.Layers.CloseAll();
            App.Router.GoHome();
            yield return Settle();
        }

        /// <summary>Shows a screen with the Hub behind it, so Back has somewhere to go.</summary>
        public IEnumerator ShowFromHub(ScreenId id)
        {
            yield return Home();
            App.Router.Show(id);
            yield return Settle();
        }

        /// <summary>Waits for the screen's fade-in and a few frames of layout.</summary>
        public IEnumerator Settle()
        {
            for (int i = 0; i < SettleTicks; i++) yield return null;
            int extra = 0;
            while (App.Router.Current != null && App.Router.Current.Group != null && App.Router.Current.Group.alpha < 0.99f && extra++ < 180)
                yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        /// <summary>A capture with no tap before it (the state a script starts from).</summary>
        public IEnumerator Shot(string label)
        {
            yield return TakeShot(label);
            Row("shot", label, "", "", "capture of the state", "captured " + _lastShot, "SHOT", _lastShot, "");
        }

        /// <summary>Writes every button on screen (name, label, size, whether the centre is on screen) to the buttons file.</summary>
        public IEnumerator Dump(string label)
        {
            List<TapCandidate> all = Candidates();
            StringBuilder sb = new StringBuilder();
            string screen = App.Router.Current != null ? App.Router.Current.Id.ToString() : "none";
            for (int i = 0; i < all.Count; i++)
            {
                TapCandidate c = all[i];
                sb.Append(Scenario).Append('\t').Append(label).Append('\t').Append(screen).Append('\t').Append(i)
                  .Append('\t').Append(Clean(c.Path)).Append('\t').Append(Clean(c.Label)).Append('\t')
                  .Append(c.Button.interactable ? "interactable" : "NOT-INTERACTABLE").Append('\t')
                  .Append(c.OnScreen ? "on-screen" : "OFF-SCREEN").Append('\t')
                  .Append(Mathf.RoundToInt(c.Size.x)).Append('x').Append(Mathf.RoundToInt(c.Size.y)).Append('\n');
            }
            Append("p2_" + Tag + "_buttons.tsv", sb.ToString());
            Debug.Log("TAPTEST " + Scenario + " dump '" + label + "': " + all.Count + " buttons on " + screen);
            yield return null;
        }

        /// <summary>
        /// One real tap. The spec names the button: "Name", "Name#2" (third of that name), "Prefix*" (name starts with),
        /// "Container>3" (fourth button inside the first node called Container) or "text:LABEL" (a button whose text contains it).
        /// A capture is taken after the tap, and one row records the target, the expectation, what was observed and the verdict.
        /// </summary>
        public IEnumerator Tap(string spec, string expected, TapExpect kind, ScreenId screen = ScreenId.MainMenu)
        {
            TapCandidate c = null;
            for (int i = 0; i < FindTicks; i++)
            {
                c = Find(spec);
                if (c != null) break;
                yield return null;
            }
            Taps++;
            if (c == null)
            {
                Problems++;
                Row("tap", spec, "", "", expected, "no such button on screen", "NOT-FOUND", "", "");
                yield break;
            }

            TapSnap before = Take();
            string hit;
            bool landed;
            bool handled = Press(c, out hit, out landed);
            yield return Settle();
            TapSnap after = Take();

            bool changed = Changed(before, after);
            string verdict;
            if (!handled) verdict = "NO-HANDLER";
            else if (!landed) verdict = "BLOCKED";
            else if (!c.Button.interactable) verdict = "NOT-INTERACTABLE";
            else
            {
                switch (kind)
                {
                    case TapExpect.Change: verdict = changed ? "OK" : "NO-EFFECT"; break;
                    case TapExpect.Screen: verdict = after.Screen == screen ? "OK" : (changed ? "WRONG-EFFECT" : "NO-EFFECT"); break;
                    case TapExpect.Layer: verdict = after.Layers > before.Layers ? "OK" : (changed ? "WRONG-EFFECT" : "NO-EFFECT"); break;
                    case TapExpect.NoChange: verdict = changed ? "WRONG-EFFECT" : "OK"; break;
                    default: verdict = "OK"; break;
                }
            }
            if (verdict != "OK") Problems++;

            string expectText = expected + (kind == TapExpect.Screen ? " [screen " + screen + "]" : "");
            yield return TakeShot(spec);
            Row("tap", spec, c.Path, c.Label, expectText, Describe(before, after) + (landed ? "" : "; tap point hit " + hit), verdict, _lastShot, hit);
        }

        /// <summary>A tap that was deliberately not made (a purchase button, a scene change), recorded so the table is complete.</summary>
        public IEnumerator Skip(string spec, string expected, string reason)
        {
            Row("skip", spec, "", "", expected, reason, "SKIPPED", "", "");
            yield return null;
        }

        /// <summary>The system back gesture (HandleBack), as the Android back key sends it.</summary>
        public IEnumerator SystemBack(string expected, TapExpect kind, ScreenId screen = ScreenId.MainMenu)
        {
            Taps++;
            TapSnap before = Take();
            bool consumed = App.HandleBack();
            yield return Settle();
            TapSnap after = Take();
            bool changed = Changed(before, after);
            string verdict = !consumed ? "NO-HANDLER" : (kind == TapExpect.Screen ? (after.Screen == screen ? "OK" : "WRONG-EFFECT") : (changed ? "OK" : "NO-EFFECT"));
            if (verdict != "OK") Problems++;
            yield return TakeShot("systemback");
            Row("back", "SystemBack", "", "", expected, Describe(before, after), verdict, _lastShot, "");
        }

        // ------------------------------------------------------------------ looking at the screen

        private Transform CanvasRoot()
        {
            Transform t = App.Router.Current != null && App.Router.Current.Root != null ? App.Router.Current.Root : null;
            if (t == null) return null;
            Canvas c = t.GetComponentInParent<Canvas>();
            return c != null ? c.rootCanvas.transform : t;
        }

        private static string PathOf(Transform t)
        {
            StringBuilder sb = new StringBuilder();
            int depth = 0;
            while (t != null && depth++ < 12)
            {
                if (sb.Length > 0) sb.Insert(0, '/');
                sb.Insert(0, t.name);
                t = t.parent;
            }
            return sb.ToString();
        }

        private static void Walk(Transform t, Action<Transform> visit)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return;
            visit(t);
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), visit);
        }

        /// <summary>Every active button, the current screen's first and then the rest of the canvas (top bar, layers), in hierarchy order.</summary>
        public List<TapCandidate> Candidates()
        {
            List<TapCandidate> list = new List<TapCandidate>();
            HashSet<Button> seen = new HashSet<Button>();
            Transform screenRoot = App.Router.Current != null ? App.Router.Current.Root : null;
            Transform canvasRoot = CanvasRoot();
            Action<Transform> visit = delegate (Transform t)
            {
                Button b = t.GetComponent<Button>();
                if (b == null || !seen.Add(b)) return;
                list.Add(Describe(b));
            };
            Walk(screenRoot, visit);
            Walk(canvasRoot, visit);
            return list;
        }

        private TapCandidate Describe(Button b)
        {
            TapCandidate c = new TapCandidate();
            c.Button = b;
            c.Path = PathOf(b.transform);
            Text label = b.GetComponentInChildren<Text>();
            c.Label = label != null ? label.text : "";
            RectTransform rt = b.transform as RectTransform;
            if (rt != null && TapHost.Measure != null)
            {
                Vector2[] m = TapHost.Measure(rt);
                c.Point = m[0];
                c.Size = m[1];
            }
            c.OnScreen = c.Point.x >= 0f && c.Point.y >= 0f && c.Point.x <= Screen.width && c.Point.y <= Screen.height;
            return c;
        }

        public TapCandidate Find(string spec)
        {
            List<TapCandidate> all = Candidates();
            if (spec.StartsWith("path:"))
            {
                // "path:<full path>|<k>": the k-th button with exactly that path (the Hub walk uses it for unnamed twins).
                string want = spec.Substring(5);
                int k = 0;
                int bar = want.LastIndexOf('|');
                if (bar >= 0) { int.TryParse(want.Substring(bar + 1), out k); want = want.Substring(0, bar); }
                int seenPath = 0;
                for (int i = 0; i < all.Count; i++)
                    if (all[i].Path == want && seenPath++ == k) return all[i];
                return null;
            }
            if (spec.StartsWith("text:"))
            {
                string want = spec.Substring(5).ToLowerInvariant();
                for (int i = 0; i < all.Count; i++)
                    if (all[i].Label.ToLowerInvariant().Contains(want)) return all[i];
                return null;
            }
            int gt = spec.IndexOf('>');
            if (gt > 0)
            {
                string container = spec.Substring(0, gt);
                int k;
                if (!int.TryParse(spec.Substring(gt + 1), out k)) return null;
                Transform host = null;
                Walk(CanvasRoot(), delegate (Transform t) { if (host == null && t.name == container) host = t; });
                if (host == null) return null;
                int seen = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!all[i].Button.transform.IsChildOf(host)) continue;
                    if (seen++ == k) return all[i];
                }
                return null;
            }
            int index = 0;
            string name = spec;
            int hash = spec.IndexOf('#');
            if (hash > 0) { name = spec.Substring(0, hash); int.TryParse(spec.Substring(hash + 1), out index); }
            bool prefix = name.EndsWith("*");
            if (prefix) name = name.Substring(0, name.Length - 1);
            int found = 0;
            for (int i = 0; i < all.Count; i++)
            {
                string n = all[i].Button.name;
                if (prefix ? n.StartsWith(name) : n == name)
                {
                    if (found++ == index) return all[i];
                }
            }
            return null;
        }

        public TapSnap Take()
        {
            TapSnap s = new TapSnap();
            s.Screen = App.Router.Current != null ? App.Router.Current.Id : ScreenId.MainMenu;
            s.Layers = App.Layers != null ? App.Layers.Count : 0;
            s.Top = App.Layers != null ? App.Layers.TopName : "";
            int th = 17, gh = 23;
            int buttons = 0;
            Walk(CanvasRoot(), delegate (Transform t)
            {
                Text text = t.GetComponent<Text>();
                if (text != null && text.text.Length > 0)
                {
                    s.Texts.Add(text.text);
                    unchecked { th = th * 31 + text.text.GetHashCode(); }
                }
                Graphic g = t.GetComponent<Graphic>();
                if (g != null && g.color.a > 0.01f)
                {
                    Color32 col = g.color;
                    RectTransform rt = t as RectTransform;
                    unchecked
                    {
                        gh = gh * 31 + col.r + 256 * col.g + 65536 * col.b + 16777216 * col.a;
                        if (rt != null) gh = gh * 31 + Mathf.RoundToInt(rt.rect.width) * 7 + Mathf.RoundToInt(rt.rect.height);
                        gh = gh * 31 + t.name.GetHashCode();
                    }
                }
                if (t.GetComponent<Button>() != null) buttons++;
            });
            s.TextHash = th;
            s.GfxHash = gh;
            s.Buttons = buttons;
            return s;
        }

        private static bool Changed(TapSnap a, TapSnap b)
        {
            return a.Screen != b.Screen || a.Layers != b.Layers || a.TextHash != b.TextHash || a.GfxHash != b.GfxHash;
        }

        private static string Describe(TapSnap a, TapSnap b)
        {
            List<string> parts = new List<string>();
            if (a.Screen != b.Screen) parts.Add("screen " + a.Screen + " to " + b.Screen);
            if (a.Layers != b.Layers) parts.Add("layers " + a.Layers + " to " + b.Layers + (b.Top.Length > 0 ? " top '" + b.Top + "'" : ""));
            if (a.TextHash != b.TextHash)
            {
                Dictionary<string, int> count = new Dictionary<string, int>();
                for (int i = 0; i < a.Texts.Count; i++) { int n; count.TryGetValue(a.Texts[i], out n); count[a.Texts[i]] = n + 1; }
                List<string> added = new List<string>();
                for (int i = 0; i < b.Texts.Count; i++)
                {
                    int n;
                    if (count.TryGetValue(b.Texts[i], out n) && n > 0) count[b.Texts[i]] = n - 1;
                    else added.Add(b.Texts[i]);
                }
                List<string> removed = new List<string>();
                foreach (KeyValuePair<string, int> pair in count) for (int k = 0; k < pair.Value; k++) removed.Add(pair.Key);
                parts.Add("text +" + added.Count + (added.Count > 0 ? " [" + Join(added) + "]" : "") + " -" + removed.Count + (removed.Count > 0 ? " [" + Join(removed) + "]" : ""));
            }
            if (a.GfxHash != b.GfxHash) parts.Add("visuals changed");
            if (a.Buttons != b.Buttons) parts.Add("buttons " + a.Buttons + " to " + b.Buttons);
            return parts.Count == 0 ? "no visible change" : string.Join("; ", parts.ToArray());
        }

        private static string Join(List<string> items)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < items.Count && i < 3; i++)
            {
                if (i > 0) sb.Append(" | ");
                string s = items[i].Replace('\n', ' ');
                sb.Append(s.Length > 32 ? s.Substring(0, 32) : s);
            }
            if (items.Count > 3) sb.Append(" | ...");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the finger

        /// <summary>
        /// Raycasts the button's centre and sends pointer enter, down, up and click to the first hit, as StandaloneInputModule does.
        /// handled: some object under the point takes a click. landed: that object is this button. hit: what the point actually hit.
        /// </summary>
        private bool Press(TapCandidate c, out string hit, out bool landed)
        {
            hit = "no finger installed";
            landed = false;
            if (TapHost.Press == null) return false;
            TapPress result = TapHost.Press(c.Button.gameObject, c.Point);
            hit = result.Hit;
            landed = result.Landed;
            return result.Handled;
        }

        // ------------------------------------------------------------------ files

        private IEnumerator TakeShot(string label)
        {
            _number++;
            StringBuilder name = new StringBuilder("p2_" + Tag + "_" + Scenario + "_" + _number.ToString("00") + "_");
            for (int i = 0; i < label.Length; i++) name.Append(char.IsLetterOrDigit(label[i]) ? label[i] : '-');
            _lastShot = name.ToString();
            string dir = Path.Combine(Root(), "Tools/Screenshots");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, ".shot"), _lastShot);
            string png = Path.Combine(dir, _lastShot + ".png");
            int waited = 0;
            while (waited++ < ShotTicks)
            {
                FileInfo info = new FileInfo(png);
                if (info.Exists && info.Length > 0) yield break;
                yield return null;
            }
            _lastShot += " (MISSING)";
            Problems++;
        }

        private static string Root()
        {
            return Path.GetDirectoryName(Application.dataPath);
        }

        private void Row(string kind, string spec, string path, string label, string expected, string observed, string verdict, string shot, string hit)
        {
            string line = Scenario + "\t" + _number.ToString("00") + "\t" + kind + "\t" + Clean(spec) + "\t" + Clean(path) + "\t" + Clean(label)
                          + "\t" + Clean(expected) + "\t" + Clean(observed) + "\t" + verdict + "\t" + shot + "\t" + Clean(hit) + "\n";
            Append("p2_" + Tag + "_taps.tsv", line);
            Debug.Log("TAPTEST " + Scenario + " " + kind + " '" + Clean(spec) + "' " + verdict + ": " + Clean(observed));
        }

        private static void Append(string file, string text)
        {
            string dir = Path.Combine(Root(), "Tools/Screenshots");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, file), text, new UTF8Encoding(false));
        }

        /// <summary>One line, tabs out, and no long dashes (the report is plain text).</summary>
        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Replace('—', '-').Replace('–', '-');
        }
    }
}
#endif
