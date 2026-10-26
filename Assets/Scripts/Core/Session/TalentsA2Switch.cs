using System.Collections.Generic;
using System.Globalization;
using Emberfall.Core.Data;
using Emberfall.Core.Progression;

namespace Emberfall.Core.Session
{
    /// <summary>
    /// THE TALENTS A2 SWITCH (R62): the Talents screen drawn as a ring. Left, the hero as a large round portrait with the
    /// three talents as round nodes around it; right, the one selected talent with what it changes, its figures with an
    /// icon each, the measured reading, and the one control that fits its state. ON by default; define
    /// EMBERFALL_TALENTS_A2_OFF to build the screen as it was before R62 (the same opt-out shape as EventsA2Switch). The
    /// field is writable so the harness and the capture targets can force it; whatever sets it puts it back.
    ///
    /// OFF IS THE OLD SCREEN, EXACTLY. TalentsScreen takes its old Build path when this is off, and the shared top bar keeps
    /// all three pills and the rank card. The switch is a presentation preference of the build: it reads nothing from a
    /// save, writes nothing to one, and changes no talent, no figure, no rule and no price. The pick is still
    /// GameSession.SelectTalent and is saved as before.
    /// </summary>
    public static class TalentsA2Switch
    {
#if EMBERFALL_TALENTS_A2_OFF
        public static readonly bool ShippedDefault = false;
#else
        public static readonly bool ShippedDefault = true;
#endif

        public static bool Enabled = ShippedDefault;
    }

    /// <summary>
    /// What the A2 Talents screen SAYS and which control leads, as plain functions so the harness can prove it without an
    /// engine. Nothing here decides a game rule: which talent runs, what it changes, what a figure is and what a tier
    /// unlocks are GameSession, TalentMath, TalentText and HeroInstance's. This words them and picks the control.
    /// </summary>
    public static class TalentsPick
    {
        /// <summary>The state of the selected talent. Exactly one holds.</summary>
        public const int StateRunnable = 0;
        public const int StateRunning = 1;
        public const int StateLocked = 2;

        /// <summary>The control that fits a state. None means no control: a status chip stands there instead.</summary>
        public const int RoleNone = 0;
        public const int RolePrimary = 1;
        public const int RoleSecondary = 2;

        /// <summary>The glyph an effect line wears. The painted piece is used where the kit has one (Energy); the rest are
        /// code drawn placeholders on the A2 colours, and IconDot is the neutral mark for an effect with no glyph.</summary>
        public const int IconDot = 0;
        public const int IconDamage = 1;
        public const int IconHeal = 2;
        public const int IconWard = 3;
        public const int IconBuff = 4;
        public const int IconDebuff = 5;
        public const int IconMark = 6;
        public const int IconVulnerable = 7;
        public const int IconResistDown = 8;
        public const int IconStack = 9;
        public const int IconEnergy = 10;
        public const int IconCount = 11;

        // Sizes at the 1920x1080 reference, pinned by R62TalentsChecks.
        public const float NodeSize = 150f;
        public const float HeroDisc = 96f;
        public const float PortraitSize = 300f;
        public const float PrimaryHeight = 96f;
        public const float QuietHeight = 64f;
        public const float EffectRow = 72f;
        public const float TouchMin = 48f;
        public const int MinTextSize = 22;
        public const int EffectTextSize = 28;
        public const int EffectTextMin = 26;

        public const string RunLabel = "RUN THIS TALENT";
        public const string RunningLabel = "RUNNING";
        public const string RunNoneLabel = "Run no talent";
        public const string NoneRunningLine = "No talent is running.";

        /// <summary>Which of the three states the selected talent is in. A locked talent is locked even when it is the stored
        /// pick: the pick is kept, but a locked talent is not in the battle, so it never reads RUNNING (the old card rule).</summary>
        public static int StateOf(bool locked, bool running)
        {
            if (locked) return StateLocked;
            return running ? StateRunning : StateRunnable;
        }

        /// <summary>The control for a state: the one Primary on a talent that can be run, a Secondary on the ascension door, none
        /// (a status chip) on the running one. Never a grey button.</summary>
        public static int RoleOf(int state)
        {
            switch (state)
            {
                case StateRunnable: return RolePrimary;
                case StateLocked: return RoleSecondary;
                default: return RoleNone;
            }
        }

