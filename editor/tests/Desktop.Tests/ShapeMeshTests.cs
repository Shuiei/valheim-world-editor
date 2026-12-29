using System.Numerics;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The mods' extensions' shapes made into a mesh for the view (ShapeMesh): z mirrored and wound the view's way, so what
/// the SDK calls their front faces the viewer, with their normals and texture places, or flat without.
/// </summary>
public class ShapeMeshTests
{
    /// <summary>In place, z mirrored.</summary>
    private static readonly Matrix4x4 InPlace = ShapeMesh.Frame(1, Quaternion.Identity, Vector3.Zero);

    /// <summary>Unity's own quad: a metre wide, its front to the south (z below 0), clockwise seen from there.</summary>
    private static Shape Quad(Action<Shape>? more = null)
    {
        var shape = new Shape([new(-0.5f, -0.5f, 0), new(0.5f, -0.5f, 0), new(-0.5f, 0.5f, 0), new(0.5f, 0.5f, 0)], [0, 3, 1, 3, 0, 2], Vector4.One);
        more?.Invoke(shape);
        return shape;
    }

    private static ShapeMesh Mesh(Shape shape, Matrix4x4? at = null)
    {
        var mesh = new ShapeMesh();
        mesh.Add(shape, at ?? InPlace);
        return mesh;
    }

    /// <summary>
    /// How much of the screen the mesh's triangles cover for a viewer at a place of the game's looking at its origin:
    /// above 0 when they turn anticlockwise there, OpenGL's front, below 0 when they show their back, which is not drawn.
    /// </summary>
    private static float SeenFrom(ShapeMesh mesh, Vector3 viewer)
    {
        var camera = Matrix4x4.CreateLookAt(viewer with { Z = -viewer.Z }, Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(1, 1, 0.1f, 100);
        Vector2 Screen(uint corner)
        {
            var p = Vector4.Transform(mesh.Corners[(int)corner].Position, camera);
            return new Vector2(p.X, p.Y) / p.W;
        }
        float area = 0;
        foreach (uint[] t in mesh.Triangles.ToArray().Chunk(3))
        {
            Vector2 a = Screen(t[0]), ab = Screen(t[1]) - a, ac = Screen(t[2]) - a;
            area += (ab.X * ac.Y - ab.Y * ac.X) / 2;
        }
        return area;
    }

    // Without normals and with them: the same triangles are turned.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AShapeWoundClockwiseFromTheFrontFacesTheViewerThere(bool normals)
    {
        var mesh = Mesh(Quad(s => s.Normals = normals ? [.. Enumerable.Repeat(-Vector3.UnitZ, 4)] : null));

        Assert.Equal(6, mesh.Triangles.Length);
        Assert.True(SeenFrom(mesh, new Vector3(0, 0, -5)) > 0, "its front is not drawn from the south");
        Assert.True(SeenFrom(mesh, new Vector3(0, 0, 5)) < 0, "its back is drawn from the north");
        // The light falls on the front: south, which is z above 0 in the view.
        Assert.All(mesh.Corners.ToArray(), c => Assert.Equal(Vector3.UnitZ, c.Normal), throwIfEmpty: true);
    }

    [Fact]
    public void AShapeTurnedSizedAndPlacedStillFacesOutwards()
    {
        // Turned a quarter round (its front to the west then), twice as large, 10 m up.
        var at = ShapeMesh.Frame(2, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), new Vector3(0, 10, 0));
        foreach (var normals in new Vector3[]?[] { null, [.. Enumerable.Repeat(-Vector3.UnitZ, 4)] })
        {
            var mesh = Mesh(Quad(s => s.Normals = normals), at);

            Assert.All(mesh.Corners.ToArray(), c =>
            {
                Assert.Equal(-1, c.Normal.X, 1e-5f);
                Assert.Equal(1, Math.Abs(c.Position.Z), 1e-5f);
                Assert.Equal(1, Math.Abs(c.Position.Y - 10), 1e-5f);
            }, throwIfEmpty: true);
        }
    }

    [Fact]
    public void CornersWithNormalsAreSharedAndKeepTheirTexturePlaces()
    {
        var mesh = Mesh(Quad(s =>
        {
            // As long as they like: made a metre.
            s.Normals = [new(0, 0, -3), new(0, 2, 0), new(5, 0, 0), new(0, 0, -1)];
            s.Uvs = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];
        }));

        Assert.Equal(4, mesh.Corners.Length);
        Assert.Equal([0u, 1u, 3u, 3u, 2u, 0u], mesh.Triangles.ToArray());
        Assert.Equal([Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ], mesh.Corners.ToArray().Select(c => c.Normal));
        Assert.Equal([new(0, 0), new(1, 0), new(0, 1), new(1, 1)], mesh.Corners.ToArray().Select(c => c.Uv));
    }

    [Fact]
    public void ACornerWhoseNormalPointsNowhereTakesItsTriangles()
    {
        var mesh = Mesh(Quad(s =>
        {
            s.Normals = [-Vector3.UnitZ, -Vector3.UnitZ, Vector3.Zero, -Vector3.UnitZ];
            s.Uvs = [default, default, new(0.25f, 0.75f), default];
        }));

        // Its second triangle has a corner of its own there.
        Assert.Equal(5, mesh.Corners.Length);
        Assert.Contains(4u, mesh.Triangles.ToArray());
        Assert.Equal(new ShapeMesh.Corner(new Vector3(-0.5f, 0.5f, 0), Vector3.UnitZ, new Vector2(0.25f, 0.75f)), mesh.Corners[4]);
    }

    [Fact]
    public void TrianglesWithoutASurfaceAreLeftOut()
    {
        Assert.Equal(0, Mesh(new Shape([Vector3.Zero, Vector3.UnitX, Vector3.UnitX * 2], [0, 1, 2, 0, 0, 1], Vector4.One)).Triangles.Length);
        // Corners so far apart that their surface is past what a float holds.
        Assert.Equal(0, Mesh(new Shape([Vector3.Zero, new(1e30f, 0, 0), new(0, 1e30f, 0)], [0, 1, 2], Vector4.One)).Triangles.Length);
    }

    [Fact]
    public void SeveralShapesGoIntoOneMesh()
    {
        var mesh = new ShapeMesh();
        mesh.Add(Quad(s => s.Normals = [.. Enumerable.Repeat(-Vector3.UnitZ, 4)]), InPlace);
        mesh.Add(Quad(), InPlace);

        Assert.Equal(4 + 6, mesh.Corners.Length);
        Assert.Equal([4u, 5u, 6u, 7u, 8u, 9u], mesh.Triangles[6..].ToArray());
    }

    [Fact]
    public void AShapeIsRichWithAnythingMoreThanAColour()
    {
        Assert.False(ShapeMesh.IsRich(Quad(s => s.PlainColor = Vector4.One)));
        Assert.True(ShapeMesh.IsRich(Quad(s => s.Normals = [])));
        Assert.True(ShapeMesh.IsRich(Quad(s => s.Uvs = [])));
        Assert.True(ShapeMesh.IsRich(Quad(s => s.Material = "wood")));
        Assert.True(ShapeMesh.IsRich(Quad(s => s.Picture = new ShapePicture([1]))));
    }
}
