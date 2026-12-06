using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Two terrain objects in one zone: the game keeps the one with the most operations, so the editor shows that one.
/// </summary>
public class WorldSaveGroundZonesTests
{
    /// <summary>A zone of ground data raised by <paramref name="level"/> at its first point, with that many operations.</summary>
    private static TerrainZone Zone(int operations, float level)
    {
        var zone = new TerrainZone
        {
            Center = new Vector3(3 * 64f, 0, 3 * 64f),
            Operations = operations,
            ModifiedHeight = new bool[EditStore.Cells],
            LevelDelta = new float[EditStore.Cells],
            SmoothDelta = new float[EditStore.Cells],
            ModifiedPaint = new bool[EditStore.Cells],
            Paint = new Vector4[EditStore.Cells],
        };
        zone.ModifiedHeight[0] = true;
        zone.LevelDelta[0] = level;
        return zone;
    }

    private static WorldSave World(params TerrainZone[] zones)
    {
        var world = new WorldSave { Directory = "none", SaveNumber = 1 };
        world.TerrainZones.AddRange(zones);
        return world;
    }

    [Fact]
    public void TheCopyWithTheMostOperationsIsTakenWhereverItIsInTheSave()
    {
        WorldSave world = World(Zone(4, 1f), Zone(9, 2f), Zone(6, 3f));

        Assert.Equal(2f, world.GroundZones()[(3, 3)].LevelDelta[0]);
        Assert.Equal(2f, world.GroundAt(3, 3)!.LevelDelta[0]);
    }

    [Fact]
    public void OfEqualCountsTheLastIsTaken()
    {
        // The game sorts the copies by their count in the order they loaded and keeps the last.
        WorldSave world = World(Zone(5, 1f), Zone(5, 2f));

        Assert.Equal(2f, world.GroundAt(3, 3)!.LevelDelta[0]);
        Assert.Equal(2f, world.GroundZones()[(3, 3)].LevelDelta[0]);
    }

    [Fact]
    public void TheEditStoreShowsTheCopyTheGameKeeps()
    {
        var store = new EditStore(World(Zone(4, 1f), Zone(9, 2f)));

        Assert.Equal(2f, store.Get(3, 3)!.Level[0]);
    }
}
