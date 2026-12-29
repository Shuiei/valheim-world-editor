using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimGen;
using Xunit;
using Vector3 = System.Numerics.Vector3;

namespace WorldEditor.Tests;

/// <summary>
/// The locations New world stands in its zones (WorldCreator.Sites), of a world's own location rules: none without rules,
/// one on the water, one turned to a side, its proxy's data, those left to the game, and the ground two of them change in
/// one zone.
/// </summary>
[Collection("World files")]
public class WorldCreatorSitesTests
{
    private const int Seed = 1234;

    public WorldCreatorSitesTests()
    {
        Fixtures.UseLocations();
    }

    /// <summary>The terrain of the test world under these rules.</summary>
    private static TerrainService Terrain(TempWorld w, WorldRules rules)
    {
        var world = w.Load();
        world.Rules = rules;
        return new TerrainService(world);
    }

    /// <summary>A camp of one stone, made of a blueprint, with what more its file changes.</summary>
    private static LocationRule Camp(string name, LocationContents? more = null) => new()
    {
        Prefab = name,
        Blueprint = true,
        Contents = (more ?? LocationContents.None) with
        {
            Blueprint = "Stone",
            Blueprints = new Dictionary<string, IReadOnlyList<BlueprintPart>> { ["Stone"] = [new("Pickable_Stone", Vector3.Zero, System.Numerics.Quaternion.Identity, Vector3.One, null, 1f)] },
        },
    };

    /// <summary>What New world makes of locations of these kinds at these spots, with the ground they change.</summary>
    private static List<WorldCreator.Site> Sites(TerrainService terrain, Dictionary<(int X, int Z), ZoneEdit> grounds, params (LocationRule Rule, float X, float Y, float Z)[] at) =>
        WorldCreator.Sites(terrain, Seed, 2, [.. at.Select(p => new SeedLocations.Placed(p.Rule, p.X, p.Y, p.Z))], grounds);

    [Fact]
    public void WithoutRulesThereAreNone()
    {
        using var w = new TempWorld();
        var terrain = Terrain(w, new WorldRules { Locations = new LocationRuleSet() });
        Assert.Empty(WorldCreator.Sites(terrain, Seed, 2, [new SeedLocations.Placed(Camp("Camp"), 0, 40, 0)]));
    }

    [Fact]
    public void OnesPastTheRadiusAreLeftOut()
    {
        using var w = new TempWorld();
        var camp = Camp("Camp");
        var terrain = Terrain(w, new WorldRules { Locations = new LocationRuleSet { Locations = [camp] } });
        var sites = Sites(terrain, [], (camp, 128, 40, 0), (camp, 192, 40, 0), (camp, 0, 40, -192));
        Assert.Equal((2, 0), Assert.Single(sites).Zone);
    }

    [Fact]
    public void OneSnappedToTheWaterStandsOnIt()
    {
        using var w = new TempWorld();
        var camp = Camp("Raft");
        camp.SnapToWater = 1;
        var terrain = Terrain(w, new WorldRules { Locations = new LocationRuleSet { Locations = [camp] } });
        var site = Assert.Single(Sites(terrain, [], (camp, 10, 12, 20)));
        Assert.Equal(new Vector3(10, 30, 20), site.Position);
        // Its stone and its proxy with it.
        Assert.Equal([new Vector3(10, 30, 20), new Vector3(10, 30, 20)], site.Objects!.Select(o => o.At));
    }

    [Fact]
    public void ALocationsProxyIsTurnedToASideAndGivenTheFilesData()
    {
        using var w = new TempWorld();
        int mark = StableHash.Of("mark");
        var temple = new LocationRule { Prefab = "StartTemple", Contents = new LocationContents { RandomCardinal = true, ProxyData = [new ContentField("ints", mark, "6")] } };
        var terrain = Terrain(w, new WorldRules { Locations = new LocationRuleSet { Locations = [temple] } });
        var site = Assert.Single(Sites(terrain, [], (temple, 10, 40, 20)));
        var proxy = ZdoData.Parse(site.Objects![^1].Zdo);
        Assert.Equal(StableHash.Of("LocationProxy"), proxy.Prefab);
        Assert.Contains((mark, 6), proxy.IntList);
        ValheimGen.UnityEngine.Random.RandomState was = ValheimGen.UnityEngine.Random.State;
        try
        {
            ValheimGen.UnityEngine.Random.InitState(LocationPrefabs.ZoneSeed(Seed, 0, 0));
            Assert.Equal(ValheimGen.UnityEngine.Random.Range(0, 4) * 90f, proxy.Rotation.Y, 1);
        }
        finally
        {
            ValheimGen.UnityEngine.Random.State = was;
        }
    }

