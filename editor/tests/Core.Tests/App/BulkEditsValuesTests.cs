using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The values of many objects changed at once (BulkEdits): set, removed or given, repaired, filled and made another
/// player's, with what is left as it is counted by why; the values several objects share.
/// </summary>
public class BulkEditsValuesTests
{
    private static readonly int Health = StableHash.Of("health"), Fuel = StableHash.Of("fuel"), Text = StableHash.Of("text");

    [Fact]
    public void AValueGoesToTheObjectsThatHaveIt()
    {
        using var w = new BulkWorld();
        int hurt = w.Add("wood_fence", z => { z.SetFloat(Health, 10); z.SetString(Text, "kept"); });
        int already = w.Add("wood_fence", z => z.SetFloat(Health, 50));
        int without = w.Add("wood_fence");

        var plan = w.Edit(BulkEdits.SetValues([new("floats", Health, "50")]), hurt, already, without, hurt);

        Assert.Equal([hurt], plan.Remove);
        Assert.Equal((1, 1), (plan.Skipped[BulkSkip.Same], plan.Skipped[BulkSkip.Missing]));
        var copy = w.Copy(plan, hurt);
        Assert.Equal("50", ObjectData.TextOf(copy, "floats", Health));
        // The rest of it is as it was, and nothing is changed yet.
        Assert.Equal("kept", ObjectData.TextOf(copy, "strings", Text));
        Assert.Equal(w.Edits.FindAdded(hurt)!.Position, copy.Position);
        Assert.False(w.Edits.IsGone(hurt));
    }

    [Fact]
    public void AValueCanBeGivenToAllOrRemoved()
    {
        using var w = new BulkWorld();
        int with = w.Add("wood_fence", z => z.SetFloat(Health, 10)), without = w.Add("wood_fence");

        var given = w.Edit(BulkEdits.SetValues([new("floats", Health, "50", Everywhere: true)]), with, without);
        Assert.Equal([without, with], given.Remove);
        Assert.Equal("50", ObjectData.TextOf(w.Copy(given, without), "floats", Health));

        var removed = w.Edit(BulkEdits.SetValues([new("floats", Health, null)]), with, without);
        Assert.Equal([with], removed.Remove);
        Assert.Null(ObjectData.TextOf(w.Copy(removed, with), "floats", Health));
    }

    [Fact]
    public void RepairGivesFullHealthAndNeverLowersIt()
    {
        using var w = new BulkWorld();
        int hurt = w.Add("wood_fence", z => z.SetFloat(Health, 10));
        int more = w.Add("wood_fence", z => z.SetFloat(Health, 900)), whole = w.Add("wood_fence");
        int boar = w.Add("Boar", z => z.SetFloat(Health, 1));

        var plan = w.Edit(BulkEdits.Repair, hurt, more, whole, boar);

        Assert.Equal([hurt], plan.Remove);
        Assert.Equal("200", ObjectData.TextOf(w.Copy(plan, hurt), "floats", Health));
        // A creature's full health is not in the game's files as a piece's is: never guessed.
        Assert.Equal((2, 1), (plan.Skipped[BulkSkip.Same], plan.Skipped[BulkSkip.NoMaximum]));
    }

    [Fact]
    public void FillFuelFillsWhatTheGameSaysBurns()
    {
        using var w = new BulkWorld();
        int low = w.Add("piece_groundtorch_wood", z => z.SetFloat(Fuel, 0.5f)), never = w.Add("smelter");
        int full = w.Add("fire_pit", z => z.SetFloat(Fuel, 10)), wall = w.Add("wood_fence");

        var plan = w.Edit(BulkEdits.FillFuel, low, never, full, wall);

        Assert.Equal([never, low], plan.Remove);
        Assert.Equal("4", ObjectData.TextOf(w.Copy(plan, low), "floats", Fuel));
        Assert.Equal("20", ObjectData.TextOf(w.Copy(plan, never), "floats", Fuel));
        Assert.Equal((1, 1), (plan.Skipped[BulkSkip.Same], plan.Skipped[BulkSkip.NoMaximum]));
    }

    [Fact]
    public void TheBuilderGoesOnThePiecesPlayersBuild()
    {
        using var w = new BulkWorld();
        int name = StableHash.Of("creatorName");
        int fence = w.Add("wood_fence", z => z.SetLong(ObjectField.CreatorKey, 5));
        int ward = w.Add("guard_stone", z => { z.SetLong(ObjectField.CreatorKey, 5); z.SetString(name, "Old"); });
        int theirs = w.Add("wood_fence", z => z.SetLong(ObjectField.CreatorKey, 7)), tree = w.Add("Beech1");

        var plan = w.Edit(BulkEdits.SetBuilder(7, "Ada"), fence, ward, theirs, tree);

        Assert.Equal([ward, fence], plan.Remove);
        Assert.Equal(7, w.Copy(plan, fence).GetLong(ObjectField.CreatorKey));
        // Only what has a name gets the new one.
        Assert.Null(ObjectData.TextOf(w.Copy(plan, fence), "strings", name));
        Assert.Equal("Ada", ObjectData.TextOf(w.Copy(plan, ward), "strings", name));
        Assert.Equal((1, 1), (plan.Skipped[BulkSkip.Same], plan.Skipped[BulkSkip.Missing]));
    }

