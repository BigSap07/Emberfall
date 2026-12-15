using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Emberfall.Core.Data;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// PG1 NAMES (DESIGN-PROGRESSION section 9, approved 2026-12-15): no screen text says Shards, Coda, Valor, Deep
    /// Recital, Proving, Armory, Echo or Brand, and the word Class is not used. Save keys, ids, node names and code
    /// symbols keep the old words. Strings only, so there is no switch.
    /// </summary>
    internal static partial class Program
    {
        private static readonly Regex Pg1Old = new Regex(
            @"(?<![A-Za-z])(shards?|coda|valor|recitals?|proving|armou?ry|echo(es)?|brands?|class(es)?)(?![A-Za-z])",
            RegexOptions.IgnoreCase);

        // Capitalised one-word literals that are identifiers (uGUI node names, screen ids, painted-art keys), not text.
        private static readonly string[] Pg1Ids =
        {
            "CurrencyStrip.cs|Shards", "HudTopBar.cs|Shards", "SummonScreen.cs|Shard", "UnitRig.cs|Shard",
            "MarketplaceShops.cs|Armory", "ShopDoors.cs|Armory", "ProvingScreen.cs|Armory", "ProvingScreen.cs|Brands",
            "ProvingScreen.cs|Valor", "RecitalScreen.cs|Coda", "RecitalScreen.cs|Echoes", "RecitalScreen.cs|Echo",
            "AudioService.cs| class=",
            "WaveResultScreen.cs|Shards", "OrdersScreenA2.cs|Shards",
            // Screen ids used as keys in onboarding.json.
            "onboarding.json|Recital", "onboarding.json|Proving", "onboarding.json|Armory",
        };

        private static void CheckPG1Names(string contentDir)
        {
            Line("");
            Line("PG1 NAMES - screen text says Wishing Lilies, Recollection Stones, Arena Coins, Labyrinth, Arena, Arena Shop");
            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            string scripts = Path.Combine(root, Path.Combine("Assets", "Scripts"));
            if (!Directory.Exists(scripts)) { Check(false, "SOURCE: Assets/Scripts is where the harness expects it (" + scripts + ")"); return; }

            List<string> found = new List<string>();
            Regex literal = new Regex("\\$?@?\"(?:[^\"\\\\\\r\\n]|\\\\.|\"\")*\"");
            foreach (string file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                // Editor tooling and the debug panels are never shown to a player.
                string leaf = Path.GetFileName(file);
                if (file.Replace('\\', '/').Contains("/Editor/") || leaf.StartsWith("Debug", StringComparison.Ordinal)
                    || leaf.StartsWith("DevArena", StringComparison.Ordinal)) continue;
                Pg1Scan(file, literal, found);
            }
            foreach (string json in new[] { "sinks.json", "onboarding.json", "orders.json", "live-events.json", "store.json", "ads.json" })
                Pg1Scan(Path.Combine(contentDir, json), literal, found);

            Check(found.Count == 0, "no old name in screen text (" + found.Count + " found)"
                  + (found.Count > 0 ? ": " + string.Join(" ; ", found.ToArray()) : ""));
        }

        private static void Pg1Scan(string file, Regex literal, List<string> found)
        {
            string name = Path.GetFileName(file);
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                foreach (Match m in literal.Matches(lines[i]))
                {
                    string s = m.Value.TrimStart('$', '@');
                    s = s.Substring(1, s.Length - 2);
                    if (!Pg1Old.IsMatch(s)) continue;
                    // A key or id: one token, lower case or joined by . : _ (coda, screen:Proving, echo_pip).
                    if (s.IndexOf(' ') < 0 && (s == s.ToLowerInvariant() || s.IndexOfAny(new[] { '.', ':', '_' }) >= 0)) continue;
                    if (Array.IndexOf(Pg1Ids, name + "|" + s) >= 0) continue;
                    found.Add(name + ":" + (i + 1) + " \"" + s + "\"");
                }
            }
        }
    }
}
