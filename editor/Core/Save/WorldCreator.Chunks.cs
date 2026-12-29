namespace TerrainEditor.Save;

public static partial class WorldCreator
{
    /// <summary>
    /// New objects grouped by the base chunk each goes into, in chunk order. Objects in the portals' chunk are never
    /// added.
    /// </summary>
    /// <param name="width">The world's sectors a side (the game's by default).</param>
    public sealed class ChunkBatch(int width = ChunkMath.VanillaWidth)
    {
        /// <summary>The objects of each chunk, by chunk.</summary>
        private readonly SortedDictionary<ushort, List<byte[]>> _byChunk = [];

        /// <summary>How many objects were added (those only put in are counted by their caller).</summary>
        public int Objects { get; set; }

        /// <summary>The chunks with their objects, in chunk order.</summary>
        public IEnumerable<(ushort Chunk, List<byte[]> Objects)> Chunks => _byChunk.Select(p => (p.Key, p.Value));

        /// <summary>Adds an object into its zone's base chunk file (never the portals' chunk).</summary>
        /// <param name="x">The object's x in metres.</param>
        /// <param name="z">The object's z in metres.</param>
        /// <param name="zdo">The object's bytes.</param>
        public void Add(float x, float z, byte[] zdo)
        {
            var (sx, sz) = ChunkMath.SectorOf(x, z);
            ushort chunk = ChunkMath.BaseChunk(sx, sz, width);
            if (chunk == ChunkMath.PortalChunk)
            {
                return;
            }
            Put(chunk, zdo);
            Objects++;
        }

        /// <summary>Adds a zone's terrain object, holding its ground changes (none: an empty one).</summary>
        /// <param name="edit">The zone's ground.</param>
        public void AddTerrain(Editing.ZoneEdit edit)
        {
            Put(ChunkMath.BaseChunk(edit.ZoneX, edit.ZoneZ, width), TerrainObject(edit));
            Objects++;
        }

        /// <summary>Puts an object's bytes into a chunk, without counting it.</summary>
        /// <param name="chunk">The chunk.</param>
        /// <param name="zdo">The object's bytes.</param>
        public void Put(ushort chunk, byte[] zdo) =>
            (_byChunk.TryGetValue(chunk, out var list) ? list : _byChunk[chunk] = []).Add(zdo);
    }
}
