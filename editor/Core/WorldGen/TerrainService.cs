using System.Collections.Concurrent;
using TerrainEditor.Save;

namespace ValheimGen;

/// <summary>
/// Base (unmodified) terrain for a world, computed offline with the ported world generator.
/// </summary>
public sealed partial class TerrainService
{
    /// <summary>
    /// Sea level, metres: the game's 30, or where the world's rules put the water (<see cref="WorldRules.WaterLevel"/>).
    /// </summary>
    public float WaterLevel => Generator.Rules.WaterLevel;

    /// <summary>
    /// The edge of the world, metres from the middle: the overview's reach, ocean beyond it (the game's 10500, or the
    /// world's rules' total radius).
    /// </summary>
    public float MapRadius => Generator.Rules.TotalRadius;

    /// <summary>
    /// This world's generator (the map reads biomes and rivers from it).
    /// </summary>
    internal WorldGenerator Generator { get; }

    /// <summary>The world's seed (what some dungeon generators add to their rooms' rolls).</summary>
    public int Seed { get; }

    /// <summary>What a world generation mod changed about this world (the game's own values by default).</summary>
    public WorldRules Rules => Generator.Rules;

    /// <summary>Other vegetation rules for the world (its global keys changed, which a mod's rules may follow).</summary>
    /// <param name="vegetation">The rules.</param>
    public void UseVegetation(IReadOnlyList<VegetationRule> vegetation) => Generator.UseVegetation(vegetation);

    /// <summary>
    /// The runtime modifiers laid over generated terrain, with BaseZone's heights and BaseMask's paint by zone built
    /// with them (on first use). Swapped whole by UseModifiers, so a zone a build with the old modifiers finishes goes
    /// into the old cache, never the new one.
    /// </summary>
    /// <param name="Modifiers">The modifiers; null for none.</param>
    private sealed record Modified(TerrainEditor.Terrain.TerrainModifiers? Modifiers)
    {
        /// <summary>BaseZone's heights by zone, built with <see cref="Modifiers"/>.</summary>
        public ConcurrentDictionary<(int, int), float[]> Zones { get; } = new();

        /// <summary>BaseMask's paint masks by zone, painted by <see cref="Modifiers"/>.</summary>
        public ConcurrentDictionary<(int, int), float[]> Masks { get; } = new();

        /// <summary>HoldZone's offsets by zone: null where no player-made modifier changed the zone.</summary>
        public ConcurrentDictionary<(int, int), float[]?> Holds { get; } = new();

        /// <summary>BareZone's heights by zone (zones a ground disc touches), built with the other modifiers.</summary>
        public ConcurrentDictionary<(int, int), float[]> Bare { get; } = new();
    }

    /// <summary>The modifiers in use and the zones built with them.</summary>
    private volatile Modified _ground;

    /// <summary>
    /// The overview PNG, rendered on first use.
    /// </summary>
    private readonly Lazy<byte[]> _overviewPng;

    /// <summary>
    /// New modifiers (ground discs added or taken away): the zones' ground is worked out again.
    /// </summary>
    public void UseModifiers(TerrainEditor.Terrain.TerrainModifiers modifiers)
    {
        _ground = new Modified(modifiers);
    }

