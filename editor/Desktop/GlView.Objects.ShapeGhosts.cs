using System.Numerics;
using Silk.NET.OpenGL;
using TerrainEditor.App;
using ValheimWorldEditor.Sdk;

namespace TerrainEditor.Desktop;

// The Place and Paste previews of objects the editor has no model of but a mod's extension draws (ModExtensions.ShapesOf):
// their shapes, see-through, where each would land: lit and textured when they are, else flat in their colour.
public sealed partial class GlView
{
    /// <summary>The see-through shade of a preview drawn by an extension's shapes.</summary>
    private const float ShapeGhostAlpha = 0.55f;

    /// <summary>The extensions' shapes of a kind with none of its data.</summary>
    /// <param name="Generation">The extensions they were made with.</param>
    /// <param name="Flat">Those with a colour and nothing more.</param>
    /// <param name="Rich">The others, in their own frame, z mirrored.</param>
    private sealed record GhostKind(int Generation, Shape[] Flat, PreviewShapes Rich)
    {
        /// <summary>Whether there is anything to draw.</summary>
        public bool Any => Flat.Length > 0 || Rich.Batches.Count > 0;
    }

    /// <summary>The extensions' shapes of the kinds previewed, by prefab.</summary>
    private readonly Dictionary<int, GhostKind> _ghostShapes = [];

    /// <summary>The previews' vertex array and buffer.</summary>
    private uint _shapeGhostVao, _shapeGhostVbo;

    /// <summary>
    /// The previews whose kind no model drew, drawn by their extension's shapes instead: each object's shapes (as the
    /// extension draws one of its prefab with none of its data) turned, sized and placed as it would land, see-through.
    /// </summary>
    /// <param name="s">The scene.</param>
    /// <param name="shown">The previews.</param>
    /// <param name="vp">The camera's view × projection of the frame.</param>
    /// <param name="drawn">The prefabs drawn; those drawn here are added.</param>
    private void DrawShapeGhosts(WorldScene s, IEnumerable<(int Prefab, Vector3 Position, Vector3 Rotation, float Scale)> shown, Matrix4x4 vp, HashSet<int> drawn)
    {
        var byColour = new Dictionary<Vector4, List<float>>();
        var rich = new Dictionary<Batch, List<Matrix4x4>>();
        var made = new HashSet<int>();
        foreach (var (prefab, position, rotation, scale) in shown)
        {
            if (drawn.Contains(prefab) || !ModExtensions.HasShapes(prefab) || GhostShapes(prefab) is not { Any: true } kind)
            {
                continue;
            }
            made.Add(prefab);
            var place = ShapeMesh.Frame(scale == 0 ? 1 : scale, BlueprintFormats.FromEuler(rotation), SceneLayers.ToView(s, position));
            foreach (var shape in kind.Flat)
            {
                var colour = shape.Color with { W = shape.Color.W * ShapeGhostAlpha };
                var tris = byColour.TryGetValue(colour, out var list) ? list : byColour[colour] = [];
                foreach (int k in shape.Triangles)
                {
                    var v = Vector3.Transform(shape.Vertices[k], place);
                    tris.AddRange([v.X, v.Y, v.Z]);
                }
            }
            foreach (var b in kind.Rich.Batches)
            {
                // (Its corners are z mirrored already: once more, then placed.)
                (rich.TryGetValue(b, out var at) ? at : rich[b] = []).Add(Matrix4x4.CreateScale(1, 1, -1) * place);
            }
        }
        if (rich.Count > 0)
        {
            var u = StartGhosts();
            foreach (var (b, at) in rich)
            {
                DrawPlaced(b, [.. at], u);
            }
            EndGhosts();
        }
        foreach (var (colour, tris) in byColour)
        {
            DrawLines(ref _shapeGhostVao, ref _shapeGhostVbo, [.. tris], vp, colour, PrimitiveType.Triangles, blend: true);
        }
        drawn.UnionWith(made);
    }

    /// <summary>
    /// The shapes the running extensions draw for an object of a prefab with none of its data, in its own frame (those in
    /// the world's left out), made once while the extensions and what they are drawn with stay the same.
    /// </summary>
    private GhostKind GhostShapes(int prefab)
    {
        int generation = ModExtensions.Generation;
        if (_ghostShapes.TryGetValue(prefab, out var kept) && kept.Generation == generation && UpToDate(kept.Rich))
        {
            return kept;
        }
        DeletePreviewShapes(kept?.Rich);
        var view = new ObjectView(Terrain.PrefabCatalog.NameOf(prefab) ?? "", Vector3.Zero, Vector3.Zero, new Save.ZdoData { Prefab = prefab });
        var shapes = ModExtensions.ShapesOf(prefab, view, ModExtensions.NoWorld).Where(sh => !sh.WorldSpace).ToLookup(ShapeMesh.IsRich);
        return _ghostShapes[prefab] = new GhostKind(generation, [.. shapes[false]],
            MakePreviewShapes(shapes[true], ShapeMesh.Frame(1, Quaternion.Identity, Vector3.Zero)));
    }
}
