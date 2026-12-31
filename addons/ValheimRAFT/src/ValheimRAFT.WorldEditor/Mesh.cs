using System.Numerics;
using System.Runtime.CompilerServices;
using ValheimWorldEditor.Sdk;

namespace ValheimRAFT.WorldEditor;

/// <summary>Triangles gathered to be drawn with one <see cref="Finish"/>: corners with the way they face and their place on its picture.</summary>
internal sealed class Mesh
{
    /// <summary>How many sides a rope is drawn with.</summary>
    private const int Sides = 6;

    /// <summary>The corners.</summary>
    public List<Vector3> Corners { get; } = [];

    /// <summary>The way the surface faces at each corner.</summary>
    public List<Vector3> Normals { get; } = [];

    /// <summary>Each corner's place on the picture.</summary>
    public List<Vector2> Uvs { get; } = [];

    /// <summary>Three corners a triangle, clockwise seen from the front.</summary>
    public List<int> Triangles { get; } = [];

    /// <summary>Adds a corner.</summary>
    /// <returns>Its number.</returns>
    public int Add(Vector3 corner, Vector3 normal, Vector2 uv)
    {
        Corners.Add(corner);
        Normals.Add(normal);
        Uvs.Add(uv);
        return Corners.Count - 1;
    }

    /// <summary>
    /// Adds a straight rope, round, its picture laid along it by the metre, as Unity lays it on the mod's lines (their
    /// "tile" mode: once a metre, the material's own tiling on top), and across it once on the half seen from any side.
    /// </summary>
    /// <param name="from">Where it starts.</param>
    /// <param name="to">Where it ends (not where it starts).</param>
    /// <param name="radius">Its half thickness.</param>
    /// <param name="start">How many metres of rope come before it.</param>
    public void AddRope(Vector3 from, Vector3 to, float radius, float start = 0)
    {
        float length = Vector3.Distance(from, to);
        var (side, up) = Across((to - from) / length);
        int first = Corners.Count;
        for (int i = 0; i <= Sides; i++)
        {
            float turn = i / (float)Sides, angle = turn * 2 * (float)Math.PI;
            var outward = (side * (float)Math.Cos(angle)) + (up * (float)Math.Sin(angle));
            Add(from + (outward * radius), outward, new Vector2(start, turn * 2));
            Add(to + (outward * radius), outward, new Vector2(start + length, turn * 2));
        }
        for (int i = first; i < first + (Sides * 2); i += 2)
        {
            Triangles.AddRange([i, i + 1, i + 2, i + 2, i + 1, i + 3]);
        }
    }

    /// <summary>
    /// Two ways across a line, square to it and to each other: on the level (along x for a line straight up or down),
    /// and the other.
    /// </summary>
    public static (Vector3 Side, Vector3 Up) Across(Vector3 direction)
    {
        var side = Vector3.Cross(direction, Vector3.UnitY);
        side = side.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(side);
        return (side, Vector3.Normalize(Vector3.Cross(side, direction)));
    }

    /// <summary>Adds a box along the axes, the whole picture on each of its faces, as on Unity's cube.</summary>
    /// <param name="middle">Its middle.</param>
    /// <param name="size">Its size.</param>
    public void AddBox(Vector3 middle, Vector3 size)
    {
        // Each face by the way it looks, and the ways its picture goes, across then up it.
        AddFace(Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY);
        AddFace(-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY);
        AddFace(Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ);
        AddFace(-Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ);
        AddFace(Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY);
        AddFace(-Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY);

        void AddFace(Vector3 normal, Vector3 across, Vector3 up)
        {
            int first = Corners.Count;
            foreach (var at in new Vector2[] { new(0, 0), new(0, 1), new(1, 1), new(1, 0) })
            {
                Add(middle + (size * ((normal / 2) + (across * (at.X - 0.5f)) + (up * (at.Y - 0.5f)))), normal, at);
            }
            Triangles.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }
    }

    /// <summary>
    /// The triangles as a shape. Only for an editor that draws materials (<see cref="Looks.Materials"/>): never inlined,
    /// since an older one lacks the members it sets.
    /// </summary>
    /// <param name="finish">What they are drawn with.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public Shape ToShape(Finish finish)
    {
        var shape = new Shape([.. Corners], [.. Triangles], finish.Tint)
        {
            Normals = [.. Normals],
            Uvs = [.. Uvs],
            Material = finish.Material,
            PlainColor = finish.Plain,
        };
        if (finish.Picture is { } picture)
        {
            shape.Picture = Pictures.Of(picture);
        }
        if (finish.Texture is { } texture)
        {
            SetTexture(shape, texture);
        }
        return shape;
    }

    /// <summary>Sets a member of editors from 1.156.0 on: never inlined, as <see cref="ToShape"/> is not.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SetTexture(Shape shape, string texture) => shape.Texture = texture;

    /// <summary>The pictures as the editor takes them, one object each, which it reads once. Apart: its field names a class older editors lack.</summary>
    private static class Pictures
    {
        private static readonly ConditionalWeakTable<byte[], ShapePicture> Made = new();

        public static ShapePicture Of(byte[] file) => Made.GetValue(file, f => new ShapePicture(f));
    }
}
