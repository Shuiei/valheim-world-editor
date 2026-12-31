using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// What the mods' extensions drew for each thing: which triangles are its own, so a click, a box selection and the
// outline go by them.
public sealed partial class GlView
{
    /// <summary>The triangles of one kind of object drawn with one material.</summary>
    /// <param name="Kind">The View kind of the things they are of.</param>
    /// <param name="Material">What they are drawn with.</param>
    /// <param name="Mesh">The triangles, in view space; not changed once gathered.</param>
    private sealed record ShapeGroup(ObjectKind Kind, ModelStore.MaterialData Material, ShapeMesh Mesh)
    {
        /// <summary>The batch drawing them, once they are on the graphics card (drawing thread).</summary>
        public Batch? Batch { get; set; }
    }

    /// <summary>A thing's triangles in a group's mesh, one after another.</summary>
    /// <param name="Group">The group.</param>
    /// <param name="First">The first of their corners among the mesh's triangles' (ShapeMesh.Triangles).</param>
    /// <param name="Count">How many: three a triangle.</param>
    /// <param name="WorldSpace">They are given in the world's frame (a rope to another object): they stay where they are
    /// while the thing is moved.</param>
    private readonly record struct ShapePart(ShapeGroup Group, int First, int Count, bool WorldSpace);

    /// <summary>What was drawn for a thing.</summary>
    /// <param name="Parts">Its triangles.</param>
    /// <param name="Own">The box, in its own frame (z mirrored, its size not applied), of those given in it; null when
    /// there are none: it is then drawn by its model or a stand-in box.</param>
    /// <param name="All">The box round all of them, in view space.</param>
    private sealed record ThingShapes(IReadOnlyList<ShapePart> Parts, (Vector3 Min, Vector3 Max)? Own, (Vector3 Min, Vector3 Max) All);

    /// <summary>What was drawn for the area's things, by thing index: replaced whole, so any thread may read it.</summary>
    private volatile IReadOnlyDictionary<int, ThingShapes> _thingShapes = new Dictionary<int, ThingShapes>();

    /// <summary>Gathers one thing's triangles, material by material, and the boxes round them.</summary>
    private sealed class ThingShapesMaker
    {
        /// <summary>The triangles so far.</summary>
        private readonly List<ShapePart> _parts = [];

        /// <summary>The boxes so far (see <see cref="ThingShapes"/>).</summary>
        private (Vector3 Min, Vector3 Max)? _own, _all;

        /// <summary>Adds a shape of the thing's to the triangles drawn with its material.</summary>
        /// <param name="group">Those triangles.</param>
        /// <param name="shape">The shape.</param>
        /// <param name="toView">The frame it is given in (ShapeMesh.Frame).</param>
        public void Add(ShapeGroup group, ValheimWorldEditor.Sdk.Shape shape, Matrix4x4 toView)
        {
            int corner = group.Mesh.Corners.Length, first = group.Mesh.Triangles.Length;
            group.Mesh.Add(shape, toView);
            int count = group.Mesh.Triangles.Length - first;
            if (count == 0)
            {
                return;
            }
            _parts.Add(new ShapePart(group, first, count, shape.WorldSpace));
            foreach (var c in group.Mesh.Corners[corner..])
            {
                _all = With(_all, c.Position);
            }
            if (!shape.WorldSpace)
            {
                foreach (int k in shape.Triangles)
                {
                    _own = With(_own, shape.Vertices[k] with { Z = -shape.Vertices[k].Z });
                }
            }
        }

        /// <summary>What was gathered; null when nothing is drawn.</summary>
        public ThingShapes? Made => _all is { } all ? new ThingShapes(_parts, _own, all) : null;

        /// <summary>A box with a point more in it.</summary>
        private static (Vector3 Min, Vector3 Max) With((Vector3 Min, Vector3 Max)? box, Vector3 p) =>
            box is var (min, max) ? (Vector3.Min(min, p), Vector3.Max(max, p)) : (p, p);
    }

