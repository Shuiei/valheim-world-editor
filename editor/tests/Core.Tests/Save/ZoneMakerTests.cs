using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimGen;
using Xunit;

using Quaternion = System.Numerics.Quaternion;
using Vector3 = System.Numerics.Vector3;

namespace WorldEditor.Tests;

/// <summary>
/// Which zones the editor generates (ZoneMaker): those not generated yet whose location it can build, the others left to
/// the game with the reason, and none in a world whose location list the game would lay out again.
/// </summary>
[Collection("World files")]
public sealed class ZoneMakerTests : WorldCreatorTestBase
{
    public ZoneMakerTests()
    {
        Fixtures.UseLocations();
    }

    /// <summary>A location's row in a world's list, in the middle of a zone.</summary>
    private static (int Hash, Vector3 Position, bool Placed) At(string kind, int x, int z, bool placed = false) => (StableHash.Of(kind), new Vector3(x * 64f, 30f, z * 64f), placed);

    private (WorldSave World, TerrainService Terrain) Fresh(string name)
    {
        WorldCreator.Create(Folder(name), name, Seed);
        var w = WorldSave.Load(Folder(name));
        return (w, new TerrainService(w));
    }

    [Fact]
    public void AWorldNeverOpenedInTheGameIsLaidOutAsTheGameWould()
    {
        var (w, terrain) = Fresh("New");
        Assert.Null(ZoneMaker.Problem(w, terrain));
        var plan = ZoneMaker.Choose(w, terrain, [(0, 0), (1, 0)]);
        Assert.True(plan.LaysOut);
        Assert.Equal(2, plan.Zones.Count + plan.LeftToGame.Count);
        var laidOut = SeedLocations.Place(terrain.Generator, SeedLocations.Which.All, cancel: TestContext.Current.CancellationToken);
        Assert.Equal(laidOut.Select(p => (StableHash.Of(p.Rule.Prefab), new Vector3(p.X, p.Y, p.Z), false)), plan.Instances);
    }

    [Fact]
    public void AListTheGameWouldLayOutAgainIsRefused()
    {
        var (w, terrain) = Fresh("Old");
        // Laid out by an older game: the current one lays it out again at its next load.
        w.Zones!.LocationsGenerated = true;
        w.Zones.LocationVersion = WorldCreator.LocationVersion - 1;
        Assert.Equal(Said.Of("generate.no.layout").English, ZoneMaker.Problem(w, terrain)?.English);
        // Generated in part without a list.
        w.Zones.LocationsGenerated = false;
        w.Zones.Generated.Add((0, 0));
        Assert.Equal(Said.Of("generate.no.layout").English, ZoneMaker.Problem(w, terrain)?.English);
        // A mod's world lays its places out itself.
        w.Zones.Generated.Clear();
        w.Rules = new WorldRules { DataInstalled = true };
        Assert.NotNull(ZoneMaker.Problem(w, terrain));
    }

    [Fact]
    public void ZonesGeneratedWaitingForAResetOrOutsideTheWorldAreNotMade()
    {
        using var t = new TempWorld();
        var w = t.Load();
        var terrain = new TerrainService(w);
        w.Zones!.Generated.Add((2, 0));
        var plan = ZoneMaker.Choose(w, terrain, [(2, 0), (3, 0), (4, 0), (400, 0), (170, 0)], new HashSet<(int X, int Z)> { (3, 0) });
        Assert.Equal(1, plan.Already);
        Assert.False(plan.LaysOut);
        Assert.Equal([(4, 0)], plan.Zones.Concat(plan.LeftToGame.Select(l => (l.X, l.Z))));
    }

    [Fact]
    public void ALocationTheEditorCannotBuildLeavesItsZoneToTheGameAndSaysWhy()
    {
        var (_, terrain) = Fresh("Why");
        var plan = ZoneMaker.Sort(terrain, [(1, 0), (2, 0), (3, 0), (4, 0), (5, 0)],
        [
            At("no_such_place", 1, 0), At("StartTemple", 2, 0), At("no_such_place", 3, 0, placed: true),
            // The only trader camps there are: the players' first find decides which one it becomes.
            At("Vendor_BlackForest", 4, 0), At("Vendor_BlackForest", 40, 0),
        ]);
        Assert.Equal([(1, ZoneMaker.Why.Unknown), (4, ZoneMaker.Why.OnlyOne)], plan.LeftToGame.Select(l => (l.X, l.Reason)));
        // Named as the rules name it, else by its number.
        Assert.Equal([StableHash.Of("no_such_place").ToString(System.Globalization.CultureInfo.InvariantCulture), "Vendor_BlackForest"], plan.LeftToGame.Select(l => l.Kind));
        // The place built before stands already: only the vegetation is made round it.
        Assert.Equal([(2, 0), (3, 0), (5, 0)], plan.Zones);
    }

