using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>A texture of an exported building.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Width">In pixels.</param>
/// <param name="Height">In pixels.</param>
/// <param name="Rgba">Four bytes per pixel, row by row, the bottom row first.</param>
public sealed record ExportImage(string Name, int Width, int Height, byte[] Rgba)
{
    /// <summary>How opaque the texture is at a place on it (0..1), which repeats past its edges.</summary>
    /// <param name="uv">The place, (0, 0) at the bottom left.</param>
    public float Alpha(Vector2 uv)
    {
        int x = Math.Min((int)((uv.X - MathF.Floor(uv.X)) * Width), Width - 1), y = Math.Min((int)((uv.Y - MathF.Floor(uv.Y)) * Height), Height - 1);
        return Rgba[(y * Width + x) * 4 + 3] / 255f;
    }
}

/// <summary>How a part of an exported building is coloured.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Color">RGBA, the colour in linear space; the texture is multiplied by it.</param>
/// <param name="Image">Its texture, as an index into <see cref="ExportScene.Images"/>; null for none.</param>
/// <param name="Cutoff">The alpha below which nothing is drawn; 0 draws everything.</param>
/// <param name="DoubleSided">Whether both faces show.</param>
/// <param name="Transparent">See-through (glass), by its alpha.</param>
public sealed record ExportMaterial(string Name, Vector4 Color, int? Image, float Cutoff, bool DoubleSided, bool Transparent);

/// <summary>The triangles of a mesh that have one material.</summary>
/// <param name="Material">The material, as an index into <see cref="ExportScene.Materials"/>.</param>
/// <param name="Positions">The corners, in metres, y up, right-handed.</param>
/// <param name="Normals">The way the surface faces at each corner.</param>
/// <param name="Uvs">Each corner's place on the texture, (0, 0) at its bottom left.</param>
/// <param name="Triangles">Three indices a triangle, anticlockwise seen from outside.</param>
public sealed record ExportPart(int Material, Vector3[] Positions, Vector3[] Normals, Vector2[] Uvs, uint[] Triangles);

/// <summary>A mesh: one kind of piece, shared by all of that kind.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Parts">Its triangles, by material.</param>
public sealed record ExportMesh(string Name, IReadOnlyList<ExportPart> Parts);

/// <summary>An object of the building: a mesh at its place.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Mesh">The mesh, as an index into <see cref="ExportScene.Meshes"/>.</param>
/// <param name="Scale">Its size.</param>
/// <param name="Turn">Its turn.</param>
/// <param name="Position">Where it is, in metres from the middle of the plot, at ground level.</param>
public sealed record ExportObject(string Name, int Mesh, Vector3 Scale, Quaternion Turn, Vector3 Position)
{
    /// <summary>From the mesh's frame to the building's.</summary>
    public Matrix4x4 Place => Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Turn) * Matrix4x4.CreateTranslation(Position);
}

/// <summary>A building to write as a 3D model: what the 3D view shows of it, without the plot.</summary>
/// <param name="Name">The building's name.</param>
/// <param name="Images">Its textures.</param>
/// <param name="Materials">Its materials.</param>
/// <param name="Meshes">Its meshes.</param>
/// <param name="Objects">What it is made of.</param>
public sealed record ExportScene(string Name, IReadOnlyList<ExportImage> Images, IReadOnlyList<ExportMaterial> Materials, IReadOnlyList<ExportMesh> Meshes, IReadOnlyList<ExportObject> Objects)
{
    /// <summary>The box round all of it, in metres; null when it has no triangle.</summary>
    public (Vector3 Min, Vector3 Max)? Bounds()
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var o in Objects)
        {
            var place = o.Place;
            foreach (var p in Meshes[o.Mesh].Parts.SelectMany(part => part.Positions))
            {
                var at = Vector3.Transform(p, place);
                min = Vector3.Min(min, at);
                max = Vector3.Max(max, at);
            }
        }
        return min.X <= max.X ? (min, max) : null;
    }
}
