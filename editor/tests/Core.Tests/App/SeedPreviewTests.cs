using TerrainEditor.App;
using ValheimGen;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A seed seen before its world exists (SeedPreview): the game's generator sampled over the whole world, the land, the
/// biomes, the likely start and how far each biome is from it; scores that follow the wishes; a search that keeps the
/// best seeds.
/// </summary>
public class SeedPreviewTests
{
    [Fact]
    public void ASeedsPreviewMeasuresItsWorld()
    {
        Fixtures.UseLocations();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var p = SeedPreview.Make("abc", 128, cancel: TestContext.Current.CancellationToken);
        var took = watch.Elapsed;
        Assert.Equal(128 * 128, p.Biome.Length);
        var s = p.Stats;
        // Valheim's worlds: about a third land (the rest ocean), every biome present.
        Assert.InRange(s.Land, 0.15f, 0.7f);
        Assert.Equal(1, s.Shares.Values.Sum(), 2);
        Assert.All([Heightmap.Biome.Meadows, Heightmap.Biome.BlackForest, Heightmap.Biome.Swamp, Heightmap.Biome.Mountain, Heightmap.Biome.Plains], b => Assert.True(s.Shares[b] > 0, b.ToString()));
        // The start: the game's start temple, in Meadows near the middle.
        Assert.True(MathF.Sqrt(s.Start.X * s.Start.X + s.Start.Z * s.Start.Z) < 1500, $"start at {s.Start}");
        Assert.Equal(Heightmap.Biome.Meadows, SeedPreview.Generator("abc").GetBiome(s.Start.X, s.Start.Z));
        Assert.True(s.Distance[Heightmap.Biome.Meadows] < p.Cell, $"Meadows at {s.Distance[Heightmap.Biome.Meadows]} m");
        Assert.Null(s.Nearest);
        Assert.True(s.TempleStart);
        Assert.Null(p.Landmarks);
        Assert.True(s.Distance[Heightmap.Biome.BlackForest] < s.Distance[Heightmap.Biome.DeepNorth]);
        Assert.InRange(s.StartContinent, 0.0001f, 1);
        // Its speed, but not under coverage (CI on main), which makes it several times slower.
        if (Environment.GetEnvironmentVariable("VWE_COVERAGE") != "1")
        {
            Assert.True(took < TimeSpan.FromSeconds(20), $"took {took}");
        }
        // The same seed, the same world.
        Assert.Equal(p.Biome, SeedPreview.Make("abc", 128, cancel: TestContext.Current.CancellationToken).Biome);
        Assert.NotEqual(p.Biome, SeedPreview.Make("abd", 128, cancel: TestContext.Current.CancellationToken).Biome);
    }

    [Fact]
    public void APreviewCanShowTheBossesAndTraders()
    {
        Fixtures.UseLocations();
        var p = SeedPreview.Make("5DCcdIcuYJ", 64, parallel: true, landmarks: true, cancel: TestContext.Current.CancellationToken);
        var start = Assert.Single(p.Landmarks!, m => m.Kind == "start");
        Assert.Equal((start.X, start.Z), p.Stats.Start);
        Assert.Equal(3, p.Landmarks!.Count(m => m.Name == "Eikthyr"));
        Assert.All(p.Landmarks!.Where(m => m.Kind == "trader"), m => Assert.True(m.OneOf), throwIfEmpty: true);
        Assert.All(p.Landmarks!.Where(m => m.Kind == "boss"), m => Assert.False(m.OneOf), throwIfEmpty: true);
        // The nearest Eikthyr altar (110, 206 from the temple at 0.4, -6.9): about 239 m.
        Assert.InRange(p.Stats.Nearest!["Eikthyr"], 235, 245);
        Assert.True(p.Stats.Nearest["Haldor"] >= 1000, "Haldor keeps away from the middle");
        var wishes = new SeedPreview.Wishes(MaxHaldorDistance: 3000);
        Assert.True(wishes.NeedsLandmarks);
        Assert.False(new SeedPreview.Wishes().NeedsLandmarks);
        Assert.True(SeedPreview.Score(p.Stats, wishes) != SeedPreview.Score(p.Stats, wishes with { MaxHaldorDistance = 0 }));
    }