        public static string AscendLabel(int tier)
        {
            return "ASCEND TO TIER " + tier.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The reason line under the ascension door: what opens the talent, in plain words.</summary>
        public static string LockedHint(string hero, int tier)
        {
            return "Ascend " + hero + " to tier " + tier.ToString(CultureInfo.InvariantCulture) + " to open this talent. It stays visible so you can judge it first.";
        }

        /// <summary>The talent that is selected for reading when the page opens: the one that is running, else the first.</summary>
        public static int InitialSelection(int running, int authored)
        {
            if (running >= 1 && running <= authored) return running;
            return 1;
        }

        /// <summary>Whether the Quiet "Run no talent" link is drawn: it can only act while some talent is picked.</summary>
        public static bool RunNoneShown(int running)
        {
            return running != 0;
        }

        /// <summary>"Changes: Take Down the Wall". Several abilities are listed once each, in the order the talent moves them.</summary>
        public static string ChangesLine(List<string> names)
        {
            List<string> seen = new List<string>();
            for (int i = 0; i < names.Count; i++)
                if (!string.IsNullOrEmpty(names[i]) && !seen.Contains(names[i])) seen.Add(names[i]);
            if (seen.Count == 0) return "";
            return "Changes: " + string.Join(", ", seen.ToArray());
        }

        /// <summary>
        /// The caption over a run of figures that belong to a different ability from the one the Changes line names. The kit's
        /// own caption read "Take Down the Wall also", which says nothing to a player; this says what it means. A run with an
        /// ordinary ability name keeps it, and the moment a passive fires is a sentence.
        /// </summary>
        public static string WhereHeading(string where)
        {
            if (string.IsNullOrEmpty(where)) return "";
            const string also = " also";
            if (where.EndsWith(also)) return "Adds to " + where.Substring(0, where.Length - also.Length);
            if (where == "WHEN IT FIRES") return "When it fires";
            return where;
        }

        /// <summary>"KAEL - 5-STAR - IN YOUR LINE": the hero, its stars, and where it stands.</summary>
        public static string Subtitle(string hero, int stars, bool has, bool deployed)
        {
            string text = hero.ToUpperInvariant() + "  -  " + stars.ToString(CultureInfo.InvariantCulture) + "-STAR";
            if (has) text += deployed ? "  -  IN YOUR LINE" : "  -  ON THE BENCH";
            return text;
        }

        /// <summary>
        /// The glyph for one effect line. The set is deliberately small: a hit, a heal, a ward, a mark, a vulnerable target, a
        /// lowered resist, stacks, Energy, and a plain up or down arrow for any other buff or debuff. An effect with no glyph
        /// (a cleanse, a turn shift, a swap) gets the neutral dot rather than a wrong picture.
        /// </summary>
        public static int IconFor(EffectKind kind, StatusKind status)
        {
            switch (kind)
            {
                case EffectKind.Damage: return IconDamage;
                case EffectKind.Heal: return IconHeal;
                case EffectKind.Shield: return IconWard;
                case EffectKind.EnergyGain: return IconEnergy;
                case EffectKind.GainResolve: return IconStack;
                case EffectKind.ApplyStatus:
                    switch (status)
                    {
                        case StatusKind.Mark:
                        case StatusKind.MarkAlt: return IconMark;
                        case StatusKind.Vulnerable: return IconVulnerable;
                        case StatusKind.EffectResistDown: return IconResistDown;
                        case StatusKind.Ledger:
                        case StatusKind.Resolve: return IconStack;
                        case StatusKind.Shield:
                        case StatusKind.Guard:
                        case StatusKind.Covered: return IconWard;
                        case StatusKind.Regen: return IconHeal;
                        case StatusKind.None: return IconDot;
                    }
                    return StatusInfo.IsHarmful(status) ? IconDebuff : IconBuff;
            }
            return IconDot;
        }

        /// <summary>The id of the ability (or passive) of this hero that has this display name, for the painted ability icon. "" when the
        /// name is not one of the kit's.</summary>
        public static string AbilityIdByName(HeroDef hero, string name)
        {
            if (hero == null || string.IsNullOrEmpty(name)) return "";
            if (hero.BasicAttack != null && hero.BasicAttack.Name == name) return hero.BasicAttack.Id;
            if (hero.Active != null && hero.Active.Name == name) return hero.Active.Id;
            for (int i = 0; i < hero.Passives.Count; i++)
                if (hero.Passives[i].Name == name) return hero.Passives[i].Id;
            for (int i = 0; i < hero.Talents.Count; i++)
                if (hero.Talents[i].Name == name) return hero.Talents[i].Id;
            return "";
        }
    }
}
