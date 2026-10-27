using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// R82 HUB TEXT: the text P1 and the ceremonies left under the A2 floor of 22, and the clips they left open, proved without
    /// Unity. The screens are not compiled into the harness, so their wiring and their rollback to the old values are read out
    /// of the source, the way P1PolishChecks does it. The look itself is proved by the BEFORE and AFTER captures and the
    /// A2AuditCheck table in the run's report.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckR82Text(string contentDir)
        {
            Line("");
            Line("R82 HUB TEXT - Hub and top bar text at 22, Store skin mark, Fusion hint clear of CLEAR, quest line, pack name (presentation only, one switch, rollback is the old layout)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, one writable field, and the define that builds it off.
            string sw = Read(root, "Assets/Scripts/Core/Session/R82TextSwitch.cs");
            Check(R82TextSwitch.ShippedDefault && R82TextSwitch.Enabled, "SWITCH: R82TextSwitch is on by default");
            Check(sw.Contains("#if EMBERFALL_R82_TEXT_OFF") && sw.Contains("public static bool Enabled = ShippedDefault;"), "SWITCH: EMBERFALL_R82_TEXT_OFF builds it off, and Enabled is the one writable field");
            bool was = R82TextSwitch.Enabled;
            R82TextSwitch.Enabled = false;
            bool off = !R82TextSwitch.Enabled;
            R82TextSwitch.Enabled = was;
            Check(off && R82TextSwitch.Enabled == was, "SWITCH: the harness can force it off and put it back");

            string hub = Read(root, "Assets/Scripts/UI/HubStyle.cs");
            string main = Read(root, "Assets/Scripts/UI/Screens/MainMenuScreen.cs");
            string widgets = Read(root, "Assets/Scripts/UI/Hud/HudWidgets.cs");
            string bar = Read(root, "Assets/Scripts/UI/HudTopBar.cs");
            string store = Read(root, "Assets/Scripts/UI/Screens/StoreScreenA2.cs");
            string fusion = Read(root, "Assets/Scripts/UI/Screens/FusionScreen.cs");
            string events = Read(root, "Assets/Scripts/UI/Screens/LiveEventsScreenA2.cs");
            string audit = Read(root, "Assets/Editor/A2AuditCheck.cs");

            // The helpers: both do nothing with the switch off, so every call site below keeps its old label.
            Check(CountR82(hub, "if (!Emberfall.Core.Session.R82TextSwitch.Enabled || label == null) return;") == 2, "HUB: PinSizeR82 and FitR82 both return at once with the switch off");
            Check(hub.Contains("public const float LineBoxR82 = 32f;") && hub.Contains("public const int SmallText = 22;"), "HUB: the floor is 22 and a line of it gets a 32 high box");

            // Group 1: the Hub and the top bar.
            Check(main.Contains("HubStyle.PinSizeR82(_chapterCount, HubStyle.SmallText);") && main.Contains("HubStyle.PinSizeR82(_continueSub, HubStyle.SmallText);")
                  && main.Contains("HubStyle.PinSizeR82(_continueButton.Label, HubStyle.FontButton);") && main.Contains("HubStyle.PinSizeR82(stamp, HubStyle.SmallText);"),
                  "HUB: the Continue card's count, next stage line and button label, and the build stamp, are pinned at the floor");
            Check(main.Contains("R82TextSwitch.Enabled ? CardSubHeightR82 : 26f") && main.Contains("private const float CardSubHeightR82 = 30f;"), "ROLLBACK: the next stage line's box is the old 26 with the switch off");
            Check(widgets.Contains("HubStyle.FitR82(element.BadgeText, UITheme.FontTiny - 6, HubStyle.SmallText);") && widgets.Contains("HubStyle.PinSizeR82(element.Caption, HubStyle.SmallText);"),
                  "HUB: the rail badge count reads at 22 (smaller only for a long count) and the chest bubble at 22");
            Check(bar.Contains("private const float PlateWidth = 470f;") && bar.Contains("private const float PillWidth = 224f;")
                  && bar.Contains("R82TextSwitch.Enabled ? PlateWidthR82 : PlateWidth") && bar.Contains("R82TextSwitch.Enabled ? PillWidthR82 : PillWidth"),
                  "ROLLBACK: the top bar's plate and pills are the old 470 and 224 with the switch off");
            Check(bar.Contains("private const float PlateWidthR82 = 560f;") && bar.Contains("private const float PillWidthR82 = 248f;") && bar.Contains("private const float PillCaptionWidthR82 = 104f;"),
                  "BAR: the plate is 560 wide, a pill 248, a pill caption 104 with the switch on");
            Check(CountR82(bar, "PlateW, PlateHeight") == 2 && CountR82(bar, "PillW, PillHeight") == 2 && bar.Contains("float step = PillW + UITheme.Space12;"),
                  "BAR: the plate, the pills and the pill step all read the switched widths");
            Check(CountR82(bar, "if (R82TextSwitch.Enabled)") == 2 && bar.Contains("FitPlateLineR82(_plate.Name);") && bar.Contains("FitPlateLineR82(_plate.Xp);")
                  && bar.Contains("HubStyle.PinSizeR82(pill.Value, UITheme.FontSmall);"), "BAR: the name, XP, rank, captions and figures are resized only with the switch on");

            // Group 2: the owned skin.
            Check(store.Contains("if (R82TextSwitch.Enabled && r.name == \"Owned\") { OwnedMarkR82(r); continue; }") && store.Contains("r.sizeDelta = new Vector2(r.sizeDelta.x, 64f);"),
                  "ROLLBACK: with the switch off the owned chip is the old 64 high wrapped chip");
            Check(store.Contains("chip.gameObject.SetActive(false);") && !store.Contains("Destroy(chip"), "SKINS: the old chip is hidden, not removed");
            Check(store.Contains("private const string OwnedWordR82 = \"YOURS\";") && store.Contains("private const string OwnedHintR82 = \"Wear it on the hero screen.\";"),
                  "SKINS: the mark says YOURS over one hint line, the chip's own words");

            // Group 3: the Fusion hint.
            Check(fusion.Contains("UIBuilder.Box(_statusNote.rectTransform, 0f, -8f, 1600f, 26f, new Vector2(0.5f, 1f));") && fusion.Contains("if (R82TextSwitch.Enabled) PlaceStatusR82();")
                  && fusion.Contains("if (R82TextSwitch.Enabled) FitStatusR82();"), "ROLLBACK: the Fusion hint keeps the old 1600 wide box unless the switch is on");
            Check(fusion.Contains("private const int StatusSizeR82 = 22;") && fusion.Contains("_statusNote.resizeTextForBestFit = false;"), "FUSION: the hint reads at 22, never shrunk");
            Check(fusion.Contains("StatusRightConvertR82 = UITheme.ScreenPadding + 580f + 260f + StatusGapR82;") && fusion.Contains("StatusRightAscendR82 = UITheme.ScreenPadding + 560f + StatusGapR82;")
                  && fusion.Contains("_convertTab ? StatusRightConvertR82 : StatusRightAscendR82"), "FUSION: the hint stops before CLEAR on the convert tab and before the act button on the ascend tab");

            // Group 4: the quest line.
            Check(events.Contains("if (R82TextSwitch.Enabled) line.lineSpacing = QuestLineSpacingR82;") && events.Contains("private const float QuestLineSpacingR82 = 0.85f;")
                  && events.Contains("private const float A2QuestRow = 60f;"), "EVENTS: the quest line's spacing changes only with the switch on, and the row stays 60");

            // Group 5: the pack name and the audit.
            Check(store.Contains("StripTop(name.rectTransform, textLeft, textRight, 6f, 38f);") && store.Contains("StripTop(limit.rectTransform, textLeft, textRight, 44f, 28f);")
                  && store.Contains("private const float PackNameSpacingR82 = 0.85f;"), "ROLLBACK: with the switch off a pack row keeps the old 38 high name box and 28 high limit box");
            Check(store.Contains("limit.gameObject.SetActive(false);") && store.Contains("StripTop(name.rectTransform, textLeft, textRight, 6f, StorePick.RowHeight - 10f);")
                  && store.Contains("name.alignment = TextAnchor.UpperLeft;"), "STORE: with the switch on the blank limit line is hidden and the name wraps in the row height, top aligned");
            Check(audit.Contains("public const int TextFloor = 22;") && audit.Contains("public const int TouchFloor = 48;") && audit.Contains("if (DrawsOver(t.transform, b)) continue;"),
                  "AUDIT: A2AuditCheck reads the 22 and 48 floors, and an overlap counts only when the button draws over the text");
            Check(audit.StartsWith("#if UNITY_EDITOR"), "AUDIT: the audit is editor only");

            string[] files = { "Assets/Scripts/Core/Session/R82TextSwitch.cs", "Assets/Editor/A2AuditCheck.cs", "Tools/a2-audit-table.ps1", "Tools/DevHarness/R82TextChecks.cs" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the R82 files");
        }

        private static int CountR82(string text, string needle)
        {
            int n = 0;
            int at = 0;
            while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0) { n++; at += needle.Length; }
            return n;
        }
    }
}
