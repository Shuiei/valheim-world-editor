using System.Numerics;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What a mod's extension kept with a copy, pasted where no such extension runs: left out, with nothing else of the paste
/// changed. Alone (DataDir): the extensions running are the whole editor's.
/// </summary>
[Collection("DataDir")]
public class ModCopiesUnreadTests
{
    [Fact]
    public void WhatNoExtensionReadsIsLeftOut()
    {
        var s = TestScenes.Flat(2);
        var clip = new CopyData { W = 1, H = 1, Rel = [float.NaN], Wt = [0f], Pnt = [-1f, -1, -1, -1], Objects = [], Poly = [new(0, 0)] };
        CopyPlacement[] here = [new(new Vector3(10, 30, 10), 0, false)];
        ToolCommit.Plan Put(IReadOnlyList<CopyPlacement> copies) => ModCopies.Put(s, s.Ground, (60, 60, 70, 70), clip, copies);
        void Nothing(ToolCommit.Plan plan)
        {
            Assert.Empty(plan.AddThings);
            Assert.Empty(plan.RemoveThings);
            Assert.Empty(plan.AddHidden);
            Assert.Empty(plan.Skipped);
        }
        Assert.Empty(ModCopies.Keep(s.Scene, clip));
        // Nothing kept, then something kept and no copy put down, then both.
        Nothing(Put(here));
        clip.Kept = new Dictionary<string, byte[]> { ["A mod long gone/canals"] = [1, 2, 3] };
        Nothing(Put([]));
        Nothing(Put(here));
        Assert.False(s.CanUndo);
    }
}
