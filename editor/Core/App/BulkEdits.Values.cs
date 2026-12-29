using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>The bulk changes of objects' values: set or removed as typed, and the shortcuts (repair, fuel, builder).</summary>
public static partial class BulkEdits
{
    /// <summary>The data keys the shortcuts write.</summary>
    private static readonly int HealthKey = StableHash.Of("health"), FuelKey = StableHash.Of("fuel"), CreatorNameKey = StableHash.Of("creatorName");

    /// <summary>A value to set on many objects, or to remove from them.</summary>
    /// <param name="Section">Which list it is in, as <see cref="ZdoData.Set"/> names it.</param>
    /// <param name="Key">Its data key.</param>
    /// <param name="Value">The value as text; null removes it.</param>
    /// <param name="Everywhere">Given to the objects that do not have it too; else those are left as they are.</param>
    public sealed record ValueChange(string Section, int Key, string? Value, bool Everywhere = false);

    /// <summary>Values set or removed. An object that has none of them, or has them already, is left as it is.</summary>
    /// <param name="changes">The values (<see cref="ZdoData.Valid"/> ones).</param>
    public static Change SetValues(IReadOnlyList<ValueChange> changes) => (_, _, z) =>
    {
        bool has = false, changed = false;
        foreach (var c in changes)
        {
            string? was = ObjectData.TextOf(z, c.Section, c.Key);
            if (was == null && !c.Everywhere)
            {
                continue;
            }
            has = true;
            z.Set(c.Section, c.Key, c.Value);
            changed |= ObjectData.TextOf(z, c.Section, c.Key) != was;
        }
        return changed ? null : has ? BulkSkip.Same : BulkSkip.Missing;
    };

    /// <summary>
    /// Building pieces given their full health back, as the hammer does. A piece without a health value was never hurt.
    /// One whose full health the game's files do not give (a mod's, a creature) is left.
    /// </summary>
    public static Change Repair { get; } = (_, _, z) =>
    {
        if (PrefabCatalog.Details(z.Prefab)?.WearHealth is not ({ } full and > 0))
        {
            return BulkSkip.NoMaximum;
        }
        if (!ZdoData.TryGet(z.FloatList, HealthKey, out float health) || health >= full)
        {
            return BulkSkip.Same;
        }
        z.SetFloat(HealthKey, full);
        return null;
    };

    /// <summary>
    /// Fires, torches, smelters and ovens given all the fuel they hold. Anything whose fuel the game's files do not give
    /// (it burns none, burns for ever, or is a mod's) is left.
    /// </summary>
    public static Change FillFuel { get; } = (_, _, z) =>
    {
        if (PrefabCatalog.Details(z.Prefab)?.MaxFuel is not ({ } full and > 0))
        {
            return BulkSkip.NoMaximum;
        }
        if (ZdoData.TryGet(z.FloatList, FuelKey, out float fuel) && fuel >= full)
        {
            return BulkSkip.Same;
        }
        z.SetFloat(FuelKey, full);
        return null;
    };

    /// <summary>
    /// The pieces players build made another builder's: the player the game keeps on them, and the name a ward shows.
    /// </summary>
    /// <param name="player">The builder's player id.</param>
    /// <param name="name">The builder's name; null when not known (a ward then shows none).</param>
    public static Change SetBuilder(long player, string? name) => (_, _, z) =>
    {
        if (PieceCatalog.Get(z.Prefab)?.Tool == null)
        {
            return BulkSkip.Missing;
        }
        bool named = ZdoData.TryGet(z.StringList, CreatorNameKey, out string? was);
        if (z.GetLong(ObjectField.CreatorKey) == player && (!named || was == (name ?? "")))
        {
            return BulkSkip.Same;
        }
        z.SetLong(ObjectField.CreatorKey, player);
        if (named)
        {
            z.SetString(CreatorNameKey, name ?? "");
        }
        return null;
    };

    /// <summary>A value some of many objects have.</summary>
    /// <param name="Section">Which list it is in.</param>
    /// <param name="Key">Its data key.</param>
    /// <param name="Value">The value as text; null when they have different ones.</param>
    /// <param name="Count">How many of the objects have it.</param>
    public sealed record SharedValue(string Section, int Key, string? Value, int Count);

    /// <summary>
    /// Every value the objects given have, bytes left out, with the value they share or none when they differ; the ones
    /// most of them have first, in the order the objects keep them.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">Its edits.</param>
    /// <param name="ids">The objects; gone and protected ones are passed over.</param>
    public static List<SharedValue> Shared(WorldSave world, EditStore edits, IEnumerable<int> ids)
    {
        var order = new List<(string, int)>();
        var all = new Dictionary<(string Section, int Key), (string? Value, int Count)>();
        lock (world.Sync)
        {
            var read = Reader(world, edits);
            foreach (var o in Existing(world, edits, ids).Where(o => Protected(world, o) == null))
            {
                if (Data(read, o.Id) is not var (_, z))
                {
                    continue;
                }
                foreach (var (section, key, value) in ObjectData.Texts(z))
                {
                    if (all.TryGetValue((section, key), out var kept))
                    {
                        all[(section, key)] = (kept.Value == value ? value : null, kept.Count + 1);
                    }
                    else
                    {
                        order.Add((section, key));
                        all[(section, key)] = (value, 1);
                    }
                }
            }
        }
        return [.. order.Select(k => new SharedValue(k.Item1, k.Item2, all[k].Value, all[k].Count)).OrderByDescending(v => v.Count)];
    }
}
