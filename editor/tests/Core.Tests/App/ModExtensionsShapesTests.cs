using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The shapes running extensions draw for an object (ModExtensions.ShapesOf): those of every provider of its prefab, the
/// ones that cannot be drawn left out. Runs alone (the extensions in use are shared).
/// </summary>
[Collection("DataDir")]
public sealed class ModExtensionsShapesTests : IDisposable
{
    /// <summary>Forgets the extensions in use.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>An extension registering a provider for each of these lists of shapes, all for the prefab "sail".</summary>
    private sealed class Sails(params IEnumerable<Shape>?[] shapes) : IWorldEditorExtension
    {
        public void Register(IExtensionRegistry registry)
        {
            foreach (var s in shapes)
            {
                registry.AddShapes(new Given(s), "sail");
            }
        }
    }

    /// <summary>A provider giving the same shapes for every object.</summary>
    private sealed class Given(IEnumerable<Shape>? shapes) : IShapeProvider
    {
        public IEnumerable<Shape> ShapesOf(IObjectView obj, IWorldView world) => shapes!;
    }

    /// <summary>The corners of a triangle, the first at this place.</summary>
    private static Vector3[] Corners(Vector3 first = default) => [first, Vector3.UnitZ, Vector3.UnitX];

    private static Shape Of(Vector3[]? corners, int[]? triangles) => new(corners!, triangles!, Vector4.One);

    private static List<Shape> Drawn() =>
        ModExtensions.ShapesOf(StableHash.Of("sail"), new ObjectView("sail", Vector3.Zero, Vector3.Zero, new ZdoData()), ModExtensions.NoWorld);

    [Fact]
    public void EveryProviderOfAPrefabIsAskedAndOneMayGiveNone()
    {
        var (first, second) = (Of(Corners(), [0, 1, 2]), Of(Corners(), []));
        ModExtensions.UseForTests(("Sails", new Sails([first], null, [second])));

        Assert.Equal([first, second], Drawn());
        Assert.Equal(ModExtensions.Status.Running, Assert.Single(ModExtensions.Offered).State);
    }

    [Fact]
    public void ShapesThatCannotBeDrawnAreLeftOut()
    {
        var good = Of(Corners(), [0, 1, 2]);
        ModExtensions.UseForTests(("Sails", new Sails(
        [
            Of(null, [0, 1, 2]),
            Of(Corners(), null),
            Of(Corners(), [0, 1]),
            Of(Corners(), [0, 1, 3]),
            Of(Corners(), [0, 1, -1]),
            Of(Corners(new Vector3(float.NaN, 0, 0)), [0, 1, 2]),
            Of(Corners(new Vector3(0, float.PositiveInfinity, 0)), [0, 1, 2]),
            Of(Corners(new Vector3(0, 0, float.NaN)), [0, 1, 2]),
            good,
        ])));

        Assert.Same(good, Assert.Single(Drawn()));
    }

    /// <summary>A whole triangle with these normals, texture places, material, picture and colours.</summary>
    private static Shape Dressed(Vector3[]? normals = null, Vector2[]? uvs = null, string? material = null, byte[]? picture = null, Vector4? color = null, Vector4? plain = null, string? texture = null) =>
        new(Corners(), [0, 1, 2], color ?? Vector4.One)
        {
            Normals = normals,
            Uvs = uvs,
            Material = material,
            Texture = texture,
            Picture = picture == null ? null : new ShapePicture(picture),
            PlainColor = plain,
        };

    [Fact]
    public void AShapeWithNormalsTexturePlacesAndAMaterialIsDrawn()
    {
        var shape = Dressed([default, Vector3.UnitY, Vector3.UnitY], [default, new(-3, 0), new(0, 7)], new string('m', 256), [1], new Vector4(1.35f, 0, 0, 1), Vector4.Zero, new string('t', 256));
        ModExtensions.UseForTests(("Sails", new Sails([shape])));

        Assert.Same(shape, Assert.Single(Drawn()));
    }

    [Fact]
    public void ShapesWhoseLookCannotBeDrawnAreLeftOut()
    {
        ModExtensions.UseForTests(("Sails", new Sails(
        [
            Dressed(normals: [Vector3.UnitY, Vector3.UnitY]),
            Dressed(normals: [Vector3.UnitY, Vector3.UnitY, new(0, float.NaN, 0)]),
            Dressed(uvs: [default, default, default, default]),
            Dressed(uvs: [default, new(float.NaN, 0), default]),
            Dressed(uvs: [default, default, new(0, float.PositiveInfinity)]),
            Dressed(material: new string('m', 257)),
            Dressed(texture: new string('t', 257)),
            Dressed(picture: []),
            Dressed(picture: new byte[(16 << 20) + 1]),
            new Shape(Corners(), [0, 1, 2], Vector4.One) { Picture = new ShapePicture(null!) },
            Dressed(color: new Vector4(float.NaN, 0, 0, 1)),
            Dressed(color: new Vector4(0, float.NaN, 0, 1)),
            Dressed(color: new Vector4(0, 0, float.NegativeInfinity, 1)),
            Dressed(color: new Vector4(0, 0, 0, float.NaN)),
            Dressed(plain: new Vector4(0, 0, float.NaN, 1)),
            null!,
        ])));

        Assert.Empty(Drawn());
        Assert.Equal(ModExtensions.Status.Running, Assert.Single(ModExtensions.Offered).State);
    }
}
