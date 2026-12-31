using Silk.NET.OpenGL;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// The shapes the mods' extensions draw for the area's things, and where they cut the ground. The steps are in
// GlView.Shapes.*.cs.
public sealed partial class GlView
{
    /// <summary>The batches of the mods' extensions' shapes (among <see cref="_batches"/>), made by RebuildShapes.</summary>
    private readonly List<Batch> _shapeBatches = [];
    /// <summary>The things changed: the extensions' shapes are made again at the next frame.</summary>
    private bool _shapesDirty = true;
    /// <summary>The extensions (ModExtensions.Generation) the shapes were made with.</summary>
    private int _shapesGeneration = -1;
    /// <summary>The looks (ShapeLooks.Version) the shapes were made with.</summary>
    private int _shapesLooks = -1;

    /// <summary>
    /// The scene's cut grid once the extensions' cuts were marked into it (null: none were, it holds zeros): the next
    /// rebuild clears it, and only then.
    /// </summary>
    private float[]? _cutMarked;

    /// <summary>
    /// The shapes the mods' running extensions draw for the area's things, made again (<see cref="GatherShapes"/>) and
    /// sent to the graphics card: one batch per kind of object and material, each a single instance the object passes draw
    /// like any model (see-through ones with the glass); and the ground's cuts sent to the terrain.
    /// </summary>
    private void RebuildShapes(WorldScene s)
    {
        ClearShapeBatches();
        bool wasCut = ReferenceEquals(_cutMarked, s.Cut);
        foreach (var group in GatherShapes(s))
        {
            var b = MakeShapeBatch(group.Kind, group.Material, group.Mesh);
            group.Batch = b;
            _batches.Add(b);
            _shapeBatches.Add(b);
        }
        _shapeLooks.ReadAsked();
        SendCuts(s, wasCut);
        // The outline of a selected thing is drawn from these batches.
        _selectionDirty |= Selected.Count > 0;
    }

    /// <summary>
    /// Gathers the shapes the mods' running extensions draw for the area's things (ModExtensions.ShapesOf), in view space,
    /// by kind of object and material (the game's, a texture, a picture or a plain colour), and which are whose
    /// (<see cref="_thingShapes"/>): the things drawn by shapes now or before are then placed again, with their boxes. And
    /// where the extensions cut the ground (ModExtensions.CutsOf): the grid points inside their outlines marked
    /// (WorldScene.Cut). The things' data is read from the world and this session's objects.
    /// </summary>
    /// <returns>The triangles to draw, those of no material left out.</returns>
    private List<ShapeGroup> GatherShapes(WorldScene s)
    {
        _shapesDirty = false;
        _shapesGeneration = ModExtensions.Generation;
        _shapesLooks = _shapeLooks.Version;
        if (s.Cut.Length != s.W * s.H)
        {
            s.Cut = new float[s.W * s.H];
        }
        // Cleared only when cuts were marked into it (no extension cuts the ground: nothing to go over).
        if (ReferenceEquals(_cutMarked, s.Cut))
        {
            Array.Clear(s.Cut);
            _cutMarked = null;
        }
        var groups = new Dictionary<(ObjectKind Kind, ModelStore.MaterialData Material), ShapeGroup>();
        var before = _thingShapes;
        _thingShapes = s.World is { } world && s.Session is { } session && (ModExtensions.AnyShapes || ModExtensions.AnyCuts)
            ? EveryThings(s, world, session, groups) : [];
        MarkShaped(s, before.Keys.Concat(_thingShapes.Keys));
        return [.. groups.Values.Where(g => g.Mesh.Triangles.Length != 0)];
    }

    /// <summary>What the extensions draw for each of the area's things (none for a hidden one: GlView.Hide), and their cuts.</summary>
    /// <param name="s">The area shown.</param>
    /// <param name="world">Its world.</param>
    /// <param name="session">Its session.</param>
    /// <param name="groups">The triangles gathered, by kind and material.</param>
    private Dictionary<int, ThingShapes> EveryThings(WorldScene s, Save.WorldSave world, EditSession session,
        Dictionary<(ObjectKind Kind, ModelStore.MaterialData Material), ShapeGroup> groups)
    {
        List<(int I, WorldScene.Thing T)> all;
        lock (s.Things)
        {
            all = [.. s.Things.Select((t, i) => (i, t)).Where(x => !x.t.Gone)];
        }
        var made = new Dictionary<int, ThingShapes>();
        ShapeWorld? around = null;
        foreach (var (i, t) in all.Where(x => ModExtensions.HasShapes(x.T.Prefab) || ModExtensions.HasCuts(x.T.Prefab)))
        {
            around ??= new ShapeWorld(world, session, all.ConvertAll(x => x.T), s);
            if (ShapeWorld.ViewOf(world, session, t) is not { } view)
            {
                continue;
            }
            MarkCuts(s, t, view, around);
            if (!_hidden.Contains(i) && ShapesFor(s, t, view, around, groups) is { } shapes)
            {
                made[i] = shapes;
            }
        }
        return made;
    }

    /// <summary>Has the groups of these things built again: their boxes, and whether a stand-in box is drawn, follow their shapes.</summary>
    /// <param name="s">The area shown.</param>
    /// <param name="things">The things, by index.</param>
    private void MarkShaped(WorldScene s, IEnumerable<int> things)
    {
        lock (_groups)
        {
            lock (s.Things)
            {
                foreach (var key in things.Where(i => i < s.Things.Count).Select(i => KeyOf(s.Things[i])).Distinct())
                {
                    if (_groups.TryGetValue(key, out var g))
                    {
                        MarkDirty(g);
                    }
                }
            }
        }
    }

    /// <summary>Deletes the batches of the extensions' shapes, made by the last rebuild.</summary>
    private void ClearShapeBatches()
    {
        foreach (var b in _shapeBatches)
        {
            _batches.Remove(b);
            DeleteShapeBatch(b);
        }
        _shapeBatches.Clear();
    }

    /// <summary>Sends the ground's cuts to the terrain, when there are any or there were.</summary>
    /// <param name="s">The scene.</param>
    /// <param name="wasCut">Whether the ground was cut before this rebuild.</param>
    private unsafe void SendCuts(WorldScene s, bool wasCut)
    {
        if (_terrainCutVbo == 0 || !wasCut && !ReferenceEquals(_cutMarked, s.Cut))
        {
            return;
        }
        _gl.BindVertexArray(0);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _terrainCutVbo);
        fixed (float* p = s.Cut)
        {
            _gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, (nuint)(s.Cut.Length * 4), p);
        }
    }
}
