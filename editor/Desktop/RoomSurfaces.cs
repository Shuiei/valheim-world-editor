using System.Collections.Concurrent;
using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

/// <summary>
/// Where a ray meets the rooms of the area's dungeons: their models' triangles (the game's look), so the cursor can
/// point at a room's floor or wall, as at the ground outside (building in a dungeon, measuring there). Pieces resting
/// on a room are held by it in game: its walls and floors are not pieces, so they count as ground for the support check
/// (WearNTear.UpdateSupport). And where it meets a location's own parts (a dungeon's entrance).
/// </summary>
public static class RoomSurfaces
{
    /// <summary>A room model's triangles in the room's own frame (Unity's axes), with their box.</summary>
    /// <param name="Corners">The triangles, three corners each.</param>
    /// <param name="Min">The lowest corner of their box.</param>
    /// <param name="Max">The highest corner of their box.</param>
    private sealed record Mesh(Vector3[] Corners, Vector3 Min, Vector3 Max);

    /// <summary>Each model's triangles, by model store and model name, made once (null: no model).</summary>
    private static readonly ConcurrentDictionary<(ModelStore, string), Mesh?> Meshes = new();

    /// <summary>A room's triangles from its model's parts, or null when the room or its model is unknown.</summary>
    private static Mesh? MeshOf(ModelStore models, int room) => Dungeons.RoomOf(room) is { } r ? MeshOf(models, r.Name) : null;

    /// <summary>
    /// The triangles a room is drawn with, in its own frame, three corners each: what a walker is stopped by in a room
    /// whose colliders are not known. None when the room or its model is unknown.
    /// </summary>
    /// <param name="models">The game's models.</param>
    /// <param name="room">The room's hash.</param>
    internal static Vector3[] Drawn(ModelStore models, int room) => MeshOf(models, room)?.Corners ?? [];

    /// <summary>A model's triangles from its parts, or null when the model is unknown.</summary>
    private static Mesh? MeshOf(ModelStore models, string name) => Meshes.GetOrAdd((models, name), key =>
    {
        var (m, wanted) = key;
        if (m.LoadModel(wanted) is not { } model)
        {
            return null;
        }
        var corners = new List<Vector3>();
        foreach (var part in model.Parts)
        {
            if (m.LoadMesh(part.Mesh) is not { } md || part.Sub >= md.Submeshes.Length)
            {
                continue;
            }
            float[] v = md.Vertices;
            // Vertices are 8 floats (position, normal, uv), mirrored in z like the part's matrix; the
            // mirror is taken back off for the room's own (Unity) frame.
            Vector3 At(uint i)
            {
                var p = Vector3.Transform(new Vector3(v[i * 8], v[i * 8 + 1], v[i * 8 + 2]), part.Matrix);
                return new Vector3(p.X, p.Y, -p.Z);
            }
            foreach (uint i in md.Submeshes[part.Sub])
            {
                corners.Add(At(i));
            }
        }
        if (corners.Count < 3)
        {
            return null;
        }
        var min = corners.Aggregate(Vector3.Min);
        var max = corners.Aggregate(Vector3.Max);
        return new Mesh([.. corners], min, max);
    });

    /// <summary>
    /// The distance along the ray (world space, d normalised) to the first room surface it meets below maxY (the cut),
    /// or null.
    /// </summary>
    /// <param name="dungeons">The area's dungeons.</param>
    /// <param name="models">The game's models; null: no hit.</param>
    /// <param name="o">The ray's origin (world space).</param>
    /// <param name="d">The ray's direction, normalised.</param>
    /// <param name="maxY">The cut: surfaces met above this world height do not count.</param>
    public static float? Hit(IReadOnlyList<DungeonRooms.Dungeon> dungeons, ModelStore? models, Vector3 o, Vector3 d, float maxY = float.MaxValue)
    {
        if (models == null)
        {
            return null;
        }
        float best = float.MaxValue;
        foreach (var dg in dungeons)
        {
            foreach (var room in dg.Rooms)
            {
                if (MeshOf(models, room.Hash) is { } mesh)
                {
                    best = Nearer(mesh, room.Position, room.Rotation, Vector3.One, o, d, maxY, best);
                }
            }
        }
        return best < float.MaxValue ? best : null;
    }

    /// <summary>
    /// The distance along the ray (world space, d normalised) to the first surface of a location's own parts, or null.
    /// </summary>
    /// <param name="location">The location.</param>
    /// <param name="models">The game's models; null: no hit.</param>
    /// <param name="o">The ray's origin (world space).</param>
    /// <param name="d">The ray's direction, normalised.</param>
    internal static float? Hit(LocationParts.Shown location, ModelStore? models, Vector3 o, Vector3 d)
    {
        if (models?.NameOf(location.Location) is not { } name || models.LoadModel(name) is not { } model || MeshOf(models, name) is not { } mesh)
        {
            return null;
        }
        float best = Nearer(mesh, location.Position, BlueprintFormats.FromEuler(location.Rotation), model.RootScale, o, d, float.MaxValue, float.MaxValue);
        return best < float.MaxValue ? best : null;
    }

    /// <summary>The distance to a placed model's first surface below maxY when it is nearer than best, else best.</summary>
    private static float Nearer(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Vector3 o, Vector3 d, float maxY, float best)
    {
        var inv = Quaternion.Inverse(rotation);
        // In the model's own frame; the direction keeps its length in the world's metres, so distances stay the world's.
        var lo = Vector3.Transform(o - position, inv) / scale;
        var ld = Vector3.Transform(d, inv) / scale;
        if (Picking.HitBox(lo, ld, mesh.Min - new Vector3(0.01f), mesh.Max + new Vector3(0.01f)) is not float enter || enter > best)
        {
            return best;
        }
        var c = mesh.Corners;
        for (int i = 0; i + 2 < c.Length; i += 3)
        {
            if (Picking.HitTriangle(lo, ld, c[i], c[i + 1], c[i + 2]) is float t && t < best && o.Y + d.Y * t <= maxY)
            {
                best = t;
            }
        }
        return best;
    }
}
