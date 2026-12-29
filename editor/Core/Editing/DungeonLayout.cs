using System.Numerics;

namespace TerrainEditor.Editing;

/// <summary>
/// A dungeon's rooms seen from above, level by level: worked out from where its rooms stand, as nothing in the save
/// says which level a room is on.
/// </summary>
/// <param name="Areas">What is drawn of it.</param>
/// <param name="Floors">The height of each level's floor, lowest first.</param>
public sealed record DungeonLayout(IReadOnlyList<DungeonLayout.Area> Areas, IReadOnlyList<float> Floors)
{
    /// <summary>Floors nearer than this in height are one level, in metres (a few steps up, a slope).</summary>
    private const float Storey = 3f;
    /// <summary>A dungeon that goes up and down all the way (a Frost Cave) is cut into at most this many levels.</summary>
    private const int Most = 8;
    /// <summary>Thinner than this a room is a wall that closes an opening: not drawn, in metres.</summary>
    private const float Wall = 1.5f;

    /// <summary>A floor piece where it stands.</summary>
    /// <param name="Position">Its place in the world.</param>
    /// <param name="Rotation">Its turn.</param>
    /// <param name="Min">The lowest corner of its box, in its own frame.</param>
    /// <param name="Max">The highest corner.</param>
    public readonly record struct Tile(Vector3 Position, Quaternion Rotation, Vector3 Min, Vector3 Max)
    {
        /// <summary>The height one stands on it at.</summary>
        public float Top => Position.Y + Max.Y;

        /// <summary>Its corners in the world (x, z), in order round it.</summary>
        internal Vector2[] Corners => CornersOf(Position, Rotation, Min, Max);
    }

    /// <summary>A room, or a floor piece.</summary>
    /// <param name="Name">The room's name; empty for a floor piece.</param>
    /// <param name="Level">Its level, from 0 at the bottom.</param>
    /// <param name="Corners">Its corners in the world (x, z), in order round it.</param>
    /// <param name="Entrance">A player arrives in it.</param>
    /// <param name="Low">Its lowest height, in metres.</param>
    /// <param name="High">Its highest.</param>
    public sealed record Area(string Name, int Level, IReadOnlyList<Vector2> Corners, bool Entrance, float Low, float High)
    {
        /// <summary>How big it is, in square metres.</summary>
        public float Size => Vector2.Distance(Corners[0], Corners[1]) * Vector2.Distance(Corners[1], Corners[2]);

        /// <summary>Whether a place is in it, seen from above.</summary>
        /// <param name="p">The place (x, z).</param>
        public bool Covers(Vector2 p)
        {
            bool left = false, right = false;
            for (int i = 0; i < Corners.Count; i++)
            {
                Vector2 a = Corners[i], b = Corners[(i + 1) % Corners.Count];
                float side = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
                left |= side > 1e-3f;
                right |= side < -1e-3f;
            }
            return !(left && right);
        }
    }

    /// <summary>The layout of a dungeon of the game's rooms.</summary>
    /// <param name="rooms">Its rooms.</param>
    public static DungeonLayout OfRooms(IReadOnlyList<Dungeons.Placed> rooms)
    {
        var boxes = rooms.Select(r => (Room: r, Box: Dungeons.Box(r))).Where(r => r.Box.Half.X * 2 >= Wall && r.Box.Half.Z * 2 >= Wall)
            .Select(r => (r.Room, r.Box, Low: FloorOf(r.Room, r.Box))).ToList();
        var floors = Levels(boxes.Select(b => b.Low));
        return new DungeonLayout([.. boxes.Select(b =>
        {
            var (middle, half, turn) = b.Box;
            return new Area(b.Room.Name, LevelAt(floors, b.Low), CornersOf(middle, turn, -half, half), b.Room.Room?.Entrance == true, b.Low, middle.Y + half.Y);
        })], floors);
    }

