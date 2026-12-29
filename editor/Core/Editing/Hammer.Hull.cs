using System.Numerics;

namespace TerrainEditor.Editing;

public static partial class Hammer
{
    /// <summary>The points a collider lies within the hull of, in the piece's frame, and how far it reaches round them.</summary>
    /// <param name="shape">The collider.</param>
    internal static (Vector3[] Points, float Radius) Hull(Shape shape) => shape switch
    {
        Box b => ([.. Enumerable.Range(0, 8).Select(i => b.C + Vector3.Transform(new Vector3((i & 1) == 0 ? -b.H.X : b.H.X, (i & 2) == 0 ? -b.H.Y : b.H.Y, (i & 4) == 0 ? -b.H.Z : b.H.Z), b.Q))], 0f),
        Sphere s => ([s.C], s.R),
        Capsule c => ([c.A, c.B], c.R),
        Mesh m => (m.V, 0f),
        _ => ([], 0f),
    };
}
