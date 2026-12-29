using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The zone controls of generated zones (WorldCreator.PlaceZoneControls): one in each, at its middle, written as the game
/// writes it; none when the world's rules turn the spawners off.
/// </summary>
public class WorldCreatorZoneControlTests
{
    [Fact]
    public void EachZoneGetsOneAtItsMiddleInTheGamesShortForm()
    {
        var batch = new WorldCreator.ChunkBatch();
        WorldCreator.PlaceZoneControls(batch, [(0, 0), (-3, 2)]);
        Assert.Equal(2, batch.Objects);
        var made = batch.Chunks.SelectMany(c => c.Objects).Select(o => ZdoData.Parse(o)).ToList();
        Assert.All(made, o => Assert.Equal((StableHash.Of("_ZoneCtrl"), true), (o.Prefab, o.SmallPosition)), throwIfEmpty: true);
        Assert.Contains(made, o => o.Position == new System.Numerics.Vector3(-192, 0, 128));
    }

    [Fact]
    public void WithoutSpawnersThereIsNone()
    {
        var batch = new WorldCreator.ChunkBatch();
        WorldCreator.PlaceZoneControls(batch, [(0, 0)], spawners: false);
        Assert.Equal(0, batch.Objects);
    }
}
