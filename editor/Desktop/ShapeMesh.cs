using System.Numerics;
using System.Runtime.InteropServices;
using ValheimWorldEditor.Sdk;

namespace TerrainEditor.Desktop;

/// <summary>
/// The triangles of the mods' extensions' shapes drawn with one material, gathered into one mesh for the graphics card,
/// in the layout of the models' (position, normal, texture place: 32 bytes a corner).
/// </summary>
internal sealed class ShapeMesh
{
    /// <summary>A corner as the graphics card reads it (GlView.SetUpVertexLayout).</summary>
    /// <param name="Position">Where it is.</param>
    /// <param name="Normal">The way the surface faces there.</param>
    /// <param name="Uv">Its place on the texture.</param>
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Corner(Vector3 Position, Vector3 Normal, Vector2 Uv);

    /// <summary>A triangle or a normal smaller than this (squared) points no way.</summary>
    private const float Nothing = 1e-12f;

    /// <summary>The corners gathered.</summary>
    private readonly List<Corner> _corners = [];

    /// <summary>The triangles gathered, three corners each.</summary>
    private readonly List<uint> _triangles = [];

    /// <summary>The corners gathered so far.</summary>
    public ReadOnlySpan<Corner> Corners => CollectionsMarshal.AsSpan(_corners);

    /// <summary>The triangles gathered so far: three indices into <see cref="Corners"/> each.</summary>
    public ReadOnlySpan<uint> Triangles => CollectionsMarshal.AsSpan(_triangles);

    /// <summary>
    /// Whether a shape has more than a colour: a preview of it is then drawn lit and textured, as the game's pieces' are,
    /// else flat in its colour.
    /// </summary>
    public static bool IsRich(Shape shape) => shape.Material != null || shape.Texture != null || shape.Picture != null || shape.Normals != null || shape.Uvs != null;

    /// <summary>
    /// From a frame of the game's (an object's, or the world's) to the view's: sized, turned and placed, z mirrored
    /// (Unity's space is left-handed, the view's right-handed).
    /// </summary>
    /// <param name="scale">The object's size.</param>
    /// <param name="turn">Its turn.</param>
    /// <param name="at">Its place in the view.</param>
    public static Matrix4x4 Frame(float scale, Quaternion turn, Vector3 at)
    {
        var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateScale(1, 1, -1);
        m.Translation = at;
        return m;
    }

    /// <summary>
    /// Adds a shape's triangles (those with no surface left out). A shape with normals keeps them, its corners shared as
    /// it shares them; without, every triangle is flat.
    /// </summary>
    /// <param name="shape">The shape, checked (ModExtensions.CanDraw).</param>
    /// <param name="toView">Its place in the mesh's frame, z mirrored (see <see cref="Frame"/>).</param>
    public void Add(Shape shape, Matrix4x4 toView)
    {
        int first = _corners.Count;
        var normals = shape.Normals;
        if (normals != null)
        {
            _corners.EnsureCapacity(first + shape.Vertices.Length);
            for (int i = 0; i < shape.Vertices.Length; i++)
            {
                _corners.Add(new Corner(Vector3.Transform(shape.Vertices[i], toView), Facing(normals[i], toView), Uv(shape, i)));
            }
        }
        // Mirroring z turns Unity's front faces into back faces: two corners swapped, as the models' (ModelStore.ReadMesh).
        for (int k = 0; k + 2 < shape.Triangles.Length; k += 3)
        {
            AddTriangle(shape, toView, normals == null ? -1 : first, (shape.Triangles[k], shape.Triangles[k + 2], shape.Triangles[k + 1]));
        }
    }

    /// <summary>
    /// Adds one triangle: its shape's shared corners (from <paramref name="first"/> on) where they have a normal, else
    /// corners of its own with the triangle's.
    /// </summary>
    private void AddTriangle(Shape shape, Matrix4x4 toView, int first, (int A, int B, int C) at)
    {
        var a = Vector3.Transform(shape.Vertices[at.A], toView);
        var b = Vector3.Transform(shape.Vertices[at.B], toView);
        var c = Vector3.Transform(shape.Vertices[at.C], toView);
        var n = Vector3.Cross(b - a, c - a);
        // (Not a number: corners too far apart to have a surface.)
        if (!(n.LengthSquared() >= Nothing) || !float.IsFinite(n.LengthSquared()))
        {
            return;
        }
        n = Vector3.Normalize(n);
        AddCorner(shape, first, at.A, a, n);
        AddCorner(shape, first, at.B, b, n);
        AddCorner(shape, first, at.C, c, n);
    }

    /// <summary>Adds one corner of a triangle: the shared one when it has a normal, else one of its own.</summary>
    private void AddCorner(Shape shape, int first, int corner, Vector3 position, Vector3 normal)
    {
        if (first >= 0 && _corners[first + corner].Normal != Vector3.Zero)
        {
            _triangles.Add((uint)(first + corner));
            return;
        }
        _triangles.Add((uint)_corners.Count);
        _corners.Add(new Corner(position, normal, Uv(shape, corner)));
    }

    /// <summary>A corner's place on the texture: 0, 0 when the shape gives none.</summary>
    private static Vector2 Uv(Shape shape, int corner) => shape.Uvs?[corner] ?? Vector2.Zero;

    /// <summary>A normal turned into the mesh's frame, a metre long; zero when it points no way.</summary>
    private static Vector3 Facing(Vector3 normal, Matrix4x4 toView)
    {
        var n = Vector3.TransformNormal(normal, toView);
        float size = n.LengthSquared();
        return size >= Nothing && float.IsFinite(size) ? n / MathF.Sqrt(size) : Vector3.Zero;
    }
}
