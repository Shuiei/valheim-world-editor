using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The per-zone census of a save (ZoneCensus.Count): every object that is not terrain, deleted or vanished is counted
/// once, and the pieces are counted among them.
/// </summary>
public class ZoneCensusTests
{
    [Fact]
    public void EveryLiveObjectIsCountedOnce()
    {
        using var w = new TempWorld();
        WorldSave world = w.Load();
        var edits = new EditStore(world);
        var (_, objects) = ZoneCensus.Count(world, edits);
        int expected = Enumerable.Range(0, world.ObjectRefs.Count)
            .Count(i => !world.ObjectRefs[i].IsTerrain && !world.Vanished.Contains(i) && !edits.Deleted.Contains(i));
        Assert.Equal(expected, objects.Values.Sum());
    }

    [Fact]
    public void PiecesAreCountedAmongTheObjects()
    {
        using var w = new TempWorld();
        WorldSave world = w.Load();
        var edits = new EditStore(world);
        // The test world has no building: a fence and a tree, in zone (78, 78).
        edits.AddObjects([
            new NewObject(-1, Fixtures.Hash("wood_fence"), new Vector3(5000, 30, 5000), Vector3.Zero, 0f),
            new NewObject(-2, Fixtures.Hash("Beech1"), new Vector3(5010, 30, 5000), Vector3.Zero, 0f),
        ]);
        var (pieces, objects) = ZoneCensus.Count(world, edits);
        Assert.Equal((1, 2), (pieces[(78, 78)], objects[(78, 78)]));
        Assert.All(pieces, p => Assert.True(p.Value <= objects[p.Key]), throwIfEmpty: true);
    }
}
