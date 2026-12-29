using System.Globalization;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>How many objects of a <see cref="DensityGroup"/> each zone holds (<see cref="ZoneDensity.Count"/>).</summary>
public sealed class DensityCounts
{
    /// <summary>
    /// How far round a zone its neighbours are counted, in zones: a player's game loads the zones this far round the one
    /// the player stands in (5 × 5), unless its simulation distance is set otherwise.
    /// </summary>
    public const int Reach = 2;

    /// <summary>How many zones a side a zone and its neighbours are.</summary>
    public const int Side = Reach * 2 + 1;

    /// <summary>Per zone, how many of each kind.</summary>
    private readonly Dictionary<(int X, int Z), Dictionary<int, int>> _kinds;

    /// <summary>Per zone, how many in all; only zones holding any.</summary>
    private readonly Dictionary<(int X, int Z), int> _zones;

    /// <summary>The counts of these zones.</summary>
    /// <param name="kinds">Per zone holding any, how many of each kind (prefab hash).</param>
    internal DensityCounts(Dictionary<(int X, int Z), Dictionary<int, int>> kinds)
    {
        _kinds = kinds;
        _zones = kinds.ToDictionary(z => z.Key, z => z.Value.Values.Sum());
    }

    /// <summary>The zones that hold any, with how many.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> Zones => _zones;

    /// <summary>How many there are in the whole world.</summary>
    public long Total => _zones.Values.Sum(n => (long)n);

    /// <summary>How many a zone holds.</summary>
    /// <param name="x">The zone's x.</param>
    /// <param name="z">The zone's z.</param>
    public int At(int x, int z) => _zones.GetValueOrDefault((x, z));

    /// <summary>How many a zone and its neighbours hold (<see cref="Side"/> × <see cref="Side"/> zones).</summary>
    /// <param name="x">The middle zone's x.</param>
    /// <param name="z">The middle zone's z.</param>
    public long Around(int x, int z)
    {
        long sum = 0;
        for (int dz = -Reach; dz <= Reach; dz++)
        {
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                sum += At(x + dx, z + dz);
            }
        }
        return sum;
    }

    /// <summary>The zones that hold the most, the heaviest first.</summary>
    /// <param name="most">How many zones at most.</param>
    public List<((int X, int Z) Zone, int Count)> Heaviest(int most) =>
        [.. _zones.OrderByDescending(z => z.Value).ThenBy(z => z.Key.Z).ThenBy(z => z.Key.X).Take(most).Select(z => (z.Key, z.Value))];

    /// <summary>The kinds a zone holds, the most common first; a kind the game's files do not name goes by its number.</summary>
    /// <param name="x">The zone's x.</param>
    /// <param name="z">The zone's z.</param>
    public List<(string Name, int Count)> Kinds(int x, int z) => !_kinds.TryGetValue((x, z), out var kinds) ? [] :
        [.. kinds.Select(k => (Name: PrefabCatalog.DisplayName(k.Key) ?? k.Key.ToString(CultureInfo.InvariantCulture), Count: k.Value))
            .OrderByDescending(k => k.Count).ThenBy(k => k.Name, StringComparer.OrdinalIgnoreCase)];
}
