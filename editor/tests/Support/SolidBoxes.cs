using System.Numerics;

namespace WorldEditor.Tests;

/// <summary>
/// Solid boxes made of triangles, as the walls and floors a walker is stopped by.
/// </summary>
public static class SolidBoxes
{
    /// <summary>
    /// A box's twelve triangles, three corners each.
    /// </summary>
    public static Vector3[] Box(Vector3 min, Vector3 max)
    {
        Vector3 At(int x, int y, int z) => new(x == 0 ? min.X : max.X, y == 0 ? min.Y : max.Y, z == 0 ? min.Z : max.Z);
        static Vector3[] Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => [a, b, c, a, c, d];
        return
        [
            .. Side(At(0, 0, 0), At(1, 0, 0), At(1, 0, 1), At(0, 0, 1)),
            .. Side(At(0, 1, 0), At(1, 1, 0), At(1, 1, 1), At(0, 1, 1)),
            .. Side(At(0, 0, 0), At(1, 0, 0), At(1, 1, 0), At(0, 1, 0)),
            .. Side(At(0, 0, 1), At(1, 0, 1), At(1, 1, 1), At(0, 1, 1)),
            .. Side(At(0, 0, 0), At(0, 0, 1), At(0, 1, 1), At(0, 1, 0)),
            .. Side(At(1, 0, 0), At(1, 0, 1), At(1, 1, 1), At(1, 1, 0)),
        ];
    }

    /// <summary>
    /// A floor, half a metre thick, whose top is at this height.
    /// </summary>
    public static Vector3[] Floor(float minX, float minZ, float maxX, float maxZ, float top = 0) => Box(new(minX, top - 0.5f, minZ), new(maxX, top, maxZ));
}
