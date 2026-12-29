using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.App;

/// <summary>What each zone of a save holds: its objects and, of those, its player-built pieces, counted with the session's edits.</summary>
internal static class ZoneCensus
{
    /// <summary>Counts the objects and the pieces per zone: the save's (deleted, vanished and terrain left out), then the objects added in the session.</summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">The session's edits (deleted and added objects).</param>
    /// <returns>Per zone, the pieces; and per zone, the objects.</returns>
    internal static (Dictionary<(int, int), int> Pieces, Dictionary<(int, int), int> Objects) Count(WorldSave world, EditStore edits)
    {
        Dictionary<(int, int), int> pieces = [], objects = [];
        foreach (Held o in Objects(world, edits).Where(o => !o.Terrain))
        {
            objects[o.Zone] = objects.GetValueOrDefault(o.Zone) + 1;
            if (o.Built)
            {
                pieces[o.Zone] = pieces.GetValueOrDefault(o.Zone) + 1;
            }
        }
        return (pieces, objects);
    }

    /// <summary>One object of a zone.</summary>
    /// <param name="Zone">The zone it is in.</param>
    /// <param name="Prefab">Its prefab hash.</param>
    /// <param name="Built">It is a player-built piece.</param>
    /// <param name="Terrain">It holds the zone's ground edits, not a thing.</param>
    internal readonly record struct Held((int X, int Z) Zone, int Prefab, bool Built, bool Terrain);

    /// <summary>
    /// Every object of the world as it is with the session's edits: the save's (deleted and vanished ones left out), then
    /// those added in the session, as the save will hold them. To be gone through with the world's lock held.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">The session's edits (deleted and added objects).</param>
    internal static IEnumerable<Held> Objects(WorldSave world, EditStore edits)
    {
        HashSet<int> deleted = edits.Deleted;
        for (int id = 0; id < world.ObjectRefs.Count; id++)
        {
            ObjectRef o = world.ObjectRefs[id];
            if (!deleted.Contains(id) && !world.Vanished.Contains(id))
            {
                yield return new Held(o.Zone, o.Prefab, o.IsPiece, o.IsTerrain);
            }
        }
        foreach (NewObject n in edits.Added)
        {
            yield return new Held(ZoneOf(n.Position), n.Prefab, IsBuilt(world, n), false);
        }
    }

    /// <summary>The zone a position lies in (as ObjectRef.Zone).</summary>
    private static (int X, int Z) ZoneOf(System.Numerics.Vector3 p) => ChunkMath.SectorOf(p.X, p.Z);

    /// <summary>
    /// Whether an added object will be a player-built piece (have a builder) once saved: a builder given in its data
    /// decides; a new one is when players build its kind (WorldSave.NewObjectBytes gives it the builder); a moved or
    /// edited one keeps its source's.
    /// </summary>
    private static bool IsBuilt(WorldSave world, NewObject n)
    {
        if (n.Data?.LastOrDefault(f => f.Section == "longs" && f.Key == ObjectField.CreatorKey) is { } given)
        {
            return given.Value is { } v && v != "0";
        }
        if (!n.Fresh && n.Raw is { } raw)
        {
            return ZdoData.Parse(raw).GetLong(ObjectField.CreatorKey) is { } creator && creator != 0;
        }
        if (!n.Fresh && n.SourceId is int s && s >= 0 && s < world.ObjectRefs.Count)
        {
            return world.ObjectRefs[s].IsPiece;
        }
        return Terrain.PieceCatalog.Get(n.Prefab)?.Tool != null;
    }
}
