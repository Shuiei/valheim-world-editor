using ValheimGen;
using Xunit;
using static WorldEditor.Tests.SeedLocationsSupport;

namespace WorldEditor.Tests;

/// <summary>
/// The seed's location rules as the editor reads and writes them (LocationRuleSet, the alt biomes), and the random biome
/// and biome map the layout draws from.
/// </summary>
public class SeedLocationsRulesTests
{
    [Fact]
    public void TheRulesRoundTripAndCanBeSwapped()
    {
        Fixtures.UseLocations();
        var copy = SeedLocations.Current;
        Assert.True(SeedLocations.Available);
        var again = LocationRuleSet.FromJson(copy.ToJson());
        Assert.Equal(copy.Locations.Select(l => (l.Prefab, l.Quantity, l.Biome, l.AltBiome)), again.Locations.Select(l => (l.Prefab, l.Quantity, l.Biome, l.AltBiome)));
        Assert.Equal(copy.ToJson(), again.ToJson());
        Assert.Equal("StartTemple", SeedLocations.Ordered[0].Prefab);
        // The tests' copy keeps only what the editor shows, and trimming it again changes nothing.
        Assert.All(copy.Locations, l => Assert.True(l.Prioritized != 0 && l.Enable != 0 && l.Quantity != 0, l.Prefab), throwIfEmpty: true);
        Assert.Equal(copy.ToJson(), SeedLocations.Prioritized(copy).ToJson());
    }

    [Fact]
    public void AltBiomesRoundTripWithTheRules()
    {
        var rules = new LocationRuleSet
        {
            Locations = [new LocationRule { Prefab = "MadeUpRuin", Name = "Made-up ruin" }],
            AltBiomes = [new AltBiomeRule { Name = "MadeUpMeadows", BlockLocationNames = ["Made-up ruin"] }],
        };
        var again = LocationRuleSet.FromJson(rules.ToJson());
        var alt = Assert.Single(again.AltBiomes);
        Assert.Equal("MadeUpMeadows", alt.Name);
        Assert.Equal(["Made-up ruin"], alt.BlockLocationNames);
        Assert.Equal(rules.ToJson(), again.ToJson());
        Assert.Throws<System.Text.Json.JsonException>(() => LocationRuleSet.FromJson("null"));
    }

    [Fact]
    public void ARandomBiomeIsOneOfTheSet()
    {
        ValheimGen.UnityEngine.Random.InitState(7);
        var two = Heightmap.Biome.Meadows | Heightmap.Biome.Swamp;
        for (int i = 0; i < 20; i++)
        {
            var b = SeedLocations.BiomeMap.RandomBiome(two);
            Assert.True(b is Heightmap.Biome.Meadows or Heightmap.Biome.Swamp, b.ToString());
        }
        // A single biome, or none: no draw.
        Assert.Equal(Heightmap.Biome.Plains, SeedLocations.BiomeMap.RandomBiome(Heightmap.Biome.Plains));
        Assert.Equal(Heightmap.Biome.None, SeedLocations.BiomeMap.RandomBiome(Heightmap.Biome.None));
    }

    [Fact]
    public void ABiomeTheMapHasNoPointOfGivesNoPoint()
    {
        // A rule of no biome indexed an empty list, and an unknown biome flag the list at -1: both threw, and the whole
        // layout of the seed was dropped.
        var map = new SeedLocations.BiomeMap(Seed(), true, TestContext.Current.CancellationToken);
        Assert.Null(map.RandomPoint(Heightmap.Biome.None, false));
        Assert.Null(map.RandomPoint((Heightmap.Biome)4096, true));
        Assert.NotNull(map.RandomPoint(Heightmap.Biome.Meadows, true));
    }

    // The game's walk through a set: the plains count as a biome but give the forests, the ocean is tested as the
    // meadows, and a set the walk finds nothing of gives the Mistlands.
    [Fact]
    public void TheGamesWalkGivesOtherBiomesThanTheSetsOwn()
    {
        ValheimGen.UnityEngine.Random.InitState(7);
        var three = Heightmap.Biome.Plains | Heightmap.Biome.AshLands | Heightmap.Biome.DeepNorth;
        var drawn = Enumerable.Range(0, 200).Select(_ => SeedLocations.BiomeMap.RandomBiome(three)).ToHashSet();
        // The last of the set is never drawn.
        Assert.Equal([Heightmap.Biome.BlackForest, Heightmap.Biome.AshLands], drawn.Order());
        Assert.Equal(Heightmap.Biome.Mistlands, SeedLocations.BiomeMap.RandomBiome(Heightmap.Biome.Mistlands | Heightmap.Biome.Ocean));
    }

    [Fact]
    public void ABiomeTheMapDoesNotKnowIsLacking()
    {
        var map = new SeedLocations.BiomeMap(Seed(), true, TestContext.Current.CancellationToken);
        Assert.False(map.LacksAny(Heightmap.Biome.Meadows | Heightmap.Biome.Swamp));
        Assert.True(map.LacksAny(Heightmap.Biome.Meadows | (Heightmap.Biome)4096));
    }
}
