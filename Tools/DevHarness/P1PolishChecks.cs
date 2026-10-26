using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// P1 POLISH: the Hub's small text at 22, the Events Track spacing and progress figure, and the Marksman chip contrast,
    /// proved without Unity. The numbers are plain functions in Core (P1Contrast, P1Layout) and are run here; the screens'
    /// wiring and their rollback to the old values are read out of the source, the way R70RoleIconsChecks does it (the UI is
    /// not compiled into the harness). The look itself is proved by the BEFORE and AFTER captures in the run's report.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckP1Polish(string contentDir)
        {
            Line("");
            Line("P1 POLISH - Hub text at 22, Events Track gap and progress figure, Marksman chip contrast (presentation only, one switch, rollback is the old layout)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, one writable field.
            Check(P1PolishSwitch.ShippedDefault && P1PolishSwitch.Enabled, "SWITCH: P1PolishSwitch is on by default");

            // The Marksman chip: the numbers.
            double oldRatio = P1Contrast.OldRatio();
            double newRatio = P1Contrast.NewRatio();
            Line("  [info] Marksman mark on its chip: " + oldRatio.ToString("0.00") + " to 1 before, " + newRatio.ToString("0.00") + " to 1 after (target " + P1Contrast.MinRatio.ToString("0.0") + ")");
            Check(oldRatio < P1Contrast.MinRatio, "CHIP: the old chip (dark ink fill, mid-brown mark) is below 4.5 to 1, which is what the brief reported");
            Check(newRatio >= P1Contrast.MinRatio, "CHIP: the new chip (cream fill, mark darkened by MarkTint) is at least 4.5 to 1");
            Check(P1Contrast.MarkTint > 0f && P1Contrast.MarkTint < 1f, "CHIP: the mark is only ever darkened (a tint cannot lighten a painted piece)");

            // The Events pane: the gap arithmetic.
            const float row = 60f, gap = 6f;
            float one1080 = P1Layout.ExtraGap(266f, 1, row, gap);
            Check(one1080 > 0f && Math.Abs(one1080 * 3f - (266f - row)) < 0.01f, "GAP: one open quest in a 266 px list area leaves the whole remainder to be spread as three equal gaps");
            float eight = P1Layout.ExtraGap(386f, 8, row, gap);
            int shown = P1Layout.RowsShown(386f, 8, row, gap);
            Check(shown == 5 && Math.Abs(shown * (row + gap) - gap + eight * 3f - 386f) < 0.01f, "GAP: eight open quests show whole rows only (5 of them in 386 px) and the viewport plus three gaps is the list area");
            Check(eight < (row + gap) / 3f + 0.01f, "GAP: with the list scrolling, the extra gap is less than a third of a row, so rows never show cut");
            Check(P1Layout.ExtraGap(258f, 4, row, gap) < 0.01f, "GAP: four open quests that exactly fill a 258 px list area add no gap");
            Check(P1Layout.ExtraGap(300f, 0, row, gap) == 0f && P1Layout.ExtraGap(0f, 3, row, gap) == 0f, "GAP: no open quests, or no room, adds no gap");
            Check(P1Layout.RowsShown(10f, 3, row, gap) == 1, "GAP: a list area shorter than a row still shows one row");

            // The screens, read out of the source.
            string hub = Read(root, "Assets/Scripts/UI/HubStyle.cs");
            string main = Read(root, "Assets/Scripts/UI/Screens/MainMenuScreen.cs");
            string widgets = Read(root, "Assets/Scripts/UI/Hud/HudWidgets.cs");
            string events = Read(root, "Assets/Scripts/UI/Screens/LiveEventsScreenA2.cs");
            string fit = Read(root, "Assets/Scripts/UI/Screens/EventsGapFit.cs");
            string formation = Read(root, "Assets/Scripts/UI/Screens/FormationScreenA2.cs");
            string heroes = Read(root, "Assets/Scripts/UI/Screens/HeroesScreenA2.cs");
            string store = Read(root, "Assets/Scripts/UI/Screens/StoreScreenA2.cs");

            Check(hub.Contains("public const int SmallText = 22;"), "HUB: the small text floor is 22");
            Check(hub.Contains("if (!Emberfall.Core.Session.P1PolishSwitch.Enabled || label == null) return;") && hub.Contains("label.resizeTextForBestFit = false;") && hub.Contains("label.fontSize = size;"),
                  "HUB: PinSize sets the size exactly, with no best fit, and does nothing with the switch off");
            Check(widgets.Contains("HubStyle.PinSize(element.Caption, HubStyle.SmallText);") && widgets.Contains("HubStyle.NavCaptionBoxHeight"), "HUB: the ten nav captions are pinned at 22 in a taller box");
            Check(hub.Contains("P1PolishSwitch.Enabled ? NavCaptionHeightP1 : NavCaptionHeight") && hub.Contains("public const float NavCaptionHeight = 24f;"), "HUB: with the switch off the nav caption box is the old 24");
            Check(main.Contains("HubStyle.PinSize(handle.Label, HubStyle.SmallText);"), "HUB: the thirteen node labels are pinned at 22");
            Check(main.Contains("PlaceRailCaption(eventsCaption);") && main.Contains("PlaceRailCaption(caption);") && main.Contains("HubStyle.PinSize(caption, HubStyle.SmallText);"), "HUB: both rail captions go through PlaceRailCaption and are pinned at 22");
            Check(main.Contains("UIBuilder.Box(caption.rectTransform, 0f, -2f, HubStyle.TouchMin, 22f, new Vector2(0.5f, 0f));"), "ROLLBACK: with the switch off a rail caption is the old 22 high box at the foot of the disc");
            Check(main.Contains("Gated(\"hub.card.Campaign\", OpenCampaign)") && CountP1(main, "SocialSwitch.HidesDoors(App.CloudExpected)") >= 2, "HUB: the Continue Campaign card and the R63 rail without a hole are untouched");

            Check(events.Contains("if (P1PolishSwitch.Enabled)") && events.Contains("AddComponent<EventsGapFit>()"), "EVENTS: the gap fit is attached only with the switch on");
            Check(events.Contains("P1PolishSwitch.Enabled ? A2QuestProgressWidthP1 : 150f") && events.Contains("A2QuestProgressRight + A2QuestProgressWidthP1 + 8f : 420f"), "EVENTS: the progress box is wider and never wraps with the switch on, the old 150 and 420 with it off");
            Check(events.Contains("progress.horizontalOverflow = HorizontalWrapMode.Overflow;"), "EVENTS: the progress figure is one line");
            Check(fit.Contains("P1Layout.ExtraGap(") && !fit.Contains("Destroy"), "EVENTS: the fit only moves four nodes of the pane and adds nothing");
            Check(events.Contains("A2OfferHeight = 276f;") && events.Contains("private const float A2QuestRow = 60f;"), "EVENTS: the offer block and the quest row keep their sizes");

            Check(formation.Contains("internal static void DressRoleChip(") && formation.Contains("if (!P1PolishSwitch.Enabled || role != HeroRole.Marksman) return;"), "CHIP: only Marksman, only with the switch on, is redrawn");
            Check(formation.Contains("chipFill.color = A2Kit.Cream;") && formation.Contains("P1Contrast.MarkTint"), "CHIP: the chip fill is cream and the mark is darkened by the harness tested tint");
            Check(CountP1(formation, "DressRoleChip(roleFill, glyph, def.Role);") == 1 && CountP1(heroes, "FormationScreen.DressRoleChip(roleFill, glyph, def.Role);") == 1, "CHIP: the Formation tile and the Heroes tile dress their chip");

            Check(!store.Contains("P1PolishSwitch"), "STORE: the SKINS tab is untouched (it has no selected skin state, so there is nothing to make the one Primary)");

            string[] files = { "Assets/Scripts/Core/Session/P1PolishSwitch.cs", "Assets/Scripts/UI/Screens/EventsGapFit.cs", "Tools/DevHarness/P1PolishChecks.cs" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the P1 files");
        }

        private static int CountP1(string text, string needle)
        {
            int n = 0;
            int at = 0;
            while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0) { n++; at += needle.Length; }
            return n;
        }
    }
}
