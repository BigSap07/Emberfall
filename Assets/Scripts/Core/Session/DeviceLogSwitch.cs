using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE DEVICE LOG SWITCH (R78): the game keeps a rolling text log on the device (DeviceLogService in Game), the last
    /// DeviceLogRules.MaxLines lines of what it printed, every unhandled exception with its stack, and the build id at the
    /// top, so a tester can hand over what happened before a crash. The Settings page shows the file's path with a COPY
    /// PATH button. ON by default; define EMBERFALL_DEVICELOG_OFF for the R77 game exactly: no file, no hook, no card.
    ///
    /// It only watches: it reads no save and writes none, and nothing leaves the device by itself. Independent of the play
    /// log (EMBERFALL_PLAYLOG), which is a friends build's list of what was opened; this one is the game's own console.
    /// </summary>
    public static class DeviceLogSwitch
    {
#if EMBERFALL_DEVICELOG_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What goes in the device log, as plain functions so the harness proves it without an engine. A line is redacted
    /// before it is kept, never after, so a secret or a piece of the save is never in memory to be written.
    /// </summary>
    public static class DeviceLogRules
    {
        /// <summary>How many lines the file keeps, newest last. The header with the build id is on top of these.</summary>
        public const int MaxLines = 500;

        /// <summary>The file's name under Application.persistentDataPath.</summary>
        public const string FileName = "emberfall_device_log.txt";

        /// <summary>The longest a single kept line may be; longer is cut with a marker.</summary>
        public const int MaxLineLength = 300;

        /// <summary>How many stack lines an exception keeps.</summary>
        public const int MaxStackLines = 12;

        /// <summary>What a dropped line becomes.</summary>
        public const string Withheld = "[line withheld: it looked like a secret or save data]";

        public const string HeaderPrefix = "EMBERFALL DEVICE LOG";

        // Words that only appear in a line that carries a credential. A line with one is withheld whole.
        private static readonly string[] SecretWords =
        {
            "apikey", "api_key", "api-key", "anon_key", "anonkey", "service_role", "authorization", "bearer ", "access_token",
            "refresh_token", "id_token", "password", "passwd", "secret", "webhook", "supabase.json", "private_key", "client_secret"
        };

        // A save is JSON that names these keys; a line carrying one is withheld whole (SaveService never logs one, this is
        // the second lock).
        private static readonly string[] SaveWords =
        {
            "\"heroes\"", "\"roster\"", "\"gold\"", "\"gems\"", "\"campaign\"", "\"inventory\"", "\"profile\"", "\"saveVersion\"",
            "\"schemaVersion\""
        };

        private static readonly Regex Url = new Regex(@"[a-zA-Z][a-zA-Z0-9+.\-]*://[^\s""'<>]+", RegexOptions.Compiled);
        // A key, a token or a JWT segment: 32 or more key characters with letters and digits mixed. No dot, so a stack
        // line's dotted type name stays readable; no digit-free run, so a plain file path stays readable.
        private static readonly Regex LongToken = new Regex(@"[A-Za-z0-9_\-+/=]{32,}", RegexOptions.Compiled);
        private static readonly Regex Email = new Regex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);

        /// <summary>
        /// One printed line made safe to keep, or Withheld. A line naming a credential or carrying save JSON is withheld
        /// whole; in any other line a URL keeps only its scheme and host (a webhook or a signed link is all path and query),
        /// a run of 32 or more key characters mixing letters and digits (a key, a token, a JWT segment) becomes [redacted], and an email address becomes
        /// [email]. Control characters become spaces and the line is cut at MaxLineLength.
        /// </summary>
        public static string Clean(string line)
        {
            if (string.IsNullOrEmpty(line)) return "";
            string lower = line.ToLowerInvariant();
            for (int i = 0; i < SecretWords.Length; i++)
            {
                if (lower.Contains(SecretWords[i])) return Withheld;
            }
            for (int i = 0; i < SaveWords.Length; i++)
            {
                if (line.Contains(SaveWords[i])) return Withheld;
            }
            string text = Url.Replace(line, UrlHostOnly);
            text = Email.Replace(text, "[email]");
            text = LongToken.Replace(text, KeyLike);
            StringBuilder sb = new StringBuilder(Math.Min(text.Length, MaxLineLength + 8));
            for (int i = 0; i < text.Length && sb.Length < MaxLineLength; i++)
            {
                char c = text[i];
                sb.Append(c < ' ' || c == '\u007f' ? ' ' : c);
            }
            if (text.Length > MaxLineLength) sb.Append(" [cut]");
            return sb.ToString();
        }

        private static string KeyLike(Match match)
        {
            string run = match.Value;
            bool letter = false, digit = false;
            for (int i = 0; i < run.Length; i++)
            {
                char c = run[i];
                if (c >= '0' && c <= '9') digit = true;
                else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) letter = true;
            }
            return letter && digit ? "[redacted]" : run;
        }

        private static string UrlHostOnly(Match match)
        {
            string url = match.Value;
            int scheme = url.IndexOf("://", StringComparison.Ordinal);
            int hostStart = scheme + 3;
            int hostEnd = url.IndexOfAny(new[] { '/', '?', '#' }, hostStart);
            string host = hostEnd < 0 ? url.Substring(hostStart) : url.Substring(hostStart, hostEnd - hostStart);
            int at = host.LastIndexOf('@');
            if (at >= 0) host = host.Substring(at + 1);
            return url.Substring(0, hostStart) + host + "/[path withheld]";
        }

        /// <summary>The lines one printed message becomes: its first line tagged with the time and the kind, then, for an
        /// error or an exception, up to MaxStackLines of its stack, each cleaned. kind is the Unity log type's name.</summary>
        public static List<string> Lines(string clock, string kind, string message, string stack)
        {
            List<string> lines = new List<string>();
            string first = message ?? "";
            int newline = first.IndexOf('\n');
            string rest = newline >= 0 ? first.Substring(newline + 1) : "";
            if (newline >= 0) first = first.Substring(0, newline);
            lines.Add(clock + " " + Tag(kind) + " " + Clean(first.TrimEnd('\r')));
            if (!IsError(kind)) return lines;
            string trace = rest.Length > 0 ? rest + "\n" + (stack ?? "") : (stack ?? "");
            string[] parts = trace.Split('\n');
            int kept = 0;
            for (int i = 0; i < parts.Length && kept < MaxStackLines; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) continue;
                lines.Add("    " + Clean(part));
                kept++;
            }
            return lines;
        }

        /// <summary>Whether a Unity log type's name is one that keeps its stack.</summary>
        public static bool IsError(string kind)
        {
            return kind == "Exception" || kind == "Error" || kind == "Assert" || kind == "Unhandled";
        }

        private static string Tag(string kind)
        {
            switch (kind)
            {
                case "Log": return "I";
                case "Warning": return "W";
                case "Error": return "E";
                case "Assert": return "A";
                case "Exception": return "X";
                case "Unhandled": return "X!";
                default: return "?";
            }
        }

        /// <summary>The header line the file starts with: what the file is and which build wrote it.</summary>
        public static string Header(string buildLabel, string platform, string startedUtc)
        {
            return HeaderPrefix + " | " + Clean(buildLabel) + " | " + Clean(platform) + " | session started " + startedUtc +
                   " UTC | the last " + MaxLines + " lines, newest last";
        }

        /// <summary>The body lines worth carrying over from the file a previous session left: everything but its header,
        /// so a crash's last lines survive the next start.</summary>
        public static List<string> Carried(string[] previousFile)
        {
            List<string> lines = new List<string>();
            if (previousFile == null) return lines;
            for (int i = 0; i < previousFile.Length; i++)
            {
                string line = previousFile[i];
                if (line == null || line.StartsWith(HeaderPrefix, StringComparison.Ordinal)) continue;
                if (line.Length == 0) continue;
                lines.Add(line);
            }
            return lines;
        }
    }

    /// <summary>The rolling buffer: the newest MaxLines lines, oldest dropped first.</summary>
    public sealed class DeviceLogBuffer
    {
        private readonly Queue<string> _lines = new Queue<string>();
        private readonly int _max;

        public DeviceLogBuffer(int max)
        {
            _max = Math.Max(1, max);
        }

        public int Count { get { return _lines.Count; } }

        public void Add(string line)
        {
            _lines.Enqueue(line ?? "");
            while (_lines.Count > _max) _lines.Dequeue();
        }

        public void AddRange(IEnumerable<string> lines)
        {
            if (lines == null) return;
            foreach (string line in lines) Add(line);
        }

        /// <summary>The file's text: the header, then the kept lines oldest first.</summary>
        public string Render(string header)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(header).Append('\n');
            foreach (string line in _lines) sb.Append(line).Append('\n');
            return sb.ToString();
        }
    }
}
