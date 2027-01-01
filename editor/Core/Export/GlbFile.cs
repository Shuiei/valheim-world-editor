using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TerrainEditor.Export;

/// <summary>
/// Writes a building as a .glb file (glTF 2.0, https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html), which Blender
/// opens by itself: every object under its own name, those of one kind sharing their mesh, all under one parent, the
/// textures in the file. glTF is right-handed with y up and in metres, as the building is.
/// </summary>
public static class GlbFile
{
    /// <summary>What a .glb starts with ("glTF"), and its two chunks' kinds ("JSON", "BIN").</summary>
    private const uint Magic = 0x46546C67, JsonChunk = 0x4E4F534A, BinChunk = 0x004E4942;

    /// <summary>glTF's numbers for what a buffer holds (corners, triangles) and how (floats, whole numbers).</summary>
    private const int Corners = 34962, Indices = 34963, Float = 5126, Unsigned = 5125;

    /// <summary>The file's binary part as it grows, and the JSON that says where each thing is in it.</summary>
    private sealed class Body
    {
        /// <summary>The bytes so far.</summary>
        public MemoryStream Bytes { get; } = new();

        /// <summary>Where things are in the bytes, and what the numbers there are.</summary>
        public JsonArray Views { get; } = [];

        /// <inheritdoc cref="Views"/>
        public JsonArray Accessors { get; } = [];

        /// <summary>Adds bytes, on a multiple of four.</summary>
        /// <param name="bytes">The bytes.</param>
        /// <param name="target">What they hold: <see cref="Corners"/>, <see cref="Indices"/>, or null.</param>
        /// <returns>The view's index.</returns>
        public int View(ReadOnlySpan<byte> bytes, int? target = null)
        {
            var view = new JsonObject { ["buffer"] = 0, ["byteOffset"] = Bytes.Length, ["byteLength"] = bytes.Length };
            if (target is { } t)
            {
                view["target"] = t;
            }
            Bytes.Write(bytes);
            while (Bytes.Length % 4 != 0)
            {
                Bytes.WriteByte(0);
            }
            Views.Add((JsonNode)view);
            return Views.Count - 1;
        }

        /// <summary>Adds numbers.</summary>
        /// <param name="data">The numbers.</param>
        /// <param name="type">glTF's name for how many go together (SCALAR, VEC2, VEC3).</param>
        /// <param name="kind">What one number is: <see cref="Float"/> or <see cref="Unsigned"/>.</param>
        /// <returns>The accessor, already among the others, and its index.</returns>
        public (JsonObject Accessor, int Index) Numbers<T>(T[] data, string type, int kind) where T : unmanaged
        {
            var accessor = new JsonObject
            {
                ["bufferView"] = View(MemoryMarshal.AsBytes(data.AsSpan()), kind == Unsigned ? Indices : Corners),
                ["componentType"] = kind,
                ["count"] = data.Length,
                ["type"] = type,
            };
            Accessors.Add((JsonNode)accessor);
            return (accessor, Accessors.Count - 1);
        }
    }

