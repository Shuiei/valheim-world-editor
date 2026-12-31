using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// One thing's contribution to the extensions' shapes: the cuts it marks into the ground, and its triangles in view
// space, gathered by the kind of object and the material they are drawn with.
public sealed partial class GlView
{
    /// <summary>Marks one thing's cuts from the mods' extensions into the ground.</summary>
    /// <param name="s">The scene.</param>
    /// <param name="t">The thing.</param>
    /// <param name="view">The thing as an extension sees it.</param>
    /// <param name="around">The world round it, as the extensions see it.</param>
    private void MarkCuts(WorldScene s, WorldScene.Thing t, ObjectView view, ShapeWorld around)
    {
        // Grid coordinates of a point on the ground (x, z in the object's frame, or the world's).
        Vector2 Grid(Vector2 p, bool worldSpace)
        {
            var v = worldSpace ? new Vector3(p.X, 0, p.Y) : t.Position + Vector3.Transform(new Vector3(p.X, 0, p.Y) * view.Scale, view.Orientation);
            return new Vector2(v.X - s.Cx + (s.W - 1) / 2f, v.Z - s.Cz + (s.H - 1) / 2f);
        }
        foreach (var cut in ModExtensions.CutsOf(t.Prefab, view, around))
        {
            GroundCuts.Mark(s.Cut, s.W, s.H, [.. cut.Outline.Select(p => Grid(p, cut.WorldSpace))]);
            _cutMarked = s.Cut;
        }
    }

    /// <summary>
    /// Adds one thing's shapes from the mods' extensions to the triangles gathered, in view space, by kind and material.
    /// </summary>
    /// <param name="s">The scene.</param>
    /// <param name="t">The thing.</param>
    /// <param name="view">The thing as an extension sees it.</param>
    /// <param name="around">The world round it, as the extensions see it.</param>
    /// <param name="groups">The triangles gathered so far, by kind and material.</param>
    /// <returns>Which are its own; null when nothing is drawn for it.</returns>
    private ThingShapes? ShapesFor(WorldScene s, WorldScene.Thing t, ObjectView view, ShapeWorld around,
        Dictionary<(ObjectKind Kind, ModelStore.MaterialData Material), ShapeGroup> groups)
    {
        // Turned and placed as the object, or where it is for a world-space shape.
        var own = ShapeMesh.Frame(view.Scale, view.Orientation, ToView(s, t.Position));
        var worlds = ShapeMesh.Frame(1, Quaternion.Identity, ToView(s, Vector3.Zero));
        // The kind its model is drawn with (see NewGroup).
        var kind = ObjectKinds.Of(NameOf(t.Prefab), t.Piece || t.Joined, t.Tamed);
        var maker = new ThingShapesMaker();
        foreach (var shape in ModExtensions.ShapesOf(t.Prefab, view, around))
        {
            var material = _shapeLooks.Of(shape, _gameLookOn);
            if (!groups.TryGetValue((kind, material), out var group))
            {
                groups[(kind, material)] = group = new ShapeGroup(kind, material, new ShapeMesh());
            }
            maker.Add(group, shape, shape.WorldSpace ? worlds : own);
        }
        return maker.Made;
    }
}
