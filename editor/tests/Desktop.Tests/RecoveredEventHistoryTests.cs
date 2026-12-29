using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The history kept against a crash, brought to what the world has now: its undone steps, the areas its steps were made
/// in and what a step takes back all go with it; and an event is the world's own only at its place, of its size.
/// </summary>
public class RecoveredEventHistoryTests
{
    private static readonly EventEdit Started = new(-1, false, 11, new Vector3(1, 30, 1), 20, 600), Other = new(-2, false, 12, new Vector3(9, 30, 9), 20, 600);

    /// <summary>No ground.</summary>
    private static readonly Ground.State Nothing = new([], [], [], [], [], []);

    /// <summary>A step that started this event.</summary>
    private static EditSession.Change Step(EventEdit e) => new("Event", [], Nothing, Nothing, []) { Events = [(e, false, true)] };

    /// <summary>What was kept: the events asked for, those saved, and the history.</summary>
    private static RecoveryFile.Contents Kept(List<EventEdit> asked, List<EventEdit> saved, EditSession.Kept history) =>
        new(null!, null!, new HashSet<int>(), [], new RecoveryFile.Asked(new HashSet<int>(), [], [], new HashSet<int>(), [], [], asked, saved), history, null);

    /// <summary>A history of these steps, none with objects.</summary>
    private static EditSession.Kept History(List<EditSession.Change> undo, List<EditSession.Change> redo, Dictionary<EditSession.Change, EditSession.Frame>? frames = null) =>
        new(undo, redo, 0, 0, 1, 0, 0, undo.Concat(redo).ToDictionary(c => c, _ => Array.Empty<int>()), frames);

    [Fact]
    public void UndoneStepsFramesAndWhatAStepTakesBackGoWithIt()
    {
        var first = Step(Started);
        var back = Step(Other) with { Label = "Back", RevertOf = first };
        var undone = Step(Other) with { Label = "Undone", RevertOf = Step(Other) with { Label = "Long gone" } };
        var frame = new EditSession.Frame(64, 0, 65, 1, 0);
        var history = History([first, back], [undone], new() { [back] = frame });
        var now = new RecoveredEvents([new ActiveEvent(Started.Source, 7, Started.Position, Started.Radius, 0, Started.Duration)], Kept([Started, Other], [Started], history)).In(history);

        Assert.Equal((Started with { Id = 7, Stop = true }, true, false), Assert.Single(now.Undo[0].Events));
        Assert.Same(now.Undo[0], now.Undo[1].RevertOf);
        var redo = Assert.Single(now.Redo);
        Assert.Equal("Undone", redo.Label);
        // The step it took back is not in the history any more.
        Assert.Null(redo.RevertOf);
        Assert.Equal(frame, now.FrameOf(now.Undo[1]));
        Assert.Equal(new EditSession.Frame(0, 0, 1, 0, 0), now.FrameOf(now.Undo[0]));
        Assert.Equal(3, now.Ids.Count);
        // All made in one area: no frames of their own.
        history = History([first], []);
        Assert.Null(new RecoveredEvents([], Kept([Started], [Started], history)).In(history).Frames);
    }

    [Fact]
    public void AHistoryWithNoEventSavedStaysAsItWas()
    {
        var history = History([Step(Started)], []);
        Assert.Same(history, new RecoveredEvents([], Kept([Started], [], history)).In(history));
    }

    [Fact]
    public void AnEventIsTheWorldsOwnOnlyAtItsPlaceAndOfItsSize()
    {
        var kept = Kept([], [Started], EditSession.Kept.None);
        ActiveEvent[] others =
        [
            new(Started.Source + 1, 5, Started.Position, Started.Radius, 0, 600),
            new(Started.Source, 6, Started.Position + Vector3.UnitX, Started.Radius, 0, 600),
            new(Started.Source, 7, Started.Position, Started.Radius + 1, 0, 600),
        ];
        Assert.Empty(new RecoveredEvents(others, kept).Pending());
        Assert.Equal([Started with { Id = 8, Stop = true }], new RecoveredEvents([.. others, new(Started.Source, 8, Started.Position, Started.Radius, 0, 600)], kept).Pending());
        // One stopped that runs again by itself: nothing to start.
        var stopped = Started with { Id = 8, Stop = true };
        Assert.Empty(new RecoveredEvents([new(Started.Source, 9, Started.Position, Started.Radius, 0, 600)], Kept([], [stopped], EditSession.Kept.None)).Pending());
    }
}
