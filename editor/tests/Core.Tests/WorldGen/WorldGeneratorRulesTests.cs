using ValheimGen;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The world generator with a world generation mod's rules (WorldGenerator.Rules.cs): the game's own values tell no
/// difference, and each setting moves what it says: the radius, the stretch, the altitude and depth, the water level,
/// the rivers and streams, the forest, the edge circles and their gaps.
/// </summary>
public class WorldGeneratorRulesTests
{
    private const int Seed = 12345;

    private static WorldGenerator Generator(WorldRules? rules = null) =>
        WorldGenerator.Create(new World { Seed = Seed, WorldGenVersion = 2, Rules = rules ?? WorldRules.Vanilla });

    private static double AshlandsGap(WorldGenerator g, float x, float z) =>
        PrivateMember.Call<double>(typeof(WorldGenerator), "AshlandsGap", g, x, z);

    /// <summary>The sea's shape is the continents' height itself (no hills, no rivers): a setting on it shows whole.</summary>
    private static float Sea(WorldGenerator g, float x, float z) => g.GetBiomeHeight(Heightmap.Biome.Ocean, x, z, out _);

    [Fact]
    public void TheRulesAreTheGeneratorsAndTellGeneratorsApart()
    {
        var plain = Generator();
        Assert.Same(WorldRules.Vanilla, plain.Rules);
        Assert.Equal(10000f, plain.WorldSize);
        Assert.Equal("", plain.Identity.Rules);
        var rules = new WorldRules { Radius = 20000f, Stretch = 2f };
        var big = Generator(rules);
        Assert.Equal(10000f, big.WorldSize);
        Assert.Equal(1000f, big.Stretched(2000f));
        Assert.NotEqual(plain.Identity, big.Identity);
        Assert.Equal(big.Identity, Generator(rules with { }).Identity);
    }

    [Fact]
    public void AStretchedWorldTwiceAsWideHasTheBiomesOfThePlainOneAtHalfTheDistance()
    {
        // Radius 20 000 m stretched by 2: every formula sees the plain world's coordinates, so the biome at (2x, 2z)
        // is the plain world's at (x, z) (the ground differs: the lakes are scanned over the wider world).
        var plain = Generator();
        var stretched = Generator(new WorldRules { Radius = 20000f, Stretch = 2f });
        var points = GeneratorPoints.Rings(200, 9800, 400, 36).ToList();
        Assert.All(points, p => Assert.Equal(plain.GetBiome(p.X, p.Z), stretched.GetBiome(2 * p.X, 2 * p.Z)), throwIfEmpty: true);
        Assert.Contains(points, p => plain.GetBiome(p.X, p.Z) == Heightmap.Biome.Plains);
    }

    [Fact]
    public void AWiderWorldKeepsLandPastTheGamesEdge()
    {
        var plain = Generator();
        var wide = Generator(new WorldRules { Radius = 20000f });
        // Past 10 500 m the plain world is the flat edge, -400 m; the wide one still has ground there.
        Assert.Equal(-400f, plain.GetHeight(0, 12000));
        Assert.NotEqual(-400f, wide.GetHeight(0, 12000));
        Assert.Equal(-400f, wide.GetHeight(0, 21000));
        Assert.Equal(20000f, wide.WorldSize);
    }

    [Fact]
    public void TheAltitudeDeltaRaisesTheContinents()
    {
        var plain = Generator();
        var raised = Generator(new WorldRules { AltitudeDelta = 10f });
        var (x, z) = GeneratorPoints.Rings(500, 3000, 500, 8).First(p => Sea(plain, p.X, p.Z) is > 35f and < 60f);
        Assert.Equal(Sea(plain, x, z) + 10f, Sea(raised, x, z), 2);
    }

    [Fact]
    public void TheDepthMultiplierDeepensTheGroundUnderTheWaterOnly()
    {
        var plain = Generator();
        var deeper = Generator(new WorldRules { WaterDepthMultiplier = 2f });
        var (x, z) = GeneratorPoints.Rings(500, 3000, 500, 8).First(p => Sea(plain, p.X, p.Z) is > 35f and < 60f);
        Assert.Equal(Sea(plain, x, z), Sea(deeper, x, z));
        var (sx, sz) = GeneratorPoints.Rings(500, 3000, 500, 8).First(p => Sea(plain, p.X, p.Z) is > 10f and < 28f);
        float under = Sea(plain, sx, sz);
        Assert.Equal((under - 30f) * 2f + 30f, Sea(deeper, sx, sz), 3);
    }

