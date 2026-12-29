using System.Collections.Immutable;
using TerrainEditor.Save;

namespace TerrainEditor.Editing;

/// <summary>One of the world's global keys set or taken away.</summary>
/// <param name="Name">The key's name, lower case.</param>
/// <param name="Line">The key to have ("name" or "name value"); null: none of that name.</param>
/// <param name="Setting">
/// Whether the game takes it for a world's setting: it then belongs in the world file, else in the zone data
/// (<see cref="WorldSettings"/>).
/// </param>
public sealed record KeyEdit(string Name, string? Line, bool Setting);

/// <summary>
/// What is changed of a world's settings (its global keys and its time), against the save it was read from. Never changed
/// once made: each change gives a new one, so undo keeps the ones before. Every key not named here stays as the save has
/// it, in its place.
/// </summary>
public sealed class SettingsEdit : IEquatable<SettingsEdit>
{
    /// <summary>Nothing changed.</summary>
    public static SettingsEdit None { get; } = new(ImmutableSortedDictionary.Create<string, KeyEdit>(StringComparer.Ordinal), null);

    /// <summary>The keys changed, by name.</summary>
    private readonly ImmutableSortedDictionary<string, KeyEdit> _keys;

    /// <summary>The keys changed, in the order of their names.</summary>
    public IEnumerable<KeyEdit> Keys => _keys.Values;

    /// <summary>The time to have, in seconds; null: the save's.</summary>
    public double? Time { get; }

    /// <summary>Whether nothing is changed.</summary>
    public bool IsEmpty => _keys.Count == 0 && Time == null;

    private SettingsEdit(ImmutableSortedDictionary<string, KeyEdit> keys, double? time)
    {
        _keys = keys;
        Time = time;
    }

    /// <summary>The change of a key's name; null when it is not changed.</summary>
    /// <param name="name">The name, lower case.</param>
    public KeyEdit? Key(string name) => _keys.GetValueOrDefault(name);

    /// <summary>With one more key changed (in place of an earlier change of that name).</summary>
    /// <param name="edit">The key's change.</param>
    public SettingsEdit With(KeyEdit edit) => new(_keys.SetItem(edit.Name, edit), Time);

    /// <summary>With a key's name as the save has it.</summary>
    /// <param name="name">The name, lower case.</param>
    public SettingsEdit Without(string name) => new(_keys.Remove(name), Time);

    /// <summary>With another time; null for the save's.</summary>
    /// <param name="time">The time, in seconds.</param>
    public SettingsEdit At(double? time) => new(_keys, time);

    /// <summary>The settings with this change made: every other key as it was, in its order.</summary>
    /// <param name="settings">The settings as the save has them.</param>
    public WorldSettings On(WorldSettings settings)
    {
        var (starting, loaded) = (settings.Starting, settings.Loaded);
        foreach (var k in _keys.Values)
        {
            if (k.Setting)
            {
                starting = WorldSettings.With(starting, k.Name, k.Line);
                loaded = WorldSettings.With(loaded, k.Name, null);
                continue;
            }
            loaded = WorldSettings.With(loaded, k.Name, k.Line);
            // The world file's key is added again at every load: changed there too, not put there.
            if (k.Line == null || starting.Any(s => WorldSettings.NameOf(s) == k.Name))
            {
                starting = WorldSettings.With(starting, k.Name, k.Line);
            }
        }
        return new WorldSettings(starting, loaded, Time ?? settings.Time);
    }

    /// <summary>Without the parts that would leave a save as it is.</summary>
    /// <param name="settings">The settings as the save has them.</param>
    public SettingsEdit Against(WorldSettings settings)
    {
        var keys = _keys;
        foreach (var k in _keys.Values.Where(k => string.Equals(settings.Line(k.Name, k.Setting), k.Line, StringComparison.OrdinalIgnoreCase)))
        {
            keys = keys.Remove(k.Name);
        }
#pragma warning disable S1244 // The very time the save has.
        return new SettingsEdit(keys, Time == settings.Time ? null : Time);
#pragma warning restore S1244
    }

    /// <summary>
    /// The change that gives another save of the world what this one gave the save it was made for, in the names that
    /// this one or the last save's changes: all of them, or those that still wait to be saved.
    /// </summary>
    /// <param name="from">The settings of the save this change was made for.</param>
    /// <param name="to">The settings of the other save.</param>
    /// <param name="saved">The change as last saved.</param>
    /// <param name="waiting">Only where this one differs from the last save's: the rest stays as the other save has it.</param>
    public SettingsEdit Onto(WorldSettings from, WorldSettings to, SettingsEdit saved, bool waiting)
    {
        var had = On(from);
        var names = (waiting ? Differing(saved) : _keys.Keys.Union(saved._keys.Keys)).ToList();
        var result = None;
        foreach (var k in names.Select(n => Key(n) ?? saved.Key(n)).OfType<KeyEdit>())
        {
            result = result.With(k with { Line = had.Line(k.Name, k.Setting) });
        }
        bool time = waiting ? names.Contains("") : Time != null || saved.Time != null;
        return result.At(time ? had.Time : null).Against(to);
    }

    /// <summary>The names whose change differs from another's, the time's as "" (no key has that name).</summary>
    /// <param name="other">The other change.</param>
    public IEnumerable<string> Differing(SettingsEdit other)
    {
        foreach (string name in _keys.Keys.Union(other._keys.Keys).Where(n => Key(n) != other.Key(n)))
        {
            yield return name;
        }
        if (!Nullable.Equals(Time, other.Time))
        {
            yield return "";
        }
    }

    /// <summary>Whether another change is the same one.</summary>
    public bool Equals(SettingsEdit? other) => other != null && !Differing(other).Any();

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as SettingsEdit);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var k in _keys.Values)
        {
            hash.Add(k);
        }
        hash.Add(Time);
        return hash.ToHashCode();
    }
}
