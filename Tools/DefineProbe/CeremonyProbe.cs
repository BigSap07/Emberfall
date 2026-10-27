using System.Collections.Generic;
using Emberfall.Core.Session;

// The ceremony flags (R85): EMBERFALL_FUSION_CEREMONY_OFF and EMBERFALL_ASCENSION_CEREMONY_OFF turn the F1 and F2
// ceremonies off in a define-built player; build-check asserts both switches in both cases.
internal static partial class Probe
{
    static partial void Extra2(List<string> lines)
    {
        lines.Add("FusionCeremonySwitch.Enabled=" + FusionCeremonySwitch.Enabled);
        lines.Add("FusionCeremonySwitch.ShippedDefault=" + FusionCeremonySwitch.ShippedDefault);
        lines.Add("AscensionCeremonySwitch.Enabled=" + AscensionCeremonySwitch.Enabled);
        lines.Add("AscensionCeremonySwitch.ShippedDefault=" + AscensionCeremonySwitch.ShippedDefault);
    }
}
