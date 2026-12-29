using System.Numerics;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>
/// What is inside a dungeon, from its saved objects: chests and what each holds, loot on the ground, what can be mined,
/// and what makes creatures.
/// </summary>
public static class DungeonContents
{
    /// <summary>What a thing found is, in the order they are listed.</summary>
    public enum Group
    {
        /// <summary>A chest, or anything else that holds items.</summary>
        Chest,
        /// <summary>Something to pick up: a thing that grows or lies there, or an item dropped.</summary>
        Loot,
        /// <summary>Something to mine (the muddy scrap piles of a sunken crypt).</summary>
        Ore,
        /// <summary>What makes creatures: a spawn point or a nest.</summary>
        Spawner,
    }

    /// <summary>How many of an item.</summary>
    /// <param name="Name">The item.</param>
    /// <param name="Count">How many.</param>
    public readonly record struct Held(string Name, int Count);

    /// <summary>A thing found.</summary>
    /// <param name="Group">What it is.</param>
    /// <param name="Index">Its index among the area's things.</param>
    /// <param name="Name">Its prefab's name.</param>
    /// <param name="Position">Where it is, in world metres.</param>
    public sealed record Found(Group Group, int Index, string Name, Vector3 Position)
    {
        /// <summary>What a chest holds: null while the game has not filled it yet.</summary>
        public IReadOnlyList<Held>? Items { get; init; }

        /// <summary>Why what a chest holds could not be read; null when it was.</summary>
        public string? Problem { get; init; }

        /// <summary>The creatures a spawner makes one of.</summary>
        public IReadOnlyList<string> Creatures { get; init; } = [];

        /// <summary>The item there to pick up, where the game chose one of several; null: the thing's own.</summary>
        public string? Item { get; init; }

        /// <summary>How many there are to pick up: a dropped item's stack, or the item's the game chose.</summary>
        public int Count { get; init; } = 1;
    }

    /// <summary>A thing in a dungeon, as the area lists it.</summary>
    /// <param name="Index">Its index among the area's things.</param>
    /// <param name="Prefab">Its prefab's hash.</param>
    /// <param name="Position">Where it is, in world metres.</param>
    /// <param name="Piece">A player's building piece.</param>
    public readonly record struct Thing(int Index, int Prefab, Vector3 Position, bool Piece);

    /// <summary>In an object's data: it was picked (Pickable), and grows back or not.</summary>
    private static readonly int PickedKey = StableHash.Of("picked");
    /// <summary>In a dropped item's data: how many it is a stack of.</summary>
    private static readonly int StackKey = StableHash.Of("stack");

    /// <summary>In a random pickup's data: the item the game chose for it, and how many.</summary>
    private static readonly int ChosenKey = StableHash.Of("itemPrefab"), ChosenStackKey = StableHash.Of("itemStack");

    /// <summary>What is worth listing among a dungeon's things.</summary>
    /// <param name="things">Its things.</param>
    /// <param name="bytes">A thing's saved data, by its index; null when it has none.</param>
    public static List<Found> Read(IEnumerable<Thing> things, Func<int, byte[]?> bytes)
    {
        var found = new List<Found>();
        foreach (var t in things)
        {
            if (PrefabCatalog.NameOf(t.Prefab) is { } name && Of(t, name, bytes) is { } f)
            {
                found.Add(f);
            }
        }
        return found;
    }

    /// <summary>What a thing is listed as, or null when it is not listed.</summary>
    private static Found? Of(Thing t, string name, Func<int, byte[]?> bytes)
    {
        Found As(Group group) => new(group, t.Index, name, t.Position);
        if (PrefabCatalog.Details(t.Prefab) is { ContainerW: > 0 })
        {
            return Chest(As(Group.Chest), bytes);
        }
        if (PrefabCatalog.SpawnOf(t.Prefab) is { } spawn)
        {
            return As(Group.Spawner) with { Creatures = spawn.Creatures };
        }
        if (PrefabCatalog.ItemKindOf(t.Prefab) != null)
        {
            return As(Group.Loot) with { Count = Math.Max(1, Value(t.Index, StackKey, bytes)) };
        }
        return ObjectKinds.Of(name, t.Piece) switch
        {
            ObjectKind.Ore => As(Group.Ore),
            ObjectKind.Pickables when Value(t.Index, PickedKey, bytes) == 0 => Pickup(As(Group.Loot), bytes),
            _ => null,
        };
    }

    /// <summary>A pickup, with the item the game chose for it (a burial chamber's are one of several).</summary>
    private static Found Pickup(Found pickup, Func<int, byte[]?> bytes) => PrefabCatalog.NameOf(Value(pickup.Index, ChosenKey, bytes)) is { } item
        ? pickup with { Item = item, Count = Math.Max(1, Value(pickup.Index, ChosenStackKey, bytes)) } : pickup;

    /// <summary>A whole number in a thing's data; 0 when it is not there or cannot be read (logged).</summary>
    private static int Value(int index, int key, Func<int, byte[]?> bytes)
    {
        try
        {
            return bytes(index) is { } data && ZdoData.Parse(data).GetInt(key) is int v ? v : 0;
        }
        catch (Exception ex) when (CheckedReads.Damaged(ex))
        {
            Log.CaughtBrief(ex, "reading an object in a dungeon (listed as it stands)");
            return 0;
        }
    }

    /// <summary>A chest with what it holds, the same items together.</summary>
    private static Found Chest(Found chest, Func<int, byte[]?> bytes)
    {
        try
        {
            var data = bytes(chest.Index) is { } b ? ZdoData.Parse(b) : null;
            if (data?.GetBytes(ObjectData.ItemsKey) is { } items)
            {
                return chest with { Items = [.. InventoryData.Read(items).Items.GroupBy(i => i.Prefab).Select(g => new Held(PrefabCatalog.NameOf(g.Key) ?? g.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), g.Sum(i => i.Stack)))] };
            }
            // Filled once, and emptied since: no list of items is kept.
            return data?.GetInt(ObjectData.AddedDefaultItemsKey) is int filled and not 0 ? chest with { Items = [] } : chest;
        }
        catch (Exception ex) when (CheckedReads.Damaged(ex))
        {
            Log.CaughtBrief(ex, "reading a chest in a dungeon (it is listed with the problem)");
            return chest with { Problem = ex.Message };
        }
    }
}
