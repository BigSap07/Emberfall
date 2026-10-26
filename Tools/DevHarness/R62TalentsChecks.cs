using System;
using System.Collections.Generic;
using System.IO;
using Emberfall.Core.Data;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R62 TALENTS: the A2 Talents screen proved without Unity. The words, the states and the order of the controls are plain
    /// functions in Core (TalentsPick) and are run here; the screen's wiring is read out of the source, the way
    /// R61EventsChecks does it (the UI is not compiled into the harness).
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR62Talents(string contentDir)
        {
            Line("");
            Line("R62 TALENTS - the A2 Talents screen (switch, the states and their one control, the words, the icons, the node names, size floors)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, off through the one define, writable for the capture twins, and back on after.
            string sw = Read(root, "Assets/Scripts/Core/Session/TalentsA2Switch.cs");
            Check(TalentsA2Switch.ShippedDefault, "TALENTS: the A2 screen is the shipped default");
            Check(sw.Contains("#if EMBERFALL_TALENTS_A2_OFF") && sw.Contains("ShippedDefault = false"), "TALENTS: EMBERFALL_TALENTS_A2_OFF gives the old screen back");
            bool was = TalentsA2Switch.Enabled;
            TalentsA2Switch.Enabled = false;
            Check(!TalentsA2Switch.Enabled, "TALENTS ROLLBACK: the switch can be forced off, and that is the old screen's path");
            TalentsA2Switch.Enabled = true;
            Check(TalentsA2Switch.Enabled, "TALENTS ROLLBACK: and back on");
            TalentsA2Switch.Enabled = was;

            // The three states and the one control each has. A locked talent is locked even when it is the stored pick.
            Check(TalentsPick.StateOf(false, false) == TalentsPick.StateRunnable, "TALENTS: an open talent that is not picked is runnable");
            Check(TalentsPick.StateOf(false, true) == TalentsPick.StateRunning, "TALENTS: an open talent that is picked is running");
            Check(TalentsPick.StateOf(true, false) == TalentsPick.StateLocked && TalentsPick.StateOf(true, true) == TalentsPick.StateLocked,
                  "TALENTS: a locked talent is locked, even when the save still holds it as the pick");
            Check(TalentsPick.RoleOf(TalentsPick.StateRunnable) == TalentsPick.RolePrimary, "TALENTS: a runnable talent carries the one Primary");
            Check(TalentsPick.RoleOf(TalentsPick.StateLocked) == TalentsPick.RoleSecondary, "TALENTS: a locked talent carries a Secondary (the ascension door), never a grey button");
            Check(TalentsPick.RoleOf(TalentsPick.StateRunning) == TalentsPick.RoleNone, "TALENTS: the running talent has no control, a status chip stands there");
            int primaries = 0;
            for (int running = 0; running <= 1; running++)
                for (int locked = 0; locked <= 1; locked++)
                    if (TalentsPick.RoleOf(TalentsPick.StateOf(locked == 1, running == 1)) == TalentsPick.RolePrimary) primaries++;
            Check(primaries == 1, "TALENTS: of the four lock and run combinations exactly one gives a Primary (" + primaries + ")");

            // The words.
            Check(TalentsPick.RunLabel == "RUN THIS TALENT" && TalentsPick.RunningLabel == "RUNNING" && TalentsPick.RunNoneLabel == "Run no talent",
                  "TALENTS: the control words are RUN THIS TALENT, RUNNING and Run no talent");
            Check(TalentsPick.AscendLabel(3) == "ASCEND TO TIER 3", "TALENTS: the locked control names its tier");
            Check(TalentsPick.LockedHint("Kael", 2).StartsWith("Ascend Kael to tier 2"), "TALENTS: the locked hint names the hero and the tier");
            Check(TalentsPick.InitialSelection(2, 3) == 2 && TalentsPick.InitialSelection(0, 3) == 1 && TalentsPick.InitialSelection(5, 3) == 1,
                  "TALENTS: the page opens on the running talent, else the first");
            Check(!TalentsPick.RunNoneShown(0) && TalentsPick.RunNoneShown(2), "TALENTS: Run no talent shows only while a talent is picked");

            List<string> none = new List<string>();
            List<string> one = new List<string>(); one.Add("Take Down the Wall");
            List<string> repeat = new List<string>(); repeat.Add("Strike"); repeat.Add("Strike"); repeat.Add("Guard");
            Check(TalentsPick.ChangesLine(none) == "", "TALENTS: a talent that names no ability has no Changes line");
            Check(TalentsPick.ChangesLine(one) == "Changes: Take Down the Wall", "TALENTS: the Changes line names the ability");
            Check(TalentsPick.ChangesLine(repeat) == "Changes: Strike, Guard", "TALENTS: an ability is named once");
            Check(TalentsPick.WhereHeading("Take Down the Wall also") == "Adds to Take Down the Wall", "TALENTS: the kit's 'X also' caption is worded 'Adds to X'");
            Check(TalentsPick.WhereHeading("WHEN IT FIRES") == "When it fires" && TalentsPick.WhereHeading("Strike") == "Strike" && TalentsPick.WhereHeading("") == "",
                  "TALENTS: the moment a passive fires is a sentence, an ordinary name stays");
            Check(TalentsPick.Subtitle("Kael", 5, true, true) == "KAEL  -  5-STAR  -  IN YOUR LINE" && TalentsPick.Subtitle("Kael", 5, true, false) == "KAEL  -  5-STAR  -  ON THE BENCH"
                  && TalentsPick.Subtitle("Dax", 3, false, false) == "DAX  -  3-STAR", "TALENTS: the subtitle reads hero, stars and where it stands");

            // The icons: one glyph per kind of figure, the neutral dot where there is none.
            Check(TalentsPick.IconFor(EffectKind.Damage, StatusKind.None) == TalentsPick.IconDamage, "TALENTS ICON: damage");
            Check(TalentsPick.IconFor(EffectKind.Heal, StatusKind.None) == TalentsPick.IconHeal, "TALENTS ICON: heal");
            Check(TalentsPick.IconFor(EffectKind.Shield, StatusKind.None) == TalentsPick.IconWard, "TALENTS ICON: ward");
            Check(TalentsPick.IconFor(EffectKind.EnergyGain, StatusKind.None) == TalentsPick.IconEnergy, "TALENTS ICON: energy");
            Check(TalentsPick.IconFor(EffectKind.GainResolve, StatusKind.None) == TalentsPick.IconStack, "TALENTS ICON: stacks");
            Check(TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.Mark) == TalentsPick.IconMark && TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.MarkAlt) == TalentsPick.IconMark,
                  "TALENTS ICON: a mark");
            Check(TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.Vulnerable) == TalentsPick.IconVulnerable, "TALENTS ICON: vulnerable");
            Check(TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.EffectResistDown) == TalentsPick.IconResistDown, "TALENTS ICON: a lowered resist");
            Check(TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.Ledger) == TalentsPick.IconStack, "TALENTS ICON: a ledger counts stacks");
            Check(TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.Guard) == TalentsPick.IconWard && TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.Regen) == TalentsPick.IconHeal,
                  "TALENTS ICON: a guard is a ward, a regen is a heal");
            Check(TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.AttackUp) == TalentsPick.IconBuff && TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.Burn) == TalentsPick.IconDebuff,
                  "TALENTS ICON: any other buff is an up arrow, any other debuff a down arrow");
            Check(TalentsPick.IconFor(EffectKind.ApplyStatus, StatusKind.None) == TalentsPick.IconDot, "TALENTS ICON: a status with no kind wears the dot, not a wrong picture");
            bool inRange = true;
            foreach (EffectKind kind in Enum.GetValues(typeof(EffectKind)))
            {
                int icon = TalentsPick.IconFor(kind, StatusKind.None);
                if (icon < 0 || icon >= TalentsPick.IconCount) inRange = false;
            }
            Check(inRange, "TALENTS ICON: every effect kind maps to a glyph the screen draws");

            // The screen source.
            string src = Read(root, "Assets/Scripts/UI/Screens/TalentsScreenA2.cs");
            string old = Read(root, "Assets/Scripts/UI/Screens/TalentsScreen.cs");
            string text = Read(root, "Assets/Scripts/UI/TalentText.cs");
            Check(old.Contains("if (TalentsA2Switch.Enabled) { BuildA2(); return; }"), "WIRING: Build takes the A2 half only while the switch is on, the old build stays below it");
            Check(old.Contains("sealed partial class TalentsScreen"), "WIRING: the screen is one partial class, the old half kept");
            Check(old.Contains("if (_a2) { OnShowA2(); return; }") && old.Contains("if (_a2) { UpdateA2(); return; }") && old.Contains("if (_a2) { LateUpdateA2(); return; }"),
                  "WIRING: show, update and late update route to the A2 half only while it is built");
            Check(src.Contains("SlimTopBar { get { return _a2; } }"), "WIRING: the rank card and Dust pill are hidden only while the A2 half is on");
            Check(src.Contains("\"Header\"") && src.Contains("\"Back\"") && src.Contains("Router.Back()"), "WIRING: Header/Back goes where it went (Router.Back)");
            Check(src.Contains("\"TALENTS\""), "WIRING: the title reads TALENTS");
            string[] names = { "\"Talent\" +", "\"Numeral\" +", "\"Portrait\"", "\"Run\"", "\"Ascend\"", "\"RunNone\"", "\"RunningChip\"", "\"Help\"", "\"Hero\" +", "\"Effect\"", "\"Cost\"" };
            string missing = "";
            for (int i = 0; i < names.Length; i++) if (!src.Contains(names[i])) missing += names[i] + " ";
            Check(missing.Length == 0, "WIRING: the screen's nodes are named" + (missing.Length > 0 ? " (missing " + missing.Trim() + ")" : ""));

            // Every pick goes through the call the old page used; the A2 half decides nothing.
            Check(src.Contains("App.Session.SelectTalent(_hero, selection)") && src.Contains("App.RequestSave()"), "WIRING: a pick is GameSession.SelectTalent and is saved at once, as before");
            Check(src.Contains("ascend.OnClick(OpenFusion)"), "WIRING: the locked control opens the fusion page through the old OpenFusion");
            Check(src.Contains("TalentMath.Changes(") && src.Contains("TalentText.Numbers(") && src.Contains("TalentAudit.For(") && src.Contains("TalentTrial.Create("),
                  "WIRING: the figures, the audit and the trial are read from TalentMath, TalentText, TalentAudit and TalentTrial");
            Check(src.Contains("TalentSlotUnlocked(") && src.Contains("HeroInstance.TierUnlockingTalent("), "WIRING: what is locked and what unlocks it are HeroInstance's");
            Check(text.Contains("TalentsPick.IconFor("), "WIRING: each figure's icon comes from TalentsPick.IconFor");
            string[] banned = { "Random", "DeterministicRng", ".Gold +=", ".Gold -=", ".RelicDust +=", ".Summon(", "GrantHeroDirect", ".Ascend(", "SelectedTalent = ", "PurchaseGrant", "GrantItem" };
            string hits = "";
            for (int i = 0; i < banned.Length; i++) if (src.Contains(banned[i])) hits += banned[i] + " ";
            Check(hits.Length == 0, "WIRING: the A2 half names no grant, no purchase, no purse, no ascension and no random call" + (hits.Length > 0 ? " (found " + hits.Trim() + ")" : ""));

            // One Primary: RUN THIS TALENT, whose role comes from TalentsPick.RoleOf. The Rift door is the other, and it shows only
            // for a hero with no talents, so the two never stand on one screen.
            Check(CountR57(src, "A2ButtonKind.Primary") == 2 && CountR57(src, "TalentsPick.RoleOf(") == 1,
                  "WIRING: Primary is named twice (RUN THIS TALENT, and OPEN THE RIFT which only the no-talents page draws), the role comes from TalentsPick.RoleOf");
            Check(CountR57(src, "A2Kit.Button(") == 4 && CountR57(src, "A2ButtonKind.Quiet") == 1 && CountR57(src, "A2ButtonKind.Secondary") == 1,
                  "WIRING: four buttons exist: RUN, ASCEND (Secondary), Run no talent (Quiet) and the Rift door");
            Check(src.Contains("TalentsPick.RunningLabel") && !src.Contains("RunningLabel, 38, A2ButtonKind"), "WIRING: RUNNING is a status chip, not a button");

            // Fonts: the kit's two, nothing else.
            Check(src.Contains("A2Kit.Display") && src.Contains("A2Kit.BodyBold") && !src.Contains("CreateDynamicFont") && !src.Contains("GetBuiltinResource") && !src.Contains("Font.CreateDynamic"),
                  "FONTS: the screen draws only the kit's Lilita One and Nunito");

            // Touch targets (48 is the floor) and text (22 is the floor), from the values in the code.
            Check(TalentsPick.NodeSize >= 48f, "SIZE: a talent node is " + TalentsPick.NodeSize + " (floor 48)");
            Check(TalentsPick.HeroDisc >= 48f, "SIZE: a hero disc is " + TalentsPick.HeroDisc + " (floor 48)");
            Check(TalentsPick.PrimaryHeight >= 48f, "SIZE: RUN and ASCEND are " + TalentsPick.PrimaryHeight + " high (floor 48)");
            Check(TalentsPick.QuietHeight >= 48f, "SIZE: Run no talent is " + TalentsPick.QuietHeight + " high (floor 48)");
            Check(TalentsPick.TouchMin >= 48f && src.Contains("HubStyle.TouchMin, HubStyle.TouchMin"), "SIZE: the back disc's hit box is HubStyle.TouchMin");
            Check(src.Contains("A2HelpSize = 56f") && src.Contains("A2ChipRunWidth = 360f"), "SIZE: the ? is 56 and the status chip 360 wide");
            Check(TalentsPick.MinTextSize >= 22 && TalentsPick.EffectTextMin >= 22 && TalentsPick.EffectTextSize >= TalentsPick.EffectTextMin,
                  "SIZE: the smallest text the screen may shrink to is " + TalentsPick.MinTextSize + " (floor 22), the figures keep " + TalentsPick.EffectTextMin);
            Check(src.Contains("UIBuilder.BestFit(label, TalentsPick.MinTextSize, size)"), "SIZE: every text shrinks no lower than TalentsPick.MinTextSize");
            Check(!src.Contains("UITheme.FontTiny") && !src.Contains("UITheme.FontSmall"), "SIZE: no 20 point tiny or small text is used on the screen");
            int smallest = R61SmallestSize(src);
            Check(smallest >= 22, "SIZE: the smallest label size written in the A2 Talents screen is " + smallest + " (floor 22)");

            string[] files =
            {
                "Assets/Scripts/Core/Session/TalentsA2Switch.cs", "Assets/Scripts/UI/Screens/TalentsScreenA2.cs",
                "Assets/Scripts/UI/Screens/TalentsScreen.cs", "Assets/Scripts/UI/TalentText.cs", "Tools/DevHarness/R62TalentsChecks.cs"
            };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R62 files");
        }
    }
}
