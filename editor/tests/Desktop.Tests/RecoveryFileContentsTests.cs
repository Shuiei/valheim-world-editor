using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What a recovery file holds (RecoveryFile) comes back as it was: the persistent events, the ground under changed zones,
/// new objects' data, what the Workshop knows of its building, and the objects whose data could not be read. A value
/// that cannot be is refused.
/// </summary>
[Collection("DataDir")]
public sealed class RecoveryFileContentsTests
{
    private static readonly int Rock = StableHash.Of("Rock_4"), TextKey = StableHash.Of("text"), LevelKey = StableHash.Of("level");

    /// <summary>A snapshot written and read back on the world's ground, its bytes changed on the way.</summary>
    private static RecoveryFile.Contents Through(RecoveryRun r, WorldSession world, RecoveryFile.Snapshot s, Action<byte[]>? damage = null)
    {
        string path = Path.Combine(r.Data, "kept");
        using (var to = File.Create(path))
        {
            RecoveryFile.Write(s, to);
        }
        if (damage != null)
        {
            byte[] raw = HistoryFileSetup.Unzip(path);
            damage(raw);
            HistoryFileSetup.Zip(path, raw);
        }
        using var from = File.OpenRead(path);
        return RecoveryFile.Read(from, world.RecoveryFit());
    }

    /// <summary>What is pending in the world, taken as the editor does.</summary>
    private static RecoveryFile.Snapshot Pending(WorldSession world) => world.TakeRecovery(new RecoveryFile.Cache());

    /// <summary>Deletes the world's files, as when the game removed that save.</summary>
    private static void DeleteFiles(RecoveryRun r)
    {
        foreach (string file in Directory.GetFiles(r.Dir))
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void EventsAreKeptWithTheStepsThatAskedForThem()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        var start = new EventEdit(-1, false, 11, new Vector3(4, 30, 4), 100f, 600);
        var stop = new EventEdit(7, true, 0, new Vector3(1, 2, 3), 50f, 0);
        var saved = new EventEdit(-2, false, 12, new Vector3(9, 30, 9), 20f, 0);
        Zone(world).Commit("Events", null, [], [], events: [(start, false, true), (stop, false, true)]);
        var s = Pending(world);

        var kept = Through(r, world, s with { Edits = s.Edits with { SavedEvents = [saved] } });

        Assert.Equal([start, stop], kept.Edits.Events);
        Assert.Equal([saved], kept.Edits.SavedEvents);
        Assert.Equal([(start, false, true), (stop, false, true)], Assert.Single(kept.History.Undo).Events);
    }

    [Fact]
    public void TheGroundUnderAChangedZoneIsKeptWithIt()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        float[] bases = [.. Enumerable.Range(0, EditStore.Cells).Select(i => i / 8f)], holds = [.. Enumerable.Repeat(1.5f, EditStore.Cells)];
        var mine = new ZoneEdit(3, -4);
        mine.Lift[5] = 2;
        var last = new ZoneEdit(3, -4);
        last.Lift[5] = 1;

        var zones = Through(r, world, Pending(world) with { Zones = [new(mine, last, bases, holds, 99), new(new ZoneEdit(5, 6), null, null, null, null)] }).Zones;

