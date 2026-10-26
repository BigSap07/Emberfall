using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Emberfall.Core.Progression;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R66 TALENTS FIX: every talent the audit reads as costing output is labelled.
    ///
    /// The audit is Docs/TALENTS-AUDIT/TALENTS-AUDIT.csv, one row per authored talent, written by
    /// DevHarness.exe --talents-audit and classify.py (R65, refreshed by R66). A row that has to be
    /// on TalentAudit.Costly, the list the Talents screen reads its trade card from, is one whose
    /// class is UTILITY or LOSES, or whose own output change is below zero in any arena the audit
    /// read (normal play, the sweep arena, the dark room). That is deliberately stricter than the
    /// harness's own two-standard-errors rule in CheckTalentsAreWorthPicking: a card that stays
    /// silent about a flat or falling output is the thing T3 forbids, and a label that is not
    /// needed costs a plate of text, not a player's pick.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR66Talents(string contentDir)
        {
            Line("");
            Line("R66 TALENTS - every talent the audit reads as costing output is on TalentAudit.Costly with a sentence");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));
            string path = Path.Combine(root, Path.Combine("Docs", Path.Combine("TALENTS-AUDIT", "TALENTS-AUDIT.csv")));
            if (!File.Exists(path)) { Check(false, "TALENTS LABELS: Docs/TALENTS-AUDIT/TALENTS-AUDIT.csv exists"); return; }

            List<List<string>> rows = R66ReadCsv(File.ReadAllText(path));
            Check(rows.Count > 1, "TALENTS LABELS: the audit csv has a header and rows (" + (rows.Count - 1) + " rows)");
            if (rows.Count < 2) return;

            List<string> head = rows[0];
            int cHero = head.IndexOf("hero"), cSlot = head.IndexOf("slot"), cClass = head.IndexOf("class");
            int[] cOut = { head.IndexOf("np_d_out"), head.IndexOf("sweep_d_out"), head.IndexOf("dark_d_out") };
            Check(cHero >= 0 && cSlot >= 0 && cClass >= 0 && cOut[0] >= 0 && cOut[1] >= 0 && cOut[2] >= 0,
                  "TALENTS LABELS: the audit csv names hero, slot, class and the three output columns");
            if (cHero < 0 || cSlot < 0 || cClass < 0 || cOut[0] < 0 || cOut[1] < 0 || cOut[2] < 0) return;

            List<string> missing = new List<string>();
            int needing = 0;
            for (int r = 1; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                if (row.Count <= cClass) continue;
                string cls = row[cClass];
                bool falls = false;
                for (int k = 0; k < cOut.Length; k++)
                {
                    double v;
                    if (cOut[k] < row.Count && double.TryParse(row[cOut[k]], NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v < 0) falls = true;
                }
                if (!(cls.StartsWith("UTILITY", StringComparison.Ordinal) || cls.StartsWith("LOSES", StringComparison.Ordinal) || falls)) continue;
                needing++;
                int slot = R66Roman(row[cSlot]);
                AuditedTalent a = TalentAudit.For(row[cHero], slot);
                if (a == null || string.IsNullOrEmpty(a.Note)) missing.Add(row[cHero] + " " + row[cSlot]);
            }
            Check(missing.Count == 0,
                  missing.Count == 0
                    ? "TALENTS LABELS: all " + needing + " talents the audit reads as UTILITY, LOSES or with a negative output change are on TalentAudit.Costly with a note"
                    : "TALENTS LABELS: " + missing.Count + " talent(s) cost output or are UTILITY and have no TalentAudit.Costly entry: " + string.Join(", ", missing.ToArray()));
            Check(needing > 0, "TALENTS LABELS: the audit names at least one talent to label, so the reading is not an empty file");

            List<string> dashes = new List<string>();
            for (int i = 0; i < TalentAudit.Costly.Length; i++)
            {
                string n = TalentAudit.Costly[i].Note ?? "";
                if (n.IndexOf('\u2013') >= 0 || n.IndexOf('\u2014') >= 0) dashes.Add(TalentAudit.Costly[i].HeroId);
            }
            Check(dashes.Count == 0, "TALENTS LABELS: no note carries an em or en dash" + (dashes.Count > 0 ? " (" + string.Join(", ", dashes.ToArray()) + ")" : ""));
        }

        private static int R66Roman(string s)
        {
            return s == "I" ? 1 : s == "II" ? 2 : s == "III" ? 3 : 0;
        }

        /// <summary>A small RFC 4180 reader: quoted fields, doubled quotes, commas and newlines inside quotes.</summary>
        private static List<List<string>> R66ReadCsv(string text)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            System.Text.StringBuilder cell = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cell.Append(c);
                    continue;
                }
                if (c == '"') quoted = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Length = 0; }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString()); cell.Length = 0;
                    if (row.Count > 1 || (row.Count == 1 && row[0].Length > 0)) rows.Add(row);
                    row = new List<string>();
                }
                else cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
