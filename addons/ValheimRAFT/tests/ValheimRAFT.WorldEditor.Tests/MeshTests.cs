using System.Numerics;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace ValheimRAFT.WorldEditor.Tests;

public sealed class MeshTests
{
    /// <summary>The way a triangle faces, by its corners' order: clockwise seen from the front, as Unity's.</summary>
    private static Vector3 Facing(Mesh mesh, int triangle)
    {
        var at = mesh.Triangles.Skip(triangle).Take(3).Select(i => mesh.Corners[i]).ToArray();
        return Vector3.Normalize(Vector3.Cross(at[1] - at[0], at[2] - at[0]));
    }

    private static void FacesOut(Mesh mesh) =>
        Assert.All(Enumerable.Range(0, mesh.Triangles.Count / 3), t => Assert.True(Vector3.Dot(Facing(mesh, t * 3), mesh.Normals[mesh.Triangles[t * 3]]) > 0.5f), throwIfEmpty: true);

    [Theory]
    [InlineData(4, 0, 0)]
    [InlineData(0, -7, 0)]
    [InlineData(3, 5, -2)]
    public void ARopeIsRoundFacesOutAndItsPictureGoesByTheMetre(float x, float y, float z)
    {
        var to = new Vector3(x, y, z);
        var mesh = new Mesh();
        mesh.AddRope(Vector3.Zero, to, 0.025f, start: 2);

        FacesOut(mesh);
        var along = Vector3.Normalize(to);
        for (int i = 0; i < mesh.Corners.Count; i++)
        {
            float down = Vector3.Dot(mesh.Corners[i], along);
            Assert.Equal(0.025f, Vector3.Distance(mesh.Corners[i], along * down), 4);
            Assert.Equal(2 + down, mesh.Uvs[i].X, 3);
            Assert.Equal(0, Vector3.Dot(mesh.Normals[i], along), 3);
        }
        // Around it, the picture once on each half.
        Assert.Equal(0, mesh.Uvs.Min(u => u.Y));
        Assert.Equal(2, mesh.Uvs.Max(u => u.Y));
    }

    [Fact]
    public void ABoxFacesOutWithTheWholePictureOnEachFace()
    {
        var mesh = new Mesh();
        mesh.AddBox(new Vector3(1, 2, 3), new Vector3(1, 0.04f, 0.15f));

        FacesOut(mesh);
        Assert.Equal(36, mesh.Triangles.Count);
        Assert.Equal(new Vector3(0.5f, 1.98f, 2.925f), mesh.Corners.Aggregate(Vector3.Min), new Near());
        Assert.Equal(new Vector3(1.5f, 2.02f, 3.075f), mesh.Corners.Aggregate(Vector3.Max), new Near());
        Assert.All(mesh.Uvs.Chunk(4), face => Assert.Equal(4, face.Distinct().Count()), throwIfEmpty: true);
    }

    [Fact]
    public void AShapeHasItsFinish()
    {
        var mesh = new Mesh();
        mesh.AddRope(Vector3.Zero, Vector3.UnitX, 0.025f);
        byte[] file = [1, 2, 3];

        var rope = mesh.ToShape(Finish.Rope);
        var painted = mesh.ToShape(new Finish(null, Vector4.One, default, file));

        Assert.Equal("cart_rope", rope.Material);
        Assert.Equal(Finish.Hemp, rope.PlainColor);
        Assert.Null(rope.Picture);
        Assert.Equal(mesh.Corners.Count, rope.Normals!.Length);
        Assert.Equal(mesh.Corners.Count, rope.Uvs!.Length);
        // One picture for the same file, which the editor reads once.
        Assert.NotNull(painted.Picture);
        Assert.Same(painted.Picture, mesh.ToShape(new Finish(null, Vector4.Zero, default, file)).Picture);
    }

    /// <summary>Two places a hundredth of a millimetre apart are one.</summary>
    private sealed class Near : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 x, Vector3 y) => Vector3.Distance(x, y) < 1e-5f;

        public int GetHashCode(Vector3 obj) => 0;
    }
}
