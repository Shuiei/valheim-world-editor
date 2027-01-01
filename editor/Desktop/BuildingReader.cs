using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Export;

namespace TerrainEditor.Desktop;

/// <summary>
/// Reads the Workshop's building, as the 3D view shows it, into an <see cref="ExportScene"/>: each kind of piece as one
/// mesh, at the same size and place, with its materials and textures. Measured from the middle of the plot, on its ground.
/// Left out: what the view draws of its own (the ground, markers, the front arrow, the support check's colours) and the
/// objects without a model.
/// </summary>
internal sealed class BuildingReader
{
    /// <summary>What the view shows.</summary>
    private readonly GlView.ShownObjects _shown;

    /// <summary>The textures read so far, and each one's index by its id (null: it cannot be read).</summary>
    private readonly List<ExportImage> _images = [];

    /// <inheritdoc cref="_images"/>
    private readonly Dictionary<string, int?> _imageOf = [];

    /// <summary>The materials so far, and each one's index.</summary>
    private readonly List<ExportMaterial> _materials = [];

    /// <inheritdoc cref="_materials"/>
    private readonly Dictionary<(string Name, ModelStore.MaterialData Data), int> _materialOf = [];

    /// <summary>The meshes so far, and each model's, with its own size (null: it has none).</summary>
    private readonly List<ExportMesh> _meshes = [];

    /// <inheritdoc cref="_meshes"/>
    private readonly Dictionary<string, (int Mesh, Vector3 Scale)?> _meshOf = [];

    /// <summary>The objects so far.</summary>
    private readonly List<ExportObject> _objects = [];

    /// <summary>A building read.</summary>
    /// <param name="Scene">The building.</param>
    /// <param name="Missing">The names of the objects left out for want of a model, each once.</param>
    /// <param name="Hidden">How many objects are left out because the view does not show them.</param>
    public sealed record Result(ExportScene Scene, IReadOnlyList<string> Missing, int Hidden);

    /// <summary>A reader for what the view shows.</summary>
    private BuildingReader(GlView.ShownObjects shown) => _shown = shown;

    /// <summary>Reads it. Not on the UI thread: the models come from the game's files.</summary>
    /// <param name="shown">What the view shows.</param>
    /// <param name="name">The building's name.</param>
    /// <param name="cancel">Stops it.</param>
    public static Result Read(GlView.ShownObjects shown, string name, CancellationToken cancel)
    {
        var r = new BuildingReader(shown);
        var missing = new SortedSet<string>(StringComparer.CurrentCulture);
        foreach (var o in shown.Objects)
        {
            cancel.ThrowIfCancellationRequested();
            bool model = o.Model != null && r.AddModel(o.Name, o.Model, o.Thing, Matrix4x4.Identity);
            r.AddShapes(o);
            if (!model && !o.Whole)
            {
                missing.Add(o.Name);
            }
        }
        foreach (var held in StandItems.Of(shown.Scene).Where(h => shown.Kinds[(int)h.Kind]))
        {
            cancel.ThrowIfCancellationRequested();
            if (shown.Models.NameOf(held.Model) is { } item)
            {
                r.AddModel(StandLook.Parse(item)?.Item ?? item, item, new WorldScene.Thing(0, held.Model, held.Position, held.Rotation, held.Scale, false), held.Pre);
            }
        }
        return new Result(new ExportScene(name, r._images, r._materials, r._meshes, r._objects), [.. missing], shown.Hidden);
    }

    /// <summary>Adds a model at an object's place; false when there is none.</summary>
    /// <param name="name">The object's name.</param>
    /// <param name="model">The model's.</param>
    /// <param name="thing">The object.</param>
    /// <param name="pre">The model's own place relative to the object.</param>
    private bool AddModel(string name, string model, WorldScene.Thing thing, Matrix4x4 pre)
    {
        if (!_meshOf.TryGetValue(model, out var mesh))
        {
            _meshOf[model] = mesh = ReadModel(model);
        }
        if (mesh is not var (index, scale))
        {
            return false;
        }
        var place = pre * GlView.PlaceOf(_shown.Scene, thing, scale);
        if (Matrix4x4.Decompose(place, out var size, out var turn, out var at))
        {
            _objects.Add(new ExportObject(name, index, size, turn, at - Ground));
            return true;
        }
        // Turned after being stretched one way: no size and turn say that, so it has a mesh of its own.
        var parts = _meshes[index].Parts.Select(p => p with
        {
            Positions = Array.ConvertAll(p.Positions, v => Vector3.Transform(v, place) - Ground),
            Normals = Array.ConvertAll(p.Normals, n => Turned(n, place)),
            Triangles = place.GetDeterminant() < 0 ? Reversed(p.Triangles) : p.Triangles,
        });
        _meshes.Add(new ExportMesh(name, [.. parts]));
        _objects.Add(new ExportObject(name, _meshes.Count - 1, Vector3.One, Quaternion.Identity, Vector3.Zero));
        return true;
    }

