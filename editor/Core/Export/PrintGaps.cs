using System.Numerics;
using System.Runtime.InteropServices;

namespace TerrainEditor.Export;

/// <summary>
/// Closes small gaps of a printed building: a handrail a little over its posts, a sign a little off its wall. The game lets
/// them hang there, but a print would lose them. What is nearest of the rest is made longer, up to the part. What stood on
/// a hillside, which is not in a blueprint, gets a plinth: a stair a few metres over the base.
/// </summary>
internal sealed class PrintGaps
{
    /// <summary>The least size of a part worth joining, in times the least thickness: smaller ones are leaves and straws.</summary>
    private const float LeastSize = 4;

    /// <summary>How much wider than the smallest gap between two parts the others filled between them may be, and by how many cells more.</summary>
    private const float Wider = 1.5f, WiderCells = 2;

    /// <summary>Where the surface is crossed along a line of the grid.</summary>
    /// <param name="Line">The line: its axis and its place across it.</param>
    /// <param name="Along">How far along it.</param>
    /// <param name="Part">The part whose surface it is.</param>
    private readonly record struct Crossing((int Axis, int U, int V) Line, float Along, int Part);

    /// <summary>A gap between two parts, along a line of the grid.</summary>
    /// <param name="A">The one part.</param>
    /// <param name="B">The other.</param>
    /// <param name="Axis">The line's axis.</param>
    /// <param name="From">Where it starts.</param>
    /// <param name="To">Where it ends.</param>
    private readonly record struct Gap(int A, int B, int Axis, Vector3 From, Vector3 To)
    {
        /// <summary>How wide it is, in cells.</summary>
        public float Width => Vector3.Distance(From, To);
    }

    /// <summary>The building.</summary>
    private readonly FieldGrid _grid;

    /// <summary>Its surface.</summary>
    private readonly SurfaceMesh _mesh;

    /// <summary>The parts looked at: the main one first.</summary>
    private readonly List<SurfacePart> _parts;

    /// <summary>The widest gap closed, in cells, but for one under a part.</summary>
    private readonly float _widest;

    /// <summary>Looks at a building.</summary>
    private PrintGaps(FieldGrid grid, SurfaceMesh mesh, List<SurfacePart> parts, float widest) => (_grid, _mesh, _parts, _widest) = (grid, mesh, parts, widest);

    /// <summary>Joins what is loose but near.</summary>
    /// <param name="grid">The building.</param>
    /// <param name="mesh">Its surface.</param>
    /// <param name="parts">The surface's parts.</param>
    /// <param name="widest">The widest gap closed, in cells.</param>
    /// <param name="least">The least thickness, in cells.</param>
    /// <returns>Whether any was.</returns>
    public static bool Close(FieldGrid grid, SurfaceMesh mesh, SurfaceParts parts, float widest, float least)
    {
        var large = parts.Loose.Where(p => p.Longest >= LeastSize * least).ToList();
        if (large.Count == 0)
        {
            return false;
        }
        large.Insert(0, parts.Main);
        var gaps = new PrintGaps(grid, mesh, large, widest);
        var chosen = gaps.Chosen(gaps.Gaps(gaps.Crossings()));
        // (A cell into the parts at both ends, to be joined.)
        Fill(grid, chosen, least / 2);
        return chosen.Count > 0;
    }

    /// <summary>Where lines of the grid cross the surface of a part, near a loose one.</summary>
    private List<Crossing> Crossings()
    {
        int[] partOf = new int[_mesh.Points.Length];
        Array.Fill(partOf, -1);
        for (int part = 0; part < _parts.Count; part++)
        {
            foreach (int i in _parts[part].Triangles)
            {
                partOf[i] = part;
            }
        }
        var (room, found) = (new Vector3(_widest), new List<Crossing>());
        for (int i = 0; i < partOf.Length; i++)
        {
            var p = _mesh.Points[i];
            if (partOf[i] >= 0 && LineOf(p) is var (line, along) && _parts.Skip(1).Any(l => Vector3.Clamp(p, l.Min - room - new Vector3(0, l.Longest, 0), l.Max + room) == p))
            {
                found.Add(new Crossing(line, along, partOf[i]));
            }
        }
        return found;
    }

    /// <summary>The line of the grid a point of the surface is on, and how far along; null for one inside a cube of the grid.</summary>
    private static ((int Axis, int U, int V) Line, float Along)? LineOf(Vector3 p)
    {
        var (x, y, z) = (p.X == MathF.Floor(p.X), p.Y == MathF.Floor(p.Y), p.Z == MathF.Floor(p.Z));
        return (x, y, z) switch
        {
            (false, true, true) => ((0, (int)p.Y, (int)p.Z), p.X),
            (true, false, true) => ((1, (int)p.X, (int)p.Z), p.Y),
            (true, true, false) => ((2, (int)p.X, (int)p.Y), p.Z),
            _ => null,
        };
    }

