using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// One thing's contribution to the extensions' shapes: the cuts it marks into the ground, and its triangles in view
// space, gathered by the kind of object and the material they are drawn with.
public sealed partial class GlView
{
    /// <summary>
    /// Adds one thing's cuts (marked into the ground) and shapes (its triangles, in view space, by kind and
    /// material) from the mods' extensions.
    /// </summary>
    /// <param name="s">The scene.</param>
    /// <param name="t">The thing.</param>
    /// <param name="view">The thing as an extension sees it.</param>
    /// <param name="around">The world round it, as the extensions see it.</param>
    /// <param name="meshes">The triangles gathered so far, by kind and material.</param>
    private void AddThingShapes(WorldScene s, WorldScene.Thing t, ObjectView view, ShapeWorld around,
        Dictionary<(ObjectKind Kind, ModelStore.MaterialData Material), ShapeMesh> meshes)
    {
        string name = view.Prefab;
        var q = view.Orientation;
        float scale = view.Scale;
        // Turned and placed as the object, or where it is for a world-space shape.
        var own = ShapeMesh.Frame(scale, q, ToView(s, t.Position));
        var worlds = ShapeMesh.Frame(1, Quaternion.Identity, ToView(s, Vector3.Zero));
        // Grid coordinates of a point on the ground (x, z in the object's frame, or the world's).
        Vector2 Grid(Vector2 p, bool worldSpace)
        {
            var v = worldSpace ? new Vector3(p.X, 0, p.Y) : t.Position + Vector3.Transform(new Vector3(p.X, 0, p.Y) * scale, q);
            return new Vector2(v.X - s.Cx + (s.W - 1) / 2f, v.Z - s.Cz + (s.H - 1) / 2f);
        }
        foreach (var cut in ModExtensions.CutsOf(t.Prefab, view, around))
        {
            GroundCuts.Mark(s.Cut, s.W, s.H, [.. cut.Outline.Select(p => Grid(p, cut.WorldSpace))]);
            _cutMarked = s.Cut;
        }
        foreach (var shape in ModExtensions.ShapesOf(t.Prefab, view, around))
        {
            var key = (ObjectKinds.Of(name, t.Piece), _shapeLooks.Of(shape, _gameLookOn));
            if (!meshes.TryGetValue(key, out var mesh))
            {
                meshes[key] = mesh = new ShapeMesh();
            }
            mesh.Add(shape, shape.WorldSpace ? worlds : own);
        }
    }
}
