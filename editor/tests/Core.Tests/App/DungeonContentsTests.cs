using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

using Group = TerrainEditor.App.DungeonContents.Group;

namespace WorldEditor.Tests;

/// <summary>
/// What is listed as inside a dungeon (DungeonContents): chests with what they hold, or that the game has not filled them
/// yet; loot, what can be mined and spawners; what was picked, walls and torches left out; damaged data said, not thrown.
/// </summary>
[Collection("World files")]
public class DungeonContentsTests
{
    private static readonly Vector3 At = new(10, 5000, 20);

    /// <summary>What is listed for one object with these saved bytes.</summary>
    private static List<DungeonContents.Found> Read(string prefab, byte[]? bytes) =>
        DungeonContents.Read([new(7, StableHash.Of(prefab), At, false)], i => i == 7 ? bytes : throw new InvalidOperationException("another object"));

    /// <summary>One object's saved bytes, with these whole numbers in its data.</summary>
    private static byte[] With(string prefab, params (string Key, int Value)[] values) =>
        MadeObjects.Zdo(prefab, At, z => z.IntList.AddRange(values.Select(v => (StableHash.Of(v.Key), v.Value))));

    /// <summary>A chest's saved bytes with these items.</summary>
    private static byte[] Chest(params (string Item, int Stack)[] items)
    {
        InventoryData contents = new();
        contents.Items.AddRange(items.Select(i => new InventoryData.Item { Prefab = StableHash.Of(i.Item), Stack = i.Stack }));
        return MadeObjects.Zdo("TreasureChest_sunkencrypt", At, z => z.ByteList.Add((ObjectData.ItemsKey, contents.Write())));
    }

    [Fact]
    public void AChestSaysWhatItHoldsTheSameItemsTogether()
    {
        var chest = Assert.Single(Read("TreasureChest_sunkencrypt", Chest(("IronScrap", 10), ("Amber", 2), ("IronScrap", 5), ("NoSuchItem", 1))));
        Assert.Equal((Group.Chest, 7, "TreasureChest_sunkencrypt", At), (chest.Group, chest.Index, chest.Name, chest.Position));
        Assert.Equal([new("IronScrap", 15), new("Amber", 2), new(StableHash.Of("NoSuchItem").ToString(System.Globalization.CultureInfo.InvariantCulture), 1)], chest.Items);
        Assert.Null(chest.Problem);
    }

    [Fact]
    public void AChestNotFilledYetIsNotAnEmptyOne()
    {
        Assert.Null(Assert.Single(Read("TreasureChest_sunkencrypt", null)).Items);
        Assert.Null(Assert.Single(Read("TreasureChest_sunkencrypt", With("TreasureChest_sunkencrypt"))).Items);
        // Filled once, and taken out since.
        Assert.Empty(Assert.Single(Read("TreasureChest_sunkencrypt", With("TreasureChest_sunkencrypt", ("addedDefaultItems", 1)))).Items!);
        Assert.Empty(Assert.Single(Read("TreasureChest_sunkencrypt", Chest())).Items!);
    }

    [Fact]
    public void AChestThatCannotBeReadSaysWhy()
    {
        byte[] damaged = MadeObjects.Zdo("TreasureChest_sunkencrypt", At, z => z.ByteList.Add((ObjectData.ItemsKey, [1, 2])));
        var chest = Assert.Single(Read("TreasureChest_sunkencrypt", damaged));
        Assert.Null(chest.Items);
        Assert.False(string.IsNullOrEmpty(chest.Problem));
    }

    [Fact]
    public void LootIsListedUntilItIsPicked()
    {
        var mushroom = Assert.Single(Read("Pickable_Mushroom_yellow", With("Pickable_Mushroom_yellow")));
        Assert.Equal((Group.Loot, 1, null), (mushroom.Group, mushroom.Count, mushroom.Item));
        Assert.Empty(Read("Pickable_Mushroom_yellow", With("Pickable_Mushroom_yellow", ("picked", 1))));
        // Its data damaged: listed as it stands.
        Assert.Single(Read("Pickable_Mushroom_yellow", [1, 2, 3]));
    }

    [Fact]
    public void ARandomPickupSaysTheItemTheGameChose()
    {
        var chosen = Assert.Single(Read("Pickable_SunkenCryptRandom", With("Pickable_SunkenCryptRandom", ("itemPrefab", StableHash.Of("Ruby")), ("itemStack", 2))));
        Assert.Equal((Group.Loot, "Ruby", 2), (chosen.Group, chosen.Item, chosen.Count));
        Assert.Equal("Pickable_SunkenCryptRandom", chosen.Name);
        // Not chosen yet.
        var open = Assert.Single(Read("Pickable_SunkenCryptRandom", null));
        Assert.Null(open.Item);
        Assert.Equal(1, open.Count);
    }

    [Fact]
    public void ADroppedItemCountsItsStack()
    {
        var iron = Assert.Single(Read("IronScrap", With("IronScrap", ("stack", 12))));
        Assert.Equal((Group.Loot, 12), (iron.Group, iron.Count));
        Assert.Equal(1, Assert.Single(Read("IronScrap", null)).Count);
    }

    [Fact]
    public void MudPilesAndSpawnersAreListedAndTheRestIsNot()
    {
        Assert.Equal(Group.Ore, Assert.Single(Read("mudpile2", null)).Group);
        var spawner = Assert.Single(Read("Spawner_Blob", null));
        Assert.Equal(Group.Spawner, spawner.Group);
        Assert.Equal(["Blob"], spawner.Creatures);
        Assert.Empty(Read("CastleKit_groundtorch_green", null));
        // No prefab the game knows.
        Assert.Empty(Read("NoSuchPrefab", null));
    }
}
