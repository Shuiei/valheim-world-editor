namespace TerrainEditor.Export;

/// <summary>
/// Takes the grid's own marks off the surface of a printed building: saw teeth along slanting edges, and grain on what is
/// round. Each point's distance becomes a mean of those round it, so flat faces stay where they are and the solid stays
/// closed; edges are rounded by about a cell, less than a printer can show.
/// </summary>
internal static class PrintSmooth
{
    /// <summary>How much each point counts, by how far along an axis it is.</summary>
    private static readonly float[] Weights = [6 / 16f, 4 / 16f, 1 / 16f];

    /// <summary>How many points past a block's sides count, and how many a block and those are a side.</summary>
    private const int Past = 2, Wide = FieldGrid.Side + 2 * Past;

    /// <summary>Does it.</summary>
    /// <param name="grid">The building.</param>
    /// <param name="cancel">Stops it.</param>
    public static void Do(FieldGrid grid, CancellationToken cancel)
    {
        // A layer of blocks is changed once the next one, which needs it as it was, is worked out.
        float[]?[] before = [];
        for (int z = 0; z < grid.Z; z++)
        {
            int layer = z;
            float[]?[] now = new float[grid.X * grid.Y][];
            Parallel.For(0, now.Length, new ParallelOptions { CancellationToken = cancel }, () => (new float[Wide * Wide * Wide], new float[Wide * Wide * Wide]),
                (i, _, room) =>
                {
                    if (grid.Block(grid.At(0, 0, layer) + i) != null)
                    {
                        now[i] = Smoothed(grid, (i % grid.X, i / grid.X, layer), room);
                    }
                    return room;
                },
                static _ => { });
            Put(grid, z - 1, before);
            before = now;
        }
        Put(grid, grid.Z - 1, before);
    }

    /// <summary>Puts a layer's blocks in the grid.</summary>
    private static void Put(FieldGrid grid, int layer, float[]?[] blocks)
    {
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] is { } points)
            {
                points.CopyTo(grid.Block(grid.At(0, 0, layer) + i)!, 0);
            }
        }
    }

    /// <summary>A block's points, each the mean of those round it.</summary>
    private static float[] Smoothed(FieldGrid grid, (int X, int Y, int Z) at, (float[] From, float[] To) room)
    {
        var (from, to) = room;
        Read(grid, at, from);
        foreach (int step in new[] { 1, Wide, Wide * Wide })
        {
            // (Those at the very edge have none past them, and are not used.)
            for (int i = 0; i < from.Length; i++)
            {
                int along = i / step % Wide;
                to[i] = along is < Past or >= Wide - Past ? from[i]
                    : from[i] * Weights[0] + (from[i - step] + from[i + step]) * Weights[1] + (from[i - 2 * step] + from[i + 2 * step]) * Weights[2];
            }
            (from, to) = (to, from);
        }
        float[] made = new float[FieldGrid.Points];
        for (int i = 0; i < made.Length; i++)
        {
            made[i] = from[Place(i % FieldGrid.Side, i / FieldGrid.Side % FieldGrid.Side, i / (FieldGrid.Side * FieldGrid.Side))];
        }
        return made;
    }

    /// <summary>Where a block's point is among those read.</summary>
    private static int Place(int x, int y, int z) => ((z + Past) * Wide + y + Past) * Wide + x + Past;

    /// <summary>Reads a block's points and those just past its sides.</summary>
    private static void Read(FieldGrid grid, (int X, int Y, int Z) at, float[] to)
    {
        for (int z = -Past; z < FieldGrid.Side + Past; z++)
        {
            for (int y = -Past; y < FieldGrid.Side + Past; y++)
            {
                for (int x = -Past; x < FieldGrid.Side + Past; x++)
                {
                    to[Place(x, y, z)] = grid.Distance(at.X * FieldGrid.Side + x, at.Y * FieldGrid.Side + y, at.Z * FieldGrid.Side + z);
                }
            }
        }
    }
}
