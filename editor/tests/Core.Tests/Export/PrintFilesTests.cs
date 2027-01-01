using System.Buffers.Binary;
using System.IO.Compression;
using System.Xml.Linq;
using TerrainEditor.Export;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>The files a printed building is written as.</summary>
public class PrintFilesTests
{
    /// <summary>A pyramid of four triangles.</summary>
    private static readonly SurfaceMesh Small = new([new(0, 0, 0), new(1.5f, 0, 0), new(0, 2, 0), new(0, 0, 3)], [0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3]);

    [Fact]
    public void AnStlHasEachTriangleWithTheWayItFaces()
    {
        var to = new MemoryStream();
        PrintFiles.WriteStl(Small, to);
        byte[] file = to.ToArray();
        Assert.Equal(84 + 4 * 50, file.Length);
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(80)));
        Assert.False(file.AsSpan().StartsWith("solid"u8));
        float At(int from) => BinaryPrimitives.ReadSingleLittleEndian(file.AsSpan(from));
        // The underside, facing down; its second corner.
        Assert.Equal((0, 0, -1), (At(84), At(88), At(92)));
        Assert.Equal((0, 2, 0), (At(108), At(112), At(116)));
    }

    [Fact]
    public void A3mfHoldsTheModelInMillimetres()
    {
        var to = new MemoryStream();
        PrintFiles.Write3mf(Small, "Hall\u0001 <1>", to);
        using var zip = new ZipArchive(new MemoryStream(to.ToArray()));
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        Assert.Contains("3D/3dmodel.model", new StreamReader(zip.GetEntry("_rels/.rels")!.Open()).ReadToEnd(), StringComparison.Ordinal);
        using var model = zip.GetEntry("3D/3dmodel.model")!.Open();
        var root = XDocument.Load(model).Root!;
        var space = root.Name.Namespace;
        Assert.Equal("millimeter", root.Attribute("unit")!.Value);
        Assert.Equal("Hall <1>", root.Descendants(space + "object").Single().Attribute("name")!.Value);
        Assert.Equal(["0", "1.5", "0", "0"], root.Descendants(space + "vertex").Select(v => v.Attribute("x")!.Value));
        Assert.Equal(4, root.Descendants(space + "triangle").Count());
    }
}
