using System.Numerics;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>A building read from what the view shows, to be exported.</summary>
public sealed class BuildingReaderTests
{
    private static BuildingReader.Result Read(GlView.ShownObjects shown) => BuildingReader.Read(shown, "Hut", TestContext.Current.CancellationToken);

    [Fact]
    public void ObjectsOfOneKindShareTheirMeshAtTheirOwnPlaces()
    {
        var scene = Read(BoxModels.Shown(("box", Vector3.Zero), ("box", new(4, 1, 0)), ("pane", new(0, 0, 3)))).Scene;
        Assert.Equal(["A box", "A box", "A pane"], scene.Objects.Select(o => o.Name));
        Assert.Equal(2, scene.Meshes.Count);
        // From the middle of the plot, at its ground; z the other way, as in the view.
        Assert.Equal([Vector3.Zero, new(4, 1, 0), new(0, 0, -3)], scene.Objects.Select(o => o.Position));
        Assert.Equal((new Vector3(-1, 0, -4), new Vector3(5, 3, 1)), scene.Bounds());
    }

    [Fact]
    public void PartsOfOneMaterialAreJoinedWithTheirPlaceOnTheTexture()
    {
        var scene = Read(BoxModels.Shown(("box", Vector3.Zero))).Scene;
        var part = Assert.Single(scene.Meshes[0].Parts);
        Assert.Equal(36, part.Triangles.Length);
        Assert.Contains(new Vector2(2.5f, 1), part.Uvs);
        Assert.Equal(0, scene.Materials[part.Material].Image);
        Assert.Single(scene.Images);
    }

    [Fact]
    public void WhatOnlyHidesTheWaterIsLeftOutAndGlassStaysGlass()
    {
        var scene = Read(BoxModels.Shown(("pane", Vector3.Zero))).Scene;
        Assert.Equal(30, Assert.Single(scene.Meshes[0].Parts).Triangles.Length);
        Assert.True(Assert.Single(scene.Materials).Transparent);
    }

    [Fact]
    public void AnObjectWithoutAModelIsNamedOnce()
    {
        var read = Read(BoxModels.Shown(("ghost", Vector3.Zero), ("ghost", Vector3.One), ("box", Vector3.Zero)) with { Hidden = 3 });
        Assert.Equal(["A ghost"], read.Missing);
        Assert.Equal(3, read.Hidden);
        Assert.Single(read.Scene.Objects);
    }
}
