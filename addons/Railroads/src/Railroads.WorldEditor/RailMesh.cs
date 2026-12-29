using System.Numerics;
using System.Runtime.CompilerServices;
using ValheimWorldEditor.Sdk;

namespace Railroads.WorldEditor;

/// <summary>A part of a piece in the piece's own frame, and what it is drawn with.</summary>
/// <param name="Corners">Its corners.</param>
/// <param name="Normals">The way its surface faces at each corner.</param>
/// <param name="Uvs">Each corner's place on its material's texture.</param>
/// <param name="Triangles">Three indices into <paramref name="Corners"/> per triangle (Unity's winding).</param>
/// <param name="Finish">What it is drawn with.</param>
public sealed record RailMesh(Vector3[] Corners, Vector3[] Normals, Vector2[] Uvs, int[] Triangles, Finish Finish)
{
    /// <summary>
    /// The first editor that draws shapes with the game's materials. In an older one the members for it do not exist, and
    /// a method naming them would fail.
    /// </summary>
    public static readonly Version FirstWithMaterials = new(1, 151, 0);

    /// <summary>The part as a shape for the editor.</summary>
    /// <param name="materials">Whether the editor draws the game's materials (<see cref="FirstWithMaterials"/>); else the plain colour.</param>
    public Shape ToShape(bool materials) => materials ? Dressed.Make(this) : new Shape(Corners, Triangles, Finish.Plain);

    /// <summary>
    /// Shapes with materials, apart: only an editor that has them ever loads this class (its field names
    /// <see cref="ShapePicture"/>) or compiles its method.
    /// </summary>
    private static class Dressed
    {
        /// <summary>
        /// How many times the mod lays its iron plates over a texture place of its models: a place is about 2.2 m of wood,
        /// a plate 2 m.
        /// </summary>
        private static readonly Vector2 PlatesPerPlace = new(1.12f, 1.095f);

        /// <summary>Each picture as the editor takes it: one object a picture, which it then reads once.</summary>
        private static readonly ConditionalWeakTable<byte[], ShapePicture> Pictures = new();

        /// <summary>The texture places of the parts drawn with a picture.</summary>
        private static readonly ConditionalWeakTable<Vector2[], Vector2[]> OnPicture = new();

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Shape Make(RailMesh mesh)
        {
            var finish = mesh.Finish;
            var shape = new Shape(mesh.Corners, mesh.Triangles, finish.Tint) { Normals = mesh.Normals, Material = finish.Material, PlainColor = finish.Plain };
            if (finish.Material != null)
            {
                shape.Uvs = mesh.Uvs;
            }
            if (finish.Picture is { } picture)
            {
                shape.Picture = Pictures.GetValue(picture, file => new ShapePicture(file));
                shape.Uvs = OnPicture.GetValue(mesh.Uvs, uvs => [.. uvs.Select(uv => uv * PlatesPerPlace)]);
            }
            return shape;
        }
    }
}
