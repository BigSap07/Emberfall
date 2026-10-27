using System.Globalization;

namespace Emberfall.EditorTools
{
    /// <summary>
    /// R88: which capture target asks for the trailer, and from which seed. No Unity calls, so the harness runs it
    /// (R88CinematicChecks.cs). This is the trailer's switch: the cut is only ever built when a capture asks for
    /// Screen:Cinematic or Screen:CinematicS&lt;seed&gt;, and every other target name answers false, so with the target not
    /// asked for the editor tooling does exactly what it did before.
    /// </summary>
    public static class CinematicTarget
    {
        /// <summary>The seed Screen:Cinematic renders from.</summary>
        public const int DefaultSeed = 8801;

        public const string OutVariable = "EMBERFALL_CINEMATIC_OUT";
        public const string FromVariable = "EMBERFALL_CINEMATIC_FROM";
        public const string ToVariable = "EMBERFALL_CINEMATIC_TO";
        public const string StepVariable = "EMBERFALL_CINEMATIC_STEP";

        /// <summary>True for "Cinematic" and for "CinematicS" followed by one or more digits, and for nothing else.</summary>
        public static bool Matches(string name)
        {
            if (name == null) return false;
            if (name == "Cinematic") return true;
            if (!name.StartsWith("CinematicS", System.StringComparison.Ordinal) || name.Length <= 10 || name.Length > 19) return false;
            for (int i = 10; i < name.Length; i++) if (name[i] < '0' || name[i] > '9') return false;
            int seed;
            return int.TryParse(name.Substring(10), NumberStyles.None, CultureInfo.InvariantCulture, out seed);
        }

        /// <summary>The seed a matching name renders from; DefaultSeed for "Cinematic".</summary>
        public static int Seed(string name)
        {
            if (!Matches(name) || name == "Cinematic") return DefaultSeed;
            return int.Parse(name.Substring(10), NumberStyles.None, CultureInfo.InvariantCulture);
        }
    }
}
