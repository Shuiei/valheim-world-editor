namespace TerrainEditor.Editing;

internal sealed partial class DungeonDresser
{
    /// <summary>
    /// Where a cluster goes, and its own directions: along (to its right, or to its left when mirrored) and into the
    /// room. At a room's corner, along is one of the corner's walls, away from the corner.
    /// </summary>
    /// <param name="U">The spot's u: the corner, or the cluster's middle.</param>
    /// <param name="V">The spot's v.</param>
    /// <param name="Yaw">The way into the room (local yaw).</param>
    /// <param name="Side">1, or -1 when along is to the left.</param>
    /// <param name="Corner">The spot is a corner, which the cluster's middle keeps its distance from.</param>
    private readonly record struct ClusterSpot(float U, float V, float Yaw, int Side = 1, bool Corner = false)
    {
        /// <summary>The place this far along and into the room from the spot.</summary>
        public (float U, float V) At(float along, float into)
        {
            var (u, v) = Beside((U, V, Yaw), along * Side);
            return In((u, v, Yaw), into);
        }

        /// <summary>The spot of the cluster's middle: this far from the corner, or the spot itself away from one.</summary>
        public ClusterSpot Middle(float along, float into)
        {
            if (!Corner)
            {
                return this;
            }
            var (u, v) = At(along, into);
            return new ClusterSpot(u, v, Yaw, Side);
        }
    }

    /// <summary>
    /// A cluster of things that belong together, facing into the room: a camp (bedroll, fire, firewood), a meal (table,
    /// seats, food), a scribe's desk (table, chair, candles, chest), stores (crates stacked, barrels), an armoury
    /// (weapon and armour stands), an altar (statue, candles, offerings), bones (a stack, skulls, a long bone), a
    /// workshop (bench and tools). Whatever has no room is left out.
    /// </summary>
    /// <returns>False when its main piece has no room, so nothing was put.</returns>
    private bool Cluster(Frame f, string kind, ClusterSpot at) => kind switch
    {
        "camp" => ClusterCamp(f, at),
        "meal" => ClusterMeal(f, at),
        "scribe" => ClusterScribe(f, at),
        "stores" => ClusterStores(f, at),
        "armoury" => ClusterArmoury(f, at),
        "altar" => ClusterAltar(f, at),
        "bones" => ClusterBones(f, at),
        "workshop" => ClusterWorkshop(f, at),
        _ => false,
    };

    /// <summary>Whether a kind stands along a wall (the ones with long furniture) rather than across the corner.</summary>
    private static bool AlongWall(string kind) => kind is "camp" or "meal" or "scribe" or "armoury" or "workshop";

    /// <summary>
    /// The spots a kind may take at a corner: along either of its walls, the one with room past the main piece first, or
    /// across the corner, its middle 1.3 m from it.
    /// </summary>
    private static ClusterSpot[] ClusterSpots(Frame f, string kind, float u, float v, float yaw)
    {
        if (AlongWall(kind))
        {
            // Into the room is 45 degrees either side of the way out of the corner; along is then to the other side.
            ClusterSpot[] walls = [new(u, v, yaw - 45, 1, true), new(u, v, yaw + 45, -1, true)];
            return [.. walls.OrderByDescending(w => Roomy(f, w))];
        }
        var (cu, cv) = In((u, v, yaw), 1.3f);
        return [new(cu, cv, yaw)];
    }

    /// <summary>Whether the wall is clear where a group's last piece stands, 3.5 to 5 m from the corner.</summary>
    private static bool Roomy(Frame f, ClusterSpot wall)
    {
        var (u, v) = wall.At(4.2f, 0.9f);
        return f.Free(u, v, 0.8f);
    }

    /// <summary>
    /// Puts a long piece (its model's long side is its own x), keeping the floor under all of it: circles as wide as it
    /// is deep, along its length.
    /// </summary>
    /// <param name="f">The room's frame.</param>
    /// <param name="prefab">The piece.</param>
    /// <param name="at">Its middle.</param>
    /// <param name="yaw">The way it faces (local yaw), its long side across.</param>
    /// <param name="half">Half its length, metres.</param>
    /// <param name="deep">Half its depth, metres.</param>
    /// <returns>False when it has no room.</returns>
    private bool PutLong(Frame f, string prefab, (float U, float V) at, float yaw, float half, float deep)
    {
        float reach = Math.Max(0, half - deep);
        int steps = (int)MathF.Ceiling(reach / deep);
        var spots = Enumerable.Range(-steps, 2 * steps + 1).Select(i => Beside((at.U, at.V, yaw), steps == 0 ? 0 : reach * i / steps)).ToList();
        if (!spots.TrueForAll(s => f.Free(s.U, s.V, deep)) || !Put(f, prefab, at.U, at.V, yaw, 0))
        {
            return false;
        }
        foreach (var (u, v) in spots)
        {
            f.Take(u, v, deep);
        }
        return true;
    }

    /// <summary>
    /// Up to n clusters in the room's corners (the convex ones, away from doorways), each a kind from the list in
    /// turn: the secondary groups that make a room read as lived in, beside its one main feature.
    /// </summary>
    private void Clusters(Frame f, int n, params string[] kinds)
    {
        int k = 0;
        foreach (var (u, v, yaw, convex) in f.Corners().Where(c => c.Convex).OrderBy(_ => _rnd.Next()))
        {
            if (k >= n)
            {
                break;
            }
            var (cu, cv) = In((u, v, yaw), 1.3f);
            if (f.NearDoor(cu, cv, 2.4f) || !f.Free(cu, cv, 0.9f))
            {
                continue;
            }
            string kind = kinds[k % kinds.Length];
            if (Array.Exists(ClusterSpots(f, kind, u, v, yaw), at => Cluster(f, kind, at)))
            {
                k++;
            }
        }
    }
}
