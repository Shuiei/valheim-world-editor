using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

public sealed partial record ZoneFilter
{
    /// <summary>
    /// The zones of the world not generated yet that the filter's biomes and distances from the middle keep, by z then x:
    /// those to generate. Its other choices are about what stands in a zone, and nothing does yet.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="biomeOf">The biome of zone (x, z); called in parallel.</param>
    public List<(int X, int Z)> Missing(WorldSave world, Func<int, int, int> biomeOf)
    {
        float edge = MathF.Min(MaxRadius ?? float.MaxValue, world.Rules.TotalRadius);
        int far = (int)MathF.Ceiling(MathF.Max(edge, 0f) / 64f);
        var generated = world.Zones?.Generated.Select(g => ((int)g.X, (int)g.Z)).ToHashSet() ?? [];
        return
        [
            .. Enumerable.Range(-far, 2 * far + 1).AsParallel().AsOrdered().SelectMany(z => Enumerable.Range(-far, 2 * far + 1).Select(x => (X: x, Z: z)))
                .Where(t => MathF.Sqrt(t.X * t.X + t.Z * t.Z) * 64f is var r && r <= edge && r >= (MinRadius ?? 0f) && !generated.Contains(t)
                    && (Biomes.Count == 0 || Biomes.Contains(biomeOf(t.X, t.Z)))),
        ];
    }
}
