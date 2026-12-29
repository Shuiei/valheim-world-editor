using Avalonia.Media;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>The object density's colours, and the squares drawn for its zones.</summary>
public class MapViewDensityTests
{
    /// <summary>How light a colour looks (its luminance, 0 to 1).</summary>
    private static double Light(Color c)
    {
        static double Linear(byte v) => Math.Pow(v / 255.0, 2.2);
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    [Fact]
    public void TheMoreObjectsTheLighterTheColour()
    {
        for (int steps = 2; steps <= DensityScale.MaxSteps; steps++)
        {
            var light = Enumerable.Range(0, steps).Select(i => Light(MapView.DensityColor(i, steps))).ToList();
            Assert.All(light.Zip(light.Skip(1)), p => Assert.True(p.First < p.Second), throwIfEmpty: true);
        }
    }

    [Fact]
    public void TheHeaviestZonesHaveTheSameColourHoweverManyStepsThereAre() =>
        Assert.All(Enumerable.Range(1, DensityScale.MaxSteps), steps => Assert.Equal(MapView.DensityColor(6, 7), MapView.DensityColor(steps - 1, steps)));

    [Fact]
    public void AZoneIsFilledFromEdgeToEdge()
    {
        float[] data = MapView.DensityFills([(2, -1, Colors.Red)]);
        // Two triangles, each corner x, z and a colour.
        Assert.Equal(36, data.Length);
        var corners = data.Chunk(6).ToList();
        Assert.Equal((96f, 160f), (corners.Min(c => c[0]), corners.Max(c => c[0])));
        Assert.Equal((-96f, -32f), (corners.Min(c => c[1]), corners.Max(c => c[1])));
        Assert.All(corners, c => Assert.Equal((1f, 0f, 0f), (c[2], c[3], c[4])));
        // The land shows through.
        Assert.All(corners, c => Assert.InRange(c[5], 0.5f, 0.9f));
    }
}
