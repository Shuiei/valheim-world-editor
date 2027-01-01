namespace TerrainEditor.Export;

/// <summary>
/// Takes away what is one cell wide, far finer than can be printed: slits are filled and the tips of whiskers cut off
/// (not what goes on both ways: it may hold something). Left in, the two sides of one would all but touch, and lie over one
/// another in the surface.
/// </summary>
internal static class PrintTidy
{
    /// <summary>How far a point changed is from the surface then, in cells: as far as it was, within these, for a shallow dent not to become a pimple.</summary>
    private const float Least = 0.02f, Most = 0.3f;

    /// <summary>Does it.</summary>
    /// <param name="grid">The building.</param>
    /// <param name="cancel">Stops it.</param>
    public static void Clean(FieldGrid grid, CancellationToken cancel)
    {
        // All found before any is changed: the blocks are done at once, in no order.
        var found = new List<int>?[grid.Count];
        var all = new ParallelOptions { CancellationToken = cancel };
        Parallel.For(0, grid.Count, all, block => found[block] = Find(grid, block));
        Parallel.For(0, grid.Count, all, block =>
        {
            if (found[block] is { Count: > 0 } points)
            {
                float[] there = grid.Block(block)!;
                foreach (int i in points)
                {
                    float far = Math.Clamp(MathF.Abs(there[i]), Least, Most);
                    there[i] = there[i] < 0 ? far : -far;
                }
            }
        });
    }

    /// <summary>The points of a block to change; null when it has no surface.</summary>
    private static List<int>? Find(FieldGrid grid, int block)
    {
        if (grid.Block(block) is not { } points)
        {
            return null;
        }
        var (bx, by, bz) = grid.Place(block);
        var found = new List<int>();
        for (int i = 0; i < points.Length; i++)
        {
            int x = bx * FieldGrid.Side + i % FieldGrid.Side, y = by * FieldGrid.Side + i / FieldGrid.Side % FieldGrid.Side, z = bz * FieldGrid.Side + i / (FieldGrid.Side * FieldGrid.Side);
            bool inside = points[i] < 0;
            // How many points beside it along each axis are of the other kind.
            int alongX = Others(x - 1, y, z, x + 1, y, z, inside), alongY = Others(x, y - 1, z, x, y + 1, z, inside), alongZ = Others(x, y, z - 1, x, y, z + 1, inside);
            if (inside ? alongX + alongY + alongZ >= 5 : Math.Max(alongX, Math.Max(alongY, alongZ)) == 2)
            {
                found.Add(i);
            }
        }
        return found;

        int Others(int ax, int ay, int az, int cx, int cy, int cz, bool inside) => (grid.IsIn(ax, ay, az) != inside ? 1 : 0) + (grid.IsIn(cx, cy, cz) != inside ? 1 : 0);
    }
}
