using Avalonia.Headless.XUnit;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The map's two ways to pick zones to generate: the filter's biomes and distances over the whole world, and a radius
/// round the picked spot; neither for a live world.
/// </summary>
[Collection("World files")]
public sealed class MapPageGenerateTests
{
    [AvaloniaFact]
    public async Task TheFiltersBiomesAndDistancesPickTheZonesNotGeneratedYet()
    {
        using var r = new MapPageRun();
        await r.Open();
        var asked = new List<IReadOnlyList<(int X, int Z)>>();
        r.M.GenerateRequested += asked.Add;
        var world = r.W.World!;
        world.World.Zones!.Generated.Add((0, 0));
        r.M.RMaxBox.Text = "128";
        await r.M.GenerateMatching();
        // Two zones round the middle, but the one generated; the other boxes (on at first) say nothing here.
        Assert.Equal(MapPage.Round(0, 0, 2).Where(z => z != (0, 0)), Assert.Single(asked));
        // One biome only.
        int biome = (int)world.Terrain.BiomeAt(64f, 0f);
        r.M.BiomeButtons[biome].IsChecked = true;
        await r.M.GenerateMatching();
        Assert.All(asked[1], z => Assert.Equal(biome, (int)world.Terrain.BiomeAt(z.X * 64f, z.Z * 64f)), throwIfEmpty: true);
        // None left there, and a distance that is not a number: said, nothing asked for.
        r.M.RMaxBox.Text = "0";
        await r.M.GenerateMatching();
        Assert.Equal("Every zone of these biomes and distances is generated already.", r.Told[^1]);
        r.M.RMaxBox.Text = "far";
        await r.M.GenerateMatching();
        Assert.Equal(2, r.Told.Count);
        Assert.Equal(2, asked.Count);
    }

    [AvaloniaFact]
    public async Task TheRadiusRoundTheSpotPicksItsZones()
    {
        using var r = new MapPageRun();
        await r.Open();
        IReadOnlyList<(int X, int Z)>? asked = null;
        r.M.GenerateRequested += z => asked = z;
        Assert.True(r.M.GenerateButton.IsVisible);
        r.M.GenerateSpot();
        Assert.Null(asked);
        r.M.Pick(5, -3);
        // The radius being set shades what it takes in, but the zones generated already; another spot clears it.
        r.W.World!.World.Zones!.Generated.Add((5, -4));
        r.M.GenerateRadius.Value = 1;
        Assert.Equal([(4, -3), (5, -3), (6, -3), (5, -2)], r.M.Map.ToGenerate);
        r.M.Pick(5, -3);
        Assert.Empty(r.M.Map.ToGenerate);
        r.M.GenerateSpot();
        Assert.Equal([(5, -4), (4, -3), (5, -3), (6, -3), (5, -2)], asked);
        r.M.GenerateRadius.Value = 0;
        r.M.GenerateSpot();
        Assert.Equal([(5, -3)], asked);
        // The largest radius is within what can be made at once.
        Assert.InRange(MapPage.Round(0, 0, MapPage.MaxGenerateRadius).Count, 1, ZoneMaker.MaxZones);
    }

    [AvaloniaFact]
    public async Task ALiveWorldHasNoneOfIt()
    {
        using var r = new WorldWindowRun();
        await r.OpenLive();
        r.W.ShowMap();
        var m = r.W.MapPage!;
        Assert.False(m.GenerateButton.IsVisible);
        Assert.False(((Avalonia.Controls.Control)m.GenerateSpotButton.Parent!).IsVisible);
    }
}