    /// <summary>Writes it.</summary>
    /// <param name="scene">The building.</param>
    /// <param name="to">Where to.</param>
    /// <param name="png">Makes a PNG of a texture, its top row first; with its alpha or without.</param>
    /// <param name="generator">The program's name, kept in the file.</param>
    /// <param name="progress">Told how far it is (0..1).</param>
    /// <param name="cancel">Stops it.</param>
    public static void Write(ExportScene scene, Stream to, Func<ExportImage, bool, byte[]> png, string generator, IProgress<float>? progress = null, CancellationToken cancel = default)
    {
        var body = new Body();
        var json = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = generator },
            ["scene"] = 0,
            ["scenes"] = new JsonArray(new JsonObject { ["name"] = scene.Name, ["nodes"] = new JsonArray(0) }),
            ["nodes"] = Nodes(scene),
            ["meshes"] = Meshes(scene, body, cancel),
        };
        if (scene.Materials.Count > 0)
        {
            json["materials"] = new JsonArray([.. scene.Materials.Select(Material)]);
        }
        if (scene.Images.Count > 0)
        {
            json["images"] = Images(scene, body, png, progress, cancel);
            json["textures"] = new JsonArray([.. scene.Images.Select((_, i) => new JsonObject { ["source"] = i, ["sampler"] = 0 })]);
            // Smoothed and repeated, as the 3D view draws them.
            json["samplers"] = new JsonArray(new JsonObject { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 10497, ["wrapT"] = 10497 });
        }
        json["accessors"] = body.Accessors;
        json["bufferViews"] = body.Views;
        json["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = body.Bytes.Length });
        Chunks(to, JsonSerializer.SerializeToUtf8Bytes(json), body.Bytes);
    }

    /// <summary>The header, then the JSON and the binary part, each filled up to a multiple of four bytes.</summary>
    private static void Chunks(Stream to, byte[] json, MemoryStream body)
    {
        int padding = (4 - json.Length % 4) % 4;
        long size = 12 + 8 + json.Length + padding + 8 + body.Length;
        if (size > uint.MaxValue)
        {
            throw new InvalidDataException("more than a .glb file can hold (4 GB)");
        }
        void Number(uint n)
        {
            Span<byte> b = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(b, n);
            to.Write(b);
        }
        Number(Magic);
        Number(2);
        Number((uint)size);
        Number((uint)(json.Length + padding));
        Number(JsonChunk);
        to.Write(json);
        to.Write("   "u8[..padding]);
        Number((uint)body.Length);
        Number(BinChunk);
        body.Position = 0;
        body.CopyTo(to);
    }

    /// <summary>The objects, after the parent they are all under.</summary>
    private static JsonArray Nodes(ExportScene scene)
    {
        var nodes = new JsonArray(new JsonObject { ["name"] = scene.Name, ["children"] = new JsonArray([.. Enumerable.Range(1, scene.Objects.Count).Select(i => JsonValue.Create(i))]) });
        foreach (var o in scene.Objects)
        {
            var turn = Quaternion.Normalize(o.Turn);
            nodes.Add((JsonNode)new JsonObject
            {
                ["name"] = o.Name,
                ["mesh"] = o.Mesh,
                ["translation"] = Three(o.Position),
                ["rotation"] = new JsonArray(turn.X, turn.Y, turn.Z, turn.W),
                ["scale"] = Three(o.Scale),
            });
        }
        return nodes;
    }

    /// <summary>The meshes, their corners and triangles put in the binary part.</summary>
    private static JsonArray Meshes(ExportScene scene, Body body, CancellationToken cancel)
    {
        var meshes = new JsonArray();
        foreach (var mesh in scene.Meshes)
        {
            cancel.ThrowIfCancellationRequested();
            var parts = new JsonArray([.. mesh.Parts.Select(p => Part(p, body))]);
            meshes.Add((JsonNode)new JsonObject { ["name"] = mesh.Name, ["primitives"] = parts });
        }
        return meshes;
    }

    /// <summary>One part of a mesh.</summary>
    private static JsonObject Part(ExportPart part, Body body)
    {
        var (positions, at) = body.Numbers(part.Positions, "VEC3", Float);
        // The box round the corners: glTF asks for it.
        positions["min"] = Three(part.Positions.Aggregate(Vector3.Min));
        positions["max"] = Three(part.Positions.Aggregate(Vector3.Max));
        return new JsonObject
        {
            ["attributes"] = new JsonObject
            {
                ["POSITION"] = at,
                ["NORMAL"] = body.Numbers(part.Normals, "VEC3", Float).Index,
                // glTF's texture places start at the top left.
                ["TEXCOORD_0"] = body.Numbers(Array.ConvertAll(part.Uvs, uv => new Vector2(uv.X, 1 - uv.Y)), "VEC2", Float).Index,
            },
            ["indices"] = body.Numbers(part.Triangles, "SCALAR", Unsigned).Index,
            ["material"] = part.Material,
        };
    }

    /// <summary>A material: no metal and no shine, as the 3D view draws it.</summary>
    private static JsonObject Material(ExportMaterial m)
    {
        // (glTF has no colour brighter than white.)
        var c = Vector4.Clamp(m.Color, Vector4.Zero, Vector4.One);
        var surface = new JsonObject { ["baseColorFactor"] = new JsonArray(c.X, c.Y, c.Z, c.W), ["metallicFactor"] = 0, ["roughnessFactor"] = 1 };
        if (m.Image is { } image)
        {
            surface["baseColorTexture"] = new JsonObject { ["index"] = image };
        }
        var material = new JsonObject { ["name"] = m.Name, ["pbrMetallicRoughness"] = surface, ["doubleSided"] = m.DoubleSided };
        if (m.Transparent)
        {
            material["alphaMode"] = "BLEND";
        }
        else if (m.Cutoff > 0)
        {
            material["alphaMode"] = "MASK";
            material["alphaCutoff"] = m.Cutoff;
        }
        return material;
    }

    /// <summary>The textures as PNG, in the binary part; made several at once.</summary>
    private static JsonArray Images(ExportScene scene, Body body, Func<ExportImage, bool, byte[]> png, IProgress<float>? progress, CancellationToken cancel)
    {
        var clear = scene.Materials.Where(m => m.Image != null && (m.Transparent || m.Cutoff > 0)).Select(m => m.Image!.Value).ToHashSet();
        byte[][] made = new byte[scene.Images.Count][];
        int done = 0;
        Parallel.For(0, made.Length, new ParallelOptions { CancellationToken = cancel }, i =>
        {
            made[i] = png(scene.Images[i], clear.Contains(i));
            progress?.Report(Interlocked.Increment(ref done) / (float)made.Length);
        });
        return [.. made.Select((file, i) => new JsonObject { ["name"] = scene.Images[i].Name, ["mimeType"] = "image/png", ["bufferView"] = body.View(file) })];
    }

    /// <summary>Three numbers.</summary>
    private static JsonArray Three(Vector3 v) => new(v.X, v.Y, v.Z);
}
