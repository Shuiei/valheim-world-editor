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
    /// <summary>
    /// A map page of the run's world of its own, whose requests only this test takes: the window's would go on to count
    /// the zones and ask, after the test ended.
    /// </summary>
    private static MapPage Alone(MapPageRun r)
    {
        var m = new MapPage { Tell = t => { r.Told.Add(t); return Task.CompletedTask; } };
        m.Show(r.W.World!);
        return m;
    }

    [AvaloniaFact]
    public async Task TheFiltersBiomesAndDistancesPickTheZonesNotGeneratedYet()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = Alone(r);
        var asked = new List<IReadOnlyList<(int X, int Z)>>();
        m.GenerateRequested += asked.Add;
        var world = r.W.World!;
        world.World.Zones!.Generated.Add((0, 0));
        m.RMaxBox.Text = "128";
        await m.GenerateMatching();
        // Two zones round the middle, but the one generated; the other boxes (on at first) say nothing here.
        Assert.Equal(MapPage.Round(0, 0, 2).Where(z => z != (0, 0)), Assert.Single(asked));
        // One biome only.
        int biome = (int)world.Terrain.BiomeAt(64f, 0f);
        m.BiomeButtons[biome].IsChecked = true;
        await m.GenerateMatching();
        Assert.All(asked[1], z => Assert.Equal(biome, (int)world.Terrain.BiomeAt(z.X * 64f, z.Z * 64f)), throwIfEmpty: true);
        // None left there, and a distance that is not a number: said, nothing asked for.
        m.RMaxBox.Text = "0";
        await m.GenerateMatching();
        Assert.Equal("Every zone of these biomes and distances is generated already.", r.Told[^1]);
        m.RMaxBox.Text = "far";
        await m.GenerateMatching();
        Assert.Equal(2, r.Told.Count);
        Assert.Equal(2, asked.Count);
        m.Dispose();
    }

    [AvaloniaFact]
    public async Task TheRadiusRoundTheSpotPicksItsZones()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = Alone(r);
        IReadOnlyList<(int X, int Z)>? asked = null;
        m.GenerateRequested += z => asked = z;
        Assert.True(m.GenerateButton.IsVisible);
        m.GenerateSpot();
        Assert.Null(asked);
        m.Pick(5, -3);
        // The radius being set shades what it takes in, but the zones generated already; another spot clears it.
        r.W.World!.World.Zones!.Generated.Add((5, -4));
        m.GenerateRadius.Value = 1;
        Assert.Equal([(4, -3), (5, -3), (6, -3), (5, -2)], m.Map.ToGenerate);
        m.Pick(5, -3);
        Assert.Empty(m.Map.ToGenerate);
        m.GenerateSpot();
        Assert.Equal([(5, -4), (4, -3), (5, -3), (6, -3), (5, -2)], asked);
        m.GenerateRadius.Value = 0;
        m.GenerateSpot();
        Assert.Equal([(5, -3)], asked);
        // The largest radius is within what can be made at once.
        Assert.InRange(MapPage.Round(0, 0, MapPage.MaxGenerateRadius).Count, 1, ZoneMaker.MaxZones);
        m.Dispose();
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
