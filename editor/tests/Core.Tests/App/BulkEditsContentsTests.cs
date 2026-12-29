using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The items of many containers and the texts of many signs and portals changed at once (BulkEdits).
/// </summary>
public class BulkEditsContentsTests
{
    private static readonly int Text = StableHash.Of("text"), Tag = StableHash.Of("tag");

    /// <summary>The same items named for each of these containers.</summary>
    private static Dictionary<int, HashSet<string>> In(int[] chests, params string[] items) => chests.ToDictionary(c => c, _ => items.ToHashSet());

    [Fact]
    public void ItemsAreTakenOutAndTheOthersStay()
    {
        using var w = new BulkWorld();
        int two = w.AddChest(("Wood", 30), ("Coins", 9), ("Wood", 2)), none = w.AddChest(("Coins", 5)), fence = w.Add("wood_fence");

        var plan = w.Edit(BulkEdits.TakeItems(In([two, none, fence], "Wood")), two, none, fence);

        Assert.Equal([two], plan.Remove);
        Assert.Equal([("Coins", 9)], w.Items(plan, two));
        Assert.Equal((2, 2), (plan.Amount, plan.Skipped[BulkSkip.Missing]));
    }

    [Fact]
    public void StacksGetWhatIsAskedUpToTheItemsMost()
    {
        using var w = new BulkWorld();
        int chest = w.AddChest(("Wood", 3), ("Coins", 9)), same = w.AddChest(("Wood", 50));

        var plan = w.Edit(BulkEdits.SetStacks(In([chest, same], "Wood", "Coins"), 60), chest, same);

        // A stack of wood holds 50 in the game, one of coins 999.
        Assert.Equal([("Wood", 50), ("Coins", 60)], w.Items(plan, chest));
        Assert.Equal((2, 1), (plan.Amount, plan.Cut));
        Assert.Equal(1, plan.Skipped[BulkSkip.Same]);
    }

    [Fact]
    public void DamagedContentsAreLeft()
    {
        using var w = new BulkWorld();
        int chest = w.Add("piece_chest_wood", z => z.SetBytes(ObjectData.ItemsKey, [1, 2, 3]));

        var plan = w.Edit(BulkEdits.TakeItems(In([chest], "Wood")), chest);

        Assert.True(plan.Empty);
        Assert.Equal(1, plan.Skipped[BulkSkip.Unread]);
    }

    [Fact]
    public void TextsAreReplacedInSignsAndPortalsOnly()
    {
        using var w = new BulkWorld();
        int sign = w.Add("sign", z => { z.SetString(Text, "Old farm, old barn"); z.SetString(StableHash.Of("author"), "old"); });
        int portal = w.Add("portal_wood", z => z.SetString(Tag, "old"));
        // A mod shows its own text over a creature and writes it again itself.
        int boar = w.Add("Boar", z => z.SetString(Text, "old"));

        var plan = w.Edit(BulkEdits.ReplaceText("old", "new", matchCase: false), sign, portal, boar);

        Assert.Equal([portal, sign], plan.Remove);
        Assert.Equal("new farm, new barn", ObjectData.TextOf(w.Copy(plan, sign), "strings", Text));
        Assert.Equal("old", ObjectData.TextOf(w.Copy(plan, sign), "strings", StableHash.Of("author")));
        Assert.Equal("new", ObjectData.TextOf(w.Copy(plan, portal), "strings", Tag));
        Assert.Equal((2, 1), (plan.Amount, plan.Skipped[BulkSkip.Missing]));

        var exact = w.Edit(BulkEdits.ReplaceText("old", "new", matchCase: true), sign);
        Assert.Equal("Old farm, new barn", ObjectData.TextOf(w.Copy(exact, sign), "strings", Text));
        // Replaced by itself: nothing to change.
        Assert.Equal(1, w.Edit(BulkEdits.ReplaceText("old", "old", matchCase: true), portal).Skipped[BulkSkip.Same]);
    }

    [Fact]
    public void AnItemsSearchNamesTheItemItFound()
    {
        using var w = new BulkWorld();
        int chest = w.AddChest(("Wood", 30), ("FineWood", 4));

        var hits = WorldSearch.Search(w.World, w.Edits, "wood", "items").Hits;

        Assert.Equal(["FineWood", "Wood"], hits.Where(h => h.Id == chest).Select(h => h.Item).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WhatTheGamesFilesDoNotNameIsLeft()
    {
        using var w = new BulkWorld();
        int unknown = w.AddChest(("mod_gone_item", 3)), notAnItem = w.AddChest(("wood_fence", 1));
        int thing = w.Add("mod_gone_piece", z => z.SetString(Text, "old"));

        // An item of a mod no longer there is never meant, whatever is asked; one with no largest stack is not set.
        Assert.Equal(1, w.Edit(BulkEdits.TakeItems(In([unknown], "mod_gone_item")), unknown).Skipped[BulkSkip.Missing]);
        Assert.Equal(1, w.Edit(BulkEdits.SetStacks(In([notAnItem], "wood_fence"), 5), notAnItem).Skipped[BulkSkip.NoMaximum]);
        Assert.Equal(1, w.Edit(BulkEdits.ReplaceText("old", "new", matchCase: true), thing).Skipped[BulkSkip.Missing]);
    }
}
