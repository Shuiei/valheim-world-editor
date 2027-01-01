using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>A triangle of a piece to print, in cells of the grid.</summary>
/// <param name="A">Its first corner.</param>
/// <param name="B">Its second corner.</param>
/// <param name="C">Its third corner.</param>
/// <param name="Thicken">How much thicker the surface is made on both its sides, at each corner.</param>
/// <param name="Cut">What it is cut out by; null when it is whole.</param>
internal readonly record struct PrintTriangle(Vector3 A, Vector3 B, Vector3 C, Vector3 Thicken, PrintCut? Cut);

/// <summary>A texture that cuts a triangle out: nothing is printed where it is see-through.</summary>
/// <param name="Image">The texture.</param>
/// <param name="A">The first corner's place on it.</param>
/// <param name="B">The second corner's.</param>
/// <param name="C">The third corner's.</param>
/// <param name="Least">The texture's alpha from which the triangle is there.</param>
internal sealed record PrintCut(ExportImage Image, Vector2 A, Vector2 B, Vector2 C, float Least)
{
    /// <summary>Whether the triangle is there at a place on it.</summary>
    /// <param name="at">How much of each corner the place is.</param>
    public bool IsThere(Vector3 at) => Image.Alpha(A * at.X + B * at.Y + C * at.Z) >= Least;

    /// <summary>How much of the triangle is there (0..1), from places spread over it, closer together the larger it is on the texture.</summary>
    public float Share()
    {
        var size = new Vector2(Image.Width, Image.Height);
        float longest = MathF.Max(((B - A) * size).Length(), MathF.Max(((C - A) * size).Length(), ((C - B) * size).Length()));
        int steps = (int)Math.Clamp(longest / 4, 3, 48), there = 0, all = 0;
        for (int i = 0; i < steps; i++)
        {
            for (int j = 0; i + j < steps; j++)
            {
                float u = (i + 1 / 3f) / steps, v = (j + 1 / 3f) / steps;
                there += IsThere(new Vector3(1 - u - v, u, v)) ? 1 : 0;
                all++;
            }
        }
        return there / (float)all;
    }
}

/// <summary>
/// One object of the building, to print: its triangles at their place in the grid, which points are inside it, and how
/// much thicker it is made where it is thinner than can be printed.
/// </summary>
internal sealed class PrintPiece
{
    /// <summary>Just off a surface, in cells.</summary>
    private const float Off = 0.02f;

    /// <summary>
    /// How far every surface is moved out at least, in cells: pieces side by side then always join, where the surface
    /// they share would else be neither in nor out of them.
    /// </summary>
    public const float LeastThicken = 0.25f;

    /// <summary>The triangles, those the texture leaves nothing of left out.</summary>
    public PrintTriangle[] Triangles { get; }

    /// <summary>The box round them.</summary>
    public Vector3 Min { get; } = new(float.MaxValue);

    /// <inheritdoc cref="Min"/>
    public Vector3 Max { get; } = new(float.MinValue);

    /// <summary>Whether some of it was thinner than can be printed.</summary>
    public bool Thin { get; }

    /// <summary>What says which points are inside: the triangles that are there, mostly.</summary>
    private readonly TriangleTree _tree;

    /// <summary>The least thickness, in cells.</summary>
    private readonly float _least;

