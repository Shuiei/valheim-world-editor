using System.Numerics;
using TerrainEditor.Export;

namespace WorldEditor.Tests;

/// <summary>Small buildings of boxes and sheets to export, and what is checked of a printed one.</summary>
internal static class ExportScenes
{
    /// <summary>A building of meshes, each once, untextured, where it is.</summary>
    public static ExportScene Of(params ExportPart[] parts) => new("Test", [], [new ExportMaterial("plain", Vector4.One, null, 0, false, false)],
        [.. parts.Select((p, i) => new ExportMesh("mesh" + i, [p]))], [.. parts.Select((_, i) => new ExportObject("piece" + i, i, Vector3.One, Quaternion.Identity, Vector3.Zero))]);

    /// <summary>A closed box between two corners.</summary>
    public static ExportPart Box(Vector3 min, Vector3 max)
    {
        Vector3[] at = [.. Enumerable.Range(0, 8).Select(c => new Vector3((c & 1) == 0 ? min.X : max.X, (c & 2) == 0 ? min.Y : max.Y, (c & 4) == 0 ? min.Z : max.Z))];
        uint[] triangles = [0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6];
        return new ExportPart(0, at, [.. at.Select(_ => Vector3.UnitY)], new Vector2[8], triangles);
    }

    /// <summary>A ball round the origin, of so many flat faces that it is all but round.</summary>
    public static ExportPart Ball(float radius)
    {
        const int Round = 96, Down = 48;
        Vector3[] at = [.. from j in Enumerable.Range(0, Down + 1) from i in Enumerable.Range(0, Round) select Place(i * MathF.Tau / Round, j * MathF.PI / Down)];
        uint[] triangles = [.. from j in Enumerable.Range(0, Down) from i in Enumerable.Range(0, Round) from corner in Face(i, j) select (uint)corner];
        return new ExportPart(0, at, at, new Vector2[at.Length], triangles);

        Vector3 Place(float round, float down) => radius * new Vector3(MathF.Sin(down) * MathF.Cos(round), MathF.Cos(down), MathF.Sin(down) * MathF.Sin(round));

        static int[] Face(int i, int j)
        {
            var (a, b) = (j * Round + i, j * Round + (i + 1) % Round);
            return [a, b, b + Round, a, b + Round, a + Round];
        }
    }

    /// <summary>A flat sheet, without any thickness, lying between two corners at a height.</summary>
    public static ExportPart Sheet(Vector2 min, Vector2 max, float y) => new(0, [new(min.X, y, min.Y), new(min.X, y, max.Y), new(max.X, y, max.Y), new(max.X, y, min.Y)],
        [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY], [new(0, 0), new(0, 1), new(1, 1), new(1, 0)], [0, 1, 2, 0, 2, 3]);

    /// <summary>A house 6 m wide with walls, a floor and a roof 0.3 m thick, a door 2 m wide to the south, and a box in its far corner.</summary>
    public static ExportScene House() => Of(
        Box(new(-3, 0, -3), new(3, 0.3f, 3)), Box(new(-3, 3, -3), new(3, 3.3f, 3)),
        Box(new(-3, 0, -3), new(-2.7f, 3.3f, 3)), Box(new(2.7f, 0, -3), new(3, 3.3f, 3)), Box(new(-3, 0, 2.7f), new(3, 3.3f, 3)),
        Box(new(-3, 0, -3), new(-1, 3.3f, -2.7f)), Box(new(1, 0, -3), new(3, 3.3f, -2.7f)), Box(new(-3, 2.2f, -3), new(3, 3.3f, -2.7f)),
        Box(new(1.5f, 0.3f, 1.5f), new(2.5f, 1.3f, 2.5f)));

    /// <summary>What a closed surface holds.</summary>
    public static double Volume(SurfaceMesh mesh)
    {
        double sum = 0;
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            sum += Vector3.Dot(mesh.Points[mesh.Triangles[t]], Vector3.Cross(mesh.Points[mesh.Triangles[t + 1]], mesh.Points[mesh.Triangles[t + 2]])) / 6.0;
        }
        return sum;
    }

    /// <summary>How many sides of triangles are not between exactly two of them, each going over it the other way.</summary>
    public static int OpenSides(SurfaceMesh mesh)
    {
        var sides = new Dictionary<(int, int), int>();
        for (int i = 0; i < mesh.Triangles.Length; i++)
        {
            var side = (mesh.Triangles[i], mesh.Triangles[SurfaceMesh.After(i)]);
            sides[side] = sides.GetValueOrDefault(side) + 1;
        }
        return sides.Count(s => s.Value != 1 || sides.GetValueOrDefault((s.Key.Item2, s.Key.Item1)) != 1);
    }

    /// <summary>How many sides have two triangles that lie back over one another.</summary>
    public static int Folds(SurfaceMesh mesh)
    {
        var facing = new Dictionary<(int, int), Vector3>();
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            var (a, b, c) = (mesh.Triangles[t], mesh.Triangles[t + 1], mesh.Triangles[t + 2]);
            var n = Vector3.Normalize(Vector3.Cross(mesh.Points[b] - mesh.Points[a], mesh.Points[c] - mesh.Points[a]));
            (facing[(a, b)], facing[(b, c)], facing[(c, a)]) = (n, n, n);
        }
        return facing.Count(s => Vector3.Dot(s.Value, facing.GetValueOrDefault((s.Key.Item2, s.Key.Item1))) < -0.99f);
    }
}
