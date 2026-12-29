using System.Numerics;
using TerrainEditor.Editing;

namespace TerrainEditor.App;

/// <summary>
/// What stops a player walking inside a dungeon: its rooms' walls, floors and stairs, and what stands in them. What a
/// player opens or breaks to get through lets the walker through, closed or not: the editor's walk is for looking round,
/// and a sunken crypt's mud would end it at the second room.
/// </summary>
public static class DungeonSolids
{
    /// <summary>What a prefab stops a walker with.</summary>
    /// <param name="Corners">Its triangles, three corners each, in its own frame (Unity's axes), its root's scale left out.</param>
    /// <param name="RootScale">Its root's scale, for an object with none of its own.</param>
    /// <param name="GivesWay">A player gets past it in game: opens it, breaks it or mines it.</param>
    public sealed record Shape(Vector3[] Corners, Vector3 RootScale, bool GivesWay);

    /// <summary>A shape somewhere in the world.</summary>
    /// <param name="Shape">What it stops a walker with.</param>
    /// <param name="Position">Where it is, in world metres.</param>
    /// <param name="Rotation">Its turn.</param>
    /// <param name="Scale">Its scale.</param>
    public readonly record struct Placed(Shape Shape, Vector3 Position, Quaternion Rotation, Vector3 Scale);

    /// <summary>A prefab's shape from the game's files; null when it has none.</summary>
    /// <param name="read">Its colliders as read.</param>
    public static Shape? Of(GameBundles.Solids? read) => read == null ? null : new Shape(
        [.. Enumerable.Range(0, read.Corners.Length / 3).Select(i => new Vector3(read.Corners[i * 3], read.Corners[i * 3 + 1], read.Corners[i * 3 + 2]))],
        new Vector3(read.RootScale[0], read.RootScale[1], read.RootScale[2]), read.GivesWay);

    /// <summary>
    /// Whether a walker goes through an object: what a player opens, breaks or mines (doors, muddy scrap piles, ice), and
    /// what a kind of dungeon closes its openings with.
    /// </summary>
    /// <param name="prefab">The object's prefab name.</param>
    /// <param name="shape">Its shape.</param>
    public static bool LetsThrough(string prefab, Shape shape) =>
        shape.GivesWay || Dungeons.Kinds.Any(k => k.Doors.Any(d => d.Prefab == prefab));

    /// <summary>
    /// The shapes' triangles that come near a place, as one lot in the world.
    /// </summary>
    /// <param name="shapes">The shapes.</param>
    /// <param name="middle">The place.</param>
    /// <param name="reach">How far from it along each axis, in metres.</param>
    public static WalkSolids Build(IEnumerable<Placed> shapes, Vector3 middle, float reach)
    {
        Vector3 min = middle - new Vector3(reach), max = middle + new Vector3(reach);
        var corners = new List<Vector3>();
        foreach (var s in shapes)
        {
            Vector3 At(Vector3 c) => s.Position + Vector3.Transform(c * s.Scale, s.Rotation);
            var from = s.Shape.Corners;
            for (int i = 0; i + 2 < from.Length; i += 3)
            {
                Vector3 a = At(from[i]), b = At(from[i + 1]), c = At(from[i + 2]);
                Vector3 low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
                if (low.X <= max.X && low.Y <= max.Y && low.Z <= max.Z && high.X >= min.X && high.Y >= min.Y && high.Z >= min.Z)
                {
                    corners.AddRange([a, b, c]);
                }
            }
        }
        return new WalkSolids([.. corners]);
    }
}