    [Fact]
    public void ScoresFollowTheWishesAndTheSearchKeepsTheBest()
    {
        var near = SeedPreview.Biomes.ToDictionary(b => b, _ => 500f);
        var far = SeedPreview.Biomes.ToDictionary(b => b, _ => 5000f);
        var shares = SeedPreview.Biomes.ToDictionary(b => b, _ => 0.1f);
        var same = SeedPreview.Biomes.ToDictionary(b => b, _ => true);
        var close = new SeedPreview.Stats(0.4f, shares, 0.6f, (0, 0), 1, 0.6f, near, same);
        var distant = close with { Distance = far, LandNearStart = 0.3f, StartContinent = 0.05f };
        var wishes = new SeedPreview.Wishes(MaxSwampDistance: 1500, MaxMountainDistance: 2000);
        Assert.True(SeedPreview.Score(close, wishes) > SeedPreview.Score(distant, wishes));
        Assert.True(SeedPreview.Score(close with { Land = 0.2f }, wishes with { MinLand = 0.35f }) < SeedPreview.Score(close, wishes with { MinLand = 0.35f }));
        Assert.Equal(10, SeedPreview.RandomSeed().Length);
        int told = 0;
        var found = SeedPreview.Search(wishes, 6, 3, size: 48, progress: (done, total) => Interlocked.Exchange(ref told, done), cancel: TestContext.Current.CancellationToken);
        Assert.Equal(3, found.Count);
        Assert.Equal(6, told);
        Assert.True(found[0].Score >= found[1].Score && found[1].Score >= found[2].Score);
        // Results are kept light (no generator or biome map: made again when one is looked at).
        Assert.All(found, f => Assert.True(f.Preview.Generator == null && f.Preview.Layout == null), throwIfEmpty: true);
        // Stopped at once: what was found so far (nothing), no error.
        Assert.Empty(SeedPreview.Search(wishes, 50, 3, cancel: new CancellationToken(true)));
    }

    /// <summary>A preview's figures with nothing that scores but these distances to the traders and bosses.</summary>
    private static SeedPreview.Stats Bare(Dictionary<string, float>? nearest = null)
    {
        var distance = SeedPreview.Biomes.ToDictionary(b => b, _ => 500f);
        return new SeedPreview.Stats(0.5f, new Dictionary<Heightmap.Biome, float>(), 0, (0, 0), 0, 0, distance, new Dictionary<Heightmap.Biome, bool>(), nearest);
    }

    [Fact]
    public void ADistanceScoresByHowFarWithinTheWishItIs()
    {
        var none = new SeedPreview.Wishes(BigStartLand: false, LandAroundStart: false);
        Assert.Equal(0, SeedPreview.Score(Bare(), none));
        // Half way of what is wished: 1 and half more.
        Assert.Equal(1.5f, SeedPreview.Score(Bare(), none with { MaxSwampDistance = 1000 }), 4);
        // A trader half as far again as wished takes half off.
        Assert.Equal(1f, SeedPreview.Score(Bare(new() { ["Haldor"] = 1500 }), none with { MaxSwampDistance = 1000, MaxHaldorDistance = 1000 }), 4);
        // One the world has nowhere takes 2 off; a score never goes under 0.
        Assert.Equal(1f, SeedPreview.Score(Bare([]), none with { MaxSwampDistance = 1000, MaxPlainsDistance = 1000, MaxHildirDistance = 1000 }), 4);
        Assert.Equal(0, SeedPreview.Score(Bare([]), none with { MaxHildirDistance = 1000 }));
    }

    [Fact]
    public void TheEarlyBossesScoreTogether()
    {
        var wishes = new SeedPreview.Wishes(BigStartLand: false, LandAroundStart: false, MaxBossDistance: 1000);
        var near = SeedPreview.EarlyBosses.ToDictionary(b => b, _ => 500f);
        Assert.Equal(1.5f, SeedPreview.Score(Bare(near), wishes), 4);
        // One of the five nowhere: (4 x 1.5 - 2) / 5.
        near.Remove("Moder");
        Assert.Equal(0.8f, SeedPreview.Score(Bare(near), wishes), 4);
    }

    [Fact]
    public void BiomesOnTheStartsLandScoreButTheAshlandsAndDeepNorth()
    {
        var stats = Bare() with
        {
            SameLand = new Dictionary<Heightmap.Biome, bool>
            {
                [Heightmap.Biome.Meadows] = true,
                [Heightmap.Biome.BlackForest] = true,
                [Heightmap.Biome.Swamp] = false,
                [Heightmap.Biome.AshLands] = true,
                [Heightmap.Biome.DeepNorth] = true,
            },
        };
        Assert.Equal(0.5f, SeedPreview.Score(stats, new SeedPreview.Wishes(BigStartLand: false, LandAroundStart: false, BiomesOnStartLand: true)), 4);
    }

    [Fact]
    public void ASampleIsTheGeneratorsBiomeAndHeightAtEachCellsMiddle()
    {
        var gen = SeedPreview.Generator("abc");
        var (biome, height) = SeedPreview.Sample(gen, 0f, 0f, 100f, 3, 2, parallel: false, TestContext.Current.CancellationToken);

        Assert.Equal((6, 6), (biome.Length, height.Length));
        for (int k = 0; k < 6; k++)
        {
            float x = (k % 3 + 0.5f) * 100, z = (k / 3 + 0.5f) * 100;
            var b = gen.GetBiome(x, z);
            float ground = gen.GetBiomeHeight(b, x, z, out _);
            Assert.Equal(ground, height[k]);
            // Ground more than a metre under water is the sea, three in a Swamp.
            bool sea = ground < gen.Rules.WaterLevel - (b == Heightmap.Biome.Swamp ? 3 : 1);
            Assert.Equal(sea ? SeedPreview.Ocean : (byte)Array.IndexOf(SeedPreview.Biomes, b), biome[k]);
        }
    }
}
