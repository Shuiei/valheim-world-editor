namespace TerrainEditor.Export;

/// <summary>
/// Fills what cannot be seen of a printed building from outside: its rooms (unless they are kept empty), and the gaps between its pieces. Doors and
/// windows stay as niches. Less to print, and the roof and the floors rest on what is under them. Close over the base more is
/// filled, and most under what stands a little above it: a house seen from the sides only then rests on it, all across.
/// </summary>
internal sealed class PrintInside
{
    /// <summary>The least share of all directions a place is seen from to stay open.</summary>
    private const float LeastSeen = 0.04f;

    /// <summary>The same close over the base.</summary>
    private const float LeastSeenLow = 0.12f;

    /// <summary>The same there, under something: a thin rail or a table leaves more to be seen under it, a house does not.</summary>
    private const float LeastSeenUnder = 0.2f;

    /// <summary>How many cells away from the edge of what is filled the next share of the directions is, about.</summary>
    private const float CellsPerShare = 130;

    /// <summary>How many cells what is known goes on into the cubes that have something in them.</summary>
    private const int Steps = 7;

    /// <summary>The building.</summary>
    private readonly FieldGrid _grid;

    /// <summary>The height of the base's top, and how far over it is close.</summary>
    private readonly float _floor, _close;

    /// <summary>Whether the rooms stay empty: then only the gaps are filled, and what is low under something.</summary>
    private readonly bool _rooms;

    /// <summary>The height of the lowest thing close over the base at each point of the grid, row by row; 0 where there is none.</summary>
    private readonly int[] _lowest;

    /// <summary>What is seen of each place.</summary>
    private readonly SeenFrom _from;

    /// <summary>How much is seen of each point of the blocks near the surface, and the step it was found at (255: not yet).</summary>
    private readonly float[]?[] _seen;

    /// <inheritdoc cref="_seen"/>
    private readonly byte[]?[] _step;

    /// <summary>Looks at a building.</summary>
    private PrintInside(FieldGrid grid, float floor, float close, bool rooms, CancellationToken cancel)
    {
        (_grid, _from, _floor, _close, _rooms) = (grid, new SeenFrom(grid, cancel), floor, close, rooms);
        (_seen, _step) = (new float[grid.Count][], new byte[grid.Count][]);
        _lowest = Lowest(cancel);
    }

    /// <summary>Finds the lowest thing close over the base at each point of the grid.</summary>
    private int[] Lowest(CancellationToken cancel)
    {
        int wide = _grid.X * FieldGrid.Side;
        int[] lowest = new int[wide * _grid.Z * FieldGrid.Side];
        // (Without a base there is nothing to be close to.)
        if (_floor < 0)
        {
            return lowest;
        }
        var (from, to) = ((int)MathF.Ceiling(_floor) + 1, (int)(_floor + _close));
        Parallel.For(0, _grid.Z * FieldGrid.Side, new ParallelOptions { CancellationToken = cancel }, z =>
        {
            for (int x = 0; x < wide; x++)
            {
                int y = from;
                while (y <= to && !_grid.IsIn(x, y, z))
                {
                    y++;
                }
                lowest[z * wide + x] = y <= to ? y : 0;
            }
        });
        return lowest;
    }

    /// <summary>Fills it.</summary>
    /// <param name="grid">The building, and its base.</param>
    /// <param name="floor">The height of the base's top, in cells; far below everything when there is none.</param>
    /// <param name="close">How far over it is close, in cells.</param>
    /// <param name="rooms">Whether the rooms stay empty.</param>
    /// <param name="cancel">Stops it.</param>
    public static void Fill(FieldGrid grid, float floor, float close, bool rooms, CancellationToken cancel)
    {
        var inside = new PrintInside(grid, floor, close, rooms, cancel);
        var all = new ParallelOptions { CancellationToken = cancel };
        Parallel.For(0, grid.Count, all, inside.Start);
        for (int step = 1; step <= Steps; step++)
        {
            byte now = (byte)step;
            Parallel.For(0, grid.Count, all, block => inside.Spread(block, now));
        }
        Parallel.For(0, grid.Count, all, inside.Fill);
    }

    /// <summary>Notes what is seen in the free cubes of a block near the surface.</summary>
    private void Start(int block)
    {
        if (_grid.Block(block) == null)
        {
            return;
        }
        var (bx, by, bz) = _grid.Place(block);
        float[] seen = new float[FieldGrid.Points];
        byte[] steps = new byte[FieldGrid.Points];
        for (int i = 0; i < seen.Length; i++)
        {
            var (x, y, z) = Cell(i);
            float? here = _from.Of(bx * FieldGrid.Side + x, by * FieldGrid.Side + y, bz * FieldGrid.Side + z);
            (seen[i], steps[i]) = (here ?? 0, here == null ? byte.MaxValue : (byte)0);
        }
        (_seen[block], _step[block]) = (seen, steps);
    }

