using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.App;

/// <summary>
/// What every zone of a world holds, by kind: read once, then counted for any <see cref="DensityGroup"/> without reading
/// the world again (the map's object density).
/// </summary>
public sealed class ZoneDensity
{
    /// <summary>How many objects are read between two looks at whether to stop.</summary>
    private const int Batch = 8192;

    /// <summary>Per zone, how many of each kind, those with a builder apart.</summary>
    private readonly Dictionary<(int X, int Z), Dictionary<(int Prefab, bool Built), int>> _zones = [];

    /// <summary>Filled by <see cref="Read"/>.</summary>
    private ZoneDensity()
    {
    }

    /// <summary>
    /// Reads the objects of every zone inside the world, with the session's edits: deleted objects left out, added ones
    /// counted. Runs under the world's lock.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">The session's edits.</param>
    /// <param name="progress">Told how much is read, 0 to 1.</param>
    /// <param name="stop">Stops the reading.</param>
    /// <exception cref="OperationCanceledException">It was stopped.</exception>
    public static ZoneDensity Read(WorldSave world, EditStore edits, Action<double>? progress = null, CancellationToken stop = default)
    {
        lock (world.Sync)
        {
            var read = new ZoneDensity();
            float edge = world.Rules.TotalRadius;
            double total = Math.Max(1, world.ObjectRefs.Count);
            int seen = 0;
            stop.ThrowIfCancellationRequested();
            foreach (var o in ZoneCensus.Objects(world, edits))
            {
                if (++seen % Batch == 0)
                {
                    stop.ThrowIfCancellationRequested();
                    progress?.Invoke(Math.Min(1, seen / total));
                }
                if (!ZoneStats.Inside(o.Zone.X, o.Zone.Z, edge))
                {
                    continue;
                }
                var kinds = read._zones.TryGetValue(o.Zone, out var k) ? k : read._zones[o.Zone] = [];
                kinds[(o.Prefab, o.Built)] = kinds.GetValueOrDefault((o.Prefab, o.Built)) + 1;
            }
            return read;
        }
    }

    /// <summary>Counts a group's objects in every zone.</summary>
    /// <param name="group">What to count.</param>
    /// <param name="bookkeeping">The game's bookkeeping objects too (<see cref="DensityGroups.IsBookkeeping"/>).</param>
    public DensityCounts Count(DensityGroup group, bool bookkeeping = false)
    {
        // Each kind is looked up once, not once a zone.
        var counted = new Dictionary<(int Prefab, bool Built), bool>();
        bool Counted((int Prefab, bool Built) kind)
        {
            if (!counted.TryGetValue(kind, out bool yes))
            {
                yes = counted[kind] = (bookkeeping || !DensityGroups.IsBookkeeping(kind.Prefab)) && DensityGroups.Holds(group, kind.Prefab, kind.Built);
            }
            return yes;
        }
        var zones = new Dictionary<(int X, int Z), Dictionary<int, int>>();
        foreach (var (zone, kinds) in _zones)
        {
            var held = new Dictionary<int, int>();
            foreach (var (kind, n) in kinds.Where(k => Counted(k.Key)))
            {
                held[kind.Prefab] = held.GetValueOrDefault(kind.Prefab) + n;
            }
            if (held.Count > 0)
            {
                zones[zone] = held;
            }
        }
        return new DensityCounts(zones);
    }
}
