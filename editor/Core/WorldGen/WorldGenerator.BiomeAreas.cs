using System.Collections.Concurrent;

namespace ValheimGen;

public sealed partial class WorldGenerator
{
    /// <summary>
    /// How far past the Ashlands' edge (in 300 m), for the sea's colour there; negative short of the edge. The point
    /// is in the generator's coordinates (<see cref="Stretched"/>: the game's map asks with it stretched).
    /// </summary>
    public float GetAshlandsOceanGradient(float x, float z)
    {
        if (_v.World != null)
        {
            // Expand World Data's prefix: the heat of the sea past the boiling rule's edge.
            return Boiling(x, z);
        }
        if (_v.AshlandsSeaFollowsEdge)
        {
            // Expand World Size's and Data's prefix: the sea boils where the biome's edge is.
            double swing = (double)AshlandsWave(x, z) * _v.AshlandsWobble;
            double middle = (double)z + (double)_v.AshlandsYOffset;
            return (float)((Math.Sqrt((double)x * (double)x + middle * middle) - ((double)_v.AshlandsMinDistance + swing)) / 300.0);
        }
        float shifted = z + _v.AshlandsYOffset;
        return (float)(((double)GenMath.Length(x, shifted) - ((double)_v.AshlandsMinDistance + (double)AshlandsWave(x, shifted) * _v.AshlandsWobble)) / 300.0);
    }

    /// <summary>
    /// The same at a map point (y is world z), in the generator's coordinates.
    /// </summary>
    internal float GetAshlandsOceanGradient(Vector2 pos) => GetAshlandsOceanGradient(pos.X, pos.Y);

    /// <summary>
    /// The same at a world position's x and z (a world position: the game stretches this one itself).
    /// </summary>
    internal float GetAshlandsOceanGradient(Vector3 pos) => GetAshlandsOceanGradient(Stretched(pos.X), Stretched(pos.Z));

    /// <summary>
    /// The wave of the Ashlands' and the Deep North's edges: twenty swings round the world, -1 to 1 (the game's
    /// WorldAngle). A point's height asks for it several times: the last one is kept on the thread (by the exact
    /// bits of the point, so the answer is the one worked out again).
    /// </summary>
    public static float WorldAngle(float x, float z) => Wave(x, z, 20f);

    /// <summary>
    /// The edges' wave with this world's number of swings: the game's twenty, or Expand World Data's wiggle frequency
    /// (its prefix on WorldAngle, applied when the frequency is not 20).
    /// </summary>
    private float Wave(float x, float z) => Wave(x, z, _v.WiggleFrequency);

    /// <summary>The Ashlands' edge's wave: the edges' wave, or the Ashlands ring's own number of swings.</summary>
    private float AshlandsWave(float x, float z) => Wave(x, z, _v.AshlandsFrequency);

    /// <summary>The Deep North's edge's wave: the edges' wave, or the Deep North ring's own number of swings.</summary>
    private float DeepNorthWave(float x, float z) => Wave(x, z, _v.DeepNorthFrequency);

    /// <summary>The sine of a number of times the angle of (x, z) from the z axis, as the mod's prefix computes it.</summary>
    private static float Wave(float x, float z, float frequency)
    {
        int bx = BitConverter.SingleToInt32Bits(x), bz = BitConverter.SingleToInt32Bits(z), bf = BitConverter.SingleToInt32Bits(frequency);
        if (_angleKnown && _angleX == bx && _angleZ == bz && _angleF == bf)
        {
            return _angle;
        }
        float angle = (float)Math.Sin((float)((double)(float)Math.Atan2(x, z) * frequency));
        (_angleX, _angleZ, _angleF, _angle, _angleKnown) = (bx, bz, bf, angle, true);
        return angle;
    }

    /// <summary>
    /// WorldAngle's last answer on this thread.
    /// </summary>
    [ThreadStatic]
    private static float _angle;

    /// <summary>
    /// Whether this thread has a last answer yet.
    /// </summary>
    [ThreadStatic]
    private static bool _angleKnown;

    /// <summary>
    /// The bits of the point and the frequency Wave last worked out on this thread.
    /// </summary>
    [ThreadStatic]
    private static int _angleX, _angleZ, _angleF;