    /// <summary>
    /// The terrain of a saved world: its generator is made from the save's seed, world gen version and rules
    /// (<see cref="WorldSave.Rules"/>: what a world generation mod changed, the game's own values by default).
    /// </summary>
    /// <param name="save">The world.</param>
    /// <param name="modifiers">Runtime modifiers to lay over BaseZone's ground; null for none.</param>
    /// <param name="overviewSize">Texels per side of <see cref="OverviewPng"/>.</param>
    public TerrainService(WorldSave save, TerrainEditor.Terrain.TerrainModifiers? modifiers = null, int overviewSize = 1024)
    {
        _ground = new Modified(modifiers);
        Seed = save.Seed;
        World world = new() { Seed = save.Seed, SeedName = save.SeedName, WorldGenVersion = save.WorldGenVersion, Rules = save.Rules };
        Generator = WorldGenerator.Create(world);
        _overviewPng = new Lazy<byte[]>(() => RenderOverview(overviewSize), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    /// A shaded PNG of the whole world, north up, transparent outside the world's edge; rendered on first use.
    /// </summary>
    public byte[] OverviewPng => _overviewPng.Value;

    /// <summary>
    /// The ground the game's saved edits apply to: generated terrain plus the runtime flattening of
    /// locations (TerrainModifier), exactly as Heightmap.ApplyModifiers does before TerrainComp.
    /// 65x65 vertex heights, row = z, cached; callers must not change the array.
    /// </summary>
    public float[] BaseZone(int zx, int zz) => BaseOf(_ground, zx, zz);

    /// <summary><see cref="BaseZone"/> from one generation of the modifiers' caches.</summary>
    private float[] BaseOf(Modified ground, int zx, int zz)
    {
        return ground.Zones.GetOrAdd((zx, zz), k =>
        {
            float[] h = Build(k.Item1, k.Item2, null);
            float[]? before = ground.Modifiers?.Apply(k.Item1, k.Item2, h);
            ground.Holds.TryAdd(k, Hold(h, before));
            return h;
        });
    }

    /// <summary>
    /// Per vertex of zone (zx, zz), how far the game's ±8 m window for the saved edits sits from <see cref="BaseZone"/>:
    /// the game holds an edited height to the ground before the player-made modifiers (the hoe and pickaxe marks old
    /// saves keep as objects: raise, digg, path...) ± 8 m, while BaseZone includes them. Null where no player-made
    /// modifier changed the zone (the window is BaseZone ± 8 m). Callers must not change the array.
    /// </summary>
    /// <param name="zx">Zone x.</param>
    /// <param name="zz">Zone z.</param>
    public float[]? HoldZone(int zx, int zz)
    {
        // One generation for both steps: modifiers swapped meanwhile must not leave the zone's hold in the other cache.
        Modified ground = _ground;
        BaseOf(ground, zx, zz);
        return ground.Holds.TryGetValue((zx, zz), out float[]? hold) ? hold : null;
    }

    /// <summary>The ground before the player-made modifiers less the ground after them; null when they are the same.</summary>
    private static float[]? Hold(float[] after, float[]? before)
    {
        if (before == null)
        {
            return null;
        }
        float[] hold = new float[after.Length];
        bool any = false;
        for (int i = 0; i < hold.Length; i++)
        {
            hold[i] = before[i] - after[i];
            any |= MathF.Abs(hold[i]) > 0f;
        }
        return any ? hold : null;
    }

    /// <summary>
    /// The ground as the world generated it where the editor's ground discs (saved No limit ground) changed it: the
    /// generated terrain and the other modifiers, without the discs. Null when no disc touches the zone (it is
    /// <see cref="BaseZone"/>). Cached; callers must not change the array.
    /// </summary>
    /// <param name="zx">Zone x.</param>
    /// <param name="zz">Zone z.</param>
    public float[]? BareZone(int zx, int zz)
    {
        Modified ground = _ground;
        if (ground.Modifiers is not { } modifiers || !modifiers.HasDiscs(zx, zz))
        {
            return null;
        }
        return ground.Bare.GetOrAdd((zx, zz), k =>
        {
            float[] h = Build(k.Item1, k.Item2, null);
            modifiers.Apply(k.Item1, k.Item2, h, discs: false);
            return h;
        });
    }

    /// <summary>
    /// A zone's <see cref="BaseZone"/> and <see cref="BaseMask"/> made ready, in one generator pass when neither is
    /// cached yet: the mask comes out of the same pass as the heights, so an area's load (zones in parallel) needs
    /// no second pass for it.
    /// </summary>
    /// <param name="zx">Zone x.</param>
    /// <param name="zz">Zone z.</param>
    public void Warm(int zx, int zz)
    {
        var key = (zx, zz);
        Modified ground = _ground;
        if (ground.Masks.ContainsKey(key))
        {
            BaseZone(zx, zz);
            return;
        }
        if (ground.Zones.ContainsKey(key))
        {
            BaseMask(zx, zz);
            return;
        }
        float[] mask = new float[65 * 65 * 4];
        float[] heights = Build(zx, zz, mask);
        float[]? before = ground.Modifiers?.Apply(zx, zz, heights, mask);
        ground.Masks.TryAdd(key, mask);
        // The hold first: HoldZone reads it once BaseZone finds the heights.
        ground.Holds.TryAdd(key, Hold(heights, before));
        ground.Zones.TryAdd(key, heights);
    }

    /// <summary>How many generator passes over a zone were made (see <see cref="ZoneBuilds"/>).</summary>
    private int _builds;

    /// <summary>How many generator passes over a zone this terrain made: a test seam.</summary>
    internal int ZoneBuilds => Volatile.Read(ref _builds);

    /// <summary>One generator pass over a zone: its heights, and its base mask when one is given (see BaseTerrain).</summary>
    private float[] Build(int zx, int zz, float[]? mask)
    {
        Interlocked.Increment(ref _builds);
        return BaseTerrain.BuildZone(Generator, zx, zz, mask);
    }
}
