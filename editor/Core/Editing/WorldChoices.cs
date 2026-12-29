using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Editing;

/// <summary>
/// The World page's choices as changes of a world's keys: what a world has chosen of the game's modifiers, switches,
/// presets and bosses, and the change that chooses otherwise. Each takes the settings as the save has them and the change
/// so far, and gives the change to have; back to what the save has, nothing is changed.
/// </summary>
public static class WorldChoices
{
    /// <summary>
    /// The key that remembers which preset the game's dialog was left on. The game sets that preset's keys over the others
    /// each time it loads the world, so it does not outlive a change of them; nothing else reads it.
    /// </summary>
    public const string PresetKey = "preset";

    /// <summary>The longest key taken: the game's are a few words.</summary>
    private const int LongestKey = 200;

    /// <summary>The last day that can be set.</summary>
    public const int LastDay = 9999;

    /// <summary>The settings a world plays with, by name: its own keys, with those of the preset it remembers over them.</summary>
    /// <param name="settings">The world's settings.</param>
    /// <param name="options">What the game offers.</param>
    public static Dictionary<string, string> Settings(WorldSettings settings, WorldOptions options)
    {
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in settings.Names.Where(options.SettingKeys.Contains))
        {
            keys[name] = settings.Line(name, setting: true)!;
        }
        if (keys.Remove(PresetKey, out string? preset))
        {
            foreach (string key in Remembered(WorldSettings.ValueOf(preset), options))
            {
                keys[WorldSettings.NameOf(key)] = key;
            }
        }
        return keys;
    }

    /// <summary>The keys a remembered preset sets: a preset's, or those of a list of modifiers ("combat_hard:raids_none").</summary>
    private static IEnumerable<string> Remembered(string preset, WorldOptions options)
    {
        if (options.Presets.FirstOrDefault(p => Same(p.Id, preset)) is { } one)
        {
            return one.Keys;
        }
        return preset.Split(':').Select(p => p.Split('_')).Where(p => p.Length == 2)
            .SelectMany(p => options.Modifiers.FirstOrDefault(m => Same(m.Id, p[0]))?.Choices.FirstOrDefault(c => Same(c.Id, p[1]))?.Keys ?? []);
    }

    /// <summary>Whether two keys or names are the same: case does not count in the game.</summary>
    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The setting a modifier is on; null when its keys are those of none (set by hand, or by a mod).</summary>
    /// <param name="modifier">The modifier.</param>
    /// <param name="keys">The world's settings (<see cref="Settings"/>).</param>
    public static WorldOptions.Choice? Chosen(WorldOptions.Modifier modifier, IReadOnlyDictionary<string, string> keys)
    {
        var there = modifier.Names.Where(keys.ContainsKey).Select(n => keys[n]).ToList();
        return modifier.Choices.FirstOrDefault(c => c.Keys.Count == there.Count && c.Keys.All(k => there.Any(t => Same(t, k))));
    }

    /// <summary>The preset whose modifiers and switches are all as the world's; null for none.</summary>
    /// <param name="keys">The world's settings (<see cref="Settings"/>).</param>
    /// <param name="options">What the game offers.</param>
    public static WorldOptions.Choice? Preset(IReadOnlyDictionary<string, string> keys, WorldOptions options)
    {
        var there = Offered(options).Where(keys.ContainsKey).Select(n => keys[n]).ToList();
        return options.Presets.FirstOrDefault(p => p.Keys.Count == there.Count && p.Keys.All(k => there.Any(t => Same(t, k))));
    }

    /// <summary>The names of the keys the game's dialog sets.</summary>
    private static HashSet<string> Offered(WorldOptions options) =>
        [.. options.Modifiers.SelectMany(m => m.Names), .. options.Switches.Select(s => s.Key), .. options.Presets.SelectMany(p => p.Keys).Select(WorldSettings.NameOf)];

    /// <summary>A modifier put on one of its settings.</summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="edit">The change so far.</param>
    /// <param name="options">What the game offers.</param>
    /// <param name="modifier">The modifier.</param>
    /// <param name="choice">The setting.</param>
    public static SettingsEdit Choose(WorldSettings save, SettingsEdit edit, WorldOptions options, WorldOptions.Modifier modifier, WorldOptions.Choice choice) =>
        Set(save, edit, options, modifier.Names, choice.Keys);

    /// <summary>A preset chosen: every modifier and switch of the game's dialog as it has them; the other settings stay.</summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="edit">The change so far.</param>
    /// <param name="options">What the game offers.</param>
    /// <param name="preset">The preset.</param>
    public static SettingsEdit ChoosePreset(WorldSettings save, SettingsEdit edit, WorldOptions options, WorldOptions.Choice preset) =>
        Set(save, edit, options, Offered(options), preset.Keys);

    /// <summary>A switch turned on or off.</summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="edit">The change so far.</param>
    /// <param name="options">What the game offers.</param>
    /// <param name="key">The switch's key.</param>
    /// <param name="on">On.</param>
    public static SettingsEdit Turn(WorldSettings save, SettingsEdit edit, WorldOptions options, string key, bool on) =>
        Set(save, edit, options, [key], on ? [key] : []);

    /// <summary>Changes the settings: some names taken away, then some keys set.</summary>
    private static SettingsEdit Set(WorldSettings save, SettingsEdit edit, WorldOptions options, IEnumerable<string> without, IEnumerable<string> with)
    {
        var was = Settings(save, options);
        var now = Settings(edit.On(save), options);
        foreach (string name in without)
        {
            now.Remove(name);
        }
        foreach (string key in with)
        {
            now[WorldSettings.NameOf(key)] = key.ToLowerInvariant();
        }
        foreach (var k in edit.Keys.Where(k => k.Setting).ToList())
        {
            edit = edit.Without(k.Name);
        }
        // As the save plays already: its file stays as it is, the preset it remembers too.
        if (was.Count == now.Count && now.All(k => was.TryGetValue(k.Key, out string? w) && Same(w, k.Value)))
        {
            return edit;
        }
        foreach (string name in save.Names.Where(options.SettingKeys.Contains).Union(now.Keys))
        {
            edit = edit.With(new KeyEdit(name, now.GetValueOrDefault(name), Setting: true));
        }
        return edit.Against(save);
    }

    /// <summary>Whether a boss is beaten: true or false, null when only some of its phases are.</summary>
    /// <param name="settings">The world's settings.</param>
    /// <param name="boss">The boss.</param>
    public static bool? Beaten(WorldSettings settings, WorldOptions.Boss boss)
    {
        int there = boss.Keys.Count(k => settings.Line(k, setting: false) != null);
        return there == 0 ? false : there == boss.Keys.Count ? true : null;
    }

    /// <summary>A boss marked as beaten, or as not beaten, all its phases.</summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="edit">The change so far.</param>
    /// <param name="boss">The boss.</param>
    /// <param name="beaten">Beaten.</param>
    public static SettingsEdit Beat(WorldSettings save, SettingsEdit edit, WorldOptions.Boss boss, bool beaten) =>
        boss.Keys.Aggregate(edit, (e, k) => e.With(new KeyEdit(k, beaten ? k : null, Setting: false))).Against(save);

    /// <summary>
    /// Whether a key must stay as it is: one the editor does not know in the world file, where mods keep how the world was
    /// made (its size, its rules).
    /// </summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="options">What the game offers.</param>
    /// <param name="name">The key's name.</param>
    public static bool Locked(WorldSettings save, WorldOptions options, string name) =>
        !options.SettingKeys.Contains(name) && !options.ProgressKeys.Contains(name) && save.Starting.Any(k => WorldSettings.NameOf(k) == name);

    /// <summary>The keys the page lists by themselves: those that no modifier, switch or boss of it shows.</summary>
    /// <param name="settings">The world's settings.</param>
    /// <param name="options">What the game offers.</param>
    /// <returns>Each key, and whether it is one of the world's settings; by name.</returns>
    public static List<(string Line, bool Setting)> OtherKeys(WorldSettings settings, WorldOptions options)
    {
        var shown = options.Modifiers.SelectMany(m => m.Names).Concat(options.Switches.Select(s => s.Key)).Concat(options.Bosses.SelectMany(b => b.Keys)).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. Settings(settings, options).Where(k => !shown.Contains(k.Key)).Select(k => (k.Value, true))
                .Concat(settings.Names.Where(n => !options.SettingKeys.Contains(n) && !shown.Contains(n)).Select(n => (settings.Line(n, setting: false)!, false)))
                .OrderBy(k => WorldSettings.NameOf(k.Item1), StringComparer.Ordinal),
        ];
    }

    /// <summary>A key put in the world ("name" or "name value").</summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="edit">The change so far.</param>
    /// <param name="options">What the game offers.</param>
    /// <param name="line">The key, as typed.</param>
    /// <returns>The change, and why there is none (null when there is).</returns>
    public static (SettingsEdit Edit, Said? Refused) Add(WorldSettings save, SettingsEdit edit, WorldOptions options, string line)
    {
        // Lower case, as the game takes every key.
        string key = string.Join(' ', line.Split(default(char[]), StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
        string name = WorldSettings.NameOf(key);
        if (name.Length == 0)
        {
            return (edit, Said.Of("worldPage.error.noKey"));
        }
        if (key.Length > LongestKey || key.Any(char.IsControl))
        {
            return (edit, Said.Of("worldPage.error.badKey", LongestKey));
        }
        if (name == PresetKey)
        {
            return (edit, Said.Of("worldPage.error.presetKey"));
        }
        if (Locked(save, options, name))
        {
            return (edit, Said.Of("worldPage.error.lockedKey", name));
        }
        return (options.SettingKeys.Contains(name) ? Set(save, edit, options, [name], [key]) : edit.With(new KeyEdit(name, key, Setting: false)).Against(save), null);
    }

    /// <summary>A key taken out of the world.</summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="edit">The change so far.</param>
    /// <param name="options">What the game offers.</param>
    /// <param name="name">The key's name.</param>
    /// <returns>The change, and why there is none (null when there is).</returns>
    public static (SettingsEdit Edit, Said? Refused) Remove(WorldSettings save, SettingsEdit edit, WorldOptions options, string name)
    {
        if (Locked(save, options, name))
        {
            return (edit, Said.Of("worldPage.error.lockedKey", name));
        }
        return (options.SettingKeys.Contains(name) ? Set(save, edit, options, [name], []) : edit.With(new KeyEdit(name, null, Setting: false)).Against(save), null);
    }

    /// <summary>
    /// The world's clock put on a later day and minute. Never earlier than the save's: what grows, cooks or comes back
    /// keeps the time it started at, in every object of the world and in mods' own data, and would stand still until the
    /// clock is there again.
    /// </summary>
    /// <param name="save">The settings as the save has them.</param>
    /// <param name="edit">The change so far.</param>
    /// <param name="options">What the game offers.</param>
    /// <param name="day">The day.</param>
    /// <param name="minute">The minute of the day.</param>
    /// <returns>The change, and why there is none (null when there is).</returns>
    public static (SettingsEdit Edit, Said? Refused) SetTime(WorldSettings save, SettingsEdit edit, WorldOptions options, int day, int minute)
    {
        if (options.DayLength <= 0)
        {
            return (edit, Said.Of("worldPage.error.noClock"));
        }
        var (savedDay, savedMinute) = WorldClock.At(save.Time, options.DayLength);
        if ((day, minute) == (savedDay, savedMinute))
        {
            return (edit.At(null), null);
        }
        double time = WorldClock.Time(day, minute, options.DayLength);
        if (time < save.Time)
        {
            return (edit, Said.Of("worldPage.error.earlier", savedDay, Clock(savedMinute)));
        }
        if (day > Math.Max(LastDay, savedDay))
        {
            return (edit, Said.Of("worldPage.error.tooLate", LastDay));
        }
        return (edit.At(time), null);
    }

    /// <summary>A minute of the day as the clock shows it: "6:05".</summary>
    /// <param name="minute">The minute.</param>
    public static string Clock(int minute) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{minute / 60}:{minute % 60:00}");

    /// <summary>
    /// How many things two changes differ in, as the page shows them: a modifier, a switch, a boss, a key or the time is
    /// one, however many keys it takes.
    /// </summary>
    /// <param name="edit">One change.</param>
    /// <param name="other">The other.</param>
    /// <param name="options">What the game offers.</param>
    public static int Count(SettingsEdit edit, SettingsEdit other, WorldOptions options)
    {
        var names = edit.Differing(other).ToList();
        // The preset remembered goes with a change of what it set: counted by itself only when nothing else differs.
        if (names.Count > 1)
        {
            names.Remove(PresetKey);
        }
        return names.Select(n => options.Modifiers.FirstOrDefault(m => m.Names.Contains(n))?.Id ?? options.Bosses.FirstOrDefault(b => b.Keys.Contains(n))?.Id ?? n).Distinct(StringComparer.Ordinal).Count();
    }
}
