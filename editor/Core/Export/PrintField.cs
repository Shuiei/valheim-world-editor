using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>Puts the pieces of a building into a grid, as the one solid they make together.</summary>
/// <param name="grid">The grid; its first point is at (0, 0, 0).</param>
internal sealed class PrintField(FieldGrid grid)
{
    /// <summary>Points along the side of the part of a block whose points are all in or all out when no surface is near.</summary>
    private const int Part = 4;

    /// <summary>The places looked at round one that is cut out: on so many rings, so many on each.</summary>
    private const int Rings = 3, Around = 12;

    /// <summary>How many times the edge between two rings is looked for in the middle of what is left.</summary>
    private const int Halvings = 3;

    /// <summary>Farther than any surface.</summary>
    private const float None = 1e6f;

    /// <summary>What a worker needs for a block: how far each point is from the surface, and from the surface made thicker.</summary>
    private sealed class Scratch
    {
        /// <summary>The distances.</summary>
        public readonly float[] Surface = new float[FieldGrid.Points], Thick = new float[FieldGrid.Points];
    }

    /// <summary>Joins a piece to the solid.</summary>
    /// <param name="piece">The piece.</param>
    /// <param name="cancel">Stops it.</param>
    public void Add(PrintPiece piece, CancellationToken cancel)
    {
        if (piece.Triangles.Length == 0)
        {
            return;
        }
        var near = NearBlocks(piece);
        var scratch = new Scratch();
        var (lo, hi) = (BlockOf(piece.Min), BlockOf(piece.Max));
        foreach (var (block, triangles) in near)
        {
            cancel.ThrowIfCancellationRequested();
            Near(piece, block, triangles, scratch);
        }
        for (int z = lo.Z; z <= hi.Z; z++)
        {
            cancel.ThrowIfCancellationRequested();
            for (int y = lo.Y; y <= hi.Y; y++)
            {
                for (int x = lo.X; x <= hi.X; x++)
                {
                    int block = grid.At(x, y, z);
                    if (!near.ContainsKey(block) && piece.Inside((new Vector3(x, y, z) + new Vector3(0.5f)) * FieldGrid.Side))
                    {
                        grid.Fill(block);
                    }
                }
            }
        }
    }

    /// <summary>The block a point is in.</summary>
    private (int X, int Y, int Z) BlockOf(Vector3 p) => (
        Math.Clamp((int)MathF.Floor(p.X / FieldGrid.Side), 0, grid.X - 1),
        Math.Clamp((int)MathF.Floor(p.Y / FieldGrid.Side), 0, grid.Y - 1),
        Math.Clamp((int)MathF.Floor(p.Z / FieldGrid.Side), 0, grid.Z - 1));

