using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Emberfall.Battle;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// GROUNDING-MAPS: battle units stand ON the painted backdrop. The fit maths (GroundingFit) is plain and runs here for every
    /// backdrop the game fights on, at the screen shapes the captures use; the wiring in BattleStage, UnitRig and UnitActor is read out
    /// of the source, the way R71HeroIdleChecks does it (the engine files are not compiled into the harness).
    ///
    /// The formation table is not touched, so the R29 and S4 geometry checks keep proving the bodies, the bars and the plates; what is
    /// proved here is that the painting's ground reaches the feet, that the quad still covers the frame, that a stage the zoom cap cannot
    /// ground says so (and keeps the centred fit), and that switching it off gives the old look.
    /// </summary>
    internal static partial class Program
    {
        /// <summary>Every backdrop id a fight can be drawn on: the campaign's, the prologue's, and the four generated ones with no
        /// campaign stage (the Proving, the guild dungeon and the Deep Recital's Umbra, Tide and Gale).</summary>
        private static readonly string[] GroundingGenerated = { "proving", "deep", "tidal", "coast" };

        private static void CheckGrounding(string contentDir)
        {
            Line("");
            Line("GROUNDING-MAPS - units stand on the painted ground: the ground band reaches the feet, the contact shadow sits under every unit; off is the old look");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch.
            Check(GroundingSwitch.ShippedDefault, "SWITCH: grounding is on in the shipped build");
            string stage = Read(root, "Assets/Scripts/Battle/BattleStage.cs");
            string rig = Read(root, "Assets/Scripts/Battle/UnitRig.cs");
            string actor = Read(root, "Assets/Scripts/Battle/UnitActor.cs");
            string define = Read(root, "Assets/Scripts/Core/Session/GroundingSwitch.cs");
            Check(define.Contains("EMBERFALL_GROUNDING_OFF") && define.Contains("ShippedDefault = false"), "SWITCH: the EMBERFALL_GROUNDING_OFF define turns it off");

            // ROLLBACK: the quad and the blob are the old ones when the switch is off.
            int fitAt = stage.IndexOf("GroundingSwitch.Enabled", StringComparison.Ordinal);
            Check(fitAt > 0 && stage.IndexOf("GroundingFit.Solve", StringComparison.Ordinal) > fitAt
                  && stage.Contains("GroundingSwitch.Enabled && FormationLayout.Enabled && StageFeel.Config.GroundBands.TryGetValue"),
                  "ROLLBACK: the backdrop fit is only grounded under the switch (and the formation, and a band for this backdrop); otherwise the centred fit runs untouched");
            Check(stage.Contains("float lift = 0f;") && stage.Contains("forward * Distance + _cameraRig.localRotation * Vector3.up * lift"),
                  "ROLLBACK: with no lift the quad is placed where it always was (a zero vector added)");
            Check(rig.Contains("public const float ShadowWidth = 1.10f;") && rig.Contains("public const float ShadowDepth = 0.85f;")
                  && rig.Contains("grounded ? BattleAssets.ContactShadow : BattleAssets.BlobShadow") && rig.Contains("grounded ? ContactAlpha : 0.55f")
                  && rig.Contains("new Vector3(ShadowWidth, ShadowDepth, 1f)"),
                  "ROLLBACK: with the switch off the shadow is the old blob, 1.10 by 0.85, alpha 0.55, same texture");
            Check(actor.Contains("Rig.ShadowScale.x * shrink") && actor.Contains("Rig.ShadowScale.y * shrink") && !actor.Contains("UnitRig.ShadowWidth"),
                  "SHADOW: death shrinks the shadow from its own footprint, so it fades with the unit");
            bool was = GroundingSwitch.Enabled;
            GroundingSwitch.Enabled = false;
            Check(!GroundingSwitch.Enabled, "ROLLBACK: the field is writable, so the capture target can force it off");
            GroundingSwitch.Enabled = was;

            // The contact shadow's numbers: alpha 0.3 to 0.4, and no deeper below the feet than the old blob (1.10 by 0.85 under the tallest
            // silhouette, the golem at 1.90; the shadow lies flat, so it reaches depth / 2 * sin(pitch) below the feet on screen).
            float alpha = FloatConst(rig, "ContactAlpha"), depthMax = FloatConst(rig, "ContactDepthMax");
            Check(alpha >= 0.3f && alpha <= 0.4f, "SHADOW: alpha " + alpha + " is within 0.3 to 0.4");
            Check(depthMax * 1.90f <= 0.85f, "SHADOW: at the tallest silhouette the ellipse is " + (depthMax * 1.90f).ToString("0.00") + " deep, within the old blob's 0.85, so it reaches no lower below the feet than the old one");
            Check(rig.Contains("Quaternion.Inverse(Root.localRotation)"), "SHADOW: held square to the screen, not swung by the three-quarter turn");
            Check(rig.Contains("Shadow.SetParent(Root, false)"), "SHADOW: it hangs off the unit's own root, so lunges and moves carry it and a boss's scale scales it");

            // The data.
            string cfgPath = Path.Combine(contentDir, "stage-v2.json");
            StagePresentation cfg = StagePresentation.FromJson(File.ReadAllText(cfgPath));
            for (int i = 0; i < cfg.Warnings.Count; i++) Line("  warning: " + cfg.Warnings[i]);
            Check(cfg.Warnings.Count == 0, "DATA: stage-v2.json loads with no warnings with the groundBands in it");

            // Every backdrop the game fights on has a band.
            HashSet<string> ids = new HashSet<string>(GroundingGenerated);
            MatchCollection found = Regex.Matches(File.ReadAllText(Path.Combine(contentDir, "campaign.json")), "\"environment\"\\s*:\\s*\"([a-z_]+)\"");
            for (int i = 0; i < found.Count; i++) ids.Add(found[i].Groups[1].Value);
            ids.Add(Emberfall.Core.Progression.PrologueScript.EnvironmentId);
            ids.Add(Emberfall.Core.Progression.ProvingGenerator.EnvironmentId);
            Line("  backdrops: " + string.Join(", ", new List<string>(ids).ToArray()));
            bool all = true;
            foreach (string id in ids) if (!cfg.GroundBands.ContainsKey(id)) { all = false; Line("  FAIL no ground band for backdrop '" + id + "'"); }
            Check(all && ids.Count >= 17, "DATA: every battle backdrop (" + ids.Count + ") has a ground band");
            bool noExtra = true;
            foreach (string id in cfg.GroundBands.Keys) if (!ids.Contains(id)) { noExtra = false; Line("  FAIL a band for '" + id + "', which no fight uses"); }
            Check(noExtra, "DATA: no band for a backdrop that does not exist");
            bool sane = true;
            foreach (KeyValuePair<string, GroundBand> pair in cfg.GroundBands) if (!pair.Value.Valid) sane = false;
            Check(sane, "DATA: every band is a top and a bottom at least 0.1 apart inside the painting");

            // The fit, per backdrop and screen shape. A painted backdrop's aspect is read from its PNG header, a generated one is 320 x 180.
            // The shapes are the captures' (1920x1080 and 2400x1080 under the 100 px top bar), the tablet's 1920x1200, and no bar at all.
            float[][] shapes =
            {
                new float[] { 1920f, 1080f, 100f }, new float[] { 2400f, 1080f, 100f }, new float[] { 1920f, 1200f, 100f }, new float[] { 1920f, 1080f, 0f }
            };
            string[] shapeNames = { "1920x1080", "2400x1080", "1920x1200", "1920x1080 no bar" };
            int fallbacks = 0, total = 0;
            bool coverOk = true, feetOk = true, bottomOk = true, zoomOk = true, identityOk = true;
            List<string> kept = new List<string>();
            foreach (string id in ids)
            {
                GroundBand band;
                if (!cfg.GroundBands.TryGetValue(id, out band)) continue;
                float aspect = PaintingAspect(root, id);
                for (int s = 0; s < shapes.Length; s++)
                {
                    float w = shapes[s][0], h = shapes[s][1], bar = shapes[s][2];
                    BattleFraming.CanvasRect safe = new BattleFraming.CanvasRect(0f, 0f, w, h);
                    BattleFraming.CanvasRect view = new BattleFraming.CanvasRect(0f, 0f, w, h - bar);
                    float highest, lowest;
                    GroundingFit.FeetRange(safe, view, out highest, out lowest);
                    float ortho = FormationLayout.OrthographicSize(view.Height, safe.Height);
                    float frameH = ortho * 2f, frameW = frameH * view.Width / view.Height;
                    BackdropFit fit = GroundingFit.Solve(band, aspect, frameW, frameH, highest);
                    total++;
                    float margin = GroundingFit.ShakeMargin;
                    float top = (frameH - fit.QuadH) * 0.5f - fit.LiftUp;
                    if (fit.QuadW < frameW + 2f * margin - 1e-3f || top > -margin + 1e-3f || top + fit.QuadH < frameH + margin - 1e-3f) coverOk = false;
                    if (fit.Zoom > GroundingFit.MaxZoom + 1e-4f) zoomOk = false;
                    if (!fit.Grounded)
                    {
                        fallbacks++;
                        kept.Add(id + " @ " + shapeNames[s] + " (zoom to ground it would pass " + GroundingFit.MaxZoom + ")");
                        if (fit.LiftUp != 0f || fit.Zoom != 1f) identityOk = false;
                        continue;
                    }
                    if (fit.LiftUp != 0f && fit.BandTopFrame > highest - GroundingFit.FootMargin + 1e-3f) feetOk = false;
                    if (fit.BandBottomFrame < lowest - 1e-3f) { bottomOk = false; Line("  band bottom above the lowest feet: " + id + " @ " + shapeNames[s]); }
                    if (fit.LiftUp == 0f && (fit.Zoom != 1f)) identityOk = false;
                }
            }
            Check(coverOk, "FIT: the quad covers the frame and the shake margin on every side, at every screen shape, for every backdrop");
            Check(zoomOk, "FIT: no painting is enlarged past " + GroundingFit.MaxZoom + "x");
            Check(feetOk, "FIT: where the fit moved a painting, the highest feet stand below the top of its ground band");
            Check(bottomOk, "FIT: the lowest feet stand above the bottom of the ground band (no shadow on the foreground)");
            Check(identityOk, "FIT: a painting the fit does not move (band already above the feet, or out of the cap's reach) is the centred fit exactly (zoom 1, no lift)");
            Line("  grounded " + (total - fallbacks) + " of " + total + " backdrop and screen shape pairs; " + fallbacks + " keep the centred fit:");
            for (int i = 0; i < kept.Count; i++) Line("    kept on the old fit: " + kept[i]);

            // The owner's case: stage 3-9, the night city, at the two shapes of the captures, is grounded.
            bool city = true;
            for (int s = 0; s < 2; s++)
            {
                BattleFraming.CanvasRect safe = new BattleFraming.CanvasRect(0f, 0f, shapes[s][0], shapes[s][1]);
                BattleFraming.CanvasRect view = new BattleFraming.CanvasRect(0f, 0f, shapes[s][0], shapes[s][1] - shapes[s][2]);
                float highest, lowest;
                GroundingFit.FeetRange(safe, view, out highest, out lowest);
                float frameH = FormationLayout.OrthographicSize(view.Height, safe.Height) * 2f;
                BackdropFit fit = GroundingFit.Solve(cfg.GroundBands["city"], PaintingAspect(root, "city"), frameH * view.Width / view.Height, frameH, highest);
                if (!fit.Grounded || fit.BandTopFrame > highest) city = false;
            }
            Check(city, "OWNER: the night city (3-9) is grounded at 1920x1080 and 2400x1080: its road starts above the highest feet");

            // The identity: a band that the centred fit already puts above the feet changes nothing.
            {
                BattleFraming.CanvasRect safe = new BattleFraming.CanvasRect(0f, 0f, 1920f, 1080f);
                BattleFraming.CanvasRect view = new BattleFraming.CanvasRect(0f, 0f, 1920f, 980f);
                float highest, lowest;
                GroundingFit.FeetRange(safe, view, out highest, out lowest);
                float frameH = FormationLayout.OrthographicSize(view.Height, safe.Height) * 2f;
                BackdropFit fit = GroundingFit.Solve(new GroundBand(0.30f, 0.9f), 16f / 9f, frameH * 1920f / 980f, frameH, highest);
                Check(fit.Grounded && fit.Zoom == 1f && fit.LiftUp == 0f, "FIT: a painting whose ground already starts above the feet is left exactly as it was");
            }

            string[] files = { "Assets/Scripts/Core/Session/GroundingSwitch.cs", "Assets/Scripts/Battle/GroundingFit.cs", "Tools/DevHarness/GroundingChecks.cs", "Tools/capture-grounding-targets.txt" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string text = Read(root, files[i]);
                if (text.IndexOf((char)0x2014) >= 0 || text.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the grounding files");
        }

        private static float FloatConst(string source, string name)
        {
            Match m = Regex.Match(source, name + @"\s*=\s*([0-9.]+)f");
            return m.Success ? float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : -1f;
        }

        /// <summary>Width over height of a painted backdrop, from its PNG header; a generated backdrop has no file and is 320 x 180.</summary>
        private static float PaintingAspect(string root, string id)
        {
            string path = Path.Combine(root, "Assets/Resources/Backgrounds/" + id + ".png");
            if (!File.Exists(path)) return 320f / 180f;
            byte[] head = new byte[24];
            using (FileStream f = File.OpenRead(path)) f.Read(head, 0, 24);
            int w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
            int h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
            return h > 0 ? w / (float)h : 320f / 180f;
        }
    }
}
