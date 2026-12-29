using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace TerrainEditor.Desktop;

// Previews of the shapes that have more than a colour (ShapeMesh.IsRich), drawn see-through with the objects' shader, as
// the game's pieces' previews are. The others are drawn flat, in their colour.
public sealed partial class GlView
{
    /// <summary>The shapes kept on the graphics card for a preview, and what they were made with.</summary>
    /// <param name="Batches">Their batches, one per material.</param>
    /// <param name="Looks">The looks (ShapeLooks.Version) they were made with.</param>
    /// <param name="Textured">Whether the game's look was on.</param>
    private sealed record PreviewShapes(List<Batch> Batches, int Looks, bool Textured);

    /// <summary>Whether what a preview keeps is still what it would be made as now.</summary>
    private bool UpToDate(PreviewShapes kept) => kept.Looks == _shapeLooks.Version && kept.Textured == _gameLookOn;

    /// <summary>Makes the batches of a preview's shapes, by material, in the frame given (z mirrored: ShapeMesh.Frame).</summary>
    private PreviewShapes MakePreviewShapes(IEnumerable<Shape> shapes, Matrix4x4 toView)
    {
        int looks = _shapeLooks.Version;
        bool textured = _gameLookOn;
        var meshes = new Dictionary<ModelStore.MaterialData, ShapeMesh>();
        foreach (var shape in shapes)
        {
            var look = _shapeLooks.Of(shape, textured);
            if (!meshes.TryGetValue(look, out var mesh))
            {
                meshes[look] = mesh = new ShapeMesh();
            }
            mesh.Add(shape, toView);
        }
        // What was not read yet: drawn plain until it is, then made again.
        _shapeLooks.ReadAsked();
        return new PreviewShapes([.. meshes.Where(m => m.Value.Triangles.Length > 0).Select(m => MakeShapeBatch(default, m.Key, m.Value))], looks, textured);
    }

    /// <summary>Deletes a preview's batches.</summary>
    private void DeletePreviewShapes(PreviewShapes? kept)
    {
        foreach (var b in kept?.Batches ?? [])
        {
            DeleteShapeBatch(b);
        }
    }
}
