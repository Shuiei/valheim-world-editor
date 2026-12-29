using System.Numerics;

namespace TerrainEditor.Editing;

public static partial class Hammer
{
    // ---- Raycasts.
    /// <summary>
    /// A ray against a collider, in the piece's frame: the distance along d (unit length) and the surface's
    /// normal; null when it misses.
    /// </summary>
    internal static (float, Vector3)? RayShape(Vector3 o, Vector3 d, Shape s) => s switch
    {
        Box b => RayBox(o, d, b),
        Sphere sp => RaySphere(o, d, sp.C, sp.R),
        Capsule c => RayCapsule(o, d, c),
        Mesh m => RayMesh(o, d, m),
        _ => null,
    };

    /// <summary>A ray against a sphere; null when it misses or starts inside.</summary>
    private static (float, Vector3)? RaySphere(Vector3 o, Vector3 d, Vector3 c, float r)
    {
        var m = o - c;
        float b = Vector3.Dot(m, d), cc = Vector3.Dot(m, m) - r * r;
        if (cc > 0 && b > 0)
        {
            return null;
        }
        float disc = b * b - cc;
        if (disc < 0)
        {
            return null;
        }
        float t = -b - MathF.Sqrt(disc);
        if (t < 0)
        {
            return null;
        }
        return (t, Vector3.Normalize(o + d * t - c));
    }

    /// <summary>
    /// A ray (its direction of length 1) against a capsule: its side, a cylinder between the two ends, else the ball at
    /// the end it passes; null when it misses, starts inside (as for a sphere or a box) or the capsule has no width.
    /// </summary>
    private static (float, Vector3)? RayCapsule(Vector3 o, Vector3 d, Capsule c)
    {
        if (c.R <= 0f || Vector3.Distance(ClosestCapsule(c with { R = 0 }, o), o) < c.R)
        {
            return null;
        }
        var axis = c.B - c.A;
        var from = o - c.A;
        // How far along the axis (0 at A, `long2` at B) the ray starts and goes, and the cylinder's quadratic.
        float long2 = axis.LengthSquared(), along = Vector3.Dot(axis, d), start = Vector3.Dot(axis, from);
        float qa = long2 - along * along, qb = long2 * Vector3.Dot(from, d) - start * along, qc = long2 * (from.LengthSquared() - c.R * c.R) - start * start;
        // A ray along the axis meets an end only.
        if (qa > 1e-6f * long2)
        {
            float h = qb * qb - qa * qc;
            if (h < 0)
            {
                return null;
            }
            float t = (-qb - MathF.Sqrt(h)) / qa, y = start + t * along;
            if (y > 0 && y < long2)
            {
                return t < 0 ? null : (t, Vector3.Normalize(from + d * t - axis * (y / long2)));
            }
        }
        var ends = new[] { RaySphere(o, d, c.A, c.R), RaySphere(o, d, c.B, c.R) };
        return ends.Where(e => e != null).MinBy(e => e!.Value.Item1);
    }
}
