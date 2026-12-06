using System.Numerics;
using TerrainEditor.Save;
using TerrainEditor.Terrain;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The modifiers of placed objects: a placed object of a prefab with modifiers brings them to the zones they reach, and
/// an object with none brings nothing.
/// </summary>
public class TerrainModifiersPlacementTests
{
    [Fact]
    public void APlacedObjectWithModifiersBringsThemToItsZone()
    {
        var m = new TerrainModifiers([new PlacedObject(StableHash.Of("raise"), 0, new Vector3(0, 0, 0), Vector3.Zero, 0)]);

        Assert.True(m.Count > 0);
        Assert.NotEmpty(m.InZone(0, 0));
    }

    [Fact]
    public void APlacedObjectWithoutModifiersBringsNone()
    {
        var m = new TerrainModifiers([new PlacedObject(StableHash.Of("NoSuchPrefab"), 0, new Vector3(0, 0, 0), Vector3.Zero, 0)]);

        Assert.Equal(0, m.Count);
        Assert.Empty(m.InZone(0, 0));
    }

    [Fact]
    public void AScaledObjectsModifiersSitWhereItsScaledPartsAre()
    {
        // rock4_coast's first modifier is a part 1.45 m west and 0.36 m up of the rock: at half the size, half as far.
        var at = new Vector3(10, 30, 10);
        var whole = new TerrainModifiers([new PlacedObject(StableHash.Of("rock4_coast"), 0, at, Vector3.Zero, 0)]);
        var half = new TerrainModifiers([new PlacedObject(StableHash.Of("rock4_coast"), 0, at, Vector3.Zero, 0, new Vector3(0.5f))]);

        Vector3 w = whole.InZone(0, 0).First(m => m.PaintRadius > 10).Position, h = half.InZone(0, 0).First(m => m.PaintRadius > 10).Position;
        Assert.Equal(10 - 1.45f, w.X, 3);
        Assert.Equal(30.36f, w.Y, 3);
        Assert.Equal(10 - 0.725f, h.X, 3);
        Assert.Equal(30.18f, h.Y, 3);
        Assert.Equal(10f, h.Z, 3);
        // The radii stay the prefab's.
        Assert.Equal(10.18f, half.InZone(0, 0).First(m => m.PaintRadius > 10).PaintRadius, 2);
    }
}
