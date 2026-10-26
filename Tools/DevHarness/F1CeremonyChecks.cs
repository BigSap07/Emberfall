using System;
using System.IO;
using Emberfall.Core.Session;

namespace Emberfall.DevHarness
{
    /// <summary>
    /// F1 FUSION CEREMONY: the shared ceremony (hold to commit, then charge, reveal and aftermath) and its first use on the
    /// Fusion page's CONVERT, proved without Unity. The clock is plain numbers in Core (CeremonyTiming) and is run here; the
    /// page's wiring, the order "decide, save, then play", and the rollback to the old one tap convert are read out of the
    /// source, the way P1PolishChecks does it (the UI is not compiled into the harness). The look is proved by the capture
    /// filmstrip in the run's report; motion and feel are not proved by anything here.
    /// </summary>
    internal static partial class Program
    {
        private static void CheckF1Ceremony(string contentDir)
        {
            Line("");
            Line("F1 FUSION CEREMONY - hold to commit, charge, reveal, aftermath (presentation only, one switch, rollback is the old one tap convert)");

            string root = Path.GetFullPath(Path.Combine(Path.Combine(Path.Combine(contentDir, ".."), ".."), ".."));

            // The switch: on by default, one writable field.
            Check(FusionCeremonySwitch.ShippedDefault && FusionCeremonySwitch.Enabled, "SWITCH: FusionCeremonySwitch is on by default");

            // The clock.
            Check(Math.Abs(CeremonyTiming.CommitHold - 0.6f) < 0.001f, "CLOCK: the hold is 0.6 s");
            Check(Math.Abs(CeremonyTiming.TotalWithHold - 3.5f) < 0.001f, "CLOCK: hold plus the played part to the aftermath is 3.5 s");
            Check(CeremonyTiming.LiftEnd < CeremonyTiming.GatherEnd && CeremonyTiming.GatherEnd <= CeremonyTiming.HushStart
                  && CeremonyTiming.HushStart < CeremonyTiming.FlashAt && CeremonyTiming.FlashAt < CeremonyTiming.FlashPeak
                  && CeremonyTiming.FlashPeak < CeremonyTiming.FlashEnd && CeremonyTiming.FlashEnd <= CeremonyTiming.NameAt
                  && CeremonyTiming.NameAt < CeremonyTiming.AspectAt && CeremonyTiming.AspectAt < CeremonyTiming.StarsAt
                  && CeremonyTiming.StarsAt + 4 * CeremonyTiming.StarGap < CeremonyTiming.AftermathAt,
                  "CLOCK: lift, gather, hush, flash, name, aspect, five stars and aftermath come in that order");
            Check(CeremonyTiming.FlashAt - CeremonyTiming.HushStart >= 0.25f, "CLOCK: the near silent beat before the flash is at least a quarter second");
            Check(CeremonyTiming.PhaseAt(-0.1f) == CeremonyPhase.Commit && CeremonyTiming.PhaseAt(0f) == CeremonyPhase.Charge
                  && CeremonyTiming.PhaseAt(CeremonyTiming.FlashAt) == CeremonyPhase.Reveal
                  && CeremonyTiming.PhaseAt(CeremonyTiming.AftermathAt) == CeremonyPhase.Aftermath,
                  "CLOCK: PhaseAt names commit, charge, reveal and aftermath at their edges");

            // The hold and the skip.
            Check(CeremonyTiming.HoldFill(0f) == 0f && Math.Abs(CeremonyTiming.HoldFill(0.3f) - 0.5f) < 0.001f && CeremonyTiming.HoldFill(5f) == 1f,
                  "HOLD: the ring fills from 0 to 1 over the hold");
            Check(!CeremonyTiming.HoldCommits(0.59f) && CeremonyTiming.HoldCommits(0.6f), "HOLD: only a full hold commits; letting go earlier does not");
            Check(!CeremonyTiming.CanSkip(0f) && !CeremonyTiming.CanSkip(0.79f) && CeremonyTiming.CanSkip(0.8f) && CeremonyTiming.CanSkip(2.5f),
                  "SKIP: a tap skips only after 0.8 s, so the finger lifting off the hold is never a skip");
            Check(!CeremonyTiming.CanSkip(CeremonyTiming.AftermathAt), "SKIP: at the aftermath there is nothing left to skip");
            Check(CeremonyTiming.StarsShown(CeremonyTiming.StarsAt - 0.01f, 5) == 0 && CeremonyTiming.StarsShown(CeremonyTiming.StarsAt, 5) == 1
                  && CeremonyTiming.StarsShown(CeremonyTiming.AftermathAt, 5) == 5 && CeremonyTiming.StarsShown(9f, 3) == 3,
                  "STARS: the stars stamp in one by one and stop at the result's count");
            Check(CeremonyTiming.Tag(true) == "NEW" && CeremonyTiming.Tag(false) == "DUPLICATE", "TAG: NEW or DUPLICATE");

            // The page, read out of the source.
            string fusion = Read(root, "Assets/Scripts/UI/Screens/FusionScreen.cs");
            string player = Read(root, "Assets/Scripts/UI/Ceremony/CeremonyPlayer.cs");
            string hold = Read(root, "Assets/Scripts/UI/Ceremony/HoldToCommit.cs");
            string sw = Read(root, "Assets/Scripts/Core/Session/FusionCeremonySwitch.cs");

            Check(sw.Contains("#if EMBERFALL_FUSION_CEREMONY_OFF") && sw.Contains("ShippedDefault = false;") && sw.Contains("ShippedDefault = true;"),
                  "SWITCH: EMBERFALL_FUSION_CEREMONY_OFF builds the switch off");
            // F2 shares the one ring, so it is attached when either switch is on and is live on the convert tab only
            // through ConvertHolds, which is false with this switch off whatever the ascension switch says.
            Check(fusion.Contains("if (FusionCeremonySwitch.Enabled || AscensionCeremonySwitch.Enabled)") && fusion.Contains("_hold = HoldToCommit.Attach(_actButton,")
                  && fusion.Contains("private bool ConvertHolds { get { return _hold != null && FusionCeremonySwitch.Enabled; } }"),
                  "PAGE: the convert tab holds only with the switch on");

            string cer = Between(fusion, "private void DoConvertCeremony()", "private List<CeremonyInput> CeremonyInputs()");
            int convertAt = cer.IndexOf("App.Session.Convert(_target, _bodies, seed, TimeUtil.NowUnix());", StringComparison.Ordinal);
            int saveAt = cer.IndexOf("App.SaveNow();", StringComparison.Ordinal);
            int playAt = cer.IndexOf("PlayCeremony(result, inputs);", StringComparison.Ordinal);
            Check(convertAt > 0 && saveAt > convertAt && playAt > saveAt,
                  "DECIDE FIRST: the ceremony path runs GameSession.Convert, then writes the save at once, and only then plays");
            Check(cer.Contains("if (!result.Success)") && cer.IndexOf("if (!result.Success)", StringComparison.Ordinal) < saveAt,
                  "DECIDE FIRST: a refused conversion plays nothing");

            string seed = "int seed = App.Session.Profile.TotalSummons * 7919\n"
                        + "                     + App.Session.Profile.Heroes.Count * 104729\n"
                        + "                     + _bodies.Count * 31\n"
                        + "                     + Mathf.RoundToInt(Time.unscaledTime * 1000f);";
            string legacy = Between(fusion, "private void DoConvert()", "// ------------------------------------------------------------------ F1: the conversion ceremony");
            Check(Norm(cer).Contains(Norm(seed)) && Norm(legacy).Contains(Norm(seed)), "SAME ROLL: both paths build the seed the same way and call the same Convert");

            Check(Norm(legacy).Contains(Norm("App.Audio.Reward();")) && legacy.Contains("App.RequestSave();") && legacy.Contains("App.Notify(result.Hero.Name + (result.IsNew")
                  && legacy.Contains("App.Session.PreviewAscension(result.Instance).Possible") && !legacy.Contains("Ceremony"),
                  "ROLLBACK: DoConvert is the old tap: toast, Reward, queued save and the jump to ascend on a ready duplicate, no ceremony");
            string act = Between(fusion, "private void Act()", "private void DoAscend()");
            Check(act.Contains("if (ConvertHolds)") && act.Contains("_hold.ConsumeCommitted()") && act.Contains("DoConvert();") && act.Contains("DoAscend();"),
                  "ROLLBACK: with the switch off a tap on CONVERT runs DoConvert; with it, the click that ends a hold is swallowed");
            Check(fusion.Contains("if (_hold != null) _hold.SetActive(_convertTab ? ConvertHolds : AscendHolds);")
                  && fusion.Contains("_statusNote.text = blocker != null ? blocker : ConvertHolds ? HoldHint : \"\";"),
                  "PAGE: on the convert tab the ring and its hint follow this switch alone");
            Check(fusion.Contains("public override void OnHide()") && fusion.Contains("_ceremony.Abort();"), "PAGE: leaving the page mid-ceremony hides it (the result is already saved)");
            Check(fusion.Contains("_ceremony.Play(inputs, reveal, _ceremonyAudio, Rebuild);"), "AFTERMATH: CONTINUE rebuilds the convert tab in place, so a second conversion is two taps away");

            // The player never decides.
            string[] forbidden = { "Convert(", "GrantHero", "Session.", "Random", "DeterministicRng", "Profile.", "Price", "SaveService" };
            bool decides = false;
            for (int i = 0; i < forbidden.Length; i++)
                if (player.Contains(forbidden[i]) || hold.Contains(forbidden[i])) { decides = true; Line("  [info] ceremony file mentions " + forbidden[i]); }
            Check(!decides, "PLAYER: CeremonyPlayer and HoldToCommit name no session call, roll, currency, price or save");
            Check(player.Contains("public void FreezeAt(float time)") && player.Contains("if (_audio == null || _frozen) return;"),
                  "PLAYER: a frozen time is an exact frame and plays no sound");
            Check(player.Contains("if (!_running || !CeremonyTiming.CanSkip(_time)) return;"), "PLAYER: the skip obeys CeremonyTiming.CanSkip");
            Check(player.Contains("_afterGroup.blocksRaycasts = live;") && player.Contains("bool live = t >= CeremonyTiming.AftermathAt;"),
                  "PLAYER: the one Primary can be pressed only at the aftermath");
            Check(player.Contains("SummonBeat.Flash") && player.Contains("HushStart") && player.Contains("Duck(\"ceremony\""),
                  "AUDIO: the music ducks and the charge loop stops at the hush, through the existing summon beats");

            string capture = Read(root, "Assets/Editor/PlayModeScreenshot.cs");
            Check(capture.Contains("return name == \"CeremonyLegacy\" ? 2 : 1;") && capture.Contains("FusionCeremonySwitch.Enabled = FusionCeremonySwitch.ShippedDefault;"),
                  "CAPTURE: the legacy twin forces the switch off for its shot only, and Stop puts the shipped default back");

            string[] files = { "Assets/Scripts/Core/Session/FusionCeremonySwitch.cs", "Assets/Scripts/UI/Ceremony/CeremonyPlayer.cs",
                               "Assets/Scripts/UI/Ceremony/HoldToCommit.cs", "Assets/Scripts/UI/Screens/FusionScreen.cs",
                               "Tools/DevHarness/F1CeremonyChecks.cs" };
            bool dashes = false;
            for (int i = 0; i < files.Length; i++)
            {
                string t = Read(root, files[i]);
                if (t.IndexOf((char)0x2014) >= 0 || t.IndexOf((char)0x2013) >= 0) dashes = true;
            }
            Check(!dashes, "no em or en dashes in the F1 files");
        }

        private static string Between(string text, string from, string to)
        {
            int a = text.IndexOf(from, StringComparison.Ordinal);
            if (a < 0) return "";
            int b = text.IndexOf(to, a + from.Length, StringComparison.Ordinal);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }

        private static string Norm(string text)
        {
            return text.Replace("\r", "").Replace(" ", "").Replace("\n", "");
        }
    }
}