    [Fact]
    public void AVillageOfRoomsIsLeftToTheGame()
    {
        // Its prefab has no interior, but a dungeon generator among its objects: the game lays its houses out.
        var (_, terrain) = Fresh("Village");
        var temple = LocationPrefabs.Get("StartTemple")!;
        Assert.Null(WorldCreator.LaidOutByTheGame(temple));
        Assert.Equal(ZoneMaker.Why.Village, WorldCreator.LaidOutByTheGame(temple with { Contents = [.. temple.Contents, new Dungeons.Content("DG_GoblinCamp", default, Quaternion.Identity, -1)] }));
        var rule = SeedLocations.RulesFor(terrain.Generator).Locations.First(l => l.Prefab == "StartTemple");
        Assert.Null(WorldCreator.LeftWhy(rule, LocationContents.None, terrain, out _));
        Assert.Equal(ZoneMaker.Why.Dungeon, WorldCreator.LeftWhy(new LocationRule { Prefab = "Crypt2" }, LocationContents.None, terrain, out _));
    }

    [Fact]
    public void WhatStandsThereAlreadyIsNotGrownOver()
    {
        using var t = new TempWorld();
        var w = t.Load();
        var terrain = new TerrainService(w);
        var plan = ZoneMaker.Choose(w, terrain, [(6, 6)]) with { Zones = [(6, 6)], LeftToGame = [] };
        var free = ZoneMaker.Make(w, terrain, new EditStore(w), plan with { Instances = [] });
        Assert.True(free.Objects > 1);
        // The whole zone under floors: the kinds that look for free ground find none.
        var edits = new EditStore(w);
        int id = 0;
        edits.AddObjects(Enumerable.Range(0, 45 * 45)
            .Select(i => new NewObject(--id, StableHash.Of("wood_floor"), new Vector3((6 * 64f) - 44f + (i % 45 * 2f), 60f, (6 * 64f) - 44f + (i / 45 * 2f)), Vector3.Zero, 0f)));
        var covered = ZoneMaker.Make(w, terrain, edits, plan with { Instances = [] });
        Assert.True(covered.Objects < free.Objects / 2, $"{covered.Objects} of {free.Objects}");
    }

    [Fact]
    public void TheEstimateIsCloseToWhatIsMade()
    {
        using var t = new TempWorld();
        var w = t.Load();
        var terrain = new TerrainService(w);
        var edits = new EditStore(w);
        var plan = ZoneMaker.Choose(w, terrain, from x in Enumerable.Range(0, 6) from z in Enumerable.Range(0, 6) select (x, z));
        var size = ZoneMaker.Estimate(w, terrain, edits, plan);
        var made = ZoneMaker.Make(w, terrain, edits, plan);
        Assert.InRange(size.Objects, made.Objects / 2, made.Objects * 2);
        Assert.True(size.Bytes > size.Objects * 10L);
        Assert.Equal(new ZoneMaker.Size(0, 0), ZoneMaker.Estimate(w, terrain, edits, plan with { Zones = [] }));
    }

    /// <summary>A world whose only location is a camp of one stone, levelled round, in the middle of zone (6, 6); nothing grows there.</summary>
    private static (WorldSave World, TerrainService Terrain, ZoneMaker.Plan Plan) WithCamp(TempWorld t)
    {
        var camp = new LocationRule
        {
            Prefab = "Camp",
            Blueprint = true,
            Contents = new LocationContents
            {
                Blueprint = "Stone",
                Blueprints = new Dictionary<string, IReadOnlyList<BlueprintPart>> { ["Stone"] = [new("Pickable_Stone", Vector3.Zero, Quaternion.Identity, Vector3.One, null, 1f)] },
                Level = new LevelArea(4f, 0f),
            },
        };
        var w = t.Load();
        w.Rules = new WorldRules { Locations = new LocationRuleSet { Locations = [camp] }, Vegetation = [] };
        return (w, new TerrainService(w), new ZoneMaker.Plan([(6, 6)], [], 0, [At("Camp", 6, 6)], false));
    }