    [Fact]
    public void TheGroundTwoLocationsChangeInOneZoneIsTheLaterOnesOverTheEarliers()
    {
        using var w = new TempWorld();
        var first = Camp("First", new LocationContents { Level = new LevelArea(6f, 0f), Paint = new PaintArea(3f, 0f, new Vector3(1, 0, 0), 1f) });
        var second = Camp("Second", new LocationContents { Level = new LevelArea(4f, 0f), Paint = new PaintArea(2f, 0f, new Vector3(0, 1, 0), 1f) });
        var terrain = Terrain(w, new WorldRules { Locations = new LocationRuleSet { Locations = [first, second] } });
        (LocationRule, float, float, float) at = (first, 0, 40, 0), beside = (second, 5, 40, 0);
        Dictionary<(int X, int Z), ZoneEdit> one = [], two = [], both = [];
        Sites(terrain, one, at);
        Sites(terrain, two, beside);
        Assert.Equal(2, Sites(terrain, both, at, beside).Count);

        var (earlier, later, ground) = (Assert.Single(one).Value, Assert.Single(two).Value, Assert.Single(both).Value);
        // They overlap, and each reaches where the other does not.
        Assert.Contains(Enumerable.Range(0, EditStore.Cells), i => earlier.Modified[i] && later.Modified[i]);
        Assert.Contains(Enumerable.Range(0, EditStore.Cells), i => earlier.Modified[i] && !later.Modified[i]);
        Assert.Contains(Enumerable.Range(0, EditStore.Cells), i => !earlier.Modified[i] && later.Modified[i]);
        Assert.Equal(Enumerable.Range(0, EditStore.Cells).Select(i => (earlier.Modified[i] || later.Modified[i], later.Modified[i] ? later.Level[i] : earlier.Level[i])),
            Enumerable.Range(0, EditStore.Cells).Select(i => (ground.Modified[i], ground.Level[i])));
        Assert.Equal(Enumerable.Range(0, EditStore.Cells * 4).Select(i => (later.PaintModified[i / 4] ? later : earlier).Paint[i]), ground.Paint);
        Assert.Equal(Enumerable.Range(0, EditStore.Cells).Select(i => earlier.PaintModified[i] || later.PaintModified[i]), ground.PaintModified);
    }

    [Fact]
    public void OnesTheEditorCannotBuildAreLeftToTheGame()
    {
        using var w = new TempWorld();
        var terrain = Terrain(w, WorldRules.Vanilla);
        static LocationRule Rule(LocationContents? contents, bool? blueprint = null, bool? custom = null) => new() { Prefab = "StartTemple", Blueprint = blueprint, Custom = custom, Contents = contents };
        static ZoneMaker.Why? Why(LocationRule rule, TerrainService terrain) => WorldCreator.LeftWhy(rule, rule.Contents ?? LocationContents.None, terrain, out _);
        Assert.Null(Why(Rule(null), terrain));
        // Changed contents the file's reader could not follow, or none read.
        Assert.Equal(ZoneMaker.Why.Unknown, Why(Rule(null, custom: true), terrain));
        Assert.Equal(ZoneMaker.Why.Unknown, Why(Rule(new LocationContents { LeftToGame = "why" }, custom: true), terrain));
        Assert.Null(Why(Rule(LocationContents.None, custom: true), terrain));
        Assert.Equal(ZoneMaker.Why.Unknown, Why(Rule(null, blueprint: true), terrain));
        Assert.Null(Why(Camp("Camp"), terrain));
        // The mod gives every location a random seed: none can be known.
        Assert.Equal(ZoneMaker.Why.Unknown, Why(Rule(null), Terrain(w, new WorldRules { DataInstalled = true, RandomLocations = true })));
    }
}
