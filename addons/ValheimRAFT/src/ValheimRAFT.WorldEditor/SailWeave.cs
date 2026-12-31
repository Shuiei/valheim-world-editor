using System.Numerics;

namespace ValheimRAFT.WorldEditor;

/// <summary>What a picture does past its edges on a sail.</summary>
internal enum Edge
{
    /// <summary>It starts again.</summary>
    Repeats,

    /// <summary>Its edge goes on.</summary>
    Stretches,

    /// <summary>There is no picture.</summary>
    Ends,
}

/// <summary>
/// A custom sail's cloth between its corners, flat, woven as the mod weaves it: a four-cornered sail (top right, bottom
/// right, bottom left, top left as the mod orders them) in squares of about a metre, its picture's width going down it; a three-cornered one (bottom left, bottom right, top) with the picture's bottom along its first side and the
/// middle of its top at the third corner. A layer of it (<see cref="Layer"/>) is the cloth with one picture.
/// </summary>
internal sealed class SailWeave
{
    /// <summary>The space between the threads of the weave, in metres (the mod's is half: no closer to see), and the most of them along a side.</summary>
    private const float Spacing = 1;

    private const int Most = 32;

    /// <summary>How far from its edges a stretched picture is read, for its other edge not to show through.</summary>
    private const float Inside = 1 / 256f;

    /// <summary>A corner of the weave: where it is, the way the cloth faces there, its place on the sail.</summary>
    private readonly record struct Knot(Vector3 At, Vector3 Normal, Vector2 Uv)
    {
        public static Knot Between(Knot a, Knot b, float t) =>
            new(Vector3.Lerp(a.At, b.At, t), Vector3.Lerp(a.Normal, b.Normal, t), Vector2.Lerp(a.Uv, b.Uv, t));
    }

    private readonly List<Knot> _knots = [];
    private readonly List<int> _triangles = [];

    /// <summary>Weaves the cloth between three or four corners.</summary>
    public SailWeave(Vector3[] corners)
    {
        if (corners.Length == 3)
        {
            var normal = Facing(corners[1] - corners[0], corners[2] - corners[0]);
            _knots.AddRange([new(corners[0], normal, Vector2.Zero), new(corners[1], normal, Vector2.UnitX), new(corners[2], normal, new Vector2(0.5f, 1))]);
            _triangles.AddRange([0, 1, 2]);
            return;
        }
        var (a, b, c, d) = (corners[0], corners[1], corners[2], corners[3]);
        // A sail whose opposite sides are alike needs no threads: its picture lies straight on it.
        bool even = Vector3.Distance(a + c, b + d) < 1e-3f;
        int down = even ? 1 : Threads(Vector3.Distance(a, b), Vector3.Distance(d, c));
        int along = even ? 1 : Threads(Vector3.Distance(a, d), Vector3.Distance(b, c));
        for (int i = 0; i <= down; i++)
        {
            for (int k = 0; k <= along; k++)
            {
                var uv = new Vector2(i / (float)down, k / (float)along);
                var at = Vector3.Lerp(Vector3.Lerp(a, b, uv.X), Vector3.Lerp(d, c, uv.X), uv.Y);
                _knots.Add(new Knot(at, Facing(Vector3.Lerp(b - a, c - d, uv.Y), Vector3.Lerp(d - a, c - b, uv.X)), uv));
            }
        }
        for (int i = 0; i < down; i++)
        {
            for (int k = 0; k < along; k++)
            {
                int here = (i * (along + 1)) + k, below = here + along + 1;
                _triangles.AddRange([here, below, here + 1, below, below + 1, here + 1]);
            }
        }
    }

    /// <summary>How many squares go along two opposite sides.</summary>
    private static int Threads(float one, float other) => Math.Min(Math.Max((int)Math.Round(Math.Max(one, other) / Spacing), 1), Most);

    /// <summary>The way a triangle with these two sides faces.</summary>
    private static Vector3 Facing(Vector3 one, Vector3 other)
    {
        var normal = Vector3.Cross(one, other);
        return normal.LengthSquared() < 1e-12f ? Vector3.UnitZ : Vector3.Normalize(normal);
    }

