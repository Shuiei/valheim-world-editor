using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>A separate part of a surface: triangles joined to each other and to no other.</summary>
/// <param name="Triangles">Its triangles, three points each.</param>
/// <param name="Size">What it holds; negative for the walls of a hollow, which face into it.</param>
/// <param name="Area">How large its surface is.</param>
/// <param name="Min">The box round it.</param>
/// <param name="Max">Its other corner.</param>
internal sealed record SurfacePart(List<int> Triangles, double Size, double Area, Vector3 Min, Vector3 Max)
{
    /// <summary>The longest side of the box round it.</summary>
    public float Longest => MathF.Max(Max.X - Min.X, MathF.Max(Max.Y - Min.Y, Max.Z - Min.Z));

    /// <summary>How wide it is, about: the distance between its sides, for one much longer than that.</summary>
    public double Width => 2 * Math.Abs(Size) / Area;

    /// <summary>Whether another's box is in this one's.</summary>
    public bool Holds(SurfacePart o) => Vector3.Min(Min, o.Min) == Min && Vector3.Max(Max, o.Max) == Max;
}

/// <summary>The separate parts of a printed building.</summary>
/// <param name="Main">The one the others should be joined to: the base's, or without one the largest.</param>
/// <param name="Loose">The others.</param>
/// <param name="Rooms">The closed rooms kept empty: hollows, those in <paramref name="Main"/> only.</param>
internal sealed record SurfaceParts(SurfacePart Main, IReadOnlyList<SurfacePart> Loose, IReadOnlyList<SurfacePart> Rooms)
{
    /// <summary>
    /// Tells the parts of a surface apart, without its closed hollows and what is in them, but for rooms kept empty: nobody
    /// sees them, and a printer would fill them with props.
    /// </summary>
    /// <param name="mesh">The surface.</param>
    /// <param name="standing">Whether the main part is the one that goes lowest (a base); else it is the largest.</param>
    /// <param name="room">How wide a hollow must be to be a room that is kept empty; null to keep none.</param>
    /// <returns>The parts; null for a surface without any.</returns>
    public static SurfaceParts? Of(SurfaceMesh mesh, bool standing, float? room = null)
    {
        var all = Apart(mesh);
        var rooms = all.Where(p => p.Size < 0 && p.Width >= room).ToList();
        var filled = WithTrees(mesh, all.Where(p => p.Size < 0).Except(rooms));
        var parts = all.Where(p => p.Size > 0 && !IsInOne(mesh, filled, p)).ToList();
        if (parts.Count == 0)
        {
            return null;
        }
        var main = standing ? parts.MinBy(p => (p.Min.Y, -p.Size))! : parts.MaxBy(p => p.Size)!;
        parts.Remove(main);
        var loose = WithTrees(mesh, parts);
        rooms.RemoveAll(r => IsInOne(mesh, filled, r) || IsInOne(mesh, loose, r));
        return new SurfaceParts(main, parts, rooms);
    }

    /// <summary>Parts, each with what tells which places are in it, made when first asked.</summary>
    private static List<(SurfacePart Part, Lazy<TriangleTree> Tree)> WithTrees(SurfaceMesh mesh, IEnumerable<SurfacePart> parts) =>
        [.. parts.Select(p => (p, new Lazy<TriangleTree>(() => new TriangleTree([.. p.Triangles.Select(i => mesh.Points[i])]))))];

    /// <summary>Whether a part is inside one of some others.</summary>
    private static bool IsInOne(SurfaceMesh mesh, List<(SurfacePart Part, Lazy<TriangleTree> Tree)> others, SurfacePart part) =>
        others.Exists(o => o.Part.Holds(part) && o.Tree.Value.Inside(mesh.Points[part.Triangles[0]]));

    /// <summary>The parts of a surface, its hollows too.</summary>
    private static List<SurfacePart> Apart(SurfaceMesh mesh)
    {
        int[] joined = [.. Enumerable.Range(0, mesh.Points.Length)];
        int First(int p)
        {
            while (joined[p] != p)
            {
                p = joined[p] = joined[joined[p]];
            }
            return p;
        }
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            int a = First(mesh.Triangles[t]);
            joined[First(mesh.Triangles[t + 1])] = a;
            joined[First(mesh.Triangles[t + 2])] = a;
        }
        var parts = new Dictionary<int, SurfacePart>();
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            int first = First(mesh.Triangles[t]);
            var part = parts.GetValueOrDefault(first) ?? new SurfacePart([], 0, 0, new(float.MaxValue), new(float.MinValue));
            var (a, b, c) = (mesh.Points[mesh.Triangles[t]], mesh.Points[mesh.Triangles[t + 1]], mesh.Points[mesh.Triangles[t + 2]]);
            part.Triangles.AddRange(mesh.Triangles.AsSpan(t, 3));
            parts[first] = part with
            {
                Size = part.Size + Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0,
                Area = part.Area + Vector3.Cross(b - a, c - a).Length() / 2,
                Min = Vector3.Min(part.Min, Vector3.Min(a, Vector3.Min(b, c))),
                Max = Vector3.Max(part.Max, Vector3.Max(a, Vector3.Max(b, c))),
            };
        }
        return [.. parts.Values];
    }
}
