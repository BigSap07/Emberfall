using System.Collections.Generic;
using Emberfall.Core.Session;

// PG6: the answer walls switch ships on, the lines switch ships off.
internal static partial class Probe
{
    static partial void Extra6(List<string> lines)
    {
        lines.Add("AnswerWallSwitch.ShippedDefault=" + AnswerWallSwitch.ShippedDefault);
        lines.Add("AnswerWallLinesSwitch.ShippedDefault=" + AnswerWallLinesSwitch.ShippedDefault);
    }
}