    /// <summary>The middle of the plot's ground in view space: where the building is measured from.</summary>
    private static Vector3 Ground => new(0, Workshop.Ground, 0);

    /// <summary>Adds what a mod's extension draws for an object, as a mesh of its own.</summary>
    private void AddShapes(GlView.ShownObject o)
    {
        if (o.Shapes.Count == 0)
        {
            return;
        }
        var at = GlView.PlaceOf(_shown.Scene, o.Thing, Vector3.One).Translation;
        var parts = new List<ExportPart>();
        foreach (var shape in o.Shapes)
        {
            var corners = shape.Mesh.Corners;
            float[] vertices = new float[shape.Count * 8];
            for (int i = 0; i < shape.Count; i++)
            {
                var c = corners[(int)shape.Mesh.Triangles[shape.First + i]];
                var p = c.Position - at;
                ((ReadOnlySpan<float>)[p.X, p.Y, p.Z, c.Normal.X, c.Normal.Y, c.Normal.Z, c.Uv.X, c.Uv.Y]).CopyTo(vertices.AsSpan(i * 8));
            }
            uint[] triangles = [.. Enumerable.Range(0, shape.Count).Select(i => (uint)i)];
            Gather(parts, MaterialOf(shape.Material.Map ?? o.Name, shape.Material), new ModelStore.MeshData(vertices, [triangles]), triangles, Matrix4x4.Identity, shape.Material.UvTransform);
        }
        if (parts.Count > 0)
        {
            _meshes.Add(new ExportMesh(o.Name, parts));
            _objects.Add(new ExportObject(o.Name, _meshes.Count - 1, Vector3.One, Quaternion.Identity, at - Ground));
        }
    }

    /// <summary>Reads a model into one mesh, its parts of the same material together; null when there is none.</summary>
    private (int Mesh, Vector3 Scale)? ReadModel(string name)
    {
        if (_shown.Models.LoadModel(name) is not { } model)
        {
            return null;
        }
        var parts = new List<ExportPart>();
        foreach (var byMesh in model.Parts.GroupBy(p => p.Mesh))
        {
            // Not from those the store keeps for the view, which it lets go of when it has them on the graphics card.
            if (_shown.Models.ReadMesh(byMesh.Key) is not { } mesh)
            {
                continue;
            }
            foreach (var part in byMesh.Where(p => p.Sub < mesh.Submeshes.Length))
            {
                var material = _shown.Models.Material(part.Material);
                if (material.HidesWater)
                {
                    continue;
                }
                uint[] triangles = mesh.Submeshes[part.Sub];
                if (mesh.BothWays)
                {
                    // Once each, seen from both sides.
                    triangles = OneWay(mesh, triangles);
                    material = material with { DoubleSided = true };
                }
                Gather(parts, MaterialOf(part.Material, material), mesh, triangles, part.Matrix, material.UvTransform);
            }
        }
        if (parts.Count == 0)
        {
            return null;
        }
        _meshes.Add(new ExportMesh(name, parts));
        return (_meshes.Count - 1, model.RootScale);
    }