    [Theory]
    // Recorded on a dedicated server with Expand World Size 1.45 (Stretch biomes 2, nothing else), seed JkhDYs42rS: the
    // point's bits, then the game's biome. The mod divides the point by the stretch before the seed's offset is added
    // (dividing the offset too moved every biome field: these came out Mistlands, Black Forest, Ocean, Ocean).
    [InlineData(0xc600fe7e, 0xc590edec, Heightmap.Biome.BlackForest)]
    [InlineData(0xc5d8d342, 0xc54fa9ba, Heightmap.Biome.Mistlands)]
    [InlineData(0x45b894e5, 0x44d7351b, Heightmap.Biome.Mistlands)]
    [InlineData(0x45b5f566, 0xc5b0595a, Heightmap.Biome.BlackForest)]
    public void TheBiomeStretchDividesThePointNotTheSeedsOffset(uint x, uint z, Heightmap.Biome biome)
    {
        var g = WorldGenerator.Create(new World
        {
            Seed = TerrainEditor.Save.StableHash.Of("JkhDYs42rS"),
            WorldGenVersion = 2,
            Rules = new WorldRules { SizeInstalled = true, BiomeStretch = 2f },
        });
        Assert.Equal(biome, g.GetBiome(BitConverter.UInt32BitsToSingle(x), BitConverter.UInt32BitsToSingle(z)));
    }

    [Theory]
    // Recorded on a dedicated server with Expand World Size 1.45 (altitude x1.3 +4 m, water depth x1.5), seed 92HN0t50CB:
    // the point's bits, then the game's height's. The mod's float formulas are worked out in double by the game's
    // runtime and rounded once: in float each step's rounding gave -22.5, -16.971634, 71.47486, -5.5773735, 82.03393.
    [InlineData(0x4583ac4f, 0x45f5eafb, 0xc1b3ffff)]
    [InlineData(0x45392e0f, 0x46192ea7, 0xc187c5e6)]
    [InlineData(0xc582299b, 0xc589cc31, 0x428ef320)]
    [InlineData(0xc600fe7e, 0xc590edec, 0xc0b279d4)]
    [InlineData(0xc5d8d342, 0xc54fa9ba, 0x42a4115e)]
    public void TheAltitudeAndDepthTransformsRoundAsTheGameDoes(uint x, uint z, uint height)
    {
        var g = WorldGenerator.Create(new World
        {
            Seed = TerrainEditor.Save.StableHash.Of("92HN0t50CB"),
            WorldGenVersion = 2,
            Rules = new WorldRules { SizeInstalled = true, AltitudeMultiplier = 1.3f, AltitudeDelta = 4f, WaterDepthMultiplier = 1.5f },
        });
        float px = BitConverter.UInt32BitsToSingle(x), pz = BitConverter.UInt32BitsToSingle(z);
        Assert.Equal(height, BitConverter.SingleToUInt32Bits(g.GetBiomeHeight(g.GetBiome(px, pz), px, pz, out _)));
    }

    [Fact]
    public void TheDeepNorthGapsRadiusIsTheDecimalProduct()
    {
        // Expand World Size 1.47 takes 1.2 and the radius as their decimal text: 1.2 times 20 500 is 24 600 m to the bit
        // (1.45 and 1.46 handed 1.2f times the radius over, a millimetre further). On the axis the wave is 0, so the
        // edge's point 24 600 m from the circle's middle (8 200 m south) is exactly on it.
        var g = Generator(new WorldRules { SizeInstalled = true, Radius = 20500f });
        Assert.Equal(0.0, g.CreateDeepNorthGap(0f, 16400f));
    }

    [Fact]
    public void TheWaterLevelMovesTheStreamsWindow()
    {
        // The streams' start and end windows follow the water level: with the water 10 m lower (and nothing else
        // changed) other streams are laid out than at 30 m.
        var plain = Generator();
        var low = Generator(new WorldRules { WaterLevel = 20f });
        Assert.NotEmpty(plain.GetStreams());
        Assert.NotEqual(plain.GetStreams().Select(s => s.P0), low.GetStreams().Select(s => s.P0));
    }