        Assert.Equal((3, -4, 2f, 1f), (zones[0].Mine.ZoneX, zones[0].Mine.ZoneZ, zones[0].Mine.Lift[5], zones[0].Last!.Lift[5]));
        Assert.Equal(bases, zones[0].Bases);
        Assert.Equal(holds, zones[0].Holds);
        Assert.Equal(99, zones[0].Disc);
        Assert.Equal((5, 6), (zones[1].Mine.ZoneX, zones[1].Mine.ZoneZ));
        Assert.True(zones[1] is { Last: null, Bases: null, Holds: null, Disc: null });
    }

    [Fact]
    public void ANewObjectKeepsTheDataGivenToIt()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        ObjectField[] data = [new("strings", TextKey, "hello"), new("ints", LevelKey, null)];
        Zone(world).Commit("Place", null, [], [(new NewObject(0, Rock, new Vector3(5, 30, 5), Vector3.Zero, 0f, Data: data), false)]);

        var added = Assert.Single(Through(r, world, Pending(world)).Edits.Added);

        Assert.Equal((Rock, new Vector3(5, 30, 5)), (added.Prefab, added.Position));
        Assert.Equal(data, added.Data);
    }

    [Fact]
    public void TheWorkshopsBuildingIsKept()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        var ground = new Dictionary<(int, int), float> { [(1, 2)] = 3.5f, [(-4, 0)] = 30f };
        var plot = new RecoveryFile.Plot("Longhouse", new("Longhouse", "By the sea", ["wood", "house"]), 0.25f, "/blueprints/longhouse.blueprint", true, ground);

        var kept = Through(r, world, Pending(world) with { Plot = plot }).Plot!;

        Assert.Equal(("Longhouse", 0.25f, "/blueprints/longhouse.blueprint", true), (kept.Name, kept.Lift, kept.File, kept.Ruin));
        Assert.Equal(("Longhouse", "By the sea"), (kept.Details!.Name, kept.Details.Description));
        Assert.Equal(["wood", "house"], kept.Details.Tags);
        Assert.Equal(ground, kept.Terrain);
        Assert.Null(kept.Ground);

        // The ground its blueprint keeps, and what stood on it.
        var held = new Workshop.HeldGround(GroundedFiles.Ground(), [new("woodwall", new Vector3(1, 2, 3), false), new("Beech1", new Vector3(-4, 0, 2), true)]);
        kept = Through(r, world, Pending(world) with { Plot = plot with { Ground = held } }).Plot!;
        Assert.Equal(held.Ground.Line(), kept.Ground!.Ground.Line());
        Assert.Equal(held.Spots, kept.Ground.Spots);

        // A building never saved: no name, no file, no blueprint's details.
        kept = Through(r, world, Pending(world) with { Plot = new RecoveryFile.Plot(null, null, 0, null, false, []) }).Plot!;
        Assert.True(kept is { Name: null, Details: null, File: null, Ruin: false, Terrain.Count: 0 });
    }

    // The game removed the save the world was opened from: an object's kind and place are kept without its data, unless
    // an earlier write read it already.
    [Fact]
    public void AnObjectWhoseDataIsGoneKeepsItsKindAndPlace()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        DeleteFirstObject(Zone(world));
        var deleted = world.World.ObjectRefs[Assert.Single(world.Edits.Deleted)];
        var cache = new RecoveryFile.Cache();
        var before = Through(r, world, world.TakeRecovery(cache));
        Assert.Empty(before.Unread);
        DeleteFiles(r);

        var again = Through(r, world, world.TakeRecovery(cache));
        Assert.Empty(again.Unread);
        int at = Assert.Single(again.Edits.Deleted);
        Assert.Equal(before.World.ObjectBytes(at), again.World.ObjectBytes(at));

        var late = Through(r, world, Pending(world));
        Assert.Equal([at], late.Unread);
        Assert.Equal((deleted.Prefab, deleted.Position), (late.World.ObjectRefs[at].Prefab, late.World.ObjectRefs[at].Position));
    }

    [Fact]
    public void AZonesSavedGroundThatIsGoneIsTakenAsNone()
    {
        using var r = new RecoveryRun();
        using (var first = WorldSession.Open(r.Dir))
        {
            Assert.True(RaisedZone(first, 32, 32).Save().Saved);
        }
        using var world = WorldSession.Open(r.Dir);
        int ground = world.World.GroundZones()[(0, 0)].Prefab;
        RaisedZone(world, 40, 40);
        DeleteFiles(r);

        var kept = Through(r, world, Pending(world));

        // The zone as edited is whole; only what the file held under it is not known.
        Assert.Equal((0, 0), (Assert.Single(kept.Zones).Mine.ZoneX, kept.Zones[0].Mine.ZoneZ));
        Assert.Equal(ground, kept.World.ObjectRefs[Assert.Single(kept.Unread)].Prefab);
    }

    [Theory]
    // Not the first four bytes of a recovery file, a layout before the first one, not its last four bytes.
    [InlineData(0, 1)]
    [InlineData(4, 0)]
    [InlineData(-4, 1)]
    public void AFileThatIsNoRecoveryFileIsRefused(int at, int value)
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        RaisedZone(world, 32, 32);

        Assert.Throws<InvalidDataException>(() => Through(r, world, Pending(world), raw => BitConverter.GetBytes(value).CopyTo(raw, at < 0 ? raw.Length + at : at)));
    }

    [Theory]
    // The new object's id (one of the editor's own is below 0), what it was copied from, and its place in the list of
    // those added.
    [InlineData(0, 5)]
    [InlineData(36, 1000)]
    [InlineData(53, 5)]
    [InlineData(53, -1)]
    public void AnObjectThatCannotBeIsRefused(int at, int value)
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        RecoveryRun.PlaceRock(Zone(world));
        int id = Assert.Single(world.Edits.Added).Id;

        void Damage(byte[] raw)
        {
            // The one object of the editor's own: id, kind, place, turn, size, source, a mark, no bytes, no data; then
            // the list of those added, of one.
            int start = raw.AsSpan().IndexOf([.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(Rock)]);
            Assert.Equal((-1, 1, 0), (BitConverter.ToInt32(raw, start + 45), BitConverter.ToInt32(raw, start + 49), BitConverter.ToInt32(raw, start + 53)));
            BitConverter.GetBytes(value).CopyTo(raw, start + at);
        }

        Assert.Throws<InvalidDataException>(() => Through(r, world, Pending(world), Damage));
    }
}
