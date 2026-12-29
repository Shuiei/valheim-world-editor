namespace TerrainEditor.Save;

/// <summary>
/// A world's settings as its save holds them. The game has two lists of global keys: the world file's (.fwl2), where its
/// settings are (the world modifiers), and the zone data's (.db2), where its progress is (bosses beaten and such). As it
/// loads a world it takes the settings from the world file alone, and adds every other key of the world file to the
/// progress again: a boss's key there comes back at every load.
/// </summary>
/// <param name="Starting">The world file's keys, in their order.</param>
/// <param name="Loaded">The zone data's keys, in their order.</param>
/// <param name="Time">The world's time, in seconds.</param>
public sealed record WorldSettings(IReadOnlyList<string> Starting, IReadOnlyList<string> Loaded, double Time)
{
    /// <summary>
    /// The settings of a world just read; null when its zone data could not be read. A running game's list has its
    /// settings and its progress together, as they are now.
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="live">Whether it is a running game's.</param>
    public static WorldSettings? Of(WorldSave world, bool live) =>
        world.Zones is { } z ? new([.. live ? [] : world.StartingGlobalKeys], [.. z.GlobalKeys], z.NetTime) : null;

    /// <summary>A key's name: what comes before its value, in lower case as the game takes it.</summary>
    /// <param name="line">The key as saved: "name" or "name value".</param>
    public static string NameOf(string line)
    {
        string key = line.Trim();
        int space = key.IndexOf(' ');
        return (space < 0 ? key : key[..space]).ToLowerInvariant();
    }

    /// <summary>A key's value, empty for none.</summary>
    /// <param name="line">The key as saved.</param>
    public static string ValueOf(string line)
    {
        string key = line.Trim();
        int space = key.IndexOf(' ');
        return space < 0 ? "" : key[(space + 1)..].Trim();
    }

    /// <summary>The key of a name as the game has it once the world is loaded; null when the world has none.</summary>
    /// <param name="name">The name, lower case.</param>
    /// <param name="setting">Whether the game takes it for a setting (else for progress).</param>
    public string? Line(string name, bool setting)
    {
        // The game keeps one value per name, the last it adds: the progress file's settings after the world file's, but
        // the world file's other keys after the progress file's.
        var (first, last) = setting ? (Starting, Loaded) : (Loaded, Starting);
        return last.LastOrDefault(k => NameOf(k) == name) ?? first.LastOrDefault(k => NameOf(k) == name);
    }

    /// <summary>The names of the keys the world has, each once, the world file's first.</summary>
    public IEnumerable<string> Names => Starting.Concat(Loaded).Select(NameOf).Where(n => n.Length > 0).Distinct(StringComparer.Ordinal);

    /// <summary>A list with one name's key changed: in its place (at the end when it was not there), any other of the name gone.</summary>
    /// <param name="keys">The list.</param>
    /// <param name="name">The name, lower case.</param>
    /// <param name="line">The key to have; null for none.</param>
    internal static List<string> With(IReadOnlyList<string> keys, string name, string? line)
    {
        var list = new List<string>(keys.Count + 1);
        foreach (string k in keys)
        {
            if (NameOf(k) != name)
            {
                list.Add(k);
            }
            else if (line != null)
            {
                list.Add(line);
                line = null;
            }
        }
        if (line != null)
        {
            list.Add(line);
        }
        return list;
    }
}
