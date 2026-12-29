using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Save;

public sealed partial class LiveSync
{
    /// <summary>
    /// How many objects one call to the game destroys, makes and moves at most (about: a zone's stay together). The game
    /// does a call in one go, standing still meanwhile, and its answer must come before the connection gives up.
    /// </summary>
    internal int PartSize { get; set; } = 2000;

    /// <summary>
    /// A call as it is sent: whole, or in parts when it is very large, none when it is empty. A zone's objects stay in
    /// one part, and an object made in the place of one destroyed is in that one's part, so a part that fails leaves no
    /// object doubled or missing between two. Objects a mod links to others are all in the first part: they name each
    /// other.
    /// </summary>
    /// <param name="world">The world the ids are of.</param>
    /// <param name="edits">The editor's deletions and new objects.</param>
    /// <param name="call">The call.</param>
    private List<Call> Parts(WorldSave world, EditStore edits, Call call)
    {
        if (call.Size <= PartSize)
        {
            return call.Empty ? [] : [call];
        }
        var byZone = new SortedDictionary<(int Linked, int X, int Z), Call>();
        Call In((int, int, int) key) => byZone.TryGetValue(key, out Call? c) ? c : byZone[key] = new Call();
        static (int, int, int) Key(bool linked, System.Numerics.Vector3 p)
        {
            var (x, z) = ChunkMath.SectorOf(p.X, p.Z);
            return linked ? (0, 0, 0) : (1, x, z);
        }
        bool Linked(int id) => id >= 0 ? world.Links.ContainsKey(id) : edits.FindAdded(id) is { } n && ObjectLinks.LinkOf(world, n) != null;
        // Where each destroyed object went, for the one made in its place.
        var placed = new Dictionary<int, (int, int, int)>();
        for (int i = 0; i < call.Destroy.Count; i++)
        {
            // The call has the saved objects first, then the editor's own.
            bool saved = i < call.DestroyIds.Count;
            int id = saved ? call.DestroyIds[i] : call.DropNew[i - call.DestroyIds.Count];
            var key = placed[id] = Key(Linked(id), call.Destroy[i].Position);
            Call part = In(key);
            part.Destroy.Add(call.Destroy[i]);
            (saved ? part.DestroyIds : part.DropNew).Add(id);
        }
        for (int i = 0; i < call.Create.Count; i++)
        {
            int id = call.CreateFor[i];
            var key = edits.FindAdded(id) is { } n && placed.TryGetValue(n.Remakes ?? n.SourceId ?? id, out var with) ? with : Key(Linked(id), call.CreateWhat[i].Position);
            Call part = In(key);
            part.Create.Add(call.Create[i]);
            part.CreateFor.Add(id);
            part.CreateWhat.Add(call.CreateWhat[i]);
            if (id >= 0)
            {
                part.RestoreIds.Add(id);
            }
        }
        for (int i = 0; i < call.Moves.Count; i++)
        {
            Call part = In(Key(false, call.Moves[i].From.Position));
            part.Moves.Add(call.Moves[i]);
            part.MoveFor.Add(call.MoveFor[i]);
        }
        var parts = new List<Call>();
        foreach (Call zone in byZone.Values)
        {
            if (parts.Count == 0 || parts[^1].Size + zone.Size > PartSize)
            {
                parts.Add(new Call());
            }
            parts[^1].Take(zone);
        }
        parts[0].Skipped.AddRange(call.Skipped);
        return parts;
    }
}
