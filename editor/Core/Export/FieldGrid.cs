namespace TerrainEditor.Export;

/// <summary>
/// How far each point of a grid is from the surface of a solid, in cells: negative inside it. Kept only near the surface,
/// in blocks of <see cref="Side"/> points a side; the other blocks are all inside or all outside.
/// </summary>
internal sealed class FieldGrid
{
    /// <summary>Points along a block's side.</summary>
    public const int Side = 16;

    /// <summary>Points in a block.</summary>
    public const int Points = Side * Side * Side;

    /// <summary>No point is said to be farther from the surface than this.</summary>
    public const float Band = 2;

    /// <summary>How many blocks along x, y and z.</summary>
    public int X { get; }

    /// <inheritdoc cref="X"/>
    public int Y { get; }

    /// <inheritdoc cref="X"/>
    public int Z { get; }

    /// <summary>How many blocks there are.</summary>
    public int Count => _blocks.Length;

    /// <summary>The blocks near the surface; null for the others.</summary>
    private readonly float[]?[] _blocks;

    /// <summary>The blocks all inside.</summary>
    private readonly bool[] _full;

    /// <summary>One held while a block is changed, for many blocks each.</summary>
    private readonly Lock[] _locks = [.. Enumerable.Range(0, 64).Select(_ => new Lock())];

    /// <summary>An empty grid: every point outside.</summary>
    public FieldGrid(int x, int y, int z)
    {
        (X, Y, Z) = (x, y, z);
        _blocks = new float[x * y * z][];
        _full = new bool[_blocks.Length];
    }

    /// <summary>A block's index.</summary>
    public int At(int x, int y, int z) => (z * Y + y) * X + x;

    /// <summary>Where a block is, in blocks.</summary>
    public (int X, int Y, int Z) Place(int block) => (block % X, block / X % Y, block / X / Y);

    /// <summary>A block's points; null when they are all inside or all outside (<see cref="IsFull"/>).</summary>
    public float[]? Block(int block) => _full[block] ? null : _blocks[block];

    /// <summary>Whether all of a block is inside.</summary>
    public bool IsFull(int block) => _full[block];

    /// <summary>Whether a point of the grid is inside; none past its edges is.</summary>
    public bool IsIn(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= X * Side || y >= Y * Side || z >= Z * Side)
        {
            return false;
        }
        int block = At(x / Side, y / Side, z / Side);
        return _full[block] || _blocks[block] is { } points && points[(z % Side * Side + y % Side) * Side + x % Side] < 0;
    }

    /// <summary>How far a point of the grid is from the surface; past its edges all is outside.</summary>
    public float Distance(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= X * Side || y >= Y * Side || z >= Z * Side)
        {
            return Band;
        }
        int block = At(x / Side, y / Side, z / Side);
        return _full[block] ? -Band : _blocks[block]?[(z % Side * Side + y % Side) * Side + x % Side] ?? Band;
    }

    /// <summary>Makes all of a block inside.</summary>
    public void Fill(int block)
    {
        lock (_locks[block % _locks.Length])
        {
            _full[block] = true;
            _blocks[block] = null;
        }
    }

    /// <summary>Makes all of a block outside.</summary>
    public void Empty(int block)
    {
        _full[block] = false;
        _blocks[block] = null;
    }

    /// <summary>Joins a solid's points in a block to what is there.</summary>
    /// <param name="block">The block.</param>
    /// <param name="points">How far the solid's surface is from each.</param>
    public void Join(int block, ReadOnlySpan<float> points)
    {
        lock (_locks[block % _locks.Length])
        {
            if (_full[block])
            {
                return;
            }
            if (_blocks[block] is not { } there)
            {
                _blocks[block] = points.ToArray();
                return;
            }
            for (int i = 0; i < there.Length; i++)
            {
                there[i] = MathF.Min(there[i], points[i]);
            }
        }
    }

    /// <summary>Changes every point of a block, kept as points from then on.</summary>
    /// <param name="block">The block.</param>
    /// <param name="change">From a point's place in the block and what it was, what it is now.</param>
    public void Change(int block, Func<int, int, int, float, float> change)
    {
        float[] points = Block(block) ?? NewBlock(_full[block] ? -Band : Band);
        for (int z = 0; z < Side; z++)
        {
            for (int y = 0; y < Side; y++)
            {
                for (int x = 0; x < Side; x++)
                {
                    int i = (z * Side + y) * Side + x;
                    points[i] = Math.Clamp(change(x, y, z, points[i]), -Band, Band);
                }
            }
        }
        _blocks[block] = points;
        _full[block] = false;
    }

    /// <summary>A block whose points are all the same.</summary>
    private static float[] NewBlock(float value)
    {
        float[] points = new float[Points];
        Array.Fill(points, value);
        return points;
    }
}
