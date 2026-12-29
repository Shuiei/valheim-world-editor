using System.Collections.Generic;
using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace ExampleVehicles.WorldEditor;

/// <summary>
/// The posts themselves (Keys.Post), which the mod makes while the game runs: a square one of the game's own wood, with
/// the picture running up it. The same whatever a post's data says, so it is also what the Place and Paste tools preview
/// and what a click on a post is tried against.
/// </summary>
/// <param name="materials">Draws a shape with a material of the game's.</param>
public sealed class Posts(GameMaterials materials) : IShapeProvider
{
    /// <summary>The wood of the game's walls and beams, by its name in the game's files.</summary>
    public const string Wood = "woodwall";

    /// <summary>Half as thick as it is, and as high as it is, in metres.</summary>
    private const float Half = 0.1f, Height = 2.1f;

    /// <summary>The wood's colour when it cannot be read.</summary>
    private static readonly Vector4 Plain = new(0.45f, 0.32f, 0.2f, 1);

    /// <inheritdoc/>
    public IEnumerable<Shape> ShapesOf(IObjectView obj, IWorldView world) => [At(Vector3.Zero)];

    /// <summary>A post standing here.</summary>
    /// <param name="foot">The middle of its foot.</param>
    public Shape At(Vector3 foot)
    {
        var corners = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        // A face: its bottom left corner as seen from outside, the way to its right and the way up it. Corners of its
        // own, as each face has its place on the picture; no normals given, so each face is flat.
        void Face(Vector3 from, Vector3 right, Vector3 up)
        {
            int first = corners.Count;
            corners.AddRange([foot + from, foot + from + up, foot + from + up + right, foot + from + right]);
            uvs.AddRange([new(0, 0), new(0, up.Length()), new(right.Length(), up.Length()), new(right.Length(), 0)]);
            // Clockwise seen from outside.
            triangles.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }
        Vector3 x = new(2 * Half, 0, 0), z = new(0, 0, 2 * Half), up = new(0, Height, 0);
        Face(new(-Half, 0, -Half), x, up);
        Face(new(Half, 0, -Half), z, up);
        Face(new(Half, 0, Half), -x, up);
        Face(new(-Half, 0, Half), -z, up);
        Face(new(-Half, Height, -Half), x, z);
        return materials.Draw([.. corners], [.. triangles], Wood, [.. uvs], Vector4.One, Plain);
    }
}
