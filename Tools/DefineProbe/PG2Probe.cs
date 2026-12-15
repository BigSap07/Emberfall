using System.Collections.Generic;
using Emberfall.Core.Session;

// PG2's flags: EMBERFALL_SWEEP_STONES and EMBERFALL_SUMMON_COST_CURVE build the two switches on, and their _OFF
// defines win over them. build-check asserts both switches in both cases.
internal static partial class Probe
{
    static partial void Extra3(List<string> lines)
    {
        lines.Add("SweepStonesSwitch.ShippedDefault=" + SweepStonesSwitch.ShippedDefault);
        lines.Add("SummonCostCurveSwitch.ShippedDefault=" + SummonCostCurveSwitch.ShippedDefault);
    }
}
