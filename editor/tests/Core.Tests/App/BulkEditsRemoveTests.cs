using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Many objects deleted, or replaced by another kind, at once (BulkEdits): a mod's linked group whole, graves only when
/// asked for, builders kept. Runs alone (the manifests' rules are shared).
/// </summary>
[Collection("DataDir")]
public sealed class BulkEditsRemoveTests : ModManifestsTestBase
{
    private static int H(string key) => StableHash.Of(key);

    [Fact]
    public void DeletingSaysHowManyOfWhichKindsInHowManyZones()
    {
        using var w = new BulkWorld();
        int near = w.Add("wood_fence"), far = w.Add("wood_fence", at: w.Here + new Vector3(640, 0, 0));
        int saved = w.World.Objects.First(o => o.Prefab == Fixtures.Hash("Beech1")).Id;

        var plan = BulkEdits.Delete(w.World, w.Edits, [near, far, saved]);

        Assert.Equal([far, near, saved], plan.Remove);
        Assert.Empty(plan.Add);
        Assert.Equal((2, 1, 2), (plan.Kinds["wood_fence"], plan.Kinds["Beech1"], plan.Zones.Count));
        // Gone ones are passed over.
        w.Edits.SetDeleted([saved], true);
        Assert.True(BulkEdits.Delete(w.World, w.Edits, [saved]).Empty);
    }

    [Fact]
    public void GravesGoOnlyWhenOnlyGravesAreAsked()
    {
        using var w = new BulkWorld();
        int grave = w.Add("Player_tombstone"), fence = w.Add("wood_fence");

        var mixed = BulkEdits.Delete(w.World, w.Edits, [grave, fence]);
        Assert.Equal([fence], mixed.Remove);
        Assert.Equal(1, mixed.Skipped[BulkSkip.Tombstone]);
        Assert.Equal([grave], BulkEdits.Delete(w.World, w.Edits, [grave]).Remove);
    }

    [Fact]
    public void ALinkedGroupIsDeletedWholeAndNotReplaced()
    {
        Manifest("Vehicles", ExampleMod.Manifest);
        ModManifests.Refresh(Settings);
        using var w = new BulkWorld();
        int hull = w.Add(ExampleMod.Hull, z => z.SetInt(H(ExampleMod.IdKey), 41));
        int floor = w.Add("wood_floor", z => z.SetInt(H(ExampleMod.VehicleKey), 41)), alone = w.Add("wood_floor");
        int register = w.Add(ExampleMod.Fleet);

        var deleted = BulkEdits.Delete(w.World, w.Edits, [floor, alone, register]);
        Assert.Equal([hull, floor, alone], deleted.Remove.OrderDescending());
        Assert.Equal((1, 1), (deleted.Linked, deleted.Skipped[BulkSkip.Kept]));

        var replaced = BulkEdits.Replace(w.World, w.Edits, [floor, alone], Fixtures.Hash("wood_fence"));
        Assert.Equal([alone], replaced.Remove);
        Assert.Equal(1, replaced.Skipped[BulkSkip.Linked]);
    }

    [Fact]
    public void AReplacementStandsThereByTheSameBuilder()
    {
        using var w = new BulkWorld();
        int built = w.Add("wood_fence", z => { z.SetLong(ObjectField.CreatorKey, 42); z.Rotation = new Vector3(0, 90, 0); });
        int ruin = w.Add("wood_fence"), tree = w.Add("Beech1"), floor = w.Add("wood_floor");

        var plan = BulkEdits.Replace(w.World, w.Edits, [built, ruin, tree, floor], Fixtures.Hash("wood_floor"));

        Assert.Equal([tree, ruin, built], plan.Remove);
        Assert.Equal(1, plan.Skipped[BulkSkip.Same]);
        var (forTree, forRuin, forBuilt) = (plan.Add[0], plan.Add[1], plan.Add[2]);
        Assert.Equal(w.Here + new Vector3(1, 0, 0), forBuilt.Position);
        Assert.Equal(90, forBuilt.Rotation.Y, 1);
        // A new object, not the old one again.
        Assert.Null(forBuilt.Remakes);
        Assert.Equal("42", Assert.Single(forBuilt.Data!).Value);
        Assert.Equal(ObjectField.NoBuilder, Assert.Single(forRuin.Data!));
        // In a tree's place: the world's chosen builder, as for anything placed.
        Assert.Null(forTree.Data);
    }