    /// <summary>Adds triangles to a mesh's parts, to the one of the same material when there is one.</summary>
    /// <param name="parts">The mesh's parts.</param>
    /// <param name="material">Their material.</param>
    /// <param name="mesh">The mesh they are from.</param>
    /// <param name="triangles">The triangles.</param>
    /// <param name="place">Their place in the new mesh.</param>
    /// <param name="uv">The texture's scale and offset.</param>
    private static void Gather(List<ExportPart> parts, int material, ModelStore.MeshData mesh, uint[] triangles, Matrix4x4 place, Vector4 uv)
    {
        if (triangles.Length < 3)
        {
            return;
        }
        int at = parts.FindIndex(p => p.Material == material);
        var old = at < 0 ? new ExportPart(material, [], [], [], []) : parts[at];
        var (positions, normals, uvs) = (old.Positions.ToList(), old.Normals.ToList(), old.Uvs.ToList());
        var now = new Dictionary<uint, uint>();
        uint[] renamed = Array.ConvertAll(triangles, i =>
        {
            if (!now.TryGetValue(i, out uint n))
            {
                now[i] = n = (uint)positions.Count;
                var v = mesh.Vertices.AsSpan((int)i * 8, 8);
                positions.Add(Vector3.Transform(new Vector3(v[0], v[1], v[2]), place));
                normals.Add(Turned(new Vector3(v[3], v[4], v[5]), place));
                uvs.Add(new Vector2(v[6] * uv.X + uv.Z, v[7] * uv.Y + uv.W));
            }
            return n;
        });
        var made = new ExportPart(material, [.. positions], [.. normals], [.. uvs], [.. old.Triangles, .. place.GetDeterminant() < 0 ? Reversed(renamed) : renamed]);
        if (at < 0)
        {
            parts.Add(made);
        }
        else
        {
            parts[at] = made;
        }
    }

    /// <summary>The triangles the other way round (a mirrored part's).</summary>
    private static uint[] Reversed(uint[] triangles)
    {
        uint[] turned = (uint[])triangles.Clone();
        for (int t = 0; t + 2 < turned.Length; t += 3)
        {
            (turned[t + 1], turned[t + 2]) = (turned[t + 2], turned[t + 1]);
        }
        return turned;
    }

    /// <summary>A way a surface faces, put in another frame: one long, straight up when it pointed nowhere.</summary>
    private static Vector3 Turned(Vector3 normal, Matrix4x4 place)
    {
        var n = Matrix4x4.Invert(place, out var back) ? Vector3.TransformNormal(normal, Matrix4x4.Transpose(back)) : normal;
        float size = n.Length();
        return size > 1e-12f && float.IsFinite(size) ? n / size : Vector3.UnitY;
    }

    /// <summary>Of triangles that are all there both ways round, those that face the way their corners do.</summary>
    private static uint[] OneWay(ModelStore.MeshData mesh, uint[] triangles)
    {
        Vector3 At(uint i, int from) => new(mesh.Vertices[i * 8 + from], mesh.Vertices[i * 8 + from + 1], mesh.Vertices[i * 8 + from + 2]);
        return [.. Enumerable.Range(0, triangles.Length / 3)
            .Select(t => (A: triangles[t * 3], B: triangles[t * 3 + 1], C: triangles[t * 3 + 2]))
            .Where(t => Vector3.Dot(Vector3.Cross(At(t.B, 0) - At(t.A, 0), At(t.C, 0) - At(t.A, 0)), At(t.A, 3) + At(t.B, 3) + At(t.C, 3)) > 0)
            .SelectMany(t => new[] { t.A, t.B, t.C })];
    }

    /// <summary>A material's index, added the first time.</summary>
    /// <param name="id">What it is named after: its id among the models', a texture's, or a name.</param>
    /// <param name="m">How it is drawn.</param>
    private int MaterialOf(string id, ModelStore.MaterialData m)
    {
        // (Where on the texture is in the mesh.)
        var key = (id, m with { UvTransform = default });
        if (!_materialOf.TryGetValue(key, out int index))
        {
            _materialOf[key] = index = _materials.Count;
            _materials.Add(new ExportMaterial(NameOf(id), m.Color, m.Map == null ? null : ImageOf(m.Map), m.Cutoff, m.DoubleSided, m.Transparent));
        }
        return index;
    }

    /// <summary>A texture's index, read the first time; null when it cannot be.</summary>
    private int? ImageOf(string id)
    {
        if (!_imageOf.TryGetValue(id, out int? index))
        {
            if ((_shown.Picture(id) ?? _shown.Models.LoadTexture(id)) is { } image)
            {
                index = _images.Count;
                _images.Add(new ExportImage(NameOf(id), image.Width, image.Height, image.Rgba));
            }
            _imageOf[id] = index;
        }
        return index;
    }

    /// <summary>A material's or texture's name in the file: without what tells a mod's picture, which has no name.</summary>
    private string NameOf(string id) => id.StartsWith('\0') ? "picture" : _shown.Models.NameOf(id);
}
