using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>
/// Changing many objects of the world at once (a search's results, or the Inspector on several objects): each call
/// works out a <see cref="BulkPlan"/> and changes nothing. Players' graves, objects that only hold a mod's data, the
/// game's own bookkeeping and locations are left alone, and counted, whatever is asked.
/// </summary>
public static partial class BulkEdits
{
    /// <summary>Changes an object's data in place.</summary>
    /// <param name="plan">The plan, to count what was changed in the object.</param>
    /// <param name="id">The object's id.</param>
    /// <param name="z">Its data, changed here.</param>
    /// <returns>Null when it changed; else why it is left as it is.</returns>
    public delegate BulkSkip? Change(BulkPlan plan, int id, ZdoData z);

    /// <summary>An object of the world as it is now, with the edits.</summary>
    /// <param name="Id">Its id.</param>
    /// <param name="Prefab">Its prefab hash.</param>
    /// <param name="Position">Where it is saved.</param>
    /// <param name="Terrain">It holds a zone's ground, not a thing.</param>
    private readonly record struct Found(int Id, int Prefab, Vector3 Position, bool Terrain);

    /// <summary>
    /// The objects given changed by <paramref name="change"/>, each replaced by a copy of it with its new data (the
    /// same object still, in a live game that can: <see cref="Changed"/>).
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">Its edits.</param>
    /// <param name="live">What the running game has, for a live world; null offline.</param>
    /// <param name="ids">The objects; gone ones are passed over.</param>
    /// <param name="change">The change.</param>
    public static BulkPlan Edit(WorldSave world, EditStore edits, LiveSync? live, IEnumerable<int> ids, Change change)
    {
        lock (world.Sync)
        {
            var plan = new BulkPlan(world, edits.ObjectsVersion);
            var read = Reader(world, edits);
            foreach (var o in Existing(world, edits, ids))
            {
                if (Protected(world, o) is { } kept)
                {
                    plan.Skip(kept);
                }
                else if (Data(read, o.Id) is not var (bytes, z))
                {
                    plan.Skip(BulkSkip.Unread);
                }
                else if (change(plan, o.Id, z) is { } why)
                {
                    plan.Skip(why);
                }
                else
                {
                    plan.Take(o.Id, o.Prefab, o.Position);
                    plan.Put(o.Id, bytes, Changed(edits, live, o.Id, z));
                }
            }
            return plan;
        }
    }

    /// <summary>
    /// The copy that stands for an object whose data was changed, where it stands: it is that object again, not one
    /// made (<see cref="NewObject.Remakes"/>); live, it names what the game has it as, so a game that can changes the
    /// object in place, under its own id.
    /// </summary>
    /// <param name="edits">The edits.</param>
    /// <param name="live">What the running game has, for a live world; null offline.</param>
    /// <param name="id">The object's id.</param>
    /// <param name="z">Its data, changed.</param>
    public static NewObject Changed(EditStore edits, LiveSync? live, int id, ZdoData z) =>
        new(0, z.Prefab, z.Position, z.Rotation, 0, live?.SourceOf(edits, id), false, z.Serialize(), Remakes: id);

    /// <summary>The objects of these ids that are in the world now, each once, by id (saved ones as their files have them).</summary>
    private static IEnumerable<Found> Existing(WorldSave world, EditStore edits, IEnumerable<int> ids)
    {
        var deleted = edits.Deleted;
        foreach (int id in ids.Distinct().Order())
        {
            if (id >= 0)
            {
                if (id < world.ObjectRefs.Count && !deleted.Contains(id) && !world.Vanished.Contains(id))
                {
                    var o = world.ObjectRefs[id];
                    yield return new Found(id, o.Prefab, o.Position, o.IsTerrain);
                }
            }
            else if (!edits.IsGone(id) && edits.FindAdded(id) is { } n)
            {
                yield return new Found(id, n.Prefab, n.Position, false);
            }
        }
    }

    /// <summary>
    /// Why an object is never changed with others; null when it can be. One off the world's grid, where no player goes, is
    /// a mod's: some keep their data in an ordinary piece put far away.
    /// </summary>
    private static BulkSkip? Protected(WorldSave world, Found o)
    {
        if (o.Prefab == WorldWriter.TombstonePrefab)
        {
            return BulkSkip.Tombstone;
        }
        var (x, z) = ChunkMath.SectorOf(o.Position.X, o.Position.Z);
        return o.Terrain || !ChunkMath.InWorld(x, z, world.GridWidth) || o.Prefab == WorldSave.LocationProxyPrefab || ModManifests.IsData(o.Prefab)
            || PrefabCatalog.NameOf(o.Prefab)?.StartsWith('_') == true ? BulkSkip.Kept : null;
    }

    /// <summary>Reads objects' bytes by id, each file of the world once; null for an object there is no data of.</summary>
    private static Func<int, byte[]?> Reader(WorldSave world, EditStore edits)
    {
        var source = world.SourceReader();
        return id => id >= 0 ? world.ObjectBytes(id, source) : edits.FindAdded(id) is { } n ? world.NewObjectBytes(n, source) : null;
    }

    /// <summary>An object's bytes and data; null when they cannot be read (logged).</summary>
    private static (byte[] Bytes, ZdoData Z)? Data(Func<int, byte[]?> read, int id)
    {
        try
        {
            return read(id) is { } bytes ? (bytes, ZdoData.Parse(bytes)) : null;
        }
        catch (Exception ex) when (CheckedReads.Damaged(ex))
        {
            Log.CaughtBrief(ex, "reading an object to change with others (damaged: left as it is)");
            return null;
        }
    }
}
