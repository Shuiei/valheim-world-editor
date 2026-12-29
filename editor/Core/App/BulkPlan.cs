using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>Why a bulk edit leaves an object as it is.</summary>
public enum BulkSkip
{
    /// <summary>A dead player's grave: what they carried is in it.</summary>
    Tombstone,
    /// <summary>The game's own bookkeeping, a location (a runestone), an object that only holds a mod's data, or one off the map.</summary>
    Kept,
    /// <summary>Part of a group a mod links into one (a ship): not replaced by another kind.</summary>
    Linked,
    /// <summary>Its data cannot be read.</summary>
    Unread,
    /// <summary>It does not have what is to be changed.</summary>
    Missing,
    /// <summary>The game's files do not say its most (health, fuel, the largest stack): never guessed.</summary>
    NoMaximum,
    /// <summary>It is already as asked.</summary>
    Same,
}

/// <summary>
/// A change of many objects worked out but not made (<see cref="BulkEdits"/>): what to take away, what to put in its
/// place, and what to tell the player before it is made. Making it is one undo step.
/// </summary>
/// <param name="world">The world it was worked out from.</param>
/// <param name="version">The edits' objects as they were then (<see cref="EditStore.ObjectsVersion"/>).</param>
public sealed class BulkPlan(WorldSave world, int version)
{
    /// <summary>The objects taken away, by id: deleted ones, and the ones a changed copy stands in for.</summary>
    public List<int> Remove { get; } = [];

    /// <summary>The objects put in: changed copies (<see cref="NewObject.Remakes"/>), or new ones of another kind.</summary>
    public List<NewObject> Add { get; } = [];

    /// <summary>How many objects of each kind change, by display name.</summary>
    public Dictionary<string, int> Kinds { get; } = new(StringComparer.Ordinal);

    /// <summary>The zones the objects that change stand in.</summary>
    public HashSet<(int X, int Z)> Zones { get; } = [];

    /// <summary>How many of the objects that change came along with one asked for, being linked to it.</summary>
    public int Linked { get; private set; }

    /// <summary>Item stacks taken out or set, or texts changed (0 for the other changes).</summary>
    public int Amount { get; private set; }

    /// <summary>Item stacks given less than asked, the item's largest stack being smaller.</summary>
    public int Cut { get; private set; }

    /// <summary>The objects left as they are, by why.</summary>
    public Dictionary<BulkSkip, int> Skipped { get; } = [];

    /// <summary>The data of the objects replaced by a changed copy as they were read, to see a change since.</summary>
    private readonly Dictionary<int, byte[]> _was = [];

    /// <summary>Whether it changes nothing.</summary>
    public bool Empty => Remove.Count == 0;

    /// <summary>
    /// Whether the objects are still as they were when it was worked out: the same world, no edit since and, live, the
    /// same data (the game changes it without an edit). Else making it could bring back old data.
    /// </summary>
    /// <param name="now">The world open now.</param>
    /// <param name="edits">Its edits.</param>
    public bool Current(WorldSave now, EditStore edits)
    {
        if (now != world || edits.ObjectsVersion != version)
        {
            return false;
        }
        lock (world.Sync)
        {
            return Remove.TrueForAll(id => !world.Vanished.Contains(id))
                && (world.LiveBytes == null || _was.All(o => ObjectData.Bytes(world, edits, o.Key) is { } bytes && bytes.AsSpan().SequenceEqual(o.Value)));
        }
    }

    /// <summary>Counts an object left as it is.</summary>
    /// <param name="why">Why.</param>
    internal void Skip(BulkSkip why) => Skipped[why] = Skipped.GetValueOrDefault(why) + 1;

    /// <summary>Counts item stacks or texts changed in an object.</summary>
    /// <param name="amount">How many.</param>
    /// <param name="cut">How many of them got less than asked.</param>
    internal void Count(int amount, int cut = 0)
    {
        Amount += amount;
        Cut += cut;
    }

    /// <summary>Takes an object away.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="prefab">Its prefab hash.</param>
    /// <param name="position">Where it stands.</param>
    /// <param name="linked">It comes along with one it is linked to.</param>
    internal void Take(int id, int prefab, Vector3 position, bool linked = false)
    {
        Remove.Add(id);
        string kind = PrefabCatalog.DisplayName(prefab) ?? prefab.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Kinds[kind] = Kinds.GetValueOrDefault(kind) + 1;
        Zones.Add(ChunkMath.SectorOf(position.X, position.Z));
        Linked += linked ? 1 : 0;
    }

    /// <summary>Puts a changed copy in the place of an object taken away.</summary>
    /// <param name="id">The object's id.</param>
    /// <param name="was">Its data as read.</param>
    /// <param name="copy">The copy.</param>
    internal void Put(int id, byte[] was, NewObject copy)
    {
        _was[id] = was;
        Add.Add(copy);
    }
}
