using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Save;

public static partial class WorldCreator
{
    /// <summary>What the vegetation step made: the objects written, the zones generated, the locations placed and the flat zone.</summary>
    /// <param name="Objects">Objects written into the chunk files.</param>
    /// <param name="Zones">Zones marked generated.</param>
    /// <param name="Placed">Locations placed from the seed.</param>
    /// <param name="FlatZone">The bare zone, when one was asked for.</param>
    /// <param name="Left">The zones left to the game, and why.</param>
    private sealed record Growth(int Objects, int Zones, int Placed, (int X, int Z, float Span)? FlatZone, IReadOnlyList<ZoneMaker.Left> Left);

    /// <summary>
    /// The game's vegetation on the seed's own ground, zone by zone, in base chunk files, and the seed's locations in
    /// those zones as the game would spawn them (ZoneMaker). A zone whose location the editor cannot make is left whole to
    /// the game: nothing grows in it, and it is not marked generated.
    /// </summary>
    /// <param name="folder">The world's folder (its files are read back for the ground).</param>
    /// <param name="main">The world's main file name without its extension.</param>
    /// <param name="db">The world's database, which gets the locations and generated zones.</param>
    /// <param name="written">The files written so far (the chunk files are added here).</param>
    /// <param name="radius">The generated radius in zones.</param>
    /// <param name="flat">Whether one zone is left bare.</param>
    /// <param name="start">Whether the zones lie round the start temple's rather than round the middle.</param>
    /// <param name="rules">What a world generation mod changes about the world.</param>
    /// <returns>What was made.</returns>
    private static Growth GrowVegetation(string folder, string main, ZoneDb db, List<string> written, int radius, bool flat, bool start, ValheimGen.WorldRules rules)
    {
        var empty = WorldSave.Load(folder);
        empty.Rules = rules;
        var terrain = new ValheimGen.TerrainService(empty);
        var laidOut = ValheimGen.SeedLocations.AvailableFor(terrain.Generator) ? ValheimGen.SeedLocations.Place(terrain.Generator, ValheimGen.SeedLocations.Which.All, parallel: true) : [];
        var (cx, cz) = start ? laidOut.Where(p => p.Rule.Prefab == ValheimGen.SeedLocations.Placer.StartPrefab).Select(p => ChunkMath.SectorOf(p.X, p.Z)).FirstOrDefault() : default;
        var square = Enumerable.Range(cz - radius, 2 * radius + 1).SelectMany(z => Enumerable.Range(cx - radius, 2 * radius + 1).Select(x => (x, z)));
        var plan = ZoneMaker.Sort(terrain, square, [.. laidOut.Select(p => (StableHash.Of(p.Rule.Prefab), new Vector3(p.X, p.Y, p.Z), false))]);
        (int X, int Z)? bare = null;
        (int X, int Z, float Span)? flatZone = null;
        if (flat)
        {
            flatZone = FlattestZone(terrain, radius, laidOut.Select(p => ChunkMath.SectorOf(p.X, p.Z)).ToHashSet()) ?? throw new InvalidOperationException("No zone of dry, even Meadows near the middle: try another seed or a larger radius.");
            bare = (flatZone.Value.X, flatZone.Value.Z);
        }
        var made = ZoneMaker.Make(empty, terrain, new EditStore(empty), plan, bare);
        // The seed's own layout is the game's to the last bit, so the game takes it as its own: what stands in the zones
        // left to it is then where the map says. A mod that changes the world lays out its own: only what is built is listed.
        bool whole = laidOut.Count > 0 && rules.IsVanilla;
        db.LocationsGenerated = whole;
        db.Locations.AddRange(plan.Instances.Select(i => (i.Hash, i.Position, Placed: made.Placed.Contains((i.Hash, i.Position)))).Where(i => whole || i.Placed));
        db.Generated.UnionWith(made.Zones.Select(z => ((short)z.X, (short)z.Z)));
        WriteChunks(folder, main, db, made.Batch, written);
        return new Growth(made.Objects, made.Zones.Count, made.Placed.Count, flatZone, made.LeftToGame);
    }

    /// <summary>Places the vegetation of the spots that may grow, each as the prefab's blank object with its data.</summary>
    /// <param name="spots">The spots that may grow.</param>
    /// <param name="batch">The chunk batch receiving the objects.</param>
    internal static void PlaceSpots(IEnumerable<Regrow.Spot> spots, ChunkBatch batch)
    {
        foreach (var s in spots)
        {
            int prefab = StableHash.Of(s.Name);
            if (Terrain.PrefabCatalog.Get(prefab) is { } info)
            {
                batch.Add(s.X, s.Z, WithFields(ZdoBuilder.Blank(prefab, info.Flags, new Vector3(s.X, s.Y, s.Z), new Vector3(s.Rx, s.Ry, s.Rz), s.Scale3), s.Data));
            }
        }
    }

    /// <summary>
    /// The game's own object of a generated zone: a zone control in each, at its middle (its creatures spawn from it; none
    /// when the world's rules turn the spawners off).
    /// </summary>
    /// <param name="batch">The chunk batch receiving the zone controls.</param>
    /// <param name="zones">The zones generated.</param>
    /// <param name="spawners">Whether each zone gets its zone control (Expand World Data's "Zone spawners").</param>
    internal static void PlaceZoneControls(ChunkBatch batch, IEnumerable<(int X, int Z)> zones, bool spawners = true)
    {
        ushort flags = Terrain.PrefabCatalog.Get(ZoneCtrl)?.Flags ?? 0x0100;
        foreach (var (x, z) in zones.Where(_ => spawners))
        {
            // At a sector's middle, on the ground of height 0: written in the short form, as the game does.
            var control = ZdoData.Parse(ZdoBuilder.Blank(ZoneCtrl, flags, new Vector3(x * 64f, 0f, z * 64f), Vector3.Zero, 0f));
            control.SmallPosition = true;
            batch.Add(x * 64f, z * 64f, control.Serialize());
        }
    }

    /// <summary>Writes each chunk file with its objects, then the chunk index and the database.</summary>
    /// <param name="folder">The world's folder.</param>
    /// <param name="main">The world's main file name without its extension.</param>
    /// <param name="db">The world's database.</param>
    /// <param name="batch">The objects by chunk.</param>
    /// <param name="written">The files written so far (each chunk file is added here).</param>
    private static void WriteChunks(string folder, string main, ZoneDb db, ChunkBatch batch, List<string> written)
    {
        var index = new List<(ushort Chunk, int Count)>();
        foreach (var (chunk, list) in batch.Chunks)
        {
            string file = Path.Combine(folder, ChunkFile.NameFor(chunk, 0, 1));
            written.Add(file);
            WriteChunk(file, list);
            index.Add((chunk, list.Count));
        }
        WorldWriter.WriteIndex(main + ".chunks", SaveFileVersion, [.. index.Select(c => (c.Chunk, (byte)0, 1u, c.Count))]);
        db.Save(main + ".db2");
    }
}