    /// <summary>The blocks a piece's surface is in or near, each with the triangles that are.</summary>
    private Dictionary<int, List<int>> NearBlocks(PrintPiece piece)
    {
        var near = new Dictionary<int, List<int>>();
        for (int i = 0; i < piece.Triangles.Length; i++)
        {
            var t = piece.Triangles[i];
            float reach = Reach(t);
            var (lo, hi) = (BlockOf(Vector3.Min(t.A, Vector3.Min(t.B, t.C)) - new Vector3(reach)), BlockOf(Vector3.Max(t.A, Vector3.Max(t.B, t.C)) + new Vector3(reach)));
            var way = Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A));
            for (int z = lo.Z; z <= hi.Z; z++)
            {
                for (int y = lo.Y; y <= hi.Y; y++)
                {
                    for (int x = lo.X; x <= hi.X; x++)
                    {
                        // Left out when its plane passes the block by.
                        var middle = new Vector3(x, y, z) * FieldGrid.Side + new Vector3((FieldGrid.Side - 1) / 2f);
                        if (MathF.Abs(Vector3.Dot(middle - t.A, way)) <= reach + FieldGrid.Side * 0.8661f)
                        {
                            (near.TryGetValue(grid.At(x, y, z), out var list) ? list : near[grid.At(x, y, z)] = []).Add(i);
                        }
                    }
                }
            }
        }
        return near;
    }

    /// <summary>How far from a triangle the points it matters to are.</summary>
    private static float Reach(in PrintTriangle t) => MathF.Max(t.Thicken.X, MathF.Max(t.Thicken.Y, t.Thicken.Z)) + FieldGrid.Band;

    /// <summary>Joins what of a piece is in a block its surface is in or near.</summary>
    private void Near(PrintPiece piece, int block, List<int> triangles, Scratch s)
    {
        Array.Fill(s.Surface, None);
        Array.Fill(s.Thick, None);
        var (x, y, z) = grid.Place(block);
        var corner = new Vector3(x, y, z) * FieldGrid.Side;
        foreach (int i in triangles)
        {
            Measure(piece.Triangles[i], corner, s);
        }
        for (int part = 0; part < 64; part++)
        {
            Sign(piece, corner, (part % 4 * Part, part / 4 % 4 * Part, part / 16 * Part), s);
        }
        grid.Join(block, s.Thick);
    }

    /// <summary>Measures how far the points of a block near a triangle are from it.</summary>
    /// <param name="t">The triangle.</param>
    /// <param name="corner">The block's first point.</param>
    /// <param name="s">The distances so far.</param>
    private static void Measure(in PrintTriangle t, Vector3 corner, Scratch s)
    {
        float reach = Reach(t);
        var most = new Vector3(FieldGrid.Side - 1);
        var lo = Vector3.Max(Vector3.Min(t.A, Vector3.Min(t.B, t.C)) - new Vector3(reach) - corner, Vector3.Zero);
        var hi = Vector3.Min(Vector3.Max(t.A, Vector3.Max(t.B, t.C)) + new Vector3(reach) - corner, most);
        var way = Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A));
        for (int z = (int)MathF.Ceiling(lo.Z); z <= (int)MathF.Floor(hi.Z); z++)
        {
            for (int y = (int)MathF.Ceiling(lo.Y); y <= (int)MathF.Floor(hi.Y); y++)
            {
                for (int x = (int)MathF.Ceiling(lo.X); x <= (int)MathF.Floor(hi.X); x++)
                {
                    var p = corner + new Vector3(x, y, z);
                    if (MathF.Abs(Vector3.Dot(p - t.A, way)) <= reach)
                    {
                        Measure(t, p, (z * FieldGrid.Side + y) * FieldGrid.Side + x, s);
                    }
                }
            }
        }
    }

    /// <summary>Measures how far one point is from a triangle.</summary>
    private static void Measure(in PrintTriangle t, Vector3 p, int i, Scratch s)
    {
        var at = Nearest(p, t.A, t.B, t.C);
        if (t.Cut is { } cut && !cut.IsThere(at))
        {
            if (Beside(t, cut, t.A * at.X + t.B * at.Y + t.C * at.Z) is not { } beside)
            {
                return;
            }
            at = beside;
        }
        float far = Vector3.Distance(p, t.A * at.X + t.B * at.Y + t.C * at.Z);
        s.Surface[i] = MathF.Min(s.Surface[i], far);
        s.Thick[i] = MathF.Min(s.Thick[i], far - Vector3.Dot(t.Thicken, at));
    }

    /// <summary>
    /// The nearest place, of some round one that is cut out, where the triangle is there: a leaf or a stalk is then made as
    /// wide as it is made thick.
    /// </summary>
    /// <param name="t">The triangle.</param>
    /// <param name="cut">What cuts it out.</param>
    /// <param name="from">The place that is cut out.</param>
    /// <returns>How much of each corner it is; null when there is none near.</returns>
    private static Vector3? Beside(in PrintTriangle t, PrintCut cut, Vector3 from)
    {
        float reach = MathF.Max(t.Thicken.X, MathF.Max(t.Thicken.Y, t.Thicken.Z));
        var along = Vector3.Normalize(t.B - t.A);
        var across = Vector3.Cross(Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A)), along);
        for (int ring = 1; ring <= Rings; ring++)
        {
            Vector3? found = null;
            float least = reach * ring / Rings;
            for (int i = 0; i < Around; i++)
            {
                var (sin, cos) = MathF.SinCos((i + ring / 2f) * MathF.Tau / Around);
                var way = along * cos + across * sin;
                // (Only what is nearer than the nearest so far.)
                var at = Nearest(from + way * least, t.A, t.B, t.C);
                if (cut.IsThere(at))
                {
                    (found, least) = Edge(t, cut, from, way, (reach * (ring - 1) / Rings, least), at);
                }
            }
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    /// <summary>Where a triangle that is cut out begins along a line: the edge is then straight, not in the grid's steps.</summary>
    /// <param name="t">The triangle.</param>
    /// <param name="cut">What cuts it out.</param>
    /// <param name="from">Where the line starts.</param>
    /// <param name="way">The way it goes.</param>
    /// <param name="between">How far along it the triangle is cut out, and how far it is there.</param>
    /// <param name="at">The place where it is there.</param>
    /// <returns>The place, as how much of each corner it is, and how far along.</returns>
    private static (Vector3 At, float Far) Edge(in PrintTriangle t, PrintCut cut, Vector3 from, Vector3 way, (float Out, float In) between, Vector3 at)
    {
        for (int i = 0; i < Halvings; i++)
        {
            float middle = (between.Out + between.In) / 2;
            var there = Nearest(from + way * middle, t.A, t.B, t.C);
            (between, at) = cut.IsThere(there) ? ((between.Out, middle), there) : ((middle, between.In), at);
        }
        return (at, between.In);
    }

    /// <summary>Makes the points of a part of a block that are inside the piece negative.</summary>
    private static void Sign(PrintPiece piece, Vector3 corner, (int X, int Y, int Z) part, Scratch s)
    {
        bool near = false;
        for (int k = 0; k < Part * Part * Part && !near; k++)
        {
            near = s.Surface[PointOf(part, k)] < FieldGrid.Band;
        }
        bool inside = !near && piece.Inside(corner + new Vector3(part.X, part.Y, part.Z) + new Vector3((Part - 1) / 2f));
        for (int k = 0; k < Part * Part * Part; k++)
        {
            int i = PointOf(part, k);
            if (near)
            {
                inside = piece.Inside(corner + new Vector3(i % FieldGrid.Side, i / FieldGrid.Side % FieldGrid.Side, i / (FieldGrid.Side * FieldGrid.Side)));
            }
            s.Thick[i] = Math.Clamp(inside ? MathF.Min(-s.Surface[i], s.Thick[i]) : s.Thick[i], -FieldGrid.Band, FieldGrid.Band);
        }
    }

    /// <summary>The index in a block of a point of a part of it.</summary>
    private static int PointOf((int X, int Y, int Z) part, int k) =>
        ((part.Z + k / 16) * FieldGrid.Side + part.Y + k / 4 % 4) * FieldGrid.Side + part.X + k % 4;

    /// <summary>
    /// The place on a triangle nearest to a point, as how much of each corner it is (Ericson, Real-Time Collision
    /// Detection, 5.1.5).
    /// </summary>
    internal static Vector3 Nearest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        var (ab, ac, ap) = (b - a, c - a, p - a);
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0)
        {
            return Vector3.UnitX;
        }
        var bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3)
        {
            return Vector3.UnitY;
        }
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            float v = d1 / (d1 - d3);
            return new Vector3(1 - v, v, 0);
        }
        var cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6)
        {
            return Vector3.UnitZ;
        }
        return NearestPast(vc, d5 * d2 - d1 * d6, d3 * d6 - d5 * d4, (d2, d6), (d4 - d3, d5 - d6));
    }

    /// <summary>The same where the nearest place is on the side from a to c, on that from b to c, or inside.</summary>
    private static Vector3 NearestPast(float vc, float vb, float va, (float A, float C) ac, (float B, float C) bc)
    {
        if (vb <= 0 && ac.A >= 0 && ac.C <= 0)
        {
            float w = ac.A / (ac.A - ac.C);
            return new Vector3(1 - w, 0, w);
        }
        if (va <= 0 && bc.B >= 0 && bc.C >= 0)
        {
            float w = bc.B / (bc.B + bc.C);
            return new Vector3(0, 1 - w, w);
        }
        float all = va + vb + vc;
        return new Vector3(va, vb, vc) / all;
    }
}
