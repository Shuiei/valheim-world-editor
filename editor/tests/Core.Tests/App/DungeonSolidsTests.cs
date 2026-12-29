using System.Numerics;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A dungeon's solid shapes put together (DungeonSolids): placed, turned and scaled in the world, those far from the walker
/// left out, and which objects a walker goes through.
/// </summary>
[Collection("World files")]
public class DungeonSolidsTests
{
    private static readonly DungeonSolids.Shape Tile = new(SolidBoxes.Floor(0, 0, 2, 1), Vector3.One, false);

    [Fact]
    public void ShapesArePlacedTurnedAndScaled()
    {
        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var solids = DungeonSolids.Build([new(Tile, new Vector3(10, 5000, 10), turned, new Vector3(2))], new Vector3(10, 5000, 10), 20);
        // The tile's 2 m along x go along -z, twice as long: 4 m, and 2 m along x.
        Assert.Equal(5000f, solids.Under(new Vector3(11.5f, 5010, 6.5f))!.Value, 2);
        Assert.Null(solids.Under(new Vector3(13.5f, 5010, 9)));
    }

    [Fact]
    public void WhatIsFarFromThePlaceIsLeftOut()
    {
        static DungeonSolids.Placed At(float x, float y) => new(Tile, new Vector3(x, y, 0), Quaternion.Identity, Vector3.One);
        Assert.Equal(12, DungeonSolids.Build([At(0, 0), At(100, 0), At(0, 100), At(-100, 0)], Vector3.Zero, 30).Count);
        Assert.Equal(0, DungeonSolids.Build([], Vector3.Zero, 30).Count);
    }

    [Fact]
    public void ReadCollidersBecomeAShape()
    {
        Assert.Null(DungeonSolids.Of(null));
        var shape = DungeonSolids.Of(new GameBundles.Solids("x", [1, 2, 3, 4, 5, 6, 7, 8, 9], [2, 3, 4], true))!;
        Assert.Equal([new(1, 2, 3), new(4, 5, 6), new(7, 8, 9)], shape.Corners);
        Assert.Equal(new Vector3(2, 3, 4), shape.RootScale);
        Assert.True(shape.GivesWay);
    }

    [Theory]
    // A burial chamber's own doors, whatever their shape says.
    [InlineData("dungeon_forestcrypt_door", false, true)]
    [InlineData("mudpile2", true, true)]
    [InlineData("TreasureChest_sunkencrypt", false, false)]
    public void WhatAPlayerOpensOrBreaksLetsAWalkerThrough(string prefab, bool givesWay, bool through)
    {
        Assert.Equal(through, DungeonSolids.LetsThrough(prefab, Tile with { GivesWay = givesWay }));
    }
}