    /// <summary>
    /// A zone's area by its corner (zone x, z times 64): on a biome's edge when the corner and the
    /// corners round it are not all in one biome, else in its middle.
    /// </summary>
    internal Heightmap.BiomeArea GetBiomeArea(Vector2s corner)
    {
        if (_cornerAreas.TryGetValue(corner, out var area))
        {
            return area;
        }
        var biome = CornerBiome(corner);
        area = Heightmap.BiomeArea.Median;
        foreach (var (dx, dz) in AroundACorner)
        {
            if (CornerBiome(corner - new Vector2s(dx, dz)) != biome)
            {
                area = Heightmap.BiomeArea.Edge;
                break;
            }
        }
        _cornerAreas.TryAdd(corner, area);
        return area;
    }

    /// <summary>
    /// The eight neighbouring corners' offsets, metres.
    /// </summary>
    private static readonly (int, int)[] AroundACorner = [(-64, -64), (64, -64), (64, 64), (-64, 64), (-64, 0), (64, 0), (0, -64), (0, 64)];

    /// <summary>
    /// The biome at a zone corner, cached.
    /// </summary>
    private Heightmap.Biome CornerBiome(Vector2s corner)
    {
        if (!_cornerBiomes.TryGetValue(corner, out var biome))
        {
            biome = GetBiome(corner.X, corner.Y);
            _cornerBiomes.TryAdd(corner, biome);
        }
        return biome;
    }

    /// <summary>
    /// Zones' biomes as asked (by zone corner; the game keeps them the same way).
    /// </summary>
    private readonly ConcurrentDictionary<Vector2s, Heightmap.Biome> _cornerBiomes = new();

    /// <summary>
    /// Zones' edges as asked (by zone corner), for <see cref="GetBiomeArea(Vector2s)"/>.
    /// </summary>
    private readonly ConcurrentDictionary<Vector2s, Heightmap.BiomeArea> _cornerAreas = new();

    /// <summary>
    /// 0 on the Ashlands' edge, rising to 1 within 400 m: the ground sinks to the sea along it (1 everywhere when
    /// the rules turn the gap off). In the generator's coordinates.
    /// </summary>
    private double AshlandsGap(float x, float z) =>
        _land != null ? 1.0 : EdgeGap(x, z + _v.AshlandsYOffset, AshlandsWave(x, z) * _v.AshlandsWobble, _v.AshlandsMinDistance, _v.AshlandsGapWidth, _v.AshlandsGap);

    /// <summary>
    /// The same for the Deep North's edge (the game's CreateDeepNorthGap).
    /// </summary>
    public double CreateDeepNorthGap(float x, float z) =>
        _land != null ? 1.0 : EdgeGap(x, z + _v.DeepNorthGapShift, DeepNorthWave(x, z) * _v.DeepNorthWobble, _v.DeepNorthGapRadius, _v.DeepNorthGapWidth, _v.DeepNorthGap);

    /// <summary>
    /// 0 on an edge circle, rising (eased) to 1 within <paramref name="width"/> m to either side; 1 everywhere when
    /// the gap is off (the rules').
    /// </summary>
    /// <param name="sx">x from the circle's middle.</param>
    /// <param name="sz">z from the circle's middle.</param>
    /// <param name="swing">How far the edge swings out at the point: its wave times its wobble.</param>
    /// <param name="radius">The circle's radius.</param>
    /// <param name="width">How far from the circle the gap reaches.</param>
    /// <param name="on">Whether the gap is there at all.</param>
    private static double EdgeGap(float sx, float sz, double swing, double radius, double width, bool on)
    {
        if (!on)
        {
            return 1.0;
        }
        double past = (double)GenMath.Length(sx, sz) - (radius + swing);
        return GenMath.SmoothBlend(0.0, 1.0, (float)GenMath.Clamp01(Math.Abs(past) / width));
    }

    /// <summary>
    /// 0 at the Deep North's edge to 1 200 m past it, with the game's literals (Expand World Size and Data move it with
    /// their Deep North ring; the editor's generation does not ask for it).
    /// </summary>
    public static double DeepNorthWaveFade(float x, float z) =>
        GenMath.Clamp01(((double)GenMath.Length(x, z + 4000f) - (12000.0 + (double)WorldAngle(x, z) * 100.0)) / 200.0);
}
