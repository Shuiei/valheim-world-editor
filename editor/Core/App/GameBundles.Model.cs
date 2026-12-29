using AssetsTools.NET.Extra;

namespace TerrainEditor.App;

/// <summary>
/// Loading a prefab's model: its parts, placed from the walk over its objects.
/// </summary>
public sealed partial class GameBundles
{
    /// <summary>
    /// A prefab's model: what the game draws of it. Left out: the worn and broken looks of pieces
    /// (WearNTear), lower levels of detail, inactive objects, disabled renderers; for dungeon rooms and
    /// locations also their networked objects (saved objects of their own) and random parts not there half
    /// the time. Skinned meshes (animated stations) are drawn in their bind pose at the renderer.
    /// </summary>
    /// <param name="name">The prefab name.</param>
    /// <param name="room">A dungeon room or a location: leave out its networked objects and its random parts not
    /// there half the time.</param>
    /// <returns>The model, or null when the game has no such prefab.</returns>
    public Model? LoadModel(string name, bool room)
    {
        lock (_sync)
        {
            var index = EnsureIndex();
            // Unity writes a bundle's paths in lower case when the mod's own build makes it: its prefab "M_Wall" is
            // "m_wall" there.
            if (!index.TryGetValue(name, out var root) && !(_lowerNames && index.TryGetValue(name.ToLowerInvariant(), out root)))
            {
                return null;
            }
            try
            {
                return ReadModel(name, root, room);
            }
            finally
            {
                _fields.Clear();
            }
        }
    }

    /// <summary>
    /// Reads the model of a prefab's root: its parts, its lights and its root's scale.
    /// </summary>
    private Model ReadModel(string name, Where root, bool room)
    {
        var walk = new ModelWalk(this, root.Bundle);
        float[] rootScale = WalkPrefab(walk, root, room);
        walk.WalkLights(root.PathId, Matrix.Identity(), true);
        return new Model(name, walk.Parts, rootScale) { Lights = walk.Lights };
    }

    /// <summary>
    /// Walks a prefab: marks worn, broken and lower-detail parts (and for rooms their networked objects and random
    /// parts) to be skipped, then goes over the active objects, each placed.
    /// </summary>
    /// <returns>The root's own scale.</returns>
    private float[] WalkPrefab(ModelWalk walk, Where root, bool room)
    {
        walk.Scan(root.PathId);
        if (room)
        {
            walk.RoomSkips(root.PathId, true);
        }
        walk.Walk(root.PathId, Matrix.Identity(), true);
        float[] rootScale = [1, 1, 1];
        if (Read(root.Bundle, root.PathId) is { } rgo && Components(root.Bundle, rgo).FirstOrDefault(c => c.Type == (int)AssetClassID.Transform).F is { } rt)
        {
            var s = rt["m_LocalScale"];
            rootScale = [s["x"].AsFloat, s["y"].AsFloat, s["z"].AsFloat];
        }
        return rootScale;
    }
}
