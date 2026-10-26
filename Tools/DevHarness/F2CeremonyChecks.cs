using System;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// F2 ASCENSION CEREMONY: F1's shared ceremony applied to the Fusion page's ASCEND tab, proved without Unity. The extra
    /// beats are plain numbers in Core (AscensionTiming) and are run here; the page's wiring, the order "decide, save, then
    /// play", where every shown figure is read from, and the rollback to the old one tap ascend are read out of the source,
    /// the way F1CeremonyChecks does it (the UI is not compiled into the harness). The look is proved by the capture
    /// filmstrip in the run's report; motion and feel are not proved by anything here.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckF2Ceremony(string contentDir)
        {
            Line("");
            Line("F2 ASCENSION CEREMONY - hold to ascend, copies dissolve into the hero, a tier star ignites, the figures turn (presentation only, own switch, rollback is the old one tap ascend)");

            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.Combine(System.IO.Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, one writable field, its own define.
            Check(AscensionCeremonySwitch.ShippedDefault && AscensionCeremonySwitch.Enabled, "SWITCH: AscensionCeremonySwitch is on by default");
            string sw = Read(root, "Assets/Scripts/Core/Session/AscensionCeremonySwitch.cs");
            Check(sw.Contains("#if EMBERFALL_ASCENSION_CEREMONY_OFF") && sw.Contains("ShippedDefault = false;") && sw.Contains("ShippedDefault = true;"),
                  "SWITCH: EMBERFALL_ASCENSION_CEREMONY_OFF builds the switch off");

            // The extra beats sit inside F1's clock.
            Check(AscensionTiming.StageIn > 0f && AscensionTiming.StageIn < CeremonyTiming.LiftEnd,
                  "CLOCK: the hero, its stars and the before figures are on stage before the copies have lifted");
            Check(AscensionTiming.IgniteAt >= CeremonyTiming.FlashAt && AscensionTiming.IgniteAt < AscensionTiming.PromoteAt
                  && AscensionTiming.PromoteAt < CeremonyTiming.AftermathAt,
                  "CLOCK: the new tier star ignites in the flash, the figures and the talent turn after it, both before the aftermath");
            Check(!AscensionTiming.Ignited(AscensionTiming.IgniteAt - 0.01f) && AscensionTiming.Ignited(AscensionTiming.IgniteAt)
                  && !AscensionTiming.Promoted(AscensionTiming.PromoteAt - 0.01f) && AscensionTiming.Promoted(AscensionTiming.PromoteAt),
                  "CLOCK: Ignited and Promoted turn at their edges");
            Check(AscensionTiming.FlashAlpha > 0.3f && AscensionTiming.FlashAlpha < 0.95f, "FLASH: softer than a fusion's, so the hero on stage stays visible");
            Check(AscensionTiming.Tag == "ASCENDED" && AscensionTiming.TagNote(2) == "TIER 2 REACHED", "TAG: ASCENDED, TIER n REACHED");

            string fusion = Read(root, "Assets/Scripts/UI/Screens/FusionScreen.cs");
            string player = Read(root, "Assets/Scripts/UI/Ceremony/CeremonyPlayer.cs");

            // The page: one ring, live on the ascend tab only through this switch.
            Check(fusion.Contains("if (FusionCeremonySwitch.Enabled || AscensionCeremonySwitch.Enabled)")
                  && fusion.Contains("private bool AscendHolds { get { return _hold != null && AscensionCeremonySwitch.Enabled; } }")
                  && fusion.Contains("if (_hold != null) _hold.SetActive(_convertTab ? ConvertHolds : AscendHolds);"),
                  "PAGE: the ascend tab holds only with the switch on, whatever the fusion switch says");
            Check(fusion.Contains("_statusNote.text = preview.Possible ? (AscendHolds ? AscendHoldHint : \"\") : preview.Blocker;"),
                  "PAGE: the hold hint shows only with the switch on; with it off the status line is as it was");
            Check(fusion.Contains("return _convertTab ? ConvertHolds && CanCommitConvert() : AscendHolds && CanCommitAscend();")
                  && fusion.Contains("if (_convertTab) DoConvertCeremony();") && fusion.Contains("else DoAscendCeremony();"),
                  "PAGE: a completed hold runs the ceremony of the tab showing");

            string cer = Between(fusion, "private void DoAscendCeremony()", "private List<CeremonyInput> AscendInputs(");
            int previewAt = cer.IndexOf("App.Session.PreviewAscension(hero);", StringComparison.Ordinal);
            int ascendAt = cer.IndexOf("App.Session.Ascend(hero);", StringComparison.Ordinal);
            int refusedAt = cer.IndexOf("if (!result.Success)", StringComparison.Ordinal);
            int saveAt = cer.IndexOf("App.SaveNow();", StringComparison.Ordinal);
            int playAt = cer.IndexOf("PlayAscendCeremony(hero, preview, result, powerBefore, inputs);", StringComparison.Ordinal);
            Check(previewAt > 0 && ascendAt > previewAt && saveAt > ascendAt && playAt > saveAt,
                  "DECIDE FIRST: the before figures are read, GameSession.Ascend takes the step, the save is written at once, and only then the ceremony plays");
            Check(refusedAt > ascendAt && refusedAt < saveAt, "DECIDE FIRST: a refused ascension plays nothing");
            Check(cer.Contains("if (!CanCommitAscend()) return;"), "DECIDE FIRST: no second ascension while a ceremony is playing");

            string play = Between(fusion, "private void PlayAscendCeremony(", "public override void OnHide()");
            Check(play.Contains("ascension.TierStars = StatMath.MaxAscensionTier(App.Session.Balance);")
                  && play.Contains("ascension.TierLevelAfter = App.Session.TierLevelOf(hero);")
                  && play.Contains("ascension.TierCapAfter = preview.TierCapAfter;")
                  && play.Contains("ascension.PowerAfter = hero.Power;")
                  && play.Contains("int slot = SlotOpenedByTier(result.ToTier);"),
                  "FIGURES: every after figure is read off the session, the preview or the hero, never worked out by the ceremony");
            Check(!play.Contains("Ascend(") && !play.Contains("SaveNow") && !play.Contains("RequestSave"),
                  "FIGURES: playing the ceremony takes no step and writes no save");
            Check(play.Contains("_ceremony.Play(inputs, reveal, _ceremonyAudio, Rebuild);"),
                  "AFTERMATH: CONTINUE rebuilds the ascend tab in place, so the next ascension is a hold away");

            // Rollback: the old tap, unchanged apart from whitespace.
            string legacyWant =
                "private void DoAscend()\n{\nif (_subject == null) return;\nHeroDef def = _subject.Def;\n"
              + "AscensionResult result = App.Session.Ascend(_subject);\nif (!result.Success)\n{\nApp.Notify(result.Message);\nRebuild();\nreturn;\n}\n"
              + "App.Audio.Reward();\nApp.Notify(def.Name + \" ascended to tier \" + result.ToTier\n+ \", and stands at tier level 1 on a longer ladder.\");\n"
              + "App.RefreshHud();\nApp.RequestSave();\nRebuild();\n}";
            string legacy = Between(fusion, "private void DoAscend()", "private void DoConvert()");
            Check(Norm(legacy) == Norm(legacyWant), "ROLLBACK: DoAscend is the old tap unchanged: Ascend, Reward, toast, queued save, rebuild, no ceremony");
            string act = Between(fusion, "private void Act()", "private void DoAscend()");
            Check(act.Contains("if (AscendHolds)") && act.Contains("App.Notify(AscendHoldHint);") && act.Contains("DoAscend();"),
                  "ROLLBACK: with the switch off a tap on ASCEND runs DoAscend; with it, the click that ends a hold is swallowed");

            // The player draws the promotion and decides none of it.
            Check(player.Contains("public CeremonyAscension Ascension;") && player.Contains("private void PoseAscension(float t)")
                  && player.Contains("AscensionTiming.Ignited(") && player.Contains("AscensionTiming.Promoted("),
                  "PLAYER: an ascension is a mode of the one CeremonyPlayer, posed on AscensionTiming's beats");
            Check(!player.Contains("Ascend(") && !player.Contains("StatMath") && !player.Contains("Balance"),
                  "PLAYER: the player takes no step and reads no cap or curve");

            string capture = Read(root, "Assets/Editor/PlayModeScreenshot.cs");
            Check(capture.Contains("return name == \"AscendCeremonyLegacy\" ? 2 : 1;")
                  && capture.Contains("AscensionCeremonySwitch.Enabled = AscensionCeremonySwitch.ShippedDefault;"),
                  "CAPTURE: the legacy twin forces the switch off for its shot only, and Stop puts the shipped default back");

            string[] files = { "Assets/Scripts/Core/Session/AscensionCeremonySwitch.cs", "Assets/Scripts/UI/Ceremony/CeremonyPlayer.cs",
                               "Assets/Scripts/UI/Screens/FusionScreen.cs", "Tools/DevHarness/F2CeremonyChecks.cs" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the F2 files");
        }
    }
}
