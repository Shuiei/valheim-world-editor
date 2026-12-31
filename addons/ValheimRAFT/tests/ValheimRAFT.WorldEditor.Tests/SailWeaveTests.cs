using System.Numerics;
using Xunit;

namespace ValheimRAFT.WorldEditor.Tests;

public sealed class SailWeaveTests
{
    private static readonly Vector3[] Square = [Vector3.Zero, new(0, -4, 0), new(-4, -4, 0), new(-4, 0, 0)];

    private static float Area(Mesh mesh)
    {
        float area = 0;
        for (int i = 0; i < mesh.Triangles.Count; i += 3)
        {
            var (a, b, c) = (mesh.Corners[mesh.Triangles[i]], mesh.Corners[mesh.Triangles[i + 1]], mesh.Corners[mesh.Triangles[i + 2]]);
            area += Vector3.Cross(b - a, c - a).Length() / 2;
        }
        return area;
    }

    [Fact]
    public void ThePicturesWidthGoesDownAFourCorneredSail()
    {
        var mesh = new SailWeave(Square).Layer(uv => uv, Edge.Repeats);

        // Even: two triangles do.
        Assert.Equal(6, mesh.Triangles.Count);
        Vector2 At(Vector3 corner) => mesh.Uvs[mesh.Corners.IndexOf(corner)];
        Assert.Equal([new(0, 0), new(1, 0), new(1, 1), new(0, 1)], Square.Select(At));
    }

    [Fact]
    public void AnUnevenSailIsWovenBetweenItsCorners()
    {
        Vector3[] corners = [Vector3.Zero, new(1, -5, 1.5f), new(-6, -3, -0.5f), new(-3, 0, 0)];
        var mesh = new SailWeave(corners).Layer(uv => uv, Edge.Repeats);

        Assert.True(mesh.Triangles.Count > 6);
        Assert.All(corners, c => Assert.Contains(mesh.Corners, m => Vector3.Distance(m, c) < 1e-4f));
        // Each place of the picture lies between the sides as far along each.
        for (int i = 0; i < mesh.Corners.Count; i++)
        {
            var uv = mesh.Uvs[i];
            var right = Vector3.Lerp(corners[0], corners[1], uv.X);
            var left = Vector3.Lerp(corners[3], corners[2], uv.X);
            Assert.True(Vector3.Distance(Vector3.Lerp(right, left, uv.Y), mesh.Corners[i]) < 1e-4f);
        }
        Assert.All(mesh.Normals, n => Assert.Equal(1, n.Length(), 3));
    }

    [Fact]
    public void AThreeCorneredSailHasThePicturesTopInItsMiddle()
    {
        var mesh = new SailWeave(Square[..3]).Layer(uv => uv, Edge.Repeats);

        Assert.Equal([new(0, 0), new(1, 0), new(0.5f, 1)], mesh.Uvs);
        Assert.Equal([0, 1, 2], mesh.Triangles);
    }

    [Fact]
    public void CornersOnALineStillFaceSomewhere()
    {
        var mesh = new SailWeave([Vector3.Zero, Vector3.UnitX, Vector3.UnitX * 2]).Layer(uv => uv, Edge.Repeats);
        Assert.All(mesh.Normals, n => Assert.Equal(Vector3.UnitZ, n), throwIfEmpty: true);
    }

    [Fact]
    public void WhatIsPaintedLiesAboveBothFaces()
    {
        var mesh = new SailWeave(Square).Layer(uv => uv, Edge.Repeats, 0.004f);

        Assert.Equal(12, mesh.Triangles.Count);
        Assert.Equal([-0.004f, 0.004f], mesh.Corners.Select(c => c.Z).Distinct().Order());
        Assert.All(Enumerable.Range(0, 4), t =>
        {
            var at = mesh.Triangles.Skip(t * 3).Take(3).Select(i => mesh.Corners[i]).ToArray();
            var normal = mesh.Normals[mesh.Triangles[t * 3]];
            Assert.True(Vector3.Dot(Vector3.Cross(at[1] - at[0], at[2] - at[0]), normal) > 0);
            Assert.Equal(Math.Sign(at[0].Z), Math.Sign(normal.Z));
        });
    }

    [Fact]
    public void APictureThatEndsIsOnTheClothOnlyWhereItIs()
    {
        // Twice the sail's size and centred: on the middle quarter of the cloth.
        var mesh = new SailWeave(Square).Layer(uv => (uv * 2) - new Vector2(0.5f), Edge.Ends);

        Assert.Equal(4, Area(mesh), 3);
        Assert.All(mesh.Corners, c => Assert.True(c.X is >= -3.001f and <= -0.999f && c.Y is >= -3.001f and <= -0.999f), throwIfEmpty: true);
        Assert.All(mesh.Uvs, u => Assert.True(u.X is >= -1e-4f and <= 1.0001f && u.Y is >= -1e-4f and <= 1.0001f), throwIfEmpty: true);
        // Past the sail altogether: nothing.
        Assert.Empty(new SailWeave(Square).Layer(uv => uv + new Vector2(5), Edge.Ends).Triangles);
    }

    [Fact]
    public void APictureThatStretchesCoversTheWholeCloth()
    {
        var mesh = new SailWeave(Square).Layer(uv => (uv * 2) - new Vector2(0.5f), Edge.Stretches);

        Assert.Equal(16, Area(mesh), 3);
        Assert.All(mesh.Uvs, u => Assert.True(u.X is > 0 and < 1 && u.Y is > 0 and < 1), throwIfEmpty: true);
        // Cut along the picture's edges: nine pieces of the cloth, its middle one the picture.
        Assert.Contains(mesh.Corners, c => Vector3.Distance(c, new Vector3(-1, -1, 0)) < 1e-4f);
        Assert.Contains(mesh.Corners, c => Vector3.Distance(c, new Vector3(-3, -3, 0)) < 1e-4f);
    }
}