    /// <summary>A place on a line of the grid.</summary>
    private static Vector3 On((int Axis, int U, int V) line, float along) => line.Axis switch
    {
        0 => new(along, line.U, line.V),
        1 => new(line.U, along, line.V),
        _ => new(line.U, line.V, along),
    };

    /// <summary>The gaps between two parts that are narrow enough.</summary>
    private List<Gap> Gaps(List<Crossing> crossings)
    {
        crossings.Sort((a, b) => a.Line.CompareTo(b.Line) is var order and not 0 ? order : a.Along.CompareTo(b.Along));
        var gaps = new List<Gap>();
        foreach (var (a, b) in crossings.Zip(crossings.Skip(1)))
        {
            if (a.Line != b.Line || a.Part == b.Part || b.Along - a.Along > Widest(b))
            {
                continue;
            }
            var (from, to) = (On(a.Line, a.Along), On(b.Line, b.Along));
            var first = On(a.Line, MathF.Ceiling(a.Along));
            if (!_grid.IsIn((int)first.X, (int)first.Y, (int)first.Z))
            {
                gaps.Add(new Gap(Math.Min(a.Part, b.Part), Math.Max(a.Part, b.Part), a.Line.Axis, from, to));
            }
        }
        return gaps;
    }

    /// <summary>
    /// The widest gap closed before a crossing: under the lowest points of a loose part, one as wide as the part is large.
    /// </summary>
    private float Widest(Crossing upper)
    {
        var part = _parts[upper.Part];
        return upper.Line.Axis == 1 && upper.Part > 0 && upper.Along <= part.Min.Y + MathF.Max(1, _widest / 2) ? MathF.Max(_widest, part.Longest) : _widest;
    }

    /// <summary>Those to close: the narrowest first, until no more parts can be joined, each pair along one axis.</summary>
    private List<Gap> Chosen(List<Gap> gaps)
    {
        int[] joined = [.. Enumerable.Range(0, _parts.Count)];
        int First(int part) => joined[part] == part ? part : First(joined[part]);
        var chosen = new List<Gap>();
        foreach (var (narrowest, all) in gaps.GroupBy(g => (g.A, g.B, g.Axis)).Select(g => (Narrowest: g.Min(one => one.Width), All: g)).OrderBy(g => g.Narrowest))
        {
            var (a, b) = (First(all.Key.A), First(all.Key.B));
            if (a != b)
            {
                joined[Math.Max(a, b)] = Math.Min(a, b);
                chosen.AddRange(all.Where(g => g.Width <= narrowest * Wider + WiderCells));
            }
        }
        return chosen;
    }

    /// <summary>Fills gaps, each with a rod.</summary>
    /// <param name="grid">The building.</param>
    /// <param name="gaps">The gaps.</param>
    /// <param name="radius">How thick half a rod is, in cells.</param>
    private static void Fill(FieldGrid grid, List<Gap> gaps, float radius)
    {
        var rods = new Dictionary<int, List<Gap>>();
        var room = new Vector3(radius + FieldGrid.Band);
        foreach (var gap in gaps)
        {
            var (low, high) = ((gap.From - room) / FieldGrid.Side, (gap.To + room) / FieldGrid.Side);
            for (int z = (int)low.Z; z <= (int)high.Z; z++)
            {
                for (int y = (int)low.Y; y <= (int)high.Y; y++)
                {
                    for (int x = (int)low.X; x <= (int)high.X; x++)
                    {
                        (CollectionsMarshal.GetValueRefOrAddDefault(rods, grid.At(x, y, z), out _) ??= []).Add(gap);
                    }
                }
            }
        }
        Parallel.ForEach(rods.Where(r => !grid.IsFull(r.Key)), r =>
        {
            var (bx, by, bz) = grid.Place(r.Key);
            var corner = new Vector3(bx, by, bz) * FieldGrid.Side;
            grid.Change(r.Key, (x, y, z, was) => r.Value.Aggregate(was, (least, rod) => MathF.Min(least, Away(corner + new Vector3(x, y, z), rod) - radius)));
        });
    }

    /// <summary>How far a place is from a gap's line.</summary>
    private static float Away(Vector3 p, Gap gap) => Vector3.Distance(p, Vector3.Clamp(p, gap.From, gap.To));
}
