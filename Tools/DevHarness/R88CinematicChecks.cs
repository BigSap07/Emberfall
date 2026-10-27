using System;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.EditorTools;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R88 CINEMATIC (the Closed Alpha trailer, Screen:Cinematic, handoff R88-CINEMATIC README). The switch is the capture
    /// target itself: CinematicTarget.Matches is executed here, and ROLLBACK is every other target name answering false, so
    /// with the target not asked for the capture tooling routes exactly as before. What the editor side does with it is
    /// read from source: scratch identity only, no network, the capture clock and the shake setting put back, and nothing
    /// under Assets/Scripts knowing the trailer exists.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR88Cinematic(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("R88 CINEMATIC - the trailer renders only when Screen:Cinematic is asked for; every other target routes as before");
            string root = Path.GetFullPath(Path.Combine(contentDir, "..", "..", ".."));

            // ---- the switch, executed
            Check(CinematicTarget.Matches("Cinematic") && CinematicTarget.Seed("Cinematic") == CinematicTarget.DefaultSeed
                  && CinematicTarget.DefaultSeed == 8801,
                  "SWITCH: Screen:Cinematic asks for the trailer from seed 8801");
            Check(CinematicTarget.Matches("CinematicS42") && CinematicTarget.Seed("CinematicS42") == 42
                  && CinematicTarget.Matches("CinematicS0") && CinematicTarget.Seed("CinematicS0") == 0,
                  "SWITCH: Screen:CinematicS<seed> asks for the trailer from that seed");
            string[] others = { null, "", "cinematic", "Cinematics", "CinematicS", "CinematicS-1", "CinematicS4x", "CinematicS 7",
                                "CinematicS99999999999", "Battle", "MainMenu", "Summon", "Hub", "TapTests", "Cinematic@1920x1080" };
            bool none = true;
            for (int i = 0; i < others.Length; i++) if (CinematicTarget.Matches(others[i])) none = false;
            Check(none, "ROLLBACK: no other target name, malformed seed or near miss asks for the trailer");
            Check(CinematicTarget.Seed("Battle") == CinematicTarget.DefaultSeed && CinematicTarget.Seed(null) == CinematicTarget.DefaultSeed,
                  "ROLLBACK: Seed never throws on a name that does not match");

            // ---- the wiring, read from source
            string pms = ReadIfThere(Path.Combine(root, "Assets", "Editor", "PlayModeScreenshot.cs"));
            string trailer = ReadIfThere(Path.Combine(root, "Assets", "Editor", "CinematicTrailer.cs"));
            int routes = CountOf(pms, "IsCinematicTarget(name)");
            Check(routes == 1 && pms.Contains("if (IsCinematicTarget(name)) { PumpCinematic("),
                  "WIRING (reads source): PlayModeScreenshot routes to the trailer from one line, behind IsCinematicTarget");
            Check(trailer.Contains("return CinematicTarget.Matches(name);") && trailer.Contains("return CinematicTarget.Seed(name);"),
                  "WIRING (reads source): IsCinematicTarget and CinematicSeed are the executed CinematicTarget answers");
            Check(trailer.Contains("if (!EditorScratchIdentity.IsScratch)") && trailer.IndexOf("if (!EditorScratchIdentity.IsScratch)", StringComparison.Ordinal)
                  < trailer.IndexOf("CreateNewProfile", StringComparison.Ordinal),
                  "WIRING (reads source): the trailer refuses to seed a profile off the scratch identity, before it seeds one");
            Check(!trailer.Contains("UnityWebRequest") && !trailer.Contains("Supabase") && !trailer.Contains("HttpClient")
                  && !trailer.Contains("AudioSource") && !trailer.Contains("AudioClip"),
                  "WIRING (reads source): the trailer makes no network call and has no audio and no audio hook");
            Check(trailer.Contains("Time.captureFramerate = 0;") && trailer.Contains("ScreenShakePrefs.Enabled = _shakeWas;"),
                  "WIRING (reads source): the capture clock and the owner's shake setting are put back when the cut ends");

            bool runtimeClean = true;
            string scripts = Path.Combine(root, "Assets", "Scripts");
            if (Directory.Exists(scripts))
            {
                foreach (string f in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
                {
                    string text = File.ReadAllText(f);
                    if (text.Contains("CinematicTarget") || text.Contains("CinematicDirector") || text.Contains("CinematicTrailer")) runtimeClean = false;
                }
            }
            Check(runtimeClean, "NO GAME CHANGE (reads source): nothing under Assets/Scripts refers to the trailer");
        }
    }
}
