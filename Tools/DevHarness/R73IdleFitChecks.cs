using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Json;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R73 IDLE FIT: the per hero fit of the idle figure to the Hero Detail tile, and the ground under it, proved without Unity.
    /// The layout maths is a plain function in Core (HeroIdlePick.FitLayout) and runs here against every margin the offline tool
    /// wrote (Resources/Sprites/Units/idle-fit.json); the wiring of the UI is read out of the source, as R71HeroIdleChecks does.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR73IdleFit(string contentDir)
        {
            Line("");
            Line("R73 IDLE FIT - the figure's real height fills about 85 percent of the portrait tile, feet on the foot line, never cropped; a soft shadow and a radial lift sit behind it; no entry or the switch off keeps the R71 tile");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on in the shipped build.
            Check(HeroIdleSwitch.FitShippedDefault, "SWITCH: the fit and the ground are on in the shipped build");

            // The generated file: one entry per idle sidecar, sane margins, and the cell it was measured on is the sidecar's.
            string units = Path.Combine(root, "Assets/Resources/Sprites/Units");
            string fitText = File.ReadAllText(Path.Combine(units, "idle-fit.json"));
            Dictionary<string, HeroIdleFit.Margins> table = new Dictionary<string, HeroIdleFit.Margins>();
            int read = HeroIdleFit.Parse(fitText, table);
            string[] sidecars = Directory.GetFiles(units, "*_idle.json");
            Check(read == sidecars.Length && read > 0, "FILE: idle-fit.json has one entry per idle sidecar (" + read + " of " + sidecars.Length + "); rerun Tools/hero-idle-fit.py when a sheet changes");
            JsonValue fitRoot = JsonValue.Parse(fitText);
            int badCell = 0, badMargin = 0, noEntry = 0;
            foreach (string sc in sidecars)
            {
                string sprite = Path.GetFileName(sc);
                sprite = sprite.Substring(0, sprite.Length - "_idle.json".Length);
                HeroIdleFit.Margins m;
                if (!table.TryGetValue(sprite, out m)) { noEntry++; continue; }
                JsonValue side = JsonValue.Parse(File.ReadAllText(sc));
                JsonValue cell = fitRoot["sprites"][sprite]["cell"];
                if (cell[0].AsInt(0) != side.GetInt("frameWidth", -1) || cell[1].AsInt(0) != side.GetInt("frameHeight", -1)) badCell++;
                if (m.Top < 0f || m.Bottom < 0f || m.Left < 0f || m.Right < 0f || m.Top + m.Bottom >= 0.9f || m.Left + m.Right >= 0.95f) badMargin++;
            }
            Check(noEntry == 0 && badCell == 0 && badMargin == 0, "FILE: every sheet has margins measured on its own cell size, none negative, none empty (missing " + noEntry + ", wrong cell " + badCell + ", bad " + badMargin + ")");

            // The fit on every measured sprite, mirrored or not, on tiles of several sizes: fills, stands, centres, never crops.
            float[][] tiles = { new float[] { 430f, 285f }, new float[] { 300f, 216f }, new float[] { 860f, 560f }, new float[] { 220f, 216f }, new float[] { 180f, 400f } };
            int tooTall = 0, cropped = 0, offCentre = 0, notFilled = 0, touchesTop = 0, laidFail = 0, stretched = 0, runs = 0;
            float minFill = 9f, maxFill = 0f;
            foreach (KeyValuePair<string, HeroIdleFit.Margins> kv in table)
            {
                HeroIdleFit.Margins m = kv.Value;
                JsonValue side = JsonValue.Parse(File.ReadAllText(Path.Combine(units, kv.Key + "_idle.json")));
                float cw = side.GetInt("frameWidth", 0), ch = side.GetInt("frameHeight", 0);
                float foot = HeroIdlePick.Foot(side["defaultAnimation"].GetFloat("footFraction", -1f), -1f);
                for (int t = 0; t < tiles.Length; t++)
                {
                    for (int mir = 0; mir < 2; mir++)
                    {
                        float tw = tiles[t][0], th = tiles[t][1];
                        float w, h, bottom, ox, footY, figW;
                        runs++;
                        if (!HeroIdlePick.FitLayout(tw, th, cw, ch, foot, mir == 1, m, out w, out h, out bottom, out ox, out footY, out figW)) { laidFail++; continue; }
                        if (Math.Abs(w / h - cw / ch) > 1e-4f) stretched++;
                        float opaqueTop = bottom + (1f - m.Top) * h;
                        float opaqueBottom = bottom + m.Bottom * h;
                        float opaqueH = (1f - m.Top - m.Bottom) * h;
                        float left = mir == 1 ? m.Right : m.Left, right = mir == 1 ? m.Left : m.Right;
                        float figLeft = tw * 0.5f + ox - w * 0.5f + left * w;
                        float figRight = tw * 0.5f + ox - w * 0.5f + (1f - right) * w;
                        if (opaqueTop > th - 2f) touchesTop++;
                        if (opaqueTop > th) tooTall++;
                        if (opaqueBottom < -0.01f || figLeft < -0.01f || figRight > tw + 0.01f) cropped++;
                        if (Math.Abs((figLeft + figRight) * 0.5f - tw * 0.5f) > 0.01f) offCentre++;
                        float fill = opaqueH / th;
                        if (fill < minFill) minFill = fill;
                        if (fill > maxFill) maxFill = fill;
                        // Filled to about 85 percent whenever the width allowed it; a wide figure on a narrow tile may be smaller.
                        bool widthLimited = figW >= tw - 2f * HeroIdlePick.FitSidePad - 0.01f;
                        if (!widthLimited && (fill < 0.60f || fill > 0.90f)) notFilled++;
                    }
                }
            }
            Check(laidFail == 0 && stretched == 0, "FIT: every sprite lays out on every tile size and the cell keeps its own aspect (" + runs + " layouts, " + laidFail + " failed, " + stretched + " stretched)");
            Check(touchesTop == 0 && tooTall == 0, "FIT: no scaled figure touches or passes the top edge (head clearance of at least 2 units in " + runs + " layouts)");
            Check(cropped == 0, "FIT: no figure is cropped at the feet, the left or the right");
            Check(offCentre == 0, "FIT: the figure's own centre sits on the tile centre, mirrored or not");
            Check(notFilled == 0, "FIT: the opaque figure fills 60 to 90 percent of the tile height (seen " + minFill.ToString("0.00") + " to " + maxFill.ToString("0.00") + ")");

            // One exact case: Kael on a 430 by 285 tile.
            HeroIdleFit.Margins kael = table["kael_the_unyielding"];
            float kw, kh, kb, kx, kf, kfw;
            bool kok = HeroIdlePick.FitLayout(430f, 285f, 336f, 396f, 0.223f, true, kael, out kw, out kh, out kb, out kx, out kf, out kfw);
            float span = 1f - kael.Top - Math.Min(0.223f, kael.Bottom);
            Check(kok && Math.Abs(span * kh - 0.85f * 285f) < 0.01f, "FIT: Kael's figure from the top of his head to the foot line is 85 percent of the tile height");
            Check(kok && Math.Abs(kf - HeroIdlePick.FitFootPad * 285f) < 0.01f && Math.Abs(kb + Math.Min(0.223f, kael.Bottom) * kh - kf) < 0.01f, "FIT: the feet stand the foot pad above the tile foot");

            // A mirrored sheet swaps its side margins, so a lopsided figure still centres.
            HeroIdleFit.Margins lop = new HeroIdleFit.Margins { Top = 0.2f, Bottom = 0.2f, Left = 0.3f, Right = 0.1f };
            float lw, lh, lb, lx1, lx2, lf, lfw;
            HeroIdlePick.FitLayout(400f, 300f, 300f, 300f, 0.2f, false, lop, out lw, out lh, out lb, out lx1, out lf, out lfw);
            HeroIdlePick.FitLayout(400f, 300f, 300f, 300f, 0.2f, true, lop, out lw, out lh, out lb, out lx2, out lf, out lfw);
            Check(Math.Abs(lx1 + lx2) < 0.001f && Math.Abs(lx1) > 1f, "FIT: a mirrored sprite shifts the cell the other way, so the figure's own centre is on the tile centre");

            // A wide figure on a narrow tile is scaled down to fit the width, never cropped.
            HeroIdleFit.Margins wide = new HeroIdleFit.Margins { Top = 0.05f, Bottom = 0.05f, Left = 0f, Right = 0f };
            float ww, wh, wb, wx, wf, wfw;
            bool wok = HeroIdlePick.FitLayout(200f, 300f, 336f, 396f, 0.05f, false, wide, out ww, out wh, out wb, out wx, out wf, out wfw);
            Check(wok && wfw <= 200f - 2f * HeroIdlePick.FitSidePad + 0.01f, "FIT: a figure wider than the tile is scaled to the tile width, not cropped");
            Check(!HeroIdlePick.FitLayout(0f, 300f, 336f, 396f, 0.2f, false, kael, out ww, out wh, out wb, out wx, out wf, out wfw)
                  && !HeroIdlePick.FitLayout(300f, 300f, 336f, 396f, 0.2f, false, new HeroIdleFit.Margins { Top = 0.95f, Bottom = 0.05f, Left = 0.1f, Right = 0.1f }, out ww, out wh, out wb, out wx, out wf, out wfw),
                  "FIT: a tile with no size, or a figure with no height, lays out nothing and the R71 sizing is used");

            // Missing sprites and bad files keep today's sizing.
            HeroIdleFit.Load(fitText);
            HeroIdleFit.Margins probe;
            Check(HeroIdleFit.TryGet("kael_the_unyielding", out probe) && !HeroIdleFit.TryGet("no_such_hero", out probe) && !HeroIdleFit.TryGet(null, out probe),
                  "FALLBACK: a sprite with no entry has no margins, so the view keeps the R71 sizing");
            HeroIdleFit.Load("not json");
            Check(HeroIdleFit.Count == 0 && !HeroIdleFit.TryGet("kael_the_unyielding", out probe), "FALLBACK: a file that does not parse leaves the table empty, so every sprite keeps the R71 sizing");
            HeroIdleFit.Load(null);
            Check(HeroIdleFit.Count == 0, "FALLBACK: a missing file leaves the table empty");

            // The wiring, read out of the source.
            string view = Read(root, "Assets/Scripts/UI/HeroIdleView.cs");
            Check(view.Contains("HeroIdleSwitch.Fit && FitFor(sprite, out margins)"), "ROLLBACK: with the fit switch off, or no entry, the view takes the R71 path");
            Check(view.Contains("if (!HeroIdlePick.Layout(tileW, tileH, Margin, cw, ch, _foot, out width, out height, out bottom)) return;"), "ROLLBACK: the R71 layout call is unchanged");
            Check(view.Contains("if (fit)") && view.Contains("GroundImage(\"Lift\"") && view.Contains("GroundImage(\"Shadow\"") && view.Contains("TextureLab.Glow("),
                  "GROUND: the shadow and the lift are code drawn from the existing soft glow sprite, built only when the fit applies");
            Check(view.Contains("img.raycastTarget = false;"), "GROUND: the shadow and the lift take no taps");
            string detail = Read(root, "Assets/Scripts/UI/Screens/HeroDetailScreenA2.cs");
            Check(detail.Contains("if (_idleView == null)"), "ROLLBACK: static portrait tiles (pending, locked, switch off) are built as before");

            string[] files = { "Assets/Scripts/Core/Session/HeroIdleSwitch.cs", "Assets/Scripts/Core/Session/HeroIdleFit.cs", "Assets/Scripts/UI/HeroIdleView.cs", "Tools/DevHarness/R73IdleFitChecks.cs", "Tools/hero-idle-fit.py" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string text = Read(root, files[i]);
                if (text.IndexOf((char)0x2014) >= 0 || text.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R73 files");
        }
    }
}
