using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

/// <summary>
/// The arrow on the ground before a piece being placed, pointing out of its front (PieceFronts): a flat arrow as wide as
/// the piece asks for, turning with it. None for a piece whose front is not known.
/// </summary>
internal static class FrontArrow
{
    /// <summary>
    /// The most pieces that each get an arrow: a row of chairs or benches shows them all. Past that (a big scatter or grid)
    /// only the first piece has one, as arrows on every one would hide what is placed.
    /// </summary>
    internal const int Most = 40;

    /// <summary>How far the arrow starts from the piece's front side, and stands above the ground or the floor, in metres.</summary>
    private const float Gap = 0.15f, Lift = 0.06f;

    /// <summary>The arrow's shortest and longest length, in metres.</summary>
    private const float Shortest = 0.7f, Longest = 2.2f;

    /// <summary>A piece whose foot is this far under the ground (a cellar, a dungeon) keeps its arrow at its own foot, in metres.</summary>
    private const float Buried = 1;

    /// <summary>What stands for the box of a piece whose model is not known: half a metre each way from its place.</summary>
    private static readonly (Vector3 Min, Vector3 Max) NoModel = (new(-0.5f, 0, -0.5f), new(0.5f, 1, 0.5f));

    /// <summary>
    /// The arrows of what the Place tool shows: triangles in world metres (Unity's axes), nine points an arrow: two for its
    /// shaft, one for its head.
    /// </summary>
    /// <param name="shown">What is shown, in order.</param>
    /// <param name="box">A kind's model box in its own frame, or null while not known (<see cref="PlaceTool.ModelBox"/>).</param>
    /// <param name="ground">The ground's height at a world point (x, z).</param>
    public static List<Vector3> Of(IReadOnlyList<PlaceTool.Placement> shown, Func<string, (Vector3 Min, Vector3 Max)?> box, Func<float, float, float> ground)
    {
        var points = new List<Vector3>();
        foreach (var p in shown.Count > Most ? shown.Take(1) : shown)
        {
            Add(points, p, box, ground);
        }
        return points;
    }

    /// <summary>Adds a piece's arrow; nothing when its front is not known or is turned straight up or down.</summary>
    private static void Add(List<Vector3> into, PlaceTool.Placement p, Func<string, (Vector3 Min, Vector3 Max)?> box, Func<float, float, float> ground)
    {
        if (PieceFronts.Of(p.Name) is not { } front)
        {
            return;
        }
        var turn = BlueprintFormats.FromEuler(p.Rotation);
        var (sin, cos) = MathF.SinCos(front * MathF.PI / 180);
        var way = Vector3.Transform(new Vector3(sin, 0, cos), turn) * new Vector3(1, 0, 1);
        if (way.Length() < 0.1f)
        {
            return;
        }
        way = Vector3.Normalize(way);
        var side = new Vector3(way.Z, 0, -way.X);
        // The turned box's reach out of its front, to its sides, and down.
        var (min, max) = box(p.Name) ?? NoModel;
        float scale = p.Scale > 0 ? p.Scale : 1, reach = float.MinValue, left = float.MaxValue, right = float.MinValue, foot = float.MaxValue;
        for (int k = 0; k < 8; k++)
        {
            var c = Vector3.Transform(GlView.Corner((min, max), k) * scale, turn);
            reach = MathF.Max(reach, Vector3.Dot(c, way));
            left = MathF.Min(left, Vector3.Dot(c, side));
            right = MathF.Max(right, Vector3.Dot(c, side));
            foot = MathF.Min(foot, c.Y);
        }
        float length = Math.Clamp((right - left) * 0.6f, Shortest, Longest), half = length * 0.3f;
        var tail = p.Position + way * (reach + Gap) + side * ((left + right) / 2);
        float floor = p.Position.Y + foot;
        Vector3 At(float along, float across)
        {
            var at = tail + way * along + side * across;
            float g = ground(at.X, at.Z);
            return at with { Y = (g > floor && g < floor + Buried ? g : floor) + Lift };
        }
        float neck = length * 0.5f, shaft = half * 0.4f;
        into.AddRange([
            At(0, -shaft), At(0, shaft), At(neck, shaft), At(0, -shaft), At(neck, shaft), At(neck, -shaft),
            At(neck, -half), At(neck, half), At(length, 0),
        ]);
    }
}
