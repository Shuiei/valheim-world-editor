using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>
/// The base under a printed building, in cells of the grid: flat, and rising where something stands a little above it. A
/// building taken from uneven ground has things at many heights, which would else hang over a flat base.
/// </summary>
internal sealed class PrintBase
{
    /// <summary>The corners of the plate: its underside, and its flat top.</summary>
    private readonly Vector3 _min, _max;

    /// <summary>How many points the grid has along x and z.</summary>
    private readonly int _wide, _deep;

    /// <summary>The top's height at each point of the grid, row by row.</summary>
    private readonly float[] _top;

    /// <summary>A flat base.</summary>
    /// <param name="grid">The grid it goes in.</param>
    /// <param name="min">Its lowest corner.</param>
    /// <param name="max">Its highest corner.</param>
    public PrintBase(FieldGrid grid, Vector3 min, Vector3 max)
    {
        (_min, _max) = (min, max);
        (_wide, _deep) = (grid.X * FieldGrid.Side, grid.Z * FieldGrid.Side);
        _top = new float[_wide * _deep];
        Array.Fill(_top, max.Y);
    }

    /// <summary>The height of its flat top.</summary>
    public float Top => _max.Y;

    /// <summary>
    /// Raises it to what stands no higher than this above its flat top, sloping down around it as a mound.
    /// </summary>
    /// <param name="mesh">The building's surface.</param>
    /// <param name="parts">What is not joined to the base.</param>
    /// <param name="most">How high it may rise, in cells; also how much of a thing's underside it meets, a third of it.</param>
    /// <returns>Whether it rose anywhere.</returns>
    public bool RiseTo(SurfaceMesh mesh, IEnumerable<SurfacePart> parts, float most)
    {
        bool rose = false;
        foreach (var part in parts.Where(p => p.Min.Y <= _max.Y + most))
        {
            foreach (int i in part.Triangles)
            {
                var p = mesh.Points[i];
                if (p.Y <= MathF.Min(part.Min.Y + most / 3, _max.Y + most))
                {
                    int at = (int)MathF.Round(p.Z) * _wide + (int)MathF.Round(p.X);
                    // (A cell into it, to be joined.)
                    _top[at] = MathF.Max(_top[at], p.Y + 1);
                    rose = true;
                }
            }
        }
        if (rose)
        {
            Slope();
        }
        return rose;
    }

    /// <summary>Lets the top go down no steeper than one cell a cell: over the points forwards, then backwards.</summary>
    private void Slope()
    {
        for (int i = 0; i < _top.Length; i++)
        {
            _top[i] = MathF.Max(_top[i], Highest(i % _wide, i / _wide, -1));
        }
        for (int i = _top.Length - 1; i >= 0; i--)
        {
            _top[i] = MathF.Max(_top[i], Highest(i % _wide, i / _wide, 1));
        }
    }

    /// <summary>The height a point must have for the slope from the four round it that were gone over already.</summary>
    private float Highest(int x, int z, int step)
    {
        float most = float.MinValue;
        void From(int fx, int fz, float away)
        {
            if (fx >= 0 && fz >= 0 && fx < _wide && fz < _deep)
            {
                most = MathF.Max(most, _top[fz * _wide + fx] - away);
            }
        }
        From(x + step, z, 1);
        From(x, z + step, 1);
        From(x + step, z + step, MathF.Sqrt(2));
        From(x - step, z + step, MathF.Sqrt(2));
        return most;
    }

    /// <summary>Joins it to what is in the grid, and takes away all that is under it.</summary>
    /// <param name="grid">The grid.</param>
    public void JoinTo(FieldGrid grid)
    {
        float highest = _top.Max() + FieldGrid.Band;
        Parallel.For(0, grid.Count, block =>
        {
            var (bx, by, bz) = grid.Place(block);
            var corner = new Vector3(bx, by, bz) * FieldGrid.Side;
            if (corner.Y <= highest)
            {
                grid.Change(block, (x, y, z, was) => MathF.Max(MathF.Min(was, At(corner + new Vector3(x, y, z))), _min.Y - corner.Y - y));
            }
        });
    }

    /// <summary>How far a point of the grid is from its surface, about: negative inside.</summary>
    private float At(Vector3 p)
    {
        float top = _top[(int)p.Z * _wide + (int)p.X];
        // Straight up is farther than across, on a slope.
        float over = (p.Y - top) * (top > _max.Y ? 0.7f : 1);
        float beside = MathF.Max(MathF.Max(_min.X - p.X, p.X - _max.X), MathF.Max(_min.Z - p.Z, p.Z - _max.Z));
        return MathF.Max(MathF.Max(over, beside), _min.Y - p.Y);
    }
}
