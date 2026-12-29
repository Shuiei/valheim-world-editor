using ValheimGen;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The shapes a world rule of Expand World Data is checked against (WorldGenerator.BiomeRules.Shapes.cs): its waved
/// inner edge, sector and rectangle, its altitudes in both evaluations and its biome's own noise seed; the sea by the
/// ground's height, and a heightmap's land under the game's layout.
/// </summary>
public class WorldGeneratorRuleShapesTests
{
    /// <summary>A generator with Expand World Data installed and these world rules.</summary>
    private static WorldGenerator WithRules(WorldRules rules) => WorldGenerator.Create(new World { Seed = 12345, WorldGenVersion = 2, Rules = rules with { DataInstalled = true } });

    /// <summary>A rule for a biome everywhere (no waves), to be narrowed.</summary>
    private static BiomeRule Rule(Heightmap.Biome biome) => new() { Biome = biome, SeedBiome = biome, WiggleDistanceWidth = 0f, WiggleSectorWidth = 0f, WiggleRectangleWidth = 0f };

    /// <summary>The swamp where this rule passes, the meadows elsewhere.</summary>
    private static WorldGenerator Swamp(BiomeRule rule, bool legacy = false, bool sectors = false) =>
        WithRules(new WorldRules { World = [rule, Rule(Heightmap.Biome.Meadows)], LegacyGeneration = legacy, CheckSectors = sectors });

    [Fact]
    public void TheInnerEdgeIsWavedRoundTheMiddle()
    {
        // One swing round the world: 100 m further out in the east, 100 m nearer in the west, none in the north.
        var g = Swamp(Rule(Heightmap.Biome.Swamp) with { MinDistance = 1000f, WiggleDistanceWidth = 100f, WiggleDistanceLength = 1f });

        Assert.Equal(Heightmap.Biome.Meadows, g.GetBiome(1050f, 0f));
        Assert.Equal(Heightmap.Biome.Swamp, g.GetBiome(1150f, 0f));
        Assert.Equal(Heightmap.Biome.Swamp, g.GetBiome(-950f, 0f));
        Assert.Equal(Heightmap.Biome.Meadows, g.GetBiome(-850f, 0f));
        Assert.Equal(Heightmap.Biome.Swamp, g.GetBiome(0f, 1050f));
        Assert.Equal(Heightmap.Biome.Meadows, g.GetBiome(0f, 950f));
    }

    [Fact]
    public void ASectorIsWavedOutFromTheMiddle()
    {
        // A tenth of the circle forward 100 m out, a tenth back 300 m out.
        var waved = Rule(Heightmap.Biome.Swamp) with { MinSector = 0.25f, MaxSector = 0.5f, WiggleSectorWidth = 0.1f, WiggleSectorLength = 200f / MathF.PI };
        var g = Swamp(waved, sectors: true);

        Assert.Equal(Heightmap.Biome.Swamp, At(g, 0.2, 100));
        Assert.Equal(Heightmap.Biome.Meadows, At(g, 0.2, 300));
        Assert.Equal(Heightmap.Biome.Swamp, At(g, 0.55, 300));
        Assert.Equal(Heightmap.Biome.Meadows, At(g, 0.45, 100));
        // Turned back past the south, it is the end of the circle.
        var last = Swamp(waved with { MinSector = 0.9f, MaxSector = 1f }, sectors: true);
        Assert.Equal(Heightmap.Biome.Swamp, At(last, 0.05, 300));
        Assert.Equal(Heightmap.Biome.Meadows, At(last, 0.05, 100));

        // The biome at a part of the circle (0 the south, 0.25 the west) and a distance from the middle.
        static Heightmap.Biome At(WorldGenerator g, double turn, double distance)
        {
            double angle = (turn * 2 - 1) * Math.PI;
            return g.GetBiome((float)(distance * Math.Sin(angle)), (float)(distance * Math.Cos(angle)));
        }
    }

    [Fact]
    public void ARectanglesSidesAreWaved()
    {
        // Its east side 50 m further out 100 m to the north, 50 m nearer 100 m to the south.
        var g = Swamp(Rule(Heightmap.Biome.Swamp) with { HasRectangle = true, HalfSizeX = 500f, HalfSizeY = 200f, WiggleRectangleWidth = 50f, WiggleRectangleLength = 200f / MathF.PI });

        Assert.Equal(Heightmap.Biome.Swamp, g.GetBiome(530f, 100f));
        Assert.Equal(Heightmap.Biome.Meadows, g.GetBiome(530f, 0f));
        Assert.Equal(Heightmap.Biome.Meadows, g.GetBiome(470f, -100f));
        // The north side 50 m further out 100 m to the east, 50 m nearer 100 m to the west.
        Assert.Equal(Heightmap.Biome.Swamp, g.GetBiome(100f, 230f));
        Assert.Equal(Heightmap.Biome.Meadows, g.GetBiome(-100f, 170f));
    }

