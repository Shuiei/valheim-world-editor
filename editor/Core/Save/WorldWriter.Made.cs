using TerrainEditor.App;

namespace TerrainEditor.Save;

// The zones the editor generated (ZoneMaker), written with the save.
public static partial class WorldWriter
{
    /// <summary>
    /// Plans the generated zones' objects: into the chunk file that covers their zone, else into a new one of its own (the
    /// game writes one base chunk by itself too, beside merged ones). Returns the finder for the save's other changes: it
    /// gives a new file as well for a zone no file covers, so that what was edited there is saved with the zones.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="plan">The save's plan.</param>
    /// <param name="made">The zones made.</param>
    /// <param name="findChunk">Finds the chunk file that covers a zone.</param>
    internal static Func<int, int, ChunkFile?> PlanMade(WorldSave world, Planned plan, ZoneMaker.Made made, Func<int, int, ChunkFile?> findChunk)
    {
        var fresh = new Dictionary<ushort, ChunkFile>();
        ChunkFile? Find(int zx, int zz)
        {
            if (findChunk(zx, zz) is { } there)
            {
                return there;
            }
            if (!ChunkMath.InWorld(zx, zz, world.GridWidth) || ChunkMath.BaseChunk(zx, zz, world.GridWidth) is var chunk && chunk == ChunkMath.PortalChunk)
            {
                return null;
            }
            if (!fresh.TryGetValue(chunk, out var file))
            {
                fresh[chunk] = file = new ChunkFile { Chunk = chunk, Size = 0, Version = 0, WorldVersion = world.SaveVersion };
                plan.Fresh.Add(file);
            }
            return file;
        }
        foreach (var (chunk, objects) in made.Batch.Chunks)
        {
            var (zx, zz) = ChunkMath.FirstSector(chunk, world.GridWidth);
            var file = Find(zx, zz) ?? throw new InvalidOperationException($"no chunk file can hold zone {zx}, {zz}");
            (plan.Additions.TryGetValue(file, out var list) ? list : plan.Additions[file] = []).AddRange(objects);
        }
        plan.Made = made;
        return Find;
    }

    /// <summary>Whether the save read back has the generated zones as they were made, and the others as they were.</summary>
    /// <param name="after">The save read back.</param>
    /// <param name="before">The world as it was.</param>
    /// <param name="made">The zones made.</param>
    /// <param name="reset">The zones reset by the same save.</param>
    /// <returns>What is wrong, or null when it is right.</returns>
    internal static string? CheckMade(WorldSave after, WorldSave before, ZoneMaker.Made made, IReadOnlySet<(int X, int Z)> reset)
    {
        if (after.Zones is not { } now || before.Zones is not { } was)
        {
            return "the zone list is missing";
        }
        var generated = was.Generated.Where(z => !reset.Contains((z.X, z.Z))).Concat(made.Zones.Select(z => ((short)z.X, (short)z.Z))).ToHashSet();
        if (!now.Generated.SetEquals(generated))
        {
            return $"{now.Generated.Count} zones are marked as generated, expected {generated.Count}";
        }
        var locations = made.Plan.Instances.Select(i => (i.Hash, i.Position, i.Placed && !reset.Contains(ChunkMath.SectorOf(i.Position.X, i.Position.Z)) || made.Placed.Contains((i.Hash, i.Position))));
        if (!now.LocationsGenerated || !now.Locations.SequenceEqual(locations))
        {
            return "the list of locations is not the one meant";
        }
        // Each object made is there: as many of its kind as were made, in the zones it was made in.
        var there = after.ObjectRefs.CountBy(o => (o.Prefab, o.Zone)).ToDictionary();
        foreach (var (kind, count) in made.Batch.Chunks.SelectMany(c => c.Objects).Select(o => ZdoData.Parse(o)).CountBy(o => (o.Prefab, ChunkMath.SectorOf(o.Position.X, o.Position.Z))))
        {
            if (there.GetValueOrDefault(kind) < count)
            {
                var (prefab, (x, z)) = kind;
                return $"zone {x}, {z} has {there.GetValueOrDefault(kind)} {Terrain.PrefabCatalog.NameOf(prefab)}, expected {count}";
            }
        }
        return null;
    }

    /// <summary>The message's part about the generated zones; empty when there are none.</summary>
    private static Said MadeSaid(Planned plan) =>
        plan.Made is { Zones.Count: > 0 } made ? Said.Of("save.writer.generated", made.Zones.Count, made.Objects, made.Placed.Count) : Said.Empty;
}
