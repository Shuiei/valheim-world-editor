using System.Numerics;

namespace TerrainEditor.Editing;

// How alike two pieces are: what is solid where, seen from six sides, and where their snap points are.
public static partial class PieceMirror
{
    /// <summary>Rays along each side of a piece's box, for one of its six faces: the square of this many.</summary>
    private const int Rays = 10;

    /// <summary>Two surfaces this far apart (metres) under one ray count as wholly different.</summary>
    private const float Apart = 0.25f;

    /// <summary>Snap points this close (metres) are the same.</summary>
    private const float SameSnap = 0.06f;

    /// <summary>How much snap points that do not match weigh, beside the shape.</summary>
    private const float SnapWeight = 0.25f;

    /// <summary>
    /// How different a piece is from another once flipped or turned: 0 the same, 1 or more nothing alike. The colliders are
    /// compared as seen from six sides (how deep each ray goes), the snap points by their places.
    /// </summary>
    /// <param name="piece">The piece.</param>
    /// <param name="other">The one it should look like.</param>
    /// <param name="move">The other's frame to the piece's, for a direction (a flip or a turn about the upright axis).</param>
    /// <param name="from">The point of the piece it is moved about.</param>
    /// <param name="to">The point of the other that lies there.</param>
    internal static float Differ(Hammer.Data piece, Hammer.Data other, Func<Vector3, Vector3> move, Vector3 from, Vector3 to)
    {
        float snaps = SnapWeight * SnapsOff(piece, other, move, from, to);
        // The box both fill, about the point they share, in the other's frame.
        var corners = other.Colliders.SelectMany(Corners).Select(v => Vector3.Abs(v - to) with { Y = v.Y }).ToList();
        // Reflecting twice is where it was: the piece's corners come to the other's frame by the same flip, and a turn's
        // box about the axis is as wide either way.
        corners.AddRange(piece.Colliders.SelectMany(Corners).Select(v => Vector3.Abs(move(v - from)) with { Y = v.Y }));
        if (corners.Count == 0)
        {
            return snaps;
        }
        float low = corners.Min(c => c.Y), high = corners.Max(c => c.Y);
        var half = new Vector3(corners.Max(c => c.X), (high - low) / 2, corners.Max(c => c.Z));
        var middle = new Vector3(0, (high + low) / 2, 0);
        float off = 0;
        int seen = 0;
        foreach (var (o, d) in RaysAt(middle, half))
        {
            float? a = Depth(piece.Colliders, from + move(o), move(d)), b = Depth(other.Colliders, to + o, d);
            if (a == null && b == null)
            {
                continue;
            }
            seen++;
            off += a == null || b == null ? 1 : MathF.Min(1, MathF.Abs(a.Value - b.Value) / Apart);
        }
        return snaps + (seen == 0 ? 0 : off / seen);
    }

    /// <summary>The rays that look at a box from its six sides, starting outside it.</summary>
    /// <param name="middle">The box's middle.</param>
    /// <param name="half">Half its size.</param>
    private static IEnumerable<(Vector3 From, Vector3 Along)> RaysAt(Vector3 middle, Vector3 half)
    {
        Vector3[] axes = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
        float reach = half.Length() + 1;
        for (int k = 0; k < 6 * Rays * Rays; k++)
        {
            int face = k / (Rays * Rays), axis = face / 2;
            // The middles of the squares the face is cut in, from -1 to 1.
            float u = (k % Rays + 0.5f) / Rays * 2 - 1, v = (k / Rays % Rays + 0.5f) / Rays * 2 - 1;
            var along = axes[axis] * (face % 2 == 0 ? 1 : -1);
            yield return (middle + half * (axes[(axis + 1) % 3] * u + axes[(axis + 2) % 3] * v) - along * reach, along);
        }
    }

    /// <summary>How far a ray goes before it meets one of the colliders; null when it meets none.</summary>
    private static float? Depth(Hammer.Shape[] colliders, Vector3 from, Vector3 along)
    {
        float? nearest = null;
        foreach (var shape in colliders)
        {
            if (Hammer.RayShape(from, along, shape) is (float t, _) && !(t >= nearest))
            {
                nearest = t;
            }
        }
        return nearest;
    }

    /// <summary>The share of a piece's snap points that lie on none of the other's once moved; 1 when they are not as many.</summary>
    private static float SnapsOff(Hammer.Data piece, Hammer.Data other, Func<Vector3, Vector3> move, Vector3 from, Vector3 to)
    {
        if (piece.Snaps.Length != other.Snaps.Length)
        {
            return 1;
        }
        // The other's points brought to the piece's frame.
        var there = other.Snaps.Select(s => from + move(s - to)).ToList();
        return piece.Snaps.Length == 0 ? 0 : there.Count(p => !piece.Snaps.Any(s => Vector3.Distance(s, p) < SameSnap)) / (float)there.Count;
    }

    /// <summary>Points a collider's box spans: a box's corners, a mesh's, the ends of a sphere or capsule.</summary>
    private static IEnumerable<Vector3> Corners(Hammer.Shape shape) => shape switch
    {
        Hammer.Box b => Enumerable.Range(0, 8).Select(k => b.C + Vector3.Transform(b.H * new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1), b.Q)),
        Hammer.Sphere s => [s.C - new Vector3(s.R), s.C + new Vector3(s.R)],
        Hammer.Capsule c => [Vector3.Min(c.A, c.B) - new Vector3(c.R), Vector3.Max(c.A, c.B) + new Vector3(c.R)],
        Hammer.Mesh m => m.V,
        _ => [],
    };
}
