using System;
using System.Collections.Generic;
using Emberfall.Core.Session;

// DEFINE PROBE (R26): prints what the build's scripting defines do to the switches that ship in Core.
// build-check compiles this with the Core files once with no defines (the shipped build) and once with
// the opt-out and test defines, runs both, and asserts the printed lines. One line per flag, "name=value".
//
// A switch owner adds a line without editing this file: write a partial class Probe in its own file
// under Tools/DefineProbe and implement Extra (for example the test store's flag).
internal static partial class Probe
{
    private static int Main()
    {
        List<string> lines = new List<string>();
        lines.Add("UiKitSwitch.Enabled=" + UiKitSwitch.Enabled);
        lines.Add("UiKitSwitch.ShippedDefault=" + UiKitSwitch.ShippedDefault);
        lines.Add("SkinA2Switch.Enabled=" + SkinA2Switch.Enabled);
        lines.Add("SkinA2Switch.ShippedDefault=" + SkinA2Switch.ShippedDefault);
        Extra(lines);
        Extra2(lines);
        Extra3(lines);
        Extra4(lines);
        Extra5(lines);
        Extra6(lines);
        for (int i = 0; i < lines.Count; i++) Console.WriteLine(lines[i]);
        return 0;
    }

    static partial void Extra(List<string> lines);
    // R85: a second slot, since the test store holds the first.
    static partial void Extra2(List<string> lines);
    static partial void Extra3(List<string> lines);
    // PG3: RecollectionSwitch.
    static partial void Extra4(List<string> lines);
    // PG4: LabyrinthSwitch.
    static partial void Extra5(List<string> lines);
    // PG6: the two answer wall switches.
    static partial void Extra6(List<string> lines);
}
