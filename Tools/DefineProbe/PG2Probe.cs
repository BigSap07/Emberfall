using System.Collections.Generic;
using Emberfall.Core.Session;

// PG2's flags: both switches ship ON, and EMBERFALL_SWEEP_STONES_OFF and EMBERFALL_SUMMON_COST_CURVE_OFF roll
// them back. build-check asserts both switches in both cases.
internal static partial class Probe
{
    static partial void Extra3(List<string> lines)
    {
        lines.Add("SweepStonesSwitch.ShippedDefault=" + SweepStonesSwitch.ShippedDefault);
        lines.Add("SummonCostCurveSwitch.ShippedDefault=" + SummonCostCurveSwitch.ShippedDefault);
    }
}
