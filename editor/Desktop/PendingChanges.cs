namespace TerrainEditor.Desktop;

/// <summary>
/// What is waiting to be saved (live: to be applied to the game). A new kind of change is added here, so that everything
/// that asks whether something waits (saving, leaving, closing, discarding) counts it too.
/// </summary>
/// <param name="Zones">Zones whose ground changed.</param>
/// <param name="Deleted">Objects deleted (and persistent events stopped).</param>
/// <param name="Added">Objects added (and persistent events started).</param>
/// <param name="Resets">Zones marked for reset.</param>
/// <param name="Settings">World settings changed (modifiers, bosses, keys, the time).</param>
public readonly record struct PendingChanges(int Zones, int Deleted, int Added, int Resets, int Settings = 0)
{
    /// <summary>Whether something waits.</summary>
    public bool Any => this != default;

    /// <summary>Changes of the zones and objects alone.</summary>
    /// <param name="p">Zones of ground, objects deleted and added, zones marked for reset.</param>
    public static implicit operator PendingChanges((int Zones, int Deleted, int Added, int Resets) p) => new(p.Zones, p.Deleted, p.Added, p.Resets);
}
