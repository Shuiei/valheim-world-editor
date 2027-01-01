using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>Opens the few folds left in a surface, where one triangle lies back over the one beside it: slicers take them for errors.</summary>
internal static class SurfaceFolds
{
    /// <summary>The cosine between two triangles side by side under which they are folded.</summary>
    private const float Folded = -0.95f;

    /// <summary>How often it is tried: opening one may fold its neighbour.</summary>
    private const int Rounds = 12;

    /// <summary>Moves the points of each fold towards the middle of those round them, until there is none.</summary>
    /// <param name="mesh">The surface; its points are changed.</param>
    public static void Open(SurfaceMesh mesh)
    {
        var (points, triangles) = mesh;
        for (int round = 0; round < Rounds; round++)
        {
            var folded = PointsOfFolds(points, triangles);
            if (folded.Count == 0)
            {
                return;
            }
            var middles = folded.ToDictionary(p => p, _ => (Sum: Vector3.Zero, Count: 0));
            for (int i = 0; i < triangles.Length; i++)
            {
                // Each point round another is the next after it in exactly one triangle.
                if (middles.TryGetValue(triangles[i], out var so))
                {
                    middles[triangles[i]] = (so.Sum + points[triangles[i % 3 == 2 ? i - 2 : i + 1]], so.Count + 1);
                }
            }
            foreach (var (p, (sum, count)) in middles)
            {
                points[p] = Vector3.Lerp(points[p], sum / count, 0.5f);
            }
        }
    }

    /// <summary>The points of the triangles that lie back over the one beside them.</summary>
    private static HashSet<int> PointsOfFolds(Vector3[] points, int[] triangles)
    {
        var facing = new Vector3[triangles.Length / 3];
        Parallel.For(0, facing.Length, t =>
        {
            var (a, b, c) = (points[triangles[t * 3]], points[triangles[t * 3 + 1]], points[triangles[t * 3 + 2]]);
            facing[t] = Vector3.Normalize(Vector3.Cross(b - a, c - a));
        });
        // Each side is in two triangles, once each way: kept the first time, compared the second.
        var beside = new Dictionary<(int, int), int>(triangles.Length / 2);
        var found = new HashSet<int>();
        for (int i = 0; i < triangles.Length; i++)
        {
            var (a, b) = (triangles[i], triangles[i % 3 == 2 ? i - 2 : i + 1]);
            if (!beside.Remove((b, a), out int other))
            {
                beside[(a, b)] = i / 3;
            }
            else if (!(Vector3.Dot(facing[i / 3], facing[other]) >= Folded))
            {
                // (A triangle without any surface faces nowhere: also one to open.)
                found.UnionWith(triangles.AsSpan(i / 3 * 3, 3).ToArray());
                found.UnionWith(triangles.AsSpan(other * 3, 3).ToArray());
            }
        }
        return found;
    }
}