    [Fact]
    public void ABoilingRectangleHeatsFromItsNearestSide()
    {
        var hot = Rule(Heightmap.Biome.AshLands) with { HasRectangle = true, HalfSizeX = 500f, HalfSizeY = 400f, Boiling = 1f };
        // 300 m from the east side, 400 m from the north and the south.
        Assert.Equal(1f, WithRules(new WorldRules { World = [hot] }).GetAshlandsOceanGradient(200f, 0f), 4);
        // With an inner edge nearer than the side, from that edge: 60 m past it.
        Assert.Equal(0.2f, WithRules(new WorldRules { World = [hot with { MinDistance = 140f }] }).GetAshlandsOceanGradient(200f, 0f), 4);
        // Further from it than from the side: the side, 50 m away.
        Assert.Equal(50f / 300f, WithRules(new WorldRules { World = [hot with { MinDistance = 140f }] }).GetAshlandsOceanGradient(450f, 0f), 4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARulePassesWithinItsAltitudes(bool legacy)
    {
        // The ground lies from 400 m under the sea to a few hundred metres over it.
        Assert.Equal(Heightmap.Biome.Swamp, Swamp(Rule(Heightmap.Biome.Swamp) with { MinAltitude = -900f, MaxAltitude = 9000f }, legacy).GetBiome(500f, 500f));
        Assert.Equal(Heightmap.Biome.Meadows, Swamp(Rule(Heightmap.Biome.Swamp) with { MinAltitude = 8000f, MaxAltitude = 9000f }, legacy).GetBiome(500f, 500f));
        Assert.Equal(Heightmap.Biome.Meadows, Swamp(Rule(Heightmap.Biome.Swamp) with { MinAltitude = -900f, MaxAltitude = -800f }, legacy).GetBiome(500f, 500f));
    }

    [Theory]
    [InlineData(Heightmap.Biome.Swamp, "_offsetA")]
    [InlineData(Heightmap.Biome.Plains, "_offsetB")]
    [InlineData(Heightmap.Biome.BlackForest, "_offsetForest")]
    [InlineData(Heightmap.Biome.Meadows, "_offsetDetail")]
    [InlineData(Heightmap.Biome.Mistlands, "_offsetMist")]
    [InlineData(Heightmap.Biome.AshLands, "_offsetAsh")]
    [InlineData(Heightmap.Biome.DeepNorth, "_offsetNorth")]
    [InlineData(Heightmap.Biome.Mountain, "_offsetMountain")]
    [InlineData(Heightmap.Biome.Ocean, "_offsetOcean")]
    [InlineData((Heightmap.Biome)4096, "_offsetA")]
    public void ARuleWithoutASeedTakesItsBiomesOwnDraw(Heightmap.Biome biome, string draw)
    {
        var half = Rule(Heightmap.Biome.Swamp) with { Amount = 0.5f, SeedBiome = biome };
        var own = Swamp(half);
        var given = Swamp(half with { Seed = (int)(float)PrivateMember.Get(own, draw)! });

        var points = GeneratorPoints.Rings(200, 9800, 400, 24).ToList();
        Assert.Contains(points, p => own.GetBiome(p.X, p.Z) == Heightmap.Biome.Swamp);
        Assert.Contains(points, p => own.GetBiome(p.X, p.Z) == Heightmap.Biome.Meadows);
        Assert.All(points, p => Assert.Equal(given.GetBiome(p.X, p.Z), own.GetBiome(p.X, p.Z)), throwIfEmpty: true);
        // The older evaluation differs only where the noise is the limit itself.
        var legacy = Swamp(half, legacy: true);
        Assert.Contains(points, p => legacy.GetBiome(p.X, p.Z) == Heightmap.Biome.Swamp);
        Assert.Contains(points, p => legacy.GetBiome(p.X, p.Z) == Heightmap.Biome.Meadows);
    }

    [Fact]
    public void TheSeaCanBeToldByTheGroundsHeight()
    {
        var rules = WithRules(new WorldRules { World = [Rule(Heightmap.Biome.Meadows)] });
        var game = WorldGenerator.Create(new World { Seed = 12345, WorldGenVersion = 2, Rules = WorldRules.Vanilla });
        foreach (var (g, land) in ((WorldGenerator, Heightmap.Biome)[])[(rules, Heightmap.Biome.Meadows), (game, game.GetBiome(300f, 300f, -10f))])
        {
            // Every ground is under 10 000 m, none under -10 000 m.
            Assert.Equal(Heightmap.Biome.Ocean, g.GetBiome(300f, 300f, 10000f, waterAlwaysOcean: true));
            Assert.Equal(land, g.GetBiome(300f, 300f, -10000f, waterAlwaysOcean: true));
        }
    }

    [Fact]
    public void AHeightmapsLandHasTheGamesLayoutPastTheEdges()
    {
        var g = WorldGenerator.Create(new World { Seed = 12345, WorldGenVersion = 2, Rules = WorldRules.Vanilla });

        // Far to the south and far to the north, whatever the land; the sea and the mountains by its height.
        Assert.Equal(Heightmap.Biome.AshLands, g.BiomeWithLand(0f, -9800f, 0.5f));
        Assert.Equal(Heightmap.Biome.DeepNorth, g.BiomeWithLand(0f, 9800f, 0.5f));
        Assert.Equal(Heightmap.Biome.Ocean, g.BiomeWithLand(0f, 9800f, 0.02f));
        Assert.Equal(Heightmap.Biome.Ocean, g.BiomeWithLand(300f, 300f, 0f));
        Assert.Equal(Heightmap.Biome.Mountain, g.BiomeWithLand(300f, 300f, 0.5f));
    }
}
