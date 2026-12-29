namespace TerrainEditor.App;

/// <summary>
/// Loading what a prefab stops a player with: its solid colliders, as triangles.
/// </summary>
public sealed partial class GameBundles
{
    /// <summary>What a prefab stops a player with.</summary>
    /// <param name="Name">The prefab's name.</param>
    /// <param name="Corners">Its colliders' triangles, three corners each (x, y, z), relative to its root with the root's scale left out; Unity's axes.</param>
    /// <param name="RootScale">Its root's scale, for an object with none of its own.</param>
    /// <param name="GivesWay">A player gets past it in game: opens it, breaks it or mines it.</param>
    public sealed record Solids(string Name, float[] Corners, float[] RootScale, bool GivesWay);

    /// <summary>
    /// A prefab's solid colliders: on, not triggers, on an active object, of the layers a player is stopped by. What
    /// its model leaves out (worn parts; for a dungeon room its saved objects and the random parts not there half the
    /// time) is left out here too, so a player is stopped by what is drawn.
    /// </summary>
    /// <param name="name">The prefab's name.</param>
    /// <param name="room">A dungeon room or a location, as in <see cref="LoadModel"/>.</param>
    /// <returns>Its colliders, or null when the game has no such prefab.</returns>
    public Solids? LoadSolids(string name, bool room)
    {
        lock (_sync)
        {
            if (!EnsureIndex().TryGetValue(name, out var root))
            {
                return null;
            }
            try
            {
                var walk = new ModelWalk(this, root.Bundle) { OnlySolids = true };
                float[] scale = WalkPrefab(walk, root, room);
                return new Solids(name, [.. walk.Corners], scale, walk.GivesWay);
            }
            finally
            {
                _fields.Clear();
            }
        }
    }
}
