using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace TerrainEditor.App;

/// <summary>
/// The shapes running extensions draw for the objects of their prefabs.
/// </summary>
public static partial class ModExtensions
{
    /// <summary>The longest material or texture name a shape may give, and the largest picture file, in bytes.</summary>
    private const int LongestMaterial = 256, LargestPicture = 16 << 20;

    /// <summary>Whether a running extension draws shapes at all.</summary>
    public static bool AnyShapes => _state.Hooks.Any(l => l.Shapes.Count > 0);

    /// <summary>Whether a running extension draws shapes for a prefab.</summary>
    public static bool HasShapes(int prefab) => _state.Hooks.Any(l => l.Shapes.ContainsKey(prefab));

    /// <summary>The shapes running extensions draw for an object of a prefab (none when none does).</summary>
    /// <param name="prefab">The prefab's hash.</param>
    /// <param name="obj">The object, as drawn.</param>
    /// <param name="world">The world around it (<see cref="NoWorld"/>: nothing to find).</param>
    public static List<Shape> ShapesOf(int prefab, IObjectView obj, IWorldView world)
    {
        var shapes = new List<Shape>();
        foreach (var l in _state.Hooks)
        {
            foreach (var p in l.Shapes.GetValueOrDefault(prefab) ?? [])
            {
                shapes.AddRange(Guard(l, () => p.ShapesOf(obj, world)?.Where(CanDraw).ToList() ?? [], []));
            }
        }
        return shapes;
    }

    /// <summary>
    /// Whether a shape an extension gave can be drawn: whole triangles of corners it has, finite corners, and, when given,
    /// as many normals and texture places as corners, all finite, finite colours, a material's and a texture's name no longer than a name
    /// is and a picture no larger than one needs to be.
    /// </summary>
    public static bool CanDraw(Shape? s) =>
        s?.Vertices != null && s.Triangles != null && s.Triangles.Length % 3 == 0
        && Array.TrueForAll(s.Triangles, i => i >= 0 && i < s.Vertices.Length)
        && Array.TrueForAll(s.Vertices, Finite)
        && (s.Normals == null || s.Normals.Length == s.Vertices.Length && Array.TrueForAll(s.Normals, Finite))
        && (s.Uvs == null || s.Uvs.Length == s.Vertices.Length && Array.TrueForAll(s.Uvs, u => float.IsFinite(u.X) && float.IsFinite(u.Y)))
        && Finite(s.Color) && (s.PlainColor is not { } plain || Finite(plain))
        && s.Material is not { Length: > LongestMaterial } && s.Texture is not { Length: > LongestMaterial }
        && (s.Picture == null || s.Picture.File is { Length: > 0 and <= LargestPicture });

    /// <summary>Whether a colour is all numbers.</summary>
    private static bool Finite(Vector4 c) => float.IsFinite(c.X) && float.IsFinite(c.Y) && float.IsFinite(c.Z) && float.IsFinite(c.W);
}
