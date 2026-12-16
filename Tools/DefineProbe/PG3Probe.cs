using System.Collections.Generic;
using Emberfall.Core.Session;

// PG3's flag: RecollectionSwitch, rolled back by EMBERFALL_RECOLLECTION_OFF. build-check asserts it in both cases.
internal static partial class Probe
{
    static partial void Extra4(List<string> lines)
    {
        lines.Add("RecollectionSwitch.ShippedDefault=" + RecollectionSwitch.ShippedDefault);
    }
}
