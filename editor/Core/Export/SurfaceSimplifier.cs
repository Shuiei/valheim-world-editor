using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>
/// Makes a closed surface of fewer triangles, large where it is flat, no farther from the first one than asked: sides are
/// shrunk to a point, those that move it least first (quadric error metrics, Garland and Heckbert 1997), and only where
/// the surface stays closed, each side between two triangles.
/// </summary>
internal static class SurfaceSimplifier
{
    /// <summary>Makes it, in blocks at once, then in others across the first ones' edges, then whole.</summary>
    /// <param name="mesh">The surface.</param>
    /// <param name="most">How far it may move.</param>
    /// <param name="block">The blocks' size.</param>
    /// <param name="progress">Told how far it is (0..1).</param>
    /// <param name="cancel">Stops it.</param>
    public static SurfaceMesh Of(SurfaceMesh mesh, float most, float block, Action<float>? progress, CancellationToken cancel)
    {
        var points = (Vector3[])mesh.Points.Clone();
        int[] triangles = mesh.Triangles;
        (float Size, float Shift)[] passes = [(block, 0), (block * 2, block * 0.7f), (block * 5, block * 1.9f), (float.PositiveInfinity, 0)];
        for (int i = 0; i < passes.Length; i++)
        {
            triangles = Pass(points, triangles, passes[i].Size, passes[i].Shift, most / passes.Length, cancel);
            progress?.Invoke((i + 1f) / passes.Length);
        }
        return Used(points, triangles);
    }

    /// <summary>The surface with only the points its triangles have.</summary>
    public static SurfaceMesh Used(Vector3[] points, int[] triangles)
    {
        int[] now = new int[points.Length];
        Array.Fill(now, -1);
        var kept = new List<Vector3>();
        int[] renamed = new int[triangles.Length];
        for (int i = 0; i < triangles.Length; i++)
        {
            int p = triangles[i];
            if (now[p] < 0)
            {
                now[p] = kept.Count;
                kept.Add(points[p]);
            }
            renamed[i] = now[p];
        }
        return new SurfaceMesh([.. kept], renamed);
    }

    /// <summary>One pass: each block's triangles on their own, the points shared by two blocks left where they are.</summary>
    private static int[] Pass(Vector3[] points, int[] triangles, float size, float shift, float most, CancellationToken cancel)
    {
        if (float.IsInfinity(size))
        {
            return new SurfacePatch(points, triangles, null, 0).Shrink(most, cancel);
        }
        var blocks = new Dictionary<(int, int, int), (int Number, List<int> Triangles)>();
        // The block each point is in; -1 for several.
        int[] of = new int[points.Length];
        Array.Fill(of, int.MinValue);
        for (int t = 0; t < triangles.Length; t += 3)
        {
            var middle = ((points[triangles[t]] + points[triangles[t + 1]] + points[triangles[t + 2]]) / 3 + new Vector3(shift)) / size;
            var key = ((int)MathF.Floor(middle.X), (int)MathF.Floor(middle.Y), (int)MathF.Floor(middle.Z));
            if (!blocks.TryGetValue(key, out var block))
            {
                blocks[key] = block = (blocks.Count, []);
            }
            for (int k = t; k < t + 3; k++)
            {
                block.Triangles.Add(triangles[k]);
                int p = triangles[k];
                of[p] = of[p] == int.MinValue || of[p] == block.Number ? block.Number : -1;
            }
        }
        int[][] made = new int[blocks.Count][];
        Parallel.ForEach(blocks.Values, new ParallelOptions { CancellationToken = cancel },
            b => made[b.Number] = new SurfacePatch(points, [.. b.Triangles], of, b.Number).Shrink(most, cancel));
        return [.. made.SelectMany(m => m)];
    }
}
