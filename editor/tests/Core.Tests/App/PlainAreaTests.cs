using TerrainEditor.App;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The area a mod's tool reads while none is open (PlainArea): its edges, one height, biome and colour everywhere, and
/// the objects it was given.
/// </summary>
public class PlainAreaTests
{
    [Fact]
    public void AnAreaIsTheSameEverywhere()
    {
        var area = new PlainArea(-64, -32, 128, 96, 31.5f) { BiomeValue = 8, Colour = 0xFF112233 };

        Assert.Equal((-64f, -32f, 128f, 96f), (area.MinX, area.MinZ, area.MaxX, area.MaxZ));
        foreach (var (x, z) in ((float, float)[])[(-64, -32), (0, 0), (127.5f, 95)])
        {
            Assert.Equal(31.5f, area.GroundHeight(x, z));
            Assert.Equal(8, area.Biome(x, z));
            Assert.False(area.IsDeepNorth(x, z));
            Assert.False(area.IsAshlands(x, z));
        }
        Assert.Equal(0xFF112233, area.BiomeColor(3, 4));
        // No dirt, cultivated or paved ground, and all of it shown.
        Assert.Equal(0xFF000000, area.GroundMask(3, 4));
    }

    [Fact]
    public void ItsObjectsAreThoseItWasGiven()
    {
        IReadOnlyList<IObjectView> beds = [];
        var area = new PlainArea(0, 0, 1, 1, 0) { Objects = new Dictionary<string, IReadOnlyList<IObjectView>> { ["bed"] = beds } };

        Assert.Same(beds, area.ObjectsOf("bed"));
        Assert.Empty(area.ObjectsOf("piece_chest"));
        Assert.Equal(0, area.Biome(0, 0));
    }
}