    [Fact]
    public void RiversAndStreamsCanBeTurnedOff()
    {
        var none = Generator(new WorldRules { Rivers = false, Streams = false });
        Assert.Empty(none.GetRivers());
        Assert.Empty(none.GetStreams());
        Assert.NotEmpty(Generator().GetRivers());
    }

    [Fact]
    public void TheForestMultiplierDividesTheFactorAndZeroMeansOne()
    {
        var pos = new Vector3(1000f, 0f, -2000f);
        float plain = Generator().GetForestFactor(pos);
        Assert.Equal(plain / 2f, Generator(new WorldRules { ForestMultiplier = 2f }).GetForestFactor(pos));
        // The mod takes a multiplier of 0 as 1.
        Assert.Equal(plain, Generator(new WorldRules { ForestMultiplier = 0f }).GetForestFactor(pos));
    }

    [Fact]
    public void TheEdgeCirclesScaleWithTheRadius()
    {
        // Twice the radius: the Deep North's edge is 24 000 m from a middle 8 000 m north, so 16 000 m up the axis.
        var g = Generator(new WorldRules { Radius = 20000f });
        Assert.Equal(0.0, g.CreateDeepNorthGap(0f, 16000f), 6);
        Assert.Equal(1.0, g.CreateDeepNorthGap(0f, 16800f), 6);
        Assert.Equal(0.0, AshlandsGap(g, 0f, -16000f), 6);
        Assert.True(g.IsDeepnorth(0f, 16100f));
        Assert.False(g.IsDeepnorth(0f, 15900f));
        Assert.True(g.IsAshlands(0f, -16100f));
        Assert.False(g.IsAshlands(0f, -15900f));
    }

    [Fact]
    public void TheEdgesSwingWithTheRadius()
    {
        // Twice the radius: the edges swing 200 m out where the wave is 1 (a twentieth of a half turn off the z axis),
        // where the game's 100 m would put a point 150 m past the circle inside the Deep North.
        double a = Math.PI / 40, past = 24150.0;
        double r = -8000.0 * Math.Cos(a) + Math.Sqrt(Math.Pow(8000.0 * Math.Cos(a), 2) - (64e6 - past * past));
        float x = (float)(r * Math.Sin(a)), z = (float)(r * Math.Cos(a));
        Assert.False(Generator(new WorldRules { Radius = 20000f }).IsDeepnorth(x, z));
        Assert.True(Generator(new WorldRules { Radius = 20000f, DeepNorthWobble = 0.005f }).IsDeepnorth(x, z));
    }

    [Fact]
    public void TheEdgesSwingTheGames100MetresWhenTheirSwingDoesNotFollowTheRadius()
    {
        // Expand World Size 1.48 by default: twice the radius, but the edges swing the game's 100 m, so the point 150 m
        // past the circle where the wave is 1 is in the Deep North.
        double a = Math.PI / 40, past = 24150.0;
        double r = -8000.0 * Math.Cos(a) + Math.Sqrt(Math.Pow(8000.0 * Math.Cos(a), 2) - (64e6 - past * past));
        float x = (float)(r * Math.Sin(a)), z = (float)(r * Math.Cos(a));
        Assert.True(Generator(new WorldRules { Radius = 20000f, PoleWobbleFollowsRadius = false }).IsDeepnorth(x, z));
    }

    [Fact]
    public void TheSeaBoilsWhereTheModsMovedTheAshlandsEdge()
    {
        // Expand World Size 1.48, and Expand World Data 1.87 when it is installed: past an Ashlands' edge it moved, the
        // sea's heat starts where the biome does.
        static int Misses(WorldGenerator g)
        {
            int misses = 0;
            for (float x = -3000f; x <= 3000f; x += 250f)
            {
                for (float z = 31600f; z <= 32900f; z += 5f)
                {
                    misses += g.IsAshlands(x, z) == g.GetAshlandsOceanGradient(x, z) > 0f ? 0 : 1;
                }
            }
            return misses;
        }
        Assert.Equal(0, Misses(Generator(new WorldRules { Radius = 20000f, SizeInstalled = true })));
        Assert.Equal(0, Misses(Generator(new WorldRules { Radius = 20000f, SizeInstalled = true, DataInstalled = true })));
    }

