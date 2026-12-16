using System.Collections.Generic;
using Emberfall.Core.Session;

// PG4's flag: LabyrinthSwitch, rolled back by EMBERFALL_LABYRINTH_OFF. build-check asserts it in both cases.
internal static partial class Probe
{
    static partial void Extra5(List<string> lines)
    {
        lines.Add("LabyrinthSwitch.ShippedDefault=" + LabyrinthSwitch.ShippedDefault);
    }
}