    [Fact]
    public void KindsTheWorldCannotMakeAreRefused()
    {
        using var w = new BulkWorld();
        int fence = w.Add("wood_fence");

        Assert.False(BulkEdits.Offered(w.World, Fixtures.Hash("Player_tombstone")));
        Assert.False(BulkEdits.Offered(w.World, Fixtures.Hash("_ZoneCtrl")));
        Assert.True(BulkEdits.Offered(w.World, Fixtures.Hash("wood_floor")));
        Assert.Throws<ArgumentException>(() => BulkEdits.Replace(w.World, w.Edits, [fence], Fixtures.Hash("no such thing")));
    }

    /// <summary>The manifest of a made-up mod whose train names its wagons.</summary>
    private const string Trains = """{ "version": 1, "ties": [ { "name": "train", "root": "Wagons", "member": "Self", "idBytes": 4 } ] }""";

    [Fact]
    public void ATiedGroupIsDeletedWholeAndNotReplaced()
    {
        Manifest("Trains", Trains);
        ModManifests.Refresh(Settings);
        using var w = new BulkWorld();
        int train = w.Add("wood_floor", z => z.SetBytes(H("Wagons"), [1, 0, 0, 0, 2, 0, 0, 0]));
        int first = w.Add("wood_floor", z => z.SetBytes(H("Self"), [1, 0, 0, 0])), second = w.Add("wood_floor", z => z.SetBytes(H("Self"), [2, 0, 0, 0]));
        int other = w.Add("wood_floor", z => z.SetBytes(H("Self"), [3, 0, 0, 0])), alone = w.Add("wood_floor");

        Assert.Equal([train, first, second, alone], BulkEdits.Delete(w.World, w.Edits, [second, alone]).Remove.OrderDescending());

        var replaced = BulkEdits.Replace(w.World, w.Edits, [first, other, alone], Fixtures.Hash("wood_fence"));
        Assert.Equal([other, alone], replaced.Remove.OrderDescending());
        Assert.Equal(1, replaced.Skipped[BulkSkip.Linked]);
    }

    [Fact]
    public void ALinkedGroupTiedToAnotherGoesWithIt()
    {
        Manifest("Vehicles", ExampleMod.Manifest);
        Manifest("Trains", Trains);
        ModManifests.Refresh(Settings);
        using var w = new BulkWorld();
        int hull = w.Add(ExampleMod.Hull, z => z.SetInt(H(ExampleMod.IdKey), 41));
        // On the vehicle, and a train's wagon.
        int floor = w.Add("wood_floor", z => { z.SetInt(H(ExampleMod.VehicleKey), 41); z.SetBytes(H("Self"), [1, 0, 0, 0]); });
        int train = w.Add("wood_floor", z => z.SetBytes(H("Wagons"), [1, 0, 0, 0]));

        Assert.Equal([hull, floor, train], BulkEdits.Delete(w.World, w.Edits, [train]).Remove.OrderDescending());
    }

    [Fact]
    public void ATreeInAPiecesPlaceIsNobodys()
    {
        using var w = new BulkWorld();
        int built = w.Add("wood_fence", z => z.SetLong(ObjectField.CreatorKey, 42));

        var tree = Assert.Single(BulkEdits.Replace(w.World, w.Edits, [built], Fixtures.Hash("Beech1")).Add);

        Assert.Equal(Fixtures.Hash("Beech1"), tree.Prefab);
        Assert.Null(tree.Data);
    }
}
