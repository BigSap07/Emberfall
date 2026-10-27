using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R84 ANDROID MEMORY: the unit sheet cache's cap and trim, the ASTC arithmetic the overlay and MEMORY-BUDGET.md use, the
    /// overlay's words, and the rollback, proved without Unity. SheetCachePolicy, TextureMemoryMath and MemoryOverlayText are
    /// Core and run here; BattleAssets, MemoryTrim, the battle and hero screens and the Playtest page are not compiled into the
    /// harness, so their wiring and their switch guards are read out of the source, the way R83PolishChecks does it. The look
    /// is proved by the BEFORE and AFTER captures, the memory by the capture walk's MEMORY PROBE lines.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR84Memory(ContentDatabase db, string contentDir)
        {
            Line("");
            Line("R84 ANDROID MEMORY - the unit sheet cache capped and let go after a battle and the hero views, a fight's ten units prewarmed, a texture memory overlay (memory only, one switch, rollback is the old behaviour)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            bool was = MemoryTrimSwitch.Enabled;
            try
            {
                // The switch.
                string sw = Read(root, "Assets/Scripts/Core/Session/MemoryTrimSwitch.cs");
                Check(MemoryTrimSwitch.ShippedDefault && MemoryTrimSwitch.Enabled, "SWITCH: MemoryTrimSwitch is on by default");
                Check(sw.Contains("#if EMBERFALL_MEMORY_TRIM_OFF") && sw.Contains("public static bool Enabled = ShippedDefault;"),
                      "SWITCH: EMBERFALL_MEMORY_TRIM_OFF builds it off, and Enabled is the one writable field");

                // The policy: least recently used first, never more than the cap, TrimAll empties it.
                SheetCachePolicy p = new SheetCachePolicy(3);
                p.Touch("a"); p.Touch("b"); p.Touch("c");
                Check(p.OverCap().Count == 0 && p.Count == 3, "CAP: three sheets under a cap of three drop nothing");
                p.Touch("a");
                p.Touch("d");
                List<string> drop = p.OverCap();
                Check(drop.Count == 1 && drop[0] == "b" && !p.Contains("b") && p.Contains("a") && p.Count == 3,
                      "CAP: a fourth sheet drops the least recently used one (b), not the one touched again (a)");
                p.Touch("e"); p.Touch("f");
                drop = p.OverCap();
                Check(drop.Count == 2 && drop[0] == "c" && drop[1] == "a" && p.Count == 3, "CAP: two over drop the two oldest, oldest first");
                List<string> all = p.TrimAll();
                Check(all.Count == 3 && all[0] == "d" && p.Count == 0 && p.OverCap().Count == 0, "TRIM: TrimAll names every sheet oldest first and empties the policy");
                Check(new SheetCachePolicy(0).Cap == 1 && SheetCachePolicy.DefaultCap == 80,
                      "CAP: the cap is at least one, and the battle cache's is 80 (ten fighters times seven clips, ten more for the hero views)");
                p.Touch(null); p.Touch("");
                Check(p.Count == 0 && !p.Contains(null), "CAP: an empty key is never tracked");

                // The arithmetic: ASTC 6x6 is 16 bytes a 6 by 6 block, the APK packs a 3024x3168 sheet at 1955x2048.
                Check(TextureMemoryMath.AstcBytes(3024, 3168, 6) == 4257792L, "ASTC: a full 3024x3168 sheet is 504 x 528 blocks, 4,257,792 bytes (4.06 MB)");
                Check(TextureMemoryMath.SheetBytes(3024, 3168, true) == 1783872L, "ASTC: as the capped APK packs it (1955x2048) 326 x 342 blocks, 1,783,872 bytes (1.70 MB)");
                Check(TextureMemoryMath.SheetBytes(3024, 3168, false) == 4257792L && TextureMemoryMath.SheetBytes(1955, 2048, true) == 1783872L,
                      "ASTC: uncapped is the full size, and a sheet already at the cap costs the same capped");
                Check(TextureMemoryMath.AstcBytes(7, 7, 6) == 64L && TextureMemoryMath.AstcBytes(0, 10, 6) == 0L, "ASTC: a partial block counts whole; an empty texture is nothing");
                Check(TextureMemoryMath.Megabytes(1783872L * 70) == "119.1 MB", "BUDGET: the worst 5v5 (70 sheets) is 119.1 MB capped, as MEMORY-BUDGET.md says");

                // The overlay's words: no dash, the off state named.
                string text = MemoryOverlayText.Format(512, 300L * 1024 * 1024, 35, 35 * 1783872L, 35 * 4257792L, 35, 80, 5800);
                Check(text.StartsWith("TEXTURES 512 loaded, 300.0 MB\n") && text.Contains("UNIT SHEETS 35 resident, 59.5 MB as packed (142.1 MB uncapped)")
                      && text.Contains("SHEET CACHE 35 of 80\n") && text.EndsWith("DEVICE RAM 5800 MB"), "OVERLAY: four lines, textures, sheets as packed and uncapped, the cache against its cap, device RAM");
                string words = text + MemoryOverlayText.CardHeading + MemoryOverlayText.CardNote + MemoryOverlayText.ShowButton + MemoryOverlayText.HideButton;
                Check(words.IndexOf((char)0x2013) < 0 && words.IndexOf((char)0x2014) < 0, "OVERLAY: no en or em dash in the overlay or the MEMORY card");

                // Rollback, run: with the switch off the overlay says so.
                MemoryTrimSwitch.Enabled = false;
                Check(MemoryOverlayText.Format(1, 0, 0, 0, 0, 0, 80, 0).Contains("SHEET CACHE 0 of 80, trim off"), "ROLLBACK: with the switch off the overlay names it");
                MemoryTrimSwitch.Enabled = was;

                // Rollback, read: every engine side place is guarded, and with the switch off is the old code.
                string assets = Read(root, "Assets/Scripts/Battle/BattleAssets.cs");
                Check(assets.Contains("if (MemoryTrimSwitch.Enabled) { SheetPolicy.Touch(key); EnforceSheetCap(); }")
                      && assets.Contains("if (MemoryTrimSwitch.Enabled && found) { SheetPolicy.Touch(key); EnforceSheetCap(); }"),
                      "ROLLBACK: BattleAssets caps its caches only with the switch on (both the clip and the plain sprite path)");
                Check(assets.Contains("if (!MemoryTrimSwitch.Enabled) return 0;") && assets.Contains("if (!MemoryTrimSwitch.Enabled || spriteIds == null) return 0;"),
                      "ROLLBACK: TrimUnitSheets and PrewarmUnits do nothing with the switch off");
                Check(assets.Contains("if (sidecar == null) { ClipCache[key] = null; return null; }") && assets.Contains("ClipCache[key] = clip;"),
                      "ROLLBACK: the clip cache still loads and keeps a clip exactly as before");
                string trim = Read(root, "Assets/Scripts/Battle/MemoryTrim.cs");
                bool twoFrames = trim.Contains("yield return null;\r\n            yield return null;") || trim.Contains("yield return null;\n            yield return null;");
                Check(trim.Contains("if (!MemoryTrimSwitch.Enabled) return;") && trim.Contains("Resources.UnloadUnusedAssets()") && twoFrames,
                      "TRIM: MemoryTrim.Request does nothing with the switch off, and unloads two frames after it drops the cache (Destroy is deferred)");
                Check(!trim.Contains("UnloadAsset("), "TRIM: nothing is unloaded by hand; UnloadUnusedAssets never unloads a referenced sheet");
                string battle = Read(root, "Assets/Scripts/UI/Screens/BattleScreen.cs");
                Check(battle.Contains("_world = null;\r\n            }\r\n            // R84") || battle.Contains("_world = null;\n            }\n            // R84"),
                      "WIRING: the battle screen asks for the trim after its world is destroyed");
                Check(battle.Contains("MemoryTrim.Request(\"battle end\");"), "WIRING: the battle end trim is named");
                string detail = Read(root, "Assets/Scripts/UI/Screens/HeroDetailScreen.cs");
                Check(detail.Contains("ReleaseIdleView();") && detail.Contains("Emberfall.Battle.MemoryTrim.Request(\"hero view closed\");"),
                      "WIRING: the hero view lets its idle sheets go when it closes");
                string stage = Read(root, "Assets/Scripts/Battle/BattleStage.cs");
                Check(stage.Contains("if (MemoryTrimSwitch.Enabled) BattleAssets.PrewarmUnits(FighterSprites(result));"),
                      "PREWARM: a battle loads only its own fighters' clips, and only with the switch on");
                string settings = Read(root, "Assets/Scripts/UI/Screens/SettingsScreen.cs");
                Check(settings.Contains("if (Core.Session.MemoryTrimSwitch.Enabled) BuildMemoryCard(list);"),
                      "OVERLAY: the Playtest page's MEMORY card is built only with the switch on");
                string overlay = Read(root, "Assets/Scripts/UI/MemoryOverlay.cs");
                Check(overlay.Contains("if (!MemoryTrimSwitch.Enabled) return;") && overlay.Contains("if (show && _instance == null) Build();"),
                      "OVERLAY: off by default, built only when shown, never with the switch off");
                string shot = Read(root, "Assets/Editor/PlayModeScreenshot.cs");
                Check(shot.Contains("target.EndsWith(\"+memoff\")") && shot.Contains("MemoryTrimSwitch.Enabled = MemoryTrimSwitch.ShippedDefault;"),
                      "CAPTURE: the +memoff twin forces the switch off and Stop puts it back");
            }
            finally
            {
                MemoryTrimSwitch.Enabled = was;
            }
        }
    }
}
