using System.Numerics;

namespace TerrainEditor.Editing;

/// <summary>
/// What stops a walker, as triangles in the world (a dungeon's rooms and what stands in them), found by place: only
/// those near the walker are tried at each step.
/// </summary>
public sealed class WalkSolids
{
    /// <summary>The size of the squares the triangles are sorted into, in metres.</summary>
    private const float Cell = 2f;

    /// <summary>The triangles, three corners each.</summary>
    private readonly Vector3[] _corners;

    /// <summary>The triangles over each square (their first corner's index).</summary>
    private readonly Dictionary<(int X, int Z), List<int>> _cells = [];

    /// <summary>Sorts the triangles.</summary>
    /// <param name="corners">Three corners for each triangle, in world metres.</param>
    public WalkSolids(Vector3[] corners)
    {
        _corners = corners;
        for (int i = 0; i + 2 < corners.Length; i += 3)
        {
            var min = Vector3.Min(corners[i], Vector3.Min(corners[i + 1], corners[i + 2]));
            var max = Vector3.Max(corners[i], Vector3.Max(corners[i + 1], corners[i + 2]));
            for (int x = At(min.X); x <= At(max.X); x++)
            {
                for (int z = At(min.Z); z <= At(max.Z); z++)
                {
                    (_cells.TryGetValue((x, z), out var list) ? list : _cells[(x, z)] = []).Add(i);
                }
            }
        }
    }

    /// <summary>How many triangles there are.</summary>
    public int Count => _corners.Length / 3;

    /// <summary>The square a coordinate is in.</summary>
    private static int At(float v) => (int)MathF.Floor(v / Cell);

    /// <summary>The triangles that come into a box, some of them twice.</summary>
    /// <param name="min">The box's lowest corner.</param>
    /// <param name="max">Its highest corner.</param>
    internal IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> In(Vector3 min, Vector3 max)
    {
        for (int x = At(min.X); x <= At(max.X); x++)
        {
            for (int z = At(min.Z); z <= At(max.Z); z++)
            {
                if (!_cells.TryGetValue((x, z), out var list))
                {
                    continue;
                }
                foreach (int i in list)
                {
                    Vector3 a = _corners[i], b = _corners[i + 1], c = _corners[i + 2];
                    var low = Vector3.Min(a, Vector3.Min(b, c));
                    var high = Vector3.Max(a, Vector3.Max(b, c));
                    if (low.X <= max.X && low.Y <= max.Y && low.Z <= max.Z && high.X >= min.X && high.Y >= min.Y && high.Z >= min.Z)
                    {
                        yield return (a, b, c);
                    }
                }
            }
        }
    }

    /// <summary>
    /// The highest surface straight under a point.
    /// </summary>
    /// <param name="p">The point.</param>
    /// <returns>Its height, or null when there is nothing under the point.</returns>
    public float? Under(Vector3 p)
    {
        float? best = null;
        if (!_cells.TryGetValue((At(p.X), At(p.Z)), out var list))
        {
            return null;
        }
        foreach (int i in list)
        {
            if (HeightAt(_corners[i], _corners[i + 1], _corners[i + 2], p.X, p.Z) is float y && y <= p.Y && !(y <= best))
            {
                best = y;
            }
        }
        return best;
    }

    /// <summary>A triangle's height over a point of the plan; null beside it, or when it stands upright.</summary>
    private static float? HeightAt(Vector3 a, Vector3 b, Vector3 c, float x, float z)
    {
        float area = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
        if (MathF.Abs(area) < 1e-7f)
        {
            return null;
        }
        float v = ((x - a.X) * (c.Z - a.Z) - (c.X - a.X) * (z - a.Z)) / area;
        float w = ((b.X - a.X) * (z - a.Z) - (x - a.X) * (b.Z - a.Z)) / area;
        // A hair past the edge counts: two triangles side by side leave no gap between them.
        const float Hair = -1e-4f;
        return v < Hair || w < Hair || v + w > 1 - Hair ? null : a.Y + v * (b.Y - a.Y) + w * (c.Y - a.Y);
    }
}
