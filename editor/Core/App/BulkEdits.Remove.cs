using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>Deleting many objects, and replacing them by another kind.</summary>
public static partial class BulkEdits
{
    /// <summary>
    /// The objects given deleted. One that a mod links to others (a ship's part, a train's wagon) takes its whole group
    /// along. Players' graves are left, unless graves are all that is asked for.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">Its edits.</param>
    /// <param name="ids">The objects; gone ones are passed over.</param>
    public static BulkPlan Delete(WorldSave world, EditStore edits, IEnumerable<int> ids)
    {
        lock (world.Sync)
        {
            var plan = new BulkPlan(world, edits.ObjectsVersion);
            var asked = Existing(world, edits, ids).ToList();
            bool graves = asked.TrueForAll(o => o.Prefab == WorldWriter.TombstonePrefab);
            var groupOf = Groups(world, edits);
            var taken = new HashSet<int>();
            var along = new List<int>();
            foreach (var o in asked)
            {
                if (Protected(world, o) is { } kept && !(graves && kept == BulkSkip.Tombstone))
                {
                    plan.Skip(kept);
                    continue;
                }
                if (taken.Add(o.Id))
                {
                    plan.Take(o.Id, o.Prefab, o.Position);
                }
                along.AddRange(groupOf(o.Id));
            }
            foreach (var o in Existing(world, edits, along).Where(o => taken.Add(o.Id)))
            {
                plan.Take(o.Id, o.Prefab, o.Position, linked: true);
            }
            return plan;
        }
    }

    /// <summary>
    /// The objects given replaced by new ones of another kind, where they are and turned as they are, by the
    /// builders of those they replace. Those a mod links to others are left: the rest of their group would have nothing to hang on.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">Its edits.</param>
    /// <param name="ids">The objects; gone ones are passed over.</param>
    /// <param name="prefab">The new kind's prefab hash (<see cref="WorldSave.CanCreate"/>).</param>
    /// <exception cref="ArgumentException">The world cannot make objects of that kind.</exception>
    public static BulkPlan Replace(WorldSave world, EditStore edits, IEnumerable<int> ids, int prefab)
    {
        if (!Offered(world, prefab))
        {
            throw new ArgumentException($"objects of kind {prefab} cannot be made", nameof(prefab));
        }
        lock (world.Sync)
        {
            var plan = new BulkPlan(world, edits.ObjectsVersion);
            var read = Reader(world, edits);
            var groupOf = Groups(world, edits);
            foreach (var o in Existing(world, edits, ids))
            {
                BulkSkip? why = Protected(world, o) ?? (o.Prefab == prefab ? BulkSkip.Same : groupOf(o.Id).Count > 1 ? BulkSkip.Linked : null);
                if (why == null && Data(read, o.Id) is var (_, z))
                {
                    plan.Take(o.Id, o.Prefab, o.Position);
                    plan.Add.Add(new NewObject(0, prefab, z.Position, z.Rotation, 0, Data: BuilderOf(z, prefab)));
                }
                else
                {
                    plan.Skip(why ?? BulkSkip.Unread);
                }
            }
            return plan;
        }
    }

    /// <summary>
    /// Who built the piece put in an object's place: whoever built that one, nobody for a ruin's. Null leaves it to the
    /// world's chosen builder: a tree's place, or a new kind that is no building piece.
    /// </summary>
    /// <param name="was">The object replaced.</param>
    /// <param name="prefab">The new kind's prefab hash.</param>
    private static List<ObjectField>? BuilderOf(ZdoData was, int prefab)
    {
        if (PieceCatalog.Get(prefab)?.Tool == null)
        {
            return null;
        }
        long builder = was.GetLong(ObjectField.CreatorKey) ?? 0;
        return builder != 0 ? [new ObjectField("longs", ObjectField.CreatorKey, builder.ToString(System.Globalization.CultureInfo.InvariantCulture))]
            : PieceCatalog.Get(was.Prefab)?.Tool != null ? [ObjectField.NoBuilder] : null;
    }

    /// <summary>Whether many objects can be replaced by this kind: one the world can make, not the game's own bookkeeping nor a mod's data.</summary>
    /// <param name="world">The world.</param>
    /// <param name="prefab">The kind's prefab hash.</param>
    public static bool Offered(WorldSave world, int prefab) =>
        world.CanCreate(prefab) && !ModManifests.IsData(prefab) && prefab != WorldWriter.TombstonePrefab && prefab != WorldSave.LocationProxyPrefab
        && PrefabCatalog.NameOf(prefab) is { } name && !name.StartsWith('_');

    /// <summary>
    /// The objects one is linked to by its mod, itself among them (<see cref="ObjectLinks"/>, <see cref="ObjectTies"/>);
    /// just the object for one that is not. The caller holds the world's lock.
    /// </summary>
    private static Func<int, List<int>> Groups(WorldSave world, EditStore edits)
    {
        var added = edits.Added;
        var links = LinkIndex.Of(world, edits.Deleted, added);
        var tied = new Dictionary<int, List<int>>();
        var rules = ObjectTies.Current;
        if (rules.Count > 0)
        {
            var read = Reader(world, edits);
            var objects = new List<(int, ZdoData)>();
            foreach (var o in Existing(world, edits, Enumerable.Range(0, world.ObjectRefs.Count).Concat(added.Select(n => n.Id))).Where(o => !o.Terrain))
            {
                if (Data(read, o.Id) is var (_, z) && ObjectTies.HoldsAny(z, rules))
                {
                    objects.Add((o.Id, z));
                }
            }
            foreach (var (group, _) in ObjectTies.Groups(objects, rules))
            {
                foreach (int id in group)
                {
                    tied.TryAdd(id, group);
                }
            }
        }
        return id =>
        {
            if (links.Get(id) == null && !tied.ContainsKey(id))
            {
                return [id];
            }
            // A linked group can be tied to others, and the other way round: until nothing more comes along.
            var all = new List<int> { id };
            var seen = new HashSet<int> { id };
            for (int n = 0; n < all.Count; n++)
            {
                IEnumerable<int> more = links.Get(all[n]) != null ? links.Group(all[n]) : [];
                all.AddRange(more.Concat(tied.GetValueOrDefault(all[n]) ?? []).Where(seen.Add));
            }
            return all;
        };
    }
}
