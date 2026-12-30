using System;
using SolDisplay.Engine;

/// <summary>Prints every display output Windows knows about. Read-only.</summary>
internal static class ListTargets
{
    private static void Main()
    {
        foreach (var t in DisplayTopology.List()) Console.WriteLine(t);
    }
}
