namespace TerrainEditor.App;

public static partial class GameCatalogues
{
    /// <summary>
    /// The placement scan of the build pieces; this part reads the colliders of any other prefab the same way.
    /// </summary>
    internal sealed partial class PlaceScan
    {
        /// <summary>The layers whose colliders are taken: the build ray's, unless told otherwise.</summary>
        private readonly HashSet<long> _layers = RayLayers;

        /// <summary>The placement scan, as the editor's start reads the pieces.</summary>
        public PlaceScan()
        {
        }

        /// <summary>A scan of the colliders on other layers than the build ray's (<see cref="Solids"/>).</summary>
        /// <param name="layers">The layers.</param>
        public PlaceScan(HashSet<long> layers) => _layers = layers;

        /// <summary>
        /// A prefab's colliders, written as a piece's are, in its own frame with its root unscaled (the game gives what it
        /// grows its own scale).
        /// </summary>
        /// <param name="b">The bundle the prefab is in.</param>
        /// <param name="go">The prefab's root GameObject.</param>
        public List<object?> Solids(Bundle b, long go)
        {
            _meshes.Clear();
            var meshes = new List<long>();
            Walk(b, go, default, Quat.Root, (1.0, 1.0, 1.0), true, null, meshes);
            b.ReadInOrder(meshes, (pid, m) =>
            {
                if (MeshData(b, m) is { } mesh)
                {
                    _meshes[pid] = mesh;
                }
            });
            var solids = new List<object?>();
            Walk(b, go, default, Quat.Root, (1.0, 1.0, 1.0), true, solids, null);
            return solids;
        }
    }
}