    /// <summary>Makes one.</summary>
    /// <param name="scene">The building.</param>
    /// <param name="o">The object.</param>
    /// <param name="toGrid">From the building's metres to the grid's cells.</param>
    /// <param name="least">The least thickness, in cells.</param>
    public PrintPiece(ExportScene scene, ExportObject o, Matrix4x4 toGrid, float least)
    {
        _least = least;
        var place = o.Place * toGrid;
        // Mirrored by its size: its triangles are the other way round.
        bool mirrored = place.GetDeterminant() < 0;
        var triangles = new List<PrintTriangle>();
        var solid = new List<Vector3>();
        foreach (var part in scene.Meshes[o.Mesh].Parts)
        {
            var at = Array.ConvertAll(part.Positions, p => Vector3.Transform(p, place));
            for (int i = 0; i + 2 < part.Triangles.Length; i += 3)
            {
                var (a, b, c) = ((int)part.Triangles[i], (int)part.Triangles[i + (mirrored ? 2 : 1)], (int)part.Triangles[i + (mirrored ? 1 : 2)]);
                var cut = CutOf(scene, part, a, b, c);
                float share = cut?.Share() ?? 1;
                if (share <= 0 || Vector3.Cross(at[b] - at[a], at[c] - at[a]).LengthSquared() < 1e-12f)
                {
                    continue;
                }
                triangles.Add(new PrintTriangle(at[a], at[b], at[c], default, share < 1 ? cut : null));
                if (share >= 0.5f)
                {
                    solid.AddRange([at[a], at[b], at[c]]);
                }
            }
        }
        _tree = new TriangleTree([.. solid]);
        Triangles = new PrintTriangle[triangles.Count];
        for (int i = 0; i < Triangles.Length; i++)
        {
            var t = triangles[i];
            var thicken = Thicken(t);
            Triangles[i] = t with { Thicken = thicken };
            Thin |= MathF.Max(thicken.X, MathF.Max(thicken.Y, thicken.Z)) > LeastThicken;
            Min = Vector3.Min(Min, Vector3.Min(t.A, Vector3.Min(t.B, t.C)));
            Max = Vector3.Max(Max, Vector3.Max(t.A, Vector3.Max(t.B, t.C)));
        }
    }

    /// <summary>What cuts a triangle out; null when nothing does.</summary>
    private static PrintCut? CutOf(ExportScene scene, ExportPart part, int a, int b, int c)
    {
        var m = scene.Materials[part.Material];
        return m.Cutoff > 0 && m.Color.W > 0 && m.Image is { } image
            ? new PrintCut(scene.Images[image], part.Uvs[a], part.Uvs[b], part.Uvs[c], m.Cutoff / m.Color.W) : null;
    }

    /// <summary>Whether a point of the grid is inside the piece.</summary>
    /// <param name="p">The point.</param>
    public bool Inside(Vector3 p) =>
        p.X >= Min.X && p.Y >= Min.Y && p.Z >= Min.Z && p.X <= Max.X && p.Y <= Max.Y && p.Z <= Max.Z && _tree.Inside(p);

    /// <summary>How much thicker a triangle's surface is made on both its sides, near each corner.</summary>
    private Vector3 Thicken(in PrintTriangle t)
    {
        var way = Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A));
        var middle = (t.A + t.B + t.C) / 3;
        return new Vector3(Thicken(Vector3.Lerp(t.A, middle, 0.1f), way), Thicken(Vector3.Lerp(t.B, middle, 0.1f), way), Thicken(Vector3.Lerp(t.C, middle, 0.1f), way));
    }

    /// <summary>
    /// The same at one place: half of what the piece lacks there to be as thick as can be printed; all of it for a sheet,
    /// with nothing inside on either side.
    /// </summary>
    private float Thicken(Vector3 at, Vector3 way)
    {
        float thick = MathF.Max(Depth(at, -way), Depth(at, way));
        return MathF.Max((_least - thick) / 2, LeastThicken);
    }

    /// <summary>How far the piece's inside goes from a place on its surface, no farther than the least thickness.</summary>
    private float Depth(Vector3 at, Vector3 way)
    {
        float deep = 0;
        // Through the surfaces met on the way while it stays inside: beams run into each other.
        for (int i = 0; i < 4 && deep < _least; i++)
        {
            float next = _tree.Hit(at + way * (deep + Off), way, _least - deep) is { } far ? deep + Off + far : _least;
            if (!_tree.Inside(at + way * ((deep + next) / 2)))
            {
                break;
            }
            deep = next;
        }
        return deep;
    }
}
