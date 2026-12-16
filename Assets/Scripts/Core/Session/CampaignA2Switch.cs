using System.Collections.Generic;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE CAMPAIGN A2 SWITCH (N1): the Campaign screen drawn to the A2 language. A round HOME disc and the word CAMPAIGN on
    /// the left, the shared top bar slimmed to Gold and Shards on the right, the selected chapter's own painting full bleed
    /// behind everything, a row of cream chapter chips (the lit one teal), the team standing on the scene, the twelve stages
    /// as a wavy path of round nodes with the step arrows at its ends, and one cream stage card along the bottom carrying
    /// the stage, its enemies, the squad power and the one orange ENTER BATTLE. ON by default; define
    /// EMBERFALL_CAMPAIGN_A2_OFF to build the screen as it was before N1 (the same opt-out shape as BagA2Switch). The field
    /// is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD SCREEN, EXACTLY. CampaignScreen takes its old Build path when this is off, and the shared top bar keeps
    /// all three pills and the rank card. The switch is a presentation preference of the build: it reads nothing from a save,
    /// writes nothing to one, and changes no stage, no number and no rule. Selecting, stepping and launching are still
    /// SelectStage, StepStage and CampaignFlow.Launch.
    /// </summary>
    public static class CampaignA2Switch
    {
#if EMBERFALL_CAMPAIGN_A2_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the A2 Campaign SAYS, which control leads, what mark a stage node wears and where on the path it sits, as plain
    /// functions so the harness can prove it without an engine. Nothing here decides a game rule: whether a stage is
    /// unlocked or cleared, what it pays and who fights it are the session's and the profile's. This words them, picks the
    /// control and the mark, and lays out the path.
    /// </summary>
    public static class CampaignPick
    {
        // ------------------------------------------------------------------ the node marks (one per stage)

        /// <summary>The mark one stage node wears. Exactly one holds for every stage.</summary>
        public const int NodeLocked = 0;
        public const int NodeOpen = 1;
        public const int NodeCleared = 2;
        public const int NodeCurrent = 3;

        /// <summary>
        /// The one mark of a stage node. The selected stage is the current one whatever else it is (it stands proud and is
        /// lit); of the rest a cleared stage is cleared, an unlocked uncleared one is open and the others are locked.
        /// </summary>
        public static int NodeState(int index, int selectedIndex, bool unlocked, bool cleared)
        {
            if (index == selectedIndex) return NodeCurrent;
            if (cleared) return NodeCleared;
            return unlocked ? NodeOpen : NodeLocked;
        }

        /// <summary>A stage you can reach shows its number; a locked one shows a padlock in the number's place (the old rule: locked is a shape, not a shade).</summary>
        public static bool NodeShowsNumber(bool unlocked)
        {
            return unlocked;
        }

        // ------------------------------------------------------------------ the controls

        public const int KindPrimary = 0;
        public const int KindSecondary = 1;
        public const int KindQuiet = 2;

        public const string EnterName = "EnterBattle";
        public const string SetupName = "SetupTeam";
        public const string HomeName = "Home";
        public const string PrevName = "Prev";
        public const string NextName = "Next";

        /// <summary>The controls the screen carries, by node name. Exactly one of them is the orange Primary.</summary>
        public static string[] ControlNames()
        {
            return new string[] { EnterName, SetupName, HomeName, PrevName, NextName };
        }

        /// <summary>Which button kind a control wears: ENTER BATTLE is the Primary, SETUP TEAM a Secondary, the rest Quiet.</summary>
        public static int ControlKind(string control)
        {
            if (control == EnterName) return KindPrimary;
            if (control == SetupName) return KindSecondary;
            return KindQuiet;
        }

        // ------------------------------------------------------------------ the words

        public static string Title { get { return "CAMPAIGN"; } }
        public static string HomeLabel { get { return "HOME"; } }
        public static string SetupLabel { get { return "SETUP TEAM"; } }
        public static string PowerCaption { get { return "YOUR SQUAD POWER"; } }
        public static string EmptyLabel { get { return "EMPTY"; } }

        /// <summary>The Primary's word: LOCKED until the stage before is cleared, SWEEP STAGE once this one is cleared, else ENTER BATTLE (the old words).</summary>
        public static string EnterLabel(bool unlocked, bool cleared)
        {
            if (!unlocked) return "LOCKED";
            return cleared ? "SWEEP STAGE" : "ENTER BATTLE";
        }

        /// <summary>"STAGE 3-1".</summary>
        public static string StageCode(string displayCode)
        {
            return "STAGE " + (displayCode ?? "");
        }

        /// <summary>The stage name in capitals, with the old [BOSS] tag after a boss.</summary>
        public static string StageName(string name, bool isBoss)
        {
            return (name ?? "").ToUpperInvariant() + (isBoss ? "   [BOSS]" : "");
        }

        /// <summary>"VERDANT ENEMIES" from "Verdant"; empty when the stage has no dominant aspect.</summary>
        public static string AspectLine(string aspectName)
        {
            if (string.IsNullOrEmpty(aspectName)) return "";
            return aspectName.ToUpperInvariant() + " ENEMIES";
        }

        /// <summary>"3 / 12 CLEARED": what a chapter chip says under the chapter's name.</summary>
        public static string ClearedText(int cleared, int total)
        {
            return cleared + " / " + total + " CLEARED";
        }

        // ------------------------------------------------------------------ the chapter painting

        /// <summary>The painting every chapter falls back to (the one shared backdrop the screen had before N1).</summary>
        public const string FallbackPainting = "campaign";

        public const string BossSuffix = "_boss";

        public static bool IsBossEnvironment(string environmentId)
        {
            return !string.IsNullOrEmpty(environmentId)
                && environmentId.EndsWith(BossSuffix, System.StringComparison.Ordinal);
        }

        /// <summary>
        /// The painting id of a chapter, from the environment ids its stages already name in campaign.json (the same ids the
        /// battle keys its backdrop on, Resources/Backgrounds/{id}): the first stage that is not a boss stage. When every
        /// stage is a boss stage the first one's id is used with the "_boss" tag taken off. Empty when there is none.
        /// </summary>
        public static string ChapterPainting(IList<string> stageEnvironments)
        {
            if (stageEnvironments == null) return "";
            for (int i = 0; i < stageEnvironments.Count; i++)
            {
                string id = stageEnvironments[i];
                if (!string.IsNullOrEmpty(id) && !IsBossEnvironment(id)) return id;
            }
            for (int i = 0; i < stageEnvironments.Count; i++)
            {
                string id = stageEnvironments[i];
                if (string.IsNullOrEmpty(id)) continue;
                return id.Substring(0, id.Length - BossSuffix.Length);
            }
            return "";
        }

        /// <summary>The Resources path of a painting id.</summary>
        public static string PaintingPath(string paintingId)
        {
            return "Backgrounds/" + (string.IsNullOrEmpty(paintingId) ? FallbackPainting : paintingId);
        }

        // ------------------------------------------------------------------ the chapter chips

        /// <summary>
        /// The chip width: the row shared out evenly, never wider than max, never narrower than min. The same rule the old
        /// chip row used, as a function. No chapter count is written anywhere.
        /// </summary>
        public static float ChipWidth(int count, float rowWidth, float gap, float min, float max)
        {
            if (count <= 1) return max;
            float share = (rowWidth - gap * (count - 1)) / count;
            if (share < min) return min;
            if (share > max) return max;
            return share;
        }

        /// <summary>True when the chips at that width are wider than the row, so the row scrolls.</summary>
        public static bool ChipsScroll(int count, float chipWidth, float rowWidth, float gap)
        {
            return ChipContentWidth(count, chipWidth, gap) > rowWidth + 0.5f;
        }

        public static float ChipContentWidth(int count, float chipWidth, float gap)
        {
            return count * chipWidth + gap * (count > 0 ? count - 1 : 0);
        }

        // ------------------------------------------------------------------ the stage path

        /// <summary>
        /// The x of stage <paramref name="index"/> of <paramref name="count"/> along a path <paramref name="width"/> wide,
        /// centred on 0: the first stage at -width/2, the last at +width/2, evenly between. One stage sits at 0.
        /// </summary>
        public static float PathX(int index, int count, float width)
        {
            if (count <= 1) return 0f;
            return -width * 0.5f + width * index / (count - 1);
        }

        /// <summary>The phase step of the wave per stage, in radians: a little under a full turn every seven stages.</summary>
        public const float PathWavePhase = 0.9f;

        /// <summary>
        /// The y of a stage along the path: a sine wave of <paramref name="amplitude"/>, so the line reads as a winding road
        /// rather than a straight bar. Up is positive and the value never leaves -amplitude..amplitude.
        /// </summary>
        public static float PathY(int index, float amplitude)
        {
            return amplitude * (float)System.Math.Sin(index * PathWavePhase);
        }

        // ------------------------------------------------------------------ sizes, at the 1920x1080 reference

        /// <summary>The smallest a touch target may be, and the smallest text the screen may draw.</summary>
        public const float TouchMin = 48f;
        public const int MinTextSize = 22;
    }
}