    /// <summary>A point's place in its block.</summary>
    private static (int X, int Y, int Z) Cell(int i) => (i % FieldGrid.Side, i / FieldGrid.Side % FieldGrid.Side, i / (FieldGrid.Side * FieldGrid.Side));

    /// <summary>
    /// Gives the free points not known yet what the known ones beside them have: the two sides of a wall, in the same cube,
    /// are each told by their own side.
    /// </summary>
    private void Spread(int block, byte step)
    {
        if (_step[block] is not { } steps)
        {
            return;
        }
        float[] points = _grid.Block(block)!, seen = _seen[block]!;
        var (bx, by, bz) = _grid.Place(block);
        for (int i = 0; i < steps.Length; i++)
        {
            if (steps[i] != byte.MaxValue || points[i] < 0)
            {
                continue;
            }
            var (x, y, z) = Cell(i);
            (x, y, z) = (bx * FieldGrid.Side + x, by * FieldGrid.Side + y, bz * FieldGrid.Side + z);
            float most = MathF.Max(MathF.Max(Known(x - 1, y, z, step), Known(x + 1, y, z, step)),
                MathF.Max(MathF.Max(Known(x, y - 1, z, step), Known(x, y + 1, z, step)), MathF.Max(Known(x, y, z - 1, step), Known(x, y, z + 1, step))));
            if (most >= 0)
            {
                (seen[i], steps[i]) = (most, step);
            }
        }
    }

    /// <summary>What was known of a point before this step; -1 when nothing was.</summary>
    private float Known(int x, int y, int z, byte step)
    {
        const int Side = FieldGrid.Side;
        if (x < 0 || y < 0 || z < 0 || x >= _grid.X * Side || y >= _grid.Y * Side || z >= _grid.Z * Side)
        {
            return -1;
        }
        int block = _grid.At(x / Side, y / Side, z / Side);
        if (_step[block] is not { } steps)
        {
            return _grid.IsFull(block) ? -1 : _from.Of(x, y, z) ?? -1;
        }
        int i = (z % Side * Side + y % Side) * Side + x % Side;
        // (Those found in this same step are being written now.)
        return steps[i] < step ? _seen[block]![i] : -1;
    }

    /// <summary>Fills a block where too little is seen.</summary>
    private void Fill(int block)
    {
        var (bx, by, bz) = _grid.Place(block);
        if (_step[block] is { } steps)
        {
            float[] seen = _seen[block]!;
            _grid.Change(block, (x, y, z, was) =>
            {
                int i = (z * FieldGrid.Side + y) * FieldGrid.Side + x;
                return was < 0 ? was : steps[i] == byte.MaxValue ? -1 : MathF.Min(was, Edge(seen[i], bx * FieldGrid.Side + x, by * FieldGrid.Side + y, bz * FieldGrid.Side + z));
            });
            return;
        }
        if (_grid.IsFull(block))
        {
            return;
        }
        var (least, most) = _from.In(bx, by, bz);
        if (most < Least((by + 1) * FieldGrid.Side))
        {
            _grid.Fill(block);
        }
        else if (least < (by * FieldGrid.Side <= _floor + _close ? LeastSeenUnder : Least(by * FieldGrid.Side)))
        {
            _grid.Change(block, (x, y, z, was) =>
            {
                (x, y, z) = (bx * FieldGrid.Side + x, by * FieldGrid.Side + y, bz * FieldGrid.Side + z);
                return MathF.Min(was, Edge(_from.Of(x, y, z) ?? 0, x, y, z));
            });
        }
    }

    /// <summary>How far the edge of what is filled is from a place, about, where this much is seen: negative in it.</summary>
    private float Edge(float seen, int x, int y, int z) =>
        (seen - (y < _lowest[z * _grid.X * FieldGrid.Side + x] ? LeastSeenUnder : Least(y))) * CellsPerShare;

    /// <summary>The share a place at this height must be seen from (any does when the rooms stay empty): as close over the base up to there, then less and less as far again.</summary>
    private float Least(int height) => _rooms ? -1 : float.Lerp(LeastSeenLow, LeastSeen, Math.Clamp((height - _floor) / _close - 1, 0, 1));
}