    /// <summary>The cloth, or what is painted on both its faces.</summary>
    /// <param name="place">Where a place on the sail is on the picture.</param>
    /// <param name="edge">What the picture does past its edges.</param>
    /// <param name="above">How far above each face it is, in metres; 0: the cloth itself, one surface.</param>
    public Mesh Layer(Func<Vector2, Vector2> place, Edge edge, float above = 0)
    {
        var mesh = new Mesh();
        var knots = _knots.ConvertAll(k => k with { Uv = place(k.Uv) });
        if (edge == Edge.Repeats || knots.TrueForAll(k => Within(k.Uv)))
        {
            Put(mesh, knots, _triangles, edge, above);
            return mesh;
        }
        // Whole triangles together, those the picture's edges go through in pieces.
        var whole = new List<int>();
        for (int i = 0; i < _triangles.Count; i += 3)
        {
            List<Knot> triangle = [knots[_triangles[i]], knots[_triangles[i + 1]], knots[_triangles[i + 2]]];
            if (Array.TrueForAll(Edges, e => !Crosses(triangle, e)))
            {
                if (Shown(triangle, edge))
                {
                    whole.AddRange([_triangles[i], _triangles[i + 1], _triangles[i + 2]]);
                }
                continue;
            }
            foreach (var piece in Cut(triangle).Where(p => Shown(p, edge)))
            {
                Put(mesh, piece, [.. Enumerable.Range(1, piece.Count - 2).SelectMany(k => new[] { 0, k, k + 1 })], edge, above);
            }
        }
        if (whole.Count > 0)
        {
            Put(mesh, knots, whole, edge, above);
        }
        return mesh;
    }

    /// <summary>How far a corner is inside each of the picture's four edges.</summary>
    private static readonly Func<Knot, float>[] Edges = [k => k.Uv.X, k => 1 - k.Uv.X, k => k.Uv.Y, k => 1 - k.Uv.Y];

    /// <summary>Whether a triangle has corners on both sides of an edge.</summary>
    private static bool Crosses(List<Knot> triangle, Func<Knot, float> edge) => triangle.Exists(k => edge(k) < 0) && triangle.Exists(k => edge(k) > 0);

    /// <summary>Whether a piece all on one side of each edge has something on it: always, but past a picture that ends.</summary>
    private static bool Shown(List<Knot> piece, Edge edge) =>
        edge == Edge.Stretches || Within(piece.Aggregate(Vector2.Zero, (sum, k) => sum + k.Uv) / piece.Count);

    /// <summary>Whether a place is on the picture, its edges included.</summary>
    private static bool Within(Vector2 uv) => uv.X is >= 0 and <= 1 && uv.Y is >= 0 and <= 1;

    /// <summary>A triangle cut along the picture's four edges: each piece is all on one side of each.</summary>
    private static List<List<Knot>> Cut(List<Knot> triangle)
    {
        List<List<Knot>> pieces = [triangle];
        foreach (var side in Edges.Where(e => Crosses(triangle, e)))
        {
            pieces = [.. pieces.SelectMany(p => new[] { Half(p, side), Half(p, k => -side(k)) }).Where(p => p.Count >= 3)];
        }
        return pieces;
    }

    /// <summary>The part of a piece where a measure is above 0 (none when it only touches it).</summary>
    private static List<Knot> Half(List<Knot> piece, Func<Knot, float> measure)
    {
        var kept = new List<Knot>();
        if (!piece.Exists(k => measure(k) > 0))
        {
            return kept;
        }
        for (int i = 0; i < piece.Count; i++)
        {
            Knot from = piece[i], to = piece[(i + 1) % piece.Count];
            float a = measure(from), b = measure(to);
            if (a >= 0)
            {
                kept.Add(from);
            }
            if (a > 0 && b < 0 || a < 0 && b > 0)
            {
                kept.Add(Knot.Between(from, to, a / (a - b)));
            }
        }
        return kept;
    }

    /// <summary>Adds triangles of the cloth to a mesh: once, or above each of its faces.</summary>
    private static void Put(Mesh mesh, List<Knot> knots, List<int> triangles, Edge edge, float above)
    {
        foreach (float face in above > 0 ? new[] { above, -above } : [0])
        {
            int first = mesh.Corners.Count;
            foreach (var k in knots)
            {
                var uv = edge == Edge.Stretches ? Vector2.Clamp(k.Uv, new Vector2(Inside), new Vector2(1 - Inside)) : k.Uv;
                mesh.Add(k.At + (k.Normal * face), face < 0 ? -k.Normal : k.Normal, uv);
            }
            // The other face's triangles turn the other way.
            for (int i = 0; i < triangles.Count; i += 3)
            {
                mesh.Triangles.AddRange(face < 0
                    ? [first + triangles[i], first + triangles[i + 2], first + triangles[i + 1]]
                    : [first + triangles[i], first + triangles[i + 1], first + triangles[i + 2]]);
            }
        }
    }
}
