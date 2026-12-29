using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A mesh as the game data's scans read it (GameCatalogues.MeshData): vertices and triangles, in 16 or 32-bit indices,
/// and none of a mesh with something not read here: no vertices, lines, positions or a channel of another format.
/// </summary>
public class GameCataloguesMeshDataTests
{
    private static readonly float[] Corners = [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1];

    /// <summary>A mesh written in a made-up game, read by the scans; null when they do not read it.</summary>
    private static (float[] Vertices, List<int[]> Triangles)? Read(TestMesh mesh)
    {
        using var game = new TestGame();
        long pid = mesh.Add(game.Bundle("meshes"));
        game.Save();
        using var read = new GameCatalogues.Game(game.BundlesDir);
        using var b = read.Open("meshes")!;
        return ((float[], List<int[]>)?)PrivateMember.Call(typeof(GameCatalogues), "MeshData", null, b, b.Field(pid)!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VerticesAndEachSubmeshsTrianglesAreRead(bool wide)
    {
        var (vertices, triangles) = Read(new TestMesh { Positions = Corners, Submeshes = [[0, 1, 2], [], [3, 2, 1]], Wide = wide })!.Value;
        Assert.Equal(Corners, vertices);
        Assert.Equal<int[]>([[0, 1, 2], [], [3, 2, 1]], triangles);
    }

    [Fact]
    public void HalfFloatsAndADataFileAreRead()
    {
        Assert.Equal(Corners, Read(new TestMesh { Positions = Corners, PositionFormat = VertexFormat.Ieee16, Submeshes = [[0, 1, 2]] })!.Value.Vertices);
        Assert.Equal(Corners, Read(new TestMesh { Positions = Corners, Submeshes = [[0, 1, 2]], Streamed = true })!.Value.Vertices);
    }

    [Fact]
    public void WhatIsNotReadHereGivesNoMesh()
    {
        Assert.Null(Read(new TestMesh { Positions = [], Submeshes = [[0, 1, 2]] }));
        // Its vertices in the compressed part only.
        Assert.Null(Read(new TestMesh { Positions = Corners, Submeshes = [[0, 1, 2]], Compressed = true }));
        // The second submesh is lines.
        Assert.Null(Read(new TestMesh { Positions = Corners, Submeshes = [[0, 1, 2], [0, 1]], Topology = [0, 3] }));
        Assert.Null(Read(new TestMesh { Positions = Corners, PositionFormat = VertexFormat.SNorm16, Submeshes = [[0, 1, 2]] }));
    }
}