    /// <summary>A box's corners seen from above (x, z), in order round it.</summary>
    /// <param name="at">Its place in the world.</param>
    /// <param name="turn">Its turn.</param>
    /// <param name="min">Its lowest corner, in its own frame.</param>
    /// <param name="max">Its highest corner.</param>
    private static Vector2[] CornersOf(Vector3 at, Quaternion turn, Vector3 min, Vector3 max) =>
        [.. new[] { new Vector3(min.X, 0, min.Z), new Vector3(max.X, 0, min.Z), new Vector3(max.X, 0, max.Z), new Vector3(min.X, 0, max.Z) }
            .Select(c => at + Vector3.Transform(c, turn)).Select(c => new Vector2(c.X, c.Z))];

    /// <summary>A room's floor: the sill of its lowest opening (its box goes on under it), or its box's bottom without one.</summary>
    private static float FloorOf(Dungeons.Placed room, (Vector3 Center, Vector3 Half, Quaternion Rotation) box) =>
        room.Room is { Openings.Length: > 0 } r ? r.Openings.Min(o => room.At(o).Position.Y) : box.Center.Y - box.Half.Y;

    /// <summary>The layout of a dungeon built of pieces: each floor piece as big as it is.</summary>
    /// <param name="pieces">Its floor pieces.</param>
    public static DungeonLayout OfPieces(IReadOnlyList<Tile> pieces)
    {
        var floors = Levels(pieces.Select(p => p.Top));
        return new DungeonLayout([.. pieces.Select(p => new Area("", LevelAt(floors, p.Top), p.Corners, false, p.Top, p.Top + Storey))], floors);
    }

    /// <summary>The level a place is on: its room's (the lowest one, where rooms are in each other), else by its height.</summary>
    /// <param name="at">The place, in world metres.</param>
    public int LevelOf(Vector3 at)
    {
        var flat = new Vector2(at.X, at.Z);
        var room = Areas.Where(a => a.Name.Length > 0 && at.Y >= a.Low - 2 && at.Y <= a.High && a.Covers(flat)).MinBy(a => a.Low);
        // A little under a floor (a chest half sunk in it) is on it.
        return room?.Level ?? LevelAt(Floors, at.Y + 1);
    }

    /// <summary>The height most of a level's floor is at: a level may have rooms a few steps, or in a cave many, higher.</summary>
    /// <param name="level">The level.</param>
    /// <returns>Null when there is no such level.</returns>
    public float? FloorAt(int level) => Areas.Where(a => a.Level == level).GroupBy(a => MathF.Round(a.Low * 2) / 2)
        .OrderByDescending(g => g.Sum(a => a.Size)).ThenBy(g => g.Key).Select(g => (float?)g.Min(a => a.Low)).FirstOrDefault();

    /// <summary>The middle of a level seen from above, and how far across it is; the whole dungeon's when the level is empty.</summary>
    /// <param name="level">The level.</param>
    /// <returns>Null when there is nothing to see.</returns>
    public (Vector2 Middle, float Across)? Extent(int level)
    {
        var corners = Areas.Where(a => a.Level == level).SelectMany(a => a.Corners).ToList();
        if (corners.Count == 0)
        {
            return null;
        }
        Vector2 min = corners.Aggregate(Vector2.Min), max = corners.Aggregate(Vector2.Max);
        return ((min + max) / 2, MathF.Max(max.X - min.X, max.Y - min.Y));
    }

    /// <summary>The levels' floors among all the floors' heights: a new one where a floor is a storey over the last.</summary>
    private static List<float> Levels(IEnumerable<float> heights)
    {
        var sorted = heights.Order().ToList();
        var levels = new List<float>();
        if (sorted.Count == 0)
        {
            return levels;
        }
        float storey = MathF.Max(Storey, (sorted[^1] - sorted[0] + 0.1f) / Most);
        foreach (float y in sorted)
        {
            if (levels.Count == 0 || y - levels[^1] >= storey)
            {
                levels.Add(y);
            }
        }
        return levels;
    }

    /// <summary>The highest level whose floor is not over a height (0 when all are).</summary>
    private static int LevelAt(IReadOnlyList<float> floors, float y)
    {
        int level = 0;
        for (int i = 1; i < floors.Count && floors[i] <= y + 0.01f; i++)
        {
            level = i;
        }
        return level;
    }
}