    [Fact]
    public void TheEdgeCirclesStayTheGamesWhenNoModMovesThem()
    {
        // Expand World Size 1.47 with Expand World Data installed leaves the circles to Data.
        var g = Generator(new WorldRules { Radius = 20000f, PoleRingsFollowRadius = false, SwapPoles = true });
        Assert.True(g.IsDeepnorth(0f, 8100f));
        Assert.True(g.IsAshlands(0f, -8100f));
        Assert.Equal(0.0, g.CreateDeepNorthGap(0f, 8000f), 6);
    }

    [Fact]
    public void TheEdgeCirclesAreInTheStretchedCoordinates()
    {
        // Twice the radius stretched twice: the circles are the game's in the generator's coordinates.
        var g = Generator(new WorldRules { Radius = 20000f, Stretch = 2f });
        Assert.True(g.IsDeepnorth(0f, 8100f));
        Assert.False(g.IsDeepnorth(0f, 7900f));
        Assert.Equal(0.0, g.CreateDeepNorthGap(0f, 8000f), 6);
    }

    [Fact]
    public void SwappedPolesPutTheDeepNorthSouthAndTheAshlandsNorth()
    {
        var g = Generator(new WorldRules { SwapPoles = true });
        Assert.True(g.IsDeepnorth(0f, -8100f));
        Assert.False(g.IsDeepnorth(0f, 8100f));
        Assert.True(g.IsAshlands(0f, 8100f));
        Assert.False(g.IsAshlands(0f, -8100f));
        Assert.Equal(0.0, g.CreateDeepNorthGap(0f, -8000f), 6);
        Assert.Equal(1.0, g.CreateDeepNorthGap(0f, 8000f), 6);
        Assert.Equal(0.0, AshlandsGap(g, 0f, 8000f), 6);
    }

    [Fact]
    public void TheRingsTakeTheirOwnFractionsOfTheRadius()
    {
        // A Deep North radius of 1.0 and an Ashlands offset of 0.2: 10 000 m round a middle 4 000 m south, and 12 000 m
        // round a middle 2 000 m north.
        var g = Generator(new WorldRules { DeepNorthRadius = 1.0f, AshlandsOffset = 0.2f });
        Assert.True(g.IsDeepnorth(0f, 6100f));
        Assert.False(g.IsDeepnorth(0f, 5900f));
        Assert.Equal(0.0, g.CreateDeepNorthGap(0f, 6000f), 6);
        Assert.True(g.IsAshlands(0f, -10100f));
        Assert.False(g.IsAshlands(0f, -9900f));
        Assert.Equal(0.0, AshlandsGap(g, 0f, -10000f), 6);
    }

    [Fact]
    public void ARingsWobbleFrequencyIsItsOwnAndRounded()
    {
        var plain = Generator();
        var waved = Generator(new WorldRules { AshlandsWobbleFrequency = 39.6f });
        // Points on the Ashlands' edge circle (12 000 m round a middle 4 000 m north), 7 degrees apart: forty swings
        // differ from twenty at most of them; the Deep North keeps the game's.
        var edge = Enumerable.Range(-5, 11).Select(k => k * 7.0 * Math.PI / 180.0).Select(a => (X: (float)(12000.0 * Math.Sin(a)), Z: (float)(4000.0 - 12000.0 * Math.Cos(a)))).ToList();
        Assert.Contains(edge, p => plain.IsAshlands(p.X, p.Z) != waved.IsAshlands(p.X, p.Z));
        Assert.All(edge, p => Assert.Equal(plain.CreateDeepNorthGap(p.X, -p.Z), waved.CreateDeepNorthGap(p.X, -p.Z)), throwIfEmpty: true);
        // 39.6 is rounded to 40.
        var forty = Generator(new WorldRules { AshlandsWobbleFrequency = 40f });
        Assert.All(edge, p => Assert.Equal(forty.IsAshlands(p.X, p.Z), waved.IsAshlands(p.X, p.Z)), throwIfEmpty: true);
    }

    [Fact]
    public void TheGapsCanBeTurnedOff()
    {
        var g = Generator(new WorldRules { AshlandsGap = false, DeepNorthGap = false });
        Assert.Equal(1.0, g.CreateDeepNorthGap(0f, 8000f));
        Assert.Equal(1.0, AshlandsGap(g, 0f, -8000f));
        // The edge itself is where it was: only the ground stops sinking along it.
        Assert.True(g.IsDeepnorth(0f, 8100f));
    }
}
