using System.Numerics;
using TerrainEditor.Editing;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Persistent events started and stopped in a world (WorldSession): how they count among what waits, before a save and
/// after one, and how they come back after a crash.
/// </summary>
[Collection("DataDir")]
public sealed class WorldSessionEventsTests
{
    private static readonly EventEdit Start = new(-1, false, 0, new Vector3(4, 30, 4), 100f, 0);

    /// <summary>Starts the event, as one step of the world's first zone.</summary>
    private static EditSession Started(WorldSession world)
    {
        var s = Zone(world);
        s.Commit("Event", null, [], [], events: [(Start, false, true)]);
        return s;
    }

    [Fact]
    public void AStartCountsAsAddedAndAStopAsDeleted()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        var s = Started(world);
        Assert.Equal((0, 0, 1, 0), world.Pending);
        s.Commit("Stop", null, [], [], events: [(new EventEdit(7, true, 0, default, 50f, 0), false, true)]);
        Assert.Equal((0, 1, 1, 0), world.Pending);
    }

    [Fact]
    public void AStartSavedThenUndoneIsStoppedByTheNextSave()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        var s = Started(world);
        var saved = world.Save();
        Assert.True(saved.Done, saved.Message);
        Assert.Equal((0, 0, 0, 0), world.Pending);

        Assert.True(s.Undo());

        Assert.Equal((0, 1, 0, 0), world.Pending);
    }

    [Fact]
    public void AStartNotSavedIsAskedForAgainAfterACrash()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            Started(world);
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        Assert.True(again.Recover(again.PrepareRecovery(RecoveryRun.Left(again)), _ => true).Done);

        Assert.Equal([Start], again.Edits.Events);
        Assert.Equal((0, 0, 1, 0), again.Pending);
    }

    // The world has the event now: what undid it stops the world's own.
    [Fact]
    public void AStartSavedThenUndoneIsAskedToStopAfterACrash()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            var s = Started(world);
            Assert.True(world.Save().Done);
            Assert.True(s.Undo());
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        int id = Assert.Single(again.World.Zones!.Events!).Id;
        Assert.True(again.Recover(again.PrepareRecovery(RecoveryRun.Left(again)), _ => true).Done);

        Assert.Equal([Start with { Id = id, Stop = true }], again.Edits.Events);
        Assert.Equal((0, 1, 0, 0), again.Pending);
    }
}
