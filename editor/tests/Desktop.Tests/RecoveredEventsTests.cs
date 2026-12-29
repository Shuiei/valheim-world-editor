using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The persistent events of work kept against a crash (RecoveredEvents): those not saved are asked for again; one saved
/// is the world's own, and undoing it asks for the opposite, on the event the world has.
/// </summary>
public sealed class RecoveredEventsTests
{
    private static readonly EventEdit Started = new(-1, false, 11, new Vector3(1, 30, 1), 20, 600), Other = new(-2, false, 12, new Vector3(9, 30, 9), 20, 600);

    /// <summary>No ground.</summary>
    private static readonly Ground.State Nothing = new([], [], [], [], [], []);

    /// <summary>What was kept: the events asked for, those saved, and one step for each event started.</summary>
    private static RecoveryFile.Contents Kept(List<EventEdit> asked, List<EventEdit> saved, params EventEdit[] steps)
    {
        List<EditSession.Change> undo = [.. steps.Select(e => new EditSession.Change("Event", [], Nothing, Nothing, []) { Events = [(e, false, true)] })];
        var history = new EditSession.Kept(undo, [], 0, 0, 1, 0, 0, undo.ToDictionary(c => c, _ => Array.Empty<int>()));
        return new RecoveryFile.Contents(null!, null!, new HashSet<int>(), [], new RecoveryFile.Asked(new HashSet<int>(), [], [], new HashSet<int>(), [], [], asked, saved), history, null);
    }

    /// <summary>The event in the world, under the id the save gave it.</summary>
    private static ActiveEvent InTheWorld(EventEdit e, int id) => new(e.Source, id, e.Position, e.Radius, 0, e.Duration);

    [Fact]
    public void OnesNotSavedAreAskedForAgainAndTheirStepsStay()
    {
        var kept = Kept([Started, Other], [Started], Started, Other);
        var events = new RecoveredEvents([InTheWorld(Started, 7)], kept);

        Assert.Equal([Other], events.Pending());
        var steps = events.In(kept.History).Undo;
        // Undoing the saved one stops the world's event.
        Assert.Equal((Started with { Id = 7, Stop = true }, true, false), Assert.Single(steps[0].Events));
        Assert.Equal((Other, false, true), Assert.Single(steps[1].Events));
    }

    [Fact]
    public void OneSavedThenUndoneIsStopped()
    {
        var kept = Kept([], [Started]);

        Assert.Equal([Started with { Id = 7, Stop = true }], new RecoveredEvents([InTheWorld(Started, 7)], kept).Pending());
        // Over in the world by now: nothing to stop.
        Assert.Empty(new RecoveredEvents([], kept).Pending());
    }

    [Fact]
    public void OneStoppedAndSavedThenUndoneIsStartedAgain()
    {
        var stopped = Started with { Id = 7, Stop = true };
        var kept = Kept([Other], [stopped]);

        Assert.Equal([Other, stopped with { Id = -3, Stop = false }], new RecoveredEvents([], kept).Pending());
    }
}
