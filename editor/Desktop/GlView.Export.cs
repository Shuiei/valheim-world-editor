using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// What the view shows of a building, to be written as a 3D model (BuildingExport).
public sealed partial class GlView
{
    /// <summary>Triangles a mod's extension draws for an object.</summary>
    /// <param name="Mesh">The mesh they are in, in view space.</param>
    /// <param name="Material">What they are drawn with.</param>
    /// <param name="First">The first of their corners among the mesh's triangles'.</param>
    /// <param name="Count">How many: three a triangle.</param>
    internal sealed record ShownShape(ShapeMesh Mesh, ModelStore.MaterialData Material, int First, int Count);

    /// <summary>An object the view shows.</summary>
    /// <param name="Name">Its name.</param>
    /// <param name="Model">The name of its model; null when it has none.</param>
    /// <param name="Thing">The object.</param>
    /// <param name="Shapes">What a mod's extension draws for it.</param>
    /// <param name="Whole">Whether the extension draws it, so that it needs no model.</param>
    internal sealed record ShownObject(string Name, string? Model, WorldScene.Thing Thing, IReadOnlyList<ShownShape> Shapes, bool Whole);

    /// <summary>What the view shows of the area's objects.</summary>
    /// <param name="Scene">The area.</param>
    /// <param name="Models">Where their models are read from.</param>
    /// <param name="Objects">The objects shown.</param>
    /// <param name="Kinds">The kinds shown (the items on stands are their stands' kind).</param>
    /// <param name="Hidden">How many objects are not shown: hidden by hand, or of a kind the View panel has off.</param>
    /// <param name="Picture">A mod's own picture, by its id.</param>
    internal sealed record ShownObjects(WorldScene Scene, ModelStore Models, IReadOnlyList<ShownObject> Objects, IReadOnlyList<bool> Kinds, int Hidden, Func<string, ModelStore.ImageData?> Picture);

    /// <summary>
    /// The area's objects as the view shows them now, without those hidden. On the UI thread; what is given may then be read
    /// on another. Null when there is no area, or no Valheim to read the models from.
    /// </summary>
    internal ShownObjects? ShownNow()
    {
        if (Scene is not { } s || Models is not { } models)
        {
            return null;
        }
        var drawn = _thingShapes;
        var shown = new List<ShownObject>();
        int hidden = 0;
        lock (s.Things)
        {
            for (int i = 0; i < s.Things.Count; i++)
            {
                var t = s.Things[i];
                if (t.Gone)
                {
                    continue;
                }
                string? name = NameOf(t.Prefab);
                if (_hidden.Contains(i) || !_shown[(int)ObjectKinds.Of(name, t.Piece || t.Joined, t.Tamed)])
                {
                    hidden++;
                    continue;
                }
                var shapes = drawn.GetValueOrDefault(i);
                shown.Add(new ShownObject(Terrain.PrefabCatalog.DisplayName(t.Prefab) ?? name ?? t.Prefab.ToString(System.Globalization.CultureInfo.InvariantCulture), name, t,
                    shapes == null ? [] : [.. shapes.Parts.Select(p => new ShownShape(p.Group.Mesh, p.Group.Material, p.First, p.Count))], shapes?.Own != null));
            }
        }
        return new ShownObjects(s, models, shown, [.. _shown], hidden, _shapeLooks.PictureOf);
    }

    /// <summary>Where an object's model goes, in view space (see <see cref="Placement"/>).</summary>
    /// <param name="s">The area.</param>
    /// <param name="t">The object.</param>
    /// <param name="rootScale">The model's own size, for an object that has none.</param>
    internal static Matrix4x4 PlaceOf(WorldScene s, WorldScene.Thing t, Vector3 rootScale) => Placement(s, t, rootScale);
}