    [Fact]
    public void TheGroundALocationLevelsIsMadeWithItsZone()
    {
        using var t = new TempWorld();
        var (w, terrain, plan) = WithCamp(t);
        var edits = new EditStore(w);
        edits.Put(WorldWriterTestHelpers.Raised(40, 40, 1f, 7));
        var made = ZoneMaker.Make(w, terrain, edits, plan);
        Assert.Equal([(6, 6)], made.Zones);
        Assert.Empty(made.LeftToGame);
        Assert.Equal((StableHash.Of("Camp"), new Vector3(6 * 64f, 30f, 6 * 64f)), Assert.Single(made.Placed));
        var objects = made.Batch.Chunks.SelectMany(c => c.Objects).Select(o => ZdoData.Parse(o)).ToList();
        Assert.Single(objects, o => o.Prefab == StableHash.Of("Pickable_Stone"));
        // Its zone's terrain object, with the ground as New world levels it round the camp.
        var ground = Assert.Single(objects, o => o.Prefab == StableHash.Of("_TerrainCompiler"));
        var zone = TerrainZone.Decode(ground.Position, ground.Prefab, ground.ByteList.Single(b => b.Key == StableHash.Of("TCData")).Value);
        var own = new Dictionary<(int X, int Z), ZoneEdit>();
        WorldCreator.Sites(terrain, w.Seed, 6, [new SeedLocations.Placed(SeedLocations.RulesFor(terrain.Generator).Locations[0], 6 * 64f, 30f, 6 * 64f)], own);
        Assert.Contains(true, own[(6, 6)].Modified);
        Assert.Equal(own[(6, 6)].Level, zone.LevelDelta);
        Assert.Equal((6, 6), (zone.ZoneX, zone.ZoneZ));
    }

    [Fact]
    public void ALocationThatWouldLevelEditedGroundIsLeftToTheGame()
    {
        using var t = new TempWorld();
        var (w, terrain, plan) = WithCamp(t);
        var edits = new EditStore(w);
        edits.Put(WorldWriterTestHelpers.Raised(6, 6, 1f, 7));
        var made = ZoneMaker.Make(w, terrain, edits, plan);
        Assert.Empty(made.Zones);
        Assert.Empty(made.Placed);
        Assert.Equal(new ZoneMaker.Left(6, 6, "Camp", ZoneMaker.Why.Unknown), Assert.Single(made.LeftToGame));
        Assert.DoesNotContain(made.Batch.Chunks.SelectMany(c => c.Objects), o => ZdoData.Parse(o).Prefab == StableHash.Of("Pickable_Stone"));
    }

    [Fact]
    public void ALargePieceStandsInTheWayAtItsSize()
    {
        using var t = new TempWorld();
        var w = t.Load();
        var terrain = new TerrainService(w);
        var plan = ZoneMaker.Choose(w, terrain, [(6, 6)]) with { Zones = [(6, 6)], LeftToGame = [], Instances = [] };
        int free = ZoneMaker.Make(w, terrain, new EditStore(w), plan).Objects;
        // Floors four times their size, 8 m apart: the whole zone under them.
        var edits = new EditStore(w);
        int id = 0;
        edits.AddObjects(Enumerable.Range(0, 12 * 12)
            .Select(i => new NewObject(--id, StableHash.Of("wood_floor"), new Vector3((6 * 64f) - 44f + (i % 12 * 8f), 60f, (6 * 64f) - 44f + (i / 12 * 8f)), Vector3.Zero, 4f)));
        int covered = ZoneMaker.Make(w, terrain, edits, plan).Objects;
        Assert.True(covered < free / 2, $"{covered} of {free}");
    }

    [Fact]
    public void ASavedObjectsScaleIsTheOneItKeeps()
    {
        static float Scale(Action<ZdoData>? fill) => PrivateMember.Call<float>(typeof(ZoneMaker), "ScaleOf", null, ZdoData.Parse(MadeObjects.Zdo("Rock_3", Vector3.Zero, fill)));
        Assert.Equal(1f, Scale(null));
        Assert.Equal(1.5f, Scale(z => z.FloatList.Add((ZdoData.ScaleScalarKey, 1.5f))));
        Assert.Equal(2f, Scale(z => z.Vec3List.Add((ZdoData.ScaleKey, new Vector3(2f, 3f, 2f)))));
    }
}