    [Fact]
    public void GravesTheGamesOwnObjectsAndThoseOffTheMapAreLeft()
    {
        using var w = new BulkWorld();
        int grave = w.Add("Player_tombstone", z => z.SetFloat(Health, 1));
        int bookkeeping = w.Add("_ZoneCtrl", z => z.SetFloat(Health, 1));
        // Where a mod keeps an ordinary piece for its own data.
        int far = w.Add("wood_fence", z => z.SetFloat(Health, 1), new Vector3(105000, -1000, 105000));

        var plan = w.Edit(BulkEdits.SetValues([new("floats", Health, "50")]), grave, bookkeeping, far);

        Assert.True(plan.Empty);
        Assert.Equal((1, 2), (plan.Skipped[BulkSkip.Tombstone], plan.Skipped[BulkSkip.Kept]));
        Assert.Empty(BulkEdits.Shared(w.World, w.Edits, [grave, bookkeeping, far]));
    }

    [Fact]
    public void SharedValuesSayTheirValueOrNone()
    {
        using var w = new BulkWorld();
        int a = w.Add("wood_fence", z => { z.SetFloat(Health, 50); z.SetString(Text, "one"); });
        int b = w.Add("wood_fence", z => { z.SetFloat(Health, 50); z.SetString(Text, "two"); z.SetFloat(Fuel, 3); });

        var shared = BulkEdits.Shared(w.World, w.Edits, [a, b]);

        Assert.Contains(new BulkEdits.SharedValue("floats", Health, "50", 2), shared);
        Assert.Contains(new BulkEdits.SharedValue("strings", Text, null, 2), shared);
        // What only one has comes last.
        Assert.Equal(new BulkEdits.SharedValue("floats", Fuel, "3", 1), shared[^1]);
    }

    [Fact]
    public void APlanIsOfTheWorldAsItWas()
    {
        using var w = new BulkWorld();
        int fence = w.Add("wood_fence", z => z.SetFloat(Health, 10));
        var plan = w.Edit(BulkEdits.Repair, fence);
        Assert.True(plan.Current(w.World, w.Edits));

        w.Add("wood_fence");
        Assert.False(plan.Current(w.World, w.Edits));
    }

    [Fact]
    public void ADamagedObjectIsLeft()
    {
        using var w = new BulkWorld();
        int bad = w.Add("wood_fence");
        w.Edits.AddObjects([w.Edits.FindAdded(bad)! with { Id = -900, Raw = [1, 2, 3] }]);

        var plan = w.Edit(BulkEdits.SetValues([new("floats", Health, "50", Everywhere: true)]), bad, -900, -901);

        // One that is not there at all is passed over, not counted.
        Assert.Equal([bad], plan.Remove);
        Assert.Equal(1, plan.Skipped[BulkSkip.Unread]);
    }

    [Fact]
    public void APieceTheGamesFilesDoNotNameIsNeitherRepairedNorFilled()
    {
        using var w = new BulkWorld();
        int piece = w.Add("mod_gone_piece", z => { z.SetFloat(Health, 1); z.SetFloat(Fuel, 1); });

        Assert.Equal(1, w.Edit(BulkEdits.Repair, piece).Skipped[BulkSkip.NoMaximum]);
        Assert.Equal(1, w.Edit(BulkEdits.FillFuel, piece).Skipped[BulkSkip.NoMaximum]);
    }

    [Fact]
    public void ABuilderWithoutANameLeavesTheWardNone()
    {
        using var w = new BulkWorld();
        int name = StableHash.Of("creatorName");
        int ward = w.Add("guard_stone", z => { z.SetLong(ObjectField.CreatorKey, 5); z.SetString(name, "Old"); });
        int renamed = w.Add("guard_stone", z => { z.SetLong(ObjectField.CreatorKey, 7); z.SetString(name, "Old"); });
        int same = w.Add("guard_stone", z => { z.SetLong(ObjectField.CreatorKey, 7); z.SetString(name, ""); });

        var plan = w.Edit(BulkEdits.SetBuilder(7, null), ward, renamed, same);

        Assert.Equal([renamed, ward], plan.Remove);
        Assert.Equal(7, w.Copy(plan, ward).GetLong(ObjectField.CreatorKey));
        Assert.Equal("", ObjectData.TextOf(w.Copy(plan, ward), "strings", name));
        Assert.Equal(1, plan.Skipped[BulkSkip.Same]);
    }

    [Fact]
    public void TheGroundAndPlacedLocationsAreLeft()
    {
        using var w = new BulkWorld();
        int proxy = w.Add("LocationProxy", z => z.SetFloat(Health, 1));
        int ground = w.World.ObjectRefs.FindIndex(o => o.IsTerrain);
        Assert.True(ground >= 0);

        var plan = w.Edit(BulkEdits.SetValues([new("floats", Health, "50", Everywhere: true)]), proxy, ground);

        Assert.True(plan.Empty);
        Assert.Equal(2, plan.Skipped[BulkSkip.Kept]);
    }

    [Fact]
    public void AChangedCopyInALiveWorldComesFromTheGamesObject()
    {
        using var rig = new LiveSyncRig();
        var z = new ZdoData { Prefab = rig.Tree.Prefab, Position = rig.Tree.Position };

        var live = BulkEdits.Changed(rig.Edits, rig.Sync, rig.Tree.Id, z);
        var saved = BulkEdits.Changed(rig.Edits, null, rig.Tree.Id, z);

        Assert.Equal((rig.Tree.Id, rig.Tree.Id), (live.SourceId, live.Remakes));
        Assert.Null(saved.SourceId);
        Assert.Equal(rig.Tree.Id, saved.Remakes);
    }
}
