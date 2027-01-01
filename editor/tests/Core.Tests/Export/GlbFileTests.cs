using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using TerrainEditor.Export;
using Xunit;
using static WorldEditor.Tests.ExportScenes;

namespace WorldEditor.Tests;

/// <summary>A building written as a .glb: its parts where the file says, its objects named, its textures in it.</summary>
public class GlbFileTests
{
    /// <summary>Two objects of one mesh, with a cut-out texture, and a pane of glass.</summary>
    private static readonly ExportScene Scene = new("Hut", [new ExportImage("leaves", 1, 1, [1, 2, 3, 4])],
        [new ExportMaterial("leaves", new(2, 1, 1, 1), 0, 0.5f, true, false), new ExportMaterial("glass", new(1, 1, 1, 0.3f), null, 0, false, true)],
        [new ExportMesh("bush", [Box(Vector3.Zero, Vector3.One)]), new ExportMesh("pane", [Sheet(Vector2.Zero, Vector2.One, 0) with { Material = 1 }])],
        [
            new ExportObject("Bush", 0, Vector3.One, Quaternion.Identity, new(1, 2, 3)),
            new ExportObject("Bush", 0, new(2, 2, 2), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), Vector3.Zero),
            new ExportObject("Pane", 1, Vector3.One, Quaternion.Identity, Vector3.Zero),
        ]);

    private static (JsonNode Json, byte[] Body, List<bool> Alpha) Write()
    {
        var to = new MemoryStream();
        var alpha = new List<bool>();
        GlbFile.Write(Scene, to, (_, clear) => { alpha.Add(clear); return [9, 8, 7]; }, "test");
        byte[] file = to.ToArray();
        int At(int from) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(from));
        Assert.True(file.AsSpan().StartsWith("glTF"u8));
        Assert.Equal((2, file.Length), (At(4), At(8)));
        int json = At(12);
        Assert.Equal(0, json % 4);
        Assert.Equal(file.Length, 28 + json + At(20 + json));
        return (JsonNode.Parse(file.AsSpan(20, json))!, file[(28 + json)..], alpha);
    }

    [Fact]
    public void EveryObjectHasItsNameAndSharesItsMeshUnderOneParent()
    {
        var nodes = Write().Json["nodes"]!.AsArray();
        Assert.Equal(["Hut", "Bush", "Bush", "Pane"], nodes.Select(n => (string?)n!["name"]));
        Assert.Equal([1, 2, 3], nodes[0]!["children"]!.AsArray().Select(n => (int)n!));
        Assert.Equal([0, 0, 1], nodes.Skip(1).Select(n => (int)n!["mesh"]!));
        Assert.Equal([1, 2, 3], nodes[1]!["translation"]!.AsArray().Select(n => (float)n!));
        Assert.Equal([2, 2, 2], nodes[2]!["scale"]!.AsArray().Select(n => (float)n!));
    }

    [Fact]
    public void TheCornersAreWhereTheFileSaysAndTheTextureIsTurnedOver()
    {
        var (json, body, _) = Write();
        var pane = json["meshes"]![1]!["primitives"]![0]!;
        float[] Numbers(string what)
        {
            var accessor = json["accessors"]![(int)pane["attributes"]![what]!]!;
            var view = json["bufferViews"]![(int)accessor["bufferView"]!]!;
            return [.. body.AsSpan((int)view["byteOffset"]!, (int)view["byteLength"]!).ToArray().Chunk(4).Select(b => BitConverter.ToSingle(b))];
        }
        Assert.Equal([0, 0, 0, 0, 0, 1, 1, 0, 1, 1, 0, 0], Numbers("POSITION"));
        Assert.Equal([0, 1, 0, 0, 1, 0, 1, 1], Numbers("TEXCOORD_0"));
        Assert.Equal((int)json["buffers"]![0]!["byteLength"]!, body.Length);
    }

    [Fact]
    public void MaterialsKeepTheirHolesAndGlass()
    {
        var (json, body, alpha) = Write();
        var (leaves, glass) = (json["materials"]![0]!, json["materials"]![1]!);
        Assert.Equal(("MASK", 0.5f, true), ((string)leaves["alphaMode"]!, (float)leaves["alphaCutoff"]!, (bool)leaves["doubleSided"]!));
        Assert.Equal(1, (float)leaves["pbrMetallicRoughness"]!["baseColorFactor"]![0]!);
        Assert.Equal("BLEND", (string)glass["alphaMode"]!);
        Assert.Equal([true], alpha);
        var view = json["bufferViews"]![(int)json["images"]![0]!["bufferView"]!]!;
        Assert.Equal([9, 8, 7], body.AsSpan((int)view["byteOffset"]!, 3).ToArray());
    }

    [Fact]
    public void AStopStopsIt() =>
        Assert.ThrowsAny<OperationCanceledException>(() => GlbFile.Write(Scene, new MemoryStream(), (_, _) => [], "test", null, new CancellationToken(true)));
}