    /// <summary>The box round two boxes.</summary>
    private static (Vector3 Min, Vector3 Max) Around((Vector3 Min, Vector3 Max) a, (Vector3 Min, Vector3 Max) b) =>
        (Vector3.Min(a.Min, b.Min), Vector3.Max(a.Max, b.Max));

    /// <summary>
    /// How far along the ray the triangles drawn for a thing are met: the solid ones, and those of leaves and grass (see
    /// MeshHit), null each where the ray misses them.
    /// </summary>
    /// <param name="shapes">What was drawn for it.</param>
    /// <param name="o">The ray's origin (view space).</param>
    /// <param name="d">The ray's direction, normalised.</param>
    /// <param name="cutY">The view's cut (null: none): nothing is met above it.</param>
    private static (float? Solid, float? Foliage) ShapeHits(ThingShapes shapes, Vector3 o, Vector3 d, float? cutY)
    {
        float? solid = null, foliage = null;
        foreach (var part in shapes.Parts)
        {
            if (Picking.HitTriangles(o, d, part.Group.Mesh, part.First, part.Count, cutY ?? float.MaxValue) is not float hit)
            {
                continue;
            }
            if (part.Group.Material.Foliage)
            {
                foliage = MathF.Min(foliage ?? hit, hit);
            }
            else
            {
                solid = MathF.Min(solid ?? hit, hit);
            }
        }
        return (solid, foliage);
    }

    /// <summary>
    /// The parts of the selection's outline for what the extensions drew of these things: their triangles where they
    /// are, or where a move in progress puts them (those given in the world's frame stay). Things drawn one after another
    /// are one part, so a selection of hundreds is a few draws.
    /// </summary>
    /// <param name="s">The area shown.</param>
    /// <param name="things">The selected things, as shown now.</param>
    /// <param name="active">The active object.</param>
    private List<OutlinePart> ShapeOutline(WorldScene s, IEnumerable<(int I, WorldScene.Thing T)> things, int? active)
    {
        var previews = _previews;
        var drawn = _thingShapes;
        var all = new List<(ShapePart Part, Matrix4x4 Move, bool Active)>();
        foreach (var (i, t) in things)
        {
            if (!drawn.TryGetValue(i, out var shapes))
            {
                continue;
            }
            var move = Matrix4x4.Identity;
            if (previews.ContainsKey(i) && Matrix4x4.Invert(Placement(s, s.Things[i], Vector3.One), out var back))
            {
                move = back * Placement(s, t, Vector3.One);
            }
            all.AddRange(shapes.Parts.Select(p => (p, p.WorldSpace ? Matrix4x4.Identity : move, i == active)));
        }
        var parts = new List<OutlinePart>();
        foreach (var same in all.Where(x => x.Part.Group.Batch != null).GroupBy(x => (x.Part.Group, x.Active)))
        {
            var (group, isActive) = same.Key;
            foreach (var (part, move, _) in same.OrderBy(x => x.Part.First))
            {
                if (parts.Count > 0 && parts[^1] is var last && last.Batch == group.Batch && last.Active == isActive
                    && last.First + last.Count == part.First && last.Placements[0] == move)
                {
                    parts[^1] = last with { Count = last.Count + part.Count };
                    continue;
                }
                parts.Add(new OutlinePart(group.Batch!, [move], isActive, part.First, part.Count));
            }
        }
        return parts;
    }

    /// <summary>
    /// Tests (headless, so nothing is drawn): the extensions' shapes gathered and every thing whose model was read placed
    /// with its box, as the first frame would.
    /// </summary>
    /// <returns>How many things of each prefab its model or the stand-in box is drawn for.</returns>
    internal Dictionary<int, int> PlaceThings()
    {
        var s = Scene!;
        GatherShapes(s);
        lock (_groups)
        {
            return _groups.Values.GroupBy(g => g.Key.Prefab).ToDictionary(same => same.Key, same => same.Sum(g => Placed(s, g).Instances.Count));
        }
    }
}
