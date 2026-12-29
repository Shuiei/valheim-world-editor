using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static WorldEditor.Tests.EditReplayHelpers;

namespace WorldEditor.Tests;

/// <summary>
/// What the work recovered after a crash asks of the replay and of the edit store: changes made on a few objects of a
/// save read back from their bytes go onto the world opened again, into its own store.
/// </summary>
public class EditReplayRecoveryTests
{
    [Fact]
    public void AFewObjectsOfASaveMakeAWorldOfTheirOwn()
    {
        using var w = new TempWorld();
        var read = w.Load();
        var near = Near(read).Take(3).ToList();

        var few = WorldSave.OfObjects([.. near.Select(o => (read.ObjectRefs[o.Id].File.WorldVersion, read.ObjectBytes(o.Id)))]);

        Assert.Equal(3, few.ObjectCount);
        Assert.Equal([0, 1, 2], few.Objects.Select(o => o.Id));
        Assert.Equal(near.Select(o => (o.Prefab, o.Position, o.Rotation, o.Scale)), few.Objects.Select(o => (o.Prefab, o.Position, o.Rotation, o.Scale)));
        Assert.Equal(near.Select(o => read.ObjectBytes(o.Id)), Enumerable.Range(0, 3).Select(few.ObjectBytes));
    }

    [Fact]
    public void BytesThatAreNotOneWholeObjectAreRefused()
    {
        using var w = new TempWorld();
        var read = w.Load();
        int id = Near(read)[0].Id;

        Assert.Throws<InvalidDataException>(() => WorldSave.OfObjects([(read.ObjectRefs[id].File.WorldVersion, [.. read.ObjectBytes(id), 0])]));
    }

    // The store of the world opened again takes the changes; the one they were made in stays as it is.
    [Fact]
    public void TheChangesGoIntoTheStoreGiven()
    {
        using var w = new TempWorld();
        var read = w.Load();
        var (id, prefab, at, rotation, _) = Near(read)[0];
        var few = WorldSave.OfObjects([(read.ObjectRefs[id].File.WorldVersion, read.ObjectBytes(id))]);
        var ghost = new EditStore(few);
        ghost.SetDeleted([0], true);
        ghost.AddObjects([new NewObject(-5, prefab, at + new Vector3(2, 0, 0), rotation, 0f, 0, Fresh: false)]);
        var into = new EditStore(read);

        var plan = EditReplay.Prepare(few, ghost, EditReplay.Saved.None, read);
        Assert.Empty(plan.Clashes);
        Assert.NotNull(plan.Apply(_ => true, ghost, IdSource(), into));

        Assert.Equal(id, Assert.Single(into.Deleted));
        var added = Assert.Single(into.Added);
        Assert.Equal((-5, id, at + new Vector3(2, 0, 0)), (added.Id, added.SourceId, added.Position));
        Assert.Equal(0, Assert.Single(ghost.Deleted));
    }

    // Data the crash took with it: whether the game changed the object cannot be told, so it is asked about.
    [Fact]
    public void AnObjectWhoseDataWasNotKeptIsAskedAbout()
    {
        using var w = new TempWorld();
        var (read, edits, first) = OpenEditsOfNearObject(w);
        edits.SetDeleted([first.Id], true);
        // The game saved, with another object gone: this one is as it was.
        GameSaves(w.Dir, [], [Near(read)[1].Id]);

        Assert.Empty(EditReplay.Prepare(read, edits, EditReplay.Saved.None, w.Load()).Clashes);
        var clash = Assert.Single(EditReplay.Prepare(read, edits, EditReplay.Saved.None with { Unread = new HashSet<int> { first.Id } }, w.Load()).Clashes);
        Assert.Equal((ReplayClash.Changed, first.Prefab, true), (clash.Kind, clash.Prefab, clash.Unsure));
    }

    [Fact]
    public void AZoneKnownToBeAsLeftIsNoClash()
    {
        using var w = new TempWorld();
        var read = w.Load();
        var edits = new EditStore(read);
        Raise(edits, 100, 2.5f);
        GameSaves(w.Dir, [GameGround(w)], []);

        Assert.Single(EditReplay.Prepare(read, edits, EditReplay.Saved.None, w.Load()).Clashes);
        Assert.Empty(EditReplay.Prepare(read, edits, EditReplay.Saved.None with { AsLeft = new HashSet<(int X, int Z)> { (0, 0) } }, w.Load()).Clashes);
    }

    // Taken without copying: what is taken stays as it was when the zone is edited again.
    [Fact]
    public void TheChangedZonesTakenStayAsTheyWere()
    {
        using var w = new TempWorld();
        var edits = new EditStore(w.Load());
        Assert.Empty(edits.ChangedShared());
        Raise(edits, 100, 2.5f);

        var (mine, last) = Assert.Single(edits.ChangedShared());
        Raise(edits, 100, 3.5f);

        Assert.Equal(2.5f, mine.Level[100]);
        Assert.NotEqual(2.5f, last!.Level[100]);
        Assert.Equal(3.5f, Assert.Single(edits.ChangedShared()).Mine.Level[100]);
    }

    [Fact]
    public void EventIdsAHistoryNamesAreNotGivenAgain()
    {
        using var w = new TempWorld();
        var edits = new EditStore(w.Load());
        edits.KeepEventIds([new EventEdit(-40, false, 1, Vector3.Zero, 10, 60), new EventEdit(7, true, 1, Vector3.Zero, 10, 60)]);

        Assert.True(edits.NewEventId() < -40);
    }
}
