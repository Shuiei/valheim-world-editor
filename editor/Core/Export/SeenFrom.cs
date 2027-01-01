using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>
/// How much of each place round a printed building is seen from outside: in cubes of a few cells, from how many directions
/// light comes straight in. In a room it is little, and only near its door and windows.
/// </summary>
internal sealed class SeenFrom
{
    /// <summary>The cells along a cube's side.</summary>
    public const int Cube = 4;

    /// <summary>How many cubes along a block's side.</summary>
    private const int PerBlock = FieldGrid.Side / Cube;

    /// <summary>How many directions light comes from (a byte counts them).</summary>
    private const int Directions = 200;

    /// <summary>How many are followed at once, each of these with a count of its own for every cube.</summary>
    private const int AtOnce = 8;

    /// <summary>How many cubes along x, y and z.</summary>
    private readonly int _wide, _high, _deep;

    /// <summary>The cubes with something in them.</summary>
    private readonly bool[] _blocked;

    /// <summary>The share of the directions that reach each cube.</summary>
    private readonly float[] _seen;

    /// <summary>Works it out.</summary>
    /// <param name="grid">The building.</param>
    /// <param name="cancel">Stops it.</param>
    public SeenFrom(FieldGrid grid, CancellationToken cancel)
    {
        (_wide, _high, _deep) = (grid.X * PerBlock, grid.Y * PerBlock, grid.Z * PerBlock);
        _blocked = new bool[_wide * _high * _deep];
        Parallel.For(0, grid.Count, block => Block(grid, block));
        byte[] count = new byte[_blocked.Length];
        Parallel.For(0, Directions, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = AtOnce }, () => new byte[count.Length], (i, _, own) =>
        {
            Follow(Direction(i), own);
            return own;
        }, own =>
        {
            lock (count)
            {
                for (int i = 0; i < own.Length; i++)
                {
                    count[i] += own[i];
                }
            }
        });
        _seen = Array.ConvertAll(count, n => (float)n / Directions);
    }

    /// <summary>One of the directions, spread evenly all round.</summary>
    private static Vector3 Direction(int i)
    {
        float y = 1 - (2 * i + 1f) / Directions, round = MathF.Sqrt(1 - y * y);
        var (sin, cos) = MathF.SinCos(i * MathF.PI * (3 - MathF.Sqrt(5)));
        return new Vector3(round * cos, y, round * sin);
    }

    /// <summary>A cube's index.</summary>
    private int At(int x, int y, int z) => (z * _high + y) * _wide + x;

    /// <summary>Marks the cubes of a block that have something in them.</summary>
    private void Block(FieldGrid grid, int block)
    {
        float[]? points = grid.Block(block);
        if (points == null && !grid.IsFull(block))
        {
            return;
        }
        var (bx, by, bz) = grid.Place(block);
        for (int i = 0; i < FieldGrid.Points; i++)
        {
            if (points == null || points[i] < 0)
            {
                int x = i % FieldGrid.Side, y = i / FieldGrid.Side % FieldGrid.Side, z = i / (FieldGrid.Side * FieldGrid.Side);
                _blocked[At(bx * PerBlock + x / Cube, by * PerBlock + y / Cube, bz * PerBlock + z / Cube)] = true;
            }
        }
    }

    /// <summary>
    /// Counts the cubes light from one direction reaches: layer by layer across the axis it goes along most, each cube lit
    /// when the one it comes from in the layer before is.
    /// </summary>
    /// <param name="way">The way the light goes.</param>
    /// <param name="count">Counts each cube reached.</param>
    private void Follow(Vector3 way, byte[] count)
    {
        var size = Vector3.Abs(way);
        // The layers' axis, and the two in a layer: how many cubes, how far on in the array, how far the light goes.
        (int Count, int Step, float Way)[] axes = [(_wide, 1, way.X), (_high, _wide, way.Y), (_deep, _wide * _high, way.Z)];
        int most = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
        var (along, u, v) = (axes[most], axes[(most + 1) % 3], axes[(most + 2) % 3]);
        var (goesU, goesV) = (u.Way / MathF.Abs(along.Way), v.Way / MathF.Abs(along.Way));
        bool[] before = new bool[u.Count * v.Count], lit = new bool[before.Length];
        Array.Fill(before, true);
        for (int layer = 0; layer < along.Count; layer++)
        {
            int from = (along.Way > 0 ? layer : along.Count - 1 - layer) * along.Step;
            int du = Moved(goesU, layer), dv = Moved(goesV, layer);
            for (int j = 0; j < v.Count; j++)
            {
                for (int i = 0; i < u.Count; i++)
                {
                    int cube = from + i * u.Step + j * v.Step, fromU = i - du, fromV = j - dv;
                    bool outside = fromU < 0 || fromV < 0 || fromU >= u.Count || fromV >= v.Count;
                    bool now = !_blocked[cube] && (outside || before[fromV * u.Count + fromU]);
                    lit[j * u.Count + i] = now;
                    count[cube] += now ? (byte)1 : (byte)0;
                }
            }
            (before, lit) = (lit, before);
        }
    }

    /// <summary>How many cubes aside light goes into a layer, when it goes this far aside in each.</summary>
    private static int Moved(float aside, int layer) => (int)MathF.Round(layer * aside) - (int)MathF.Round((layer - 1) * aside);

    /// <summary>The share seen at a cell, between the cubes round it; null in a cube with something in it.</summary>
    public float? Of(int x, int y, int z)
    {
        if (_blocked[At(x / Cube, y / Cube, z / Cube)])
        {
            return null;
        }
        var at = new Vector3(x, y, z) / Cube - new Vector3(0.5f - 0.5f / Cube);
        var (x0, y0, z0) = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z));
        float sum = 0, weights = 0;
        for (int n = 0; n < 8; n++)
        {
            var (cx, cy, cz) = (x0 + (n & 1), y0 + (n >> 1 & 1), z0 + (n >> 2));
            if (cx < 0 || cy < 0 || cz < 0 || cx >= _wide || cy >= _high || cz >= _deep || _blocked[At(cx, cy, cz)])
            {
                continue;
            }
            float weight = (1 - MathF.Abs(at.X - cx)) * (1 - MathF.Abs(at.Y - cy)) * (1 - MathF.Abs(at.Z - cz));
            sum += weight * _seen[At(cx, cy, cz)];
            weights += weight;
        }
        return weights > 0 ? sum / weights : _seen[At(x / Cube, y / Cube, z / Cube)];
    }

    /// <summary>The least and the most seen in a block and just round it (blocks with nothing in them).</summary>
    public (float Least, float Most) In(int bx, int by, int bz)
    {
        var (least, most) = (float.MaxValue, float.MinValue);
        for (int z = Math.Max(0, bz * PerBlock - 1); z < Math.Min(_deep, (bz + 1) * PerBlock + 1); z++)
        {
            for (int y = Math.Max(0, by * PerBlock - 1); y < Math.Min(_high, (by + 1) * PerBlock + 1); y++)
            {
                for (int x = Math.Max(0, bx * PerBlock - 1); x < Math.Min(_wide, (bx + 1) * PerBlock + 1); x++)
                {
                    if (!_blocked[At(x, y, z)])
                    {
                        (least, most) = (MathF.Min(least, _seen[At(x, y, z)]), MathF.Max(most, _seen[At(x, y, z)]));
                    }
                }
            }
        }
        return (least, most);
    }
}
