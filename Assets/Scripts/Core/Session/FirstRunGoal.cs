using System.Collections.Generic;
using Emberfall.Core.Data;
using Emberfall.Core.Model;
using Emberfall.Core.Progression;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// R83 (FirstRunPolishSwitch): the Hub's one-line goal once the guided flow is over, so a stranger who has just been
    /// let go is told where the road goes next. It is read from the unlock table and nothing else: the nearest stage whose
    /// clear opens a feature still shut, and the features it opens ("Goal: clear 1-6 to open Fusion."). The same words the
    /// UNLOCKS AT tags already say on each door, gathered in one line. It never says how to clear the stage.
    ///
    /// Empty while the guided flow runs (the coach is talking then), once every feature is open (the card's own "Next:"
    /// line is the goal from there), or with the switch off. Reads the profile, writes nothing.
    /// </summary>
    public static class FirstRunGoal
    {
        public static string Line(ContentDatabase content, PlayerProfile profile)
        {
            if (!FirstRunPolishSwitch.Enabled || content == null || profile == null) return "";
            if (!Onboarding.IsComplete(profile)) return "";
            StageDef nearest = null;
            List<string> names = new List<string>();
            foreach (Feature f in System.Enum.GetValues(typeof(Feature)))
            {
                StageDef stage = FeatureGate.UnlockStage(content, f);
                if (stage == null || profile.HasClearedStage(stage.Id)) continue;
                if (nearest == null || stage.GlobalIndex < nearest.GlobalIndex)
                {
                    nearest = stage;
                    names.Clear();
                }
                if (stage.Id == nearest.Id) names.Add(NameOf(f));
            }
            if (nearest == null) return "";
            return "Goal: clear " + nearest.DisplayCode + " to open " + JoinNames(names) + ".";
        }

        /// <summary>A feature as the goal line names it: the word on its Hub door.</summary>
        public static string NameOf(Feature feature)
        {
            switch (feature)
            {
                case Feature.Guilds: return "Guilds";
                case Feature.Proving: return "the Proving";
                case Feature.Recital: return "the Deep Recital";
                case Feature.Quartermaster: return "the Quartermaster";
                case Feature.Marketplace: return "the Marketplace";
                default: return feature.ToString();
            }
        }

        private static string JoinNames(List<string> names)
        {
            if (names.Count == 1) return names[0];
            return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
        }
    }
}
