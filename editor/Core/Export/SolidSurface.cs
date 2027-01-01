using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>A surface of triangles.</summary>
/// <param name="Points">Its points.</param>
/// <param name="Triangles">Three indices a triangle, anticlockwise seen from outside.</param>
public sealed record SurfaceMesh(Vector3[] Points, int[] Triangles)
{
    /// <summary>Where in <see cref="Triangles"/> the corner after one is, in the same triangle.</summary>
    /// <param name="corner">Where the one is.</param>
    public static int After(int corner) => corner - corner % 3 + (corner + 1) % 3;
}

/// <summary>
/// The surface of the solid in a grid, as triangles: closed, each side of a triangle shared by exactly two. Marching cubes
/// (Lorensen and Cline, 1987), its cases worked out here: a face of a cube whose corners are in and out crosswise is cut
/// the same way in both the cubes it is between, so no hole is left.
/// </summary>
internal static class SolidSurface
{
    /// <summary>The sides of a cube, each between two of its corners (1: along x, 2: along y, 4: along z), the lower first.</summary>
    private static readonly (int From, int To)[] Sides =
        [.. from axis in new[] { 1, 2, 4 } from corner in Enumerable.Range(0, 8) where (corner & axis) == 0 select (corner, corner | axis)];

    /// <summary>The faces of a cube, each by its corners, anticlockwise seen from outside.</summary>
    private static readonly int[][] Faces = [[0, 4, 6, 2], [1, 3, 7, 5], [0, 1, 5, 4], [2, 6, 7, 3], [0, 2, 3, 1], [4, 5, 7, 6]];

    /// <summary>A cube's loops of crossed sides, for each of the 256 ways its corners can be in (a bit each) or out.</summary>
    private static readonly int[][][] Cases = [.. Enumerable.Range(0, 256).Select(Loops)];

    /// <summary>The side between two corners.</summary>
    private static int SideOf(int a, int b) => Array.IndexOf(Sides, (Math.Min(a, b), Math.Max(a, b)));

    /// <summary>
    /// The loops the surface makes round a cube: on each face, from where going round it leaves the solid to where it comes
    /// back in, which is where the next face leaves it. Clockwise, seen from outside the solid.
    /// </summary>
    /// <param name="inside">The corners inside, a bit each.</param>
    private static int[][] Loops(int inside)
    {
        var next = new Dictionary<int, int>();
        foreach (int[] face in Faces)
        {
            bool In(int k) => (inside >> face[k % 4] & 1) != 0;
            for (int k = 0; k < 4; k++)
            {
                if (!In(k) || In(k + 1))
                {
                    continue;
                }
                int back = k + 1;
                while (!In(back + 1))
                {
                    back++;
                }
                next[SideOf(face[k], face[(k + 1) % 4])] = SideOf(face[back % 4], face[(back + 1) % 4]);
            }
        }
        var loops = new List<int[]>();
        while (next.Count > 0)
        {
            var loop = new List<int>();
            int at = next.Keys.First();
            while (next.Remove(at, out int to))
            {
                loop.Add(at);
                at = to;
            }
            loops.Add(Start(loop));
        }
        return [.. loops];
    }

    /// <summary>
    /// Turns a loop so that it can be cut into triangles from its first side, none of them lying across a face of the cube
    /// (the next cube could have the same one); with a -1 before it when there is no such side.
    /// </summary>
    private static int[] Start(List<int> loop)
    {
        bool Across(int a, int b) => Faces.Any(f => new[] { Sides[a].From, Sides[a].To, Sides[b].From, Sides[b].To }.All(f.Contains));
        for (int first = 0; first < loop.Count; first++)
        {
            int[] turned = [.. loop.Skip(first), .. loop.Take(first)];
            if (turned.Skip(2).SkipLast(1).All(side => !Across(turned[0], side)))
            {
                return turned;
            }
        }
        return [-1, .. loop];
    }

    /// <summary>What one block gives: its points, each with the side of the grid it is on (-1: inside a cube), and its triangles.</summary>
    private sealed record Piece(List<Vector3> Points, List<long> On, List<int> Triangles);

    /// <summary>Makes the surface.</summary>
    /// <param name="grid">The solid. Its outermost blocks are outside it.</param>
    /// <param name="cancel">Stops it.</param>
    public static SurfaceMesh Of(FieldGrid grid, CancellationToken cancel)
    {
        var pieces = new Piece?[grid.Count];
        Parallel.For(0, grid.Count, new ParallelOptions { CancellationToken = cancel },
            () => new float[(FieldGrid.Side + 1) * (FieldGrid.Side + 1) * (FieldGrid.Side + 1)],
            (block, _, points) =>
            {
                if (Read(grid, block, points))
                {
                    pieces[block] = Cut(grid, block, points);
                }
                return points;
            },
            static _ => { });
        return Weld([.. pieces.OfType<Piece>()]);
    }

