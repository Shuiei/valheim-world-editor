namespace TerrainEditor.Editing;

public sealed partial class EditStore
{
    /// <summary>
    /// The zones changed since the last save or apply, each with its ground then (null: it had no terrain data): the
    /// store's own, not copies, so taking them costs nothing whatever their number. Only to be read, and only their
    /// ground: the store puts a new edit in place of a zone's, and never writes into one it holds, so another thread can
    /// go on reading these (the work kept against a crash).
    /// </summary>
    public List<(ZoneEdit Mine, ZoneEdit? Last)> ChangedShared()
    {
        lock (_lock)
        {
            return [.. _zones.Where(z => z.Value.Changed).Select(z => (z.Value, _baseline.GetValueOrDefault(z.Key)))];
        }
    }
}