    /// <summary>A block's points with the first ones of the blocks after it; false when they are all inside or all outside.</summary>
    private static bool Read(FieldGrid grid, int block, float[] points)
    {
        const int Side = FieldGrid.Side, Wide = Side + 1;
        var (bx, by, bz) = grid.Place(block);
        if (bx == grid.X - 1 || by == grid.Y - 1 || bz == grid.Z - 1)
        {
            return false;
        }
        bool any = false, full = grid.IsFull(block);
        for (int n = 0; n < 8; n++)
        {
            int from = grid.At(bx + (n & 1), by + (n >> 1 & 1), bz + (n >> 2));
            float[]? there = grid.Block(from);
            any |= there != null || grid.IsFull(from) != full;
            float all = grid.IsFull(from) ? -FieldGrid.Band : FieldGrid.Band;
            int nx = (n & 1) == 0 ? Side : 1, ny = (n & 2) == 0 ? Side : 1, nz = (n & 4) == 0 ? Side : 1;
            for (int z = 0; z < nz; z++)
            {
                for (int y = 0; y < ny; y++)
                {
                    var row = points.AsSpan((((n >> 2) * Side + z) * Wide + (n >> 1 & 1) * Side + y) * Wide + (n & 1) * Side, nx);
                    if (there == null)
                    {
                        row.Fill(all);
                    }
                    else
                    {
                        there.AsSpan((z * Side + y) * Side, nx).CopyTo(row);
                    }
                }
            }
        }
        return any;
    }

    /// <summary>The surface in one block's cubes.</summary>
    private static Piece Cut(FieldGrid grid, int block, float[] points)
    {
        const int Side = FieldGrid.Side, Wide = Side + 1;
        var made = new Piece([], [], []);
        var on = new Dictionary<int, int>();
        var (bx, by, bz) = grid.Place(block);
        var start = new Vector3(bx, by, bz) * Side;
        for (int i = 0; i < points.Length; i++)
        {
            int x = i % Wide, y = i / Wide % Wide, z = i / (Wide * Wide);
            if (x == Side || y == Side || z == Side)
            {
                continue;
            }
            int inside = 0;
            for (int c = 0; c < 8; c++)
            {
                inside |= points[i + Step(c)] < 0 ? 1 << c : 0;
            }
            foreach (int[] loop in Cases[inside])
            {
                int[] at = [.. loop.Where(side => side >= 0).Select(side => PointOn(side))];
                Close(made, at, loop[0] < 0);
            }

            int PointOn(int side)
            {
                var (from, to) = Sides[side];
                int key = (i + Step(from)) * 3 + side / 4;
                if (!on.TryGetValue(key, out int point))
                {
                    float a = points[i + Step(from)], b = points[i + Step(to)];
                    // Never on a corner: the triangles there would have no surface.
                    var p = Vector3.Lerp(Corner(from), Corner(to), Math.Clamp(a / (a - b), 0.02f, 0.98f));
                    on[key] = point = made.Points.Count;
                    made.Points.Add(start + new Vector3(x, y, z) + p);
                    made.On.Add(OnGrid(grid, start + new Vector3(x, y, z) + Corner(from), side / 4));
                }
                return point;
            }
        }
        return made;
    }

    /// <summary>How far on a cube's corner is among a block's points.</summary>
    private static int Step(int corner) => ((corner >> 2) * (FieldGrid.Side + 1) + (corner >> 1 & 1)) * (FieldGrid.Side + 1) + (corner & 1);

    /// <summary>Where a cube's corner is in it.</summary>
    private static Vector3 Corner(int corner) => new(corner & 1, corner >> 1 & 1, corner >> 2);

    /// <summary>A number of its own for a side of the grid's cubes.</summary>
    private static long OnGrid(FieldGrid grid, Vector3 from, int axis) =>
        (((long)from.Z * grid.Y * FieldGrid.Side + (long)from.Y) * grid.X * FieldGrid.Side + (long)from.X) * 3 + axis;

    /// <summary>Cuts a loop into triangles, from its first point or from one put in its middle.</summary>
    private static void Close(Piece made, int[] loop, bool middle)
    {
        if (!middle)
        {
            for (int k = 2; k < loop.Length; k++)
            {
                made.Triangles.AddRange([loop[0], loop[k], loop[k - 1]]);
            }
            return;
        }
        int centre = made.Points.Count;
        made.Points.Add(loop.Aggregate(Vector3.Zero, (sum, p) => sum + made.Points[p]) / loop.Length);
        made.On.Add(-1);
        for (int k = 0; k < loop.Length; k++)
        {
            made.Triangles.AddRange([centre, loop[(k + 1) % loop.Length], loop[k]]);
        }
    }

    /// <summary>Joins the blocks' surfaces: points on the same side of the grid are one.</summary>
    private static SurfaceMesh Weld(Piece[] pieces)
    {
        var points = new List<Vector3>(pieces.Sum(p => p.Points.Count));
        int[] triangles = new int[pieces.Sum(p => p.Triangles.Count)];
        var on = new Dictionary<long, int>();
        int t = 0;
        foreach (var piece in pieces)
        {
            int[] now = new int[piece.Points.Count];
            for (int i = 0; i < now.Length; i++)
            {
                long side = piece.On[i];
                if (side >= 0 && on.TryGetValue(side, out now[i]))
                {
                    continue;
                }
                now[i] = points.Count;
                points.Add(piece.Points[i]);
                if (side >= 0)
                {
                    on[side] = now[i];
                }
            }
            foreach (int i in piece.Triangles)
            {
                triangles[t++] = now[i];
            }
        }
        return new SurfaceMesh([.. points], triangles);
    }
}
