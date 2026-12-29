using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

// The world's settings (the World page): changed for the whole world, with no area open, so their undo is the world's own
// and not a step of an area's history. Each step keeps the change before and after it (SettingsEdit is never changed
// once made), which goes back exactly, saved in between or not: every save is made from the save the world was read from.
public sealed partial class WorldSession
{
    /// <summary>One change of the world's settings, which can be taken back.</summary>
    /// <param name="Label">What it changed, for the user.</param>
    /// <param name="Before">The settings changed before it.</param>
    /// <param name="After">The settings changed after it.</param>
    private sealed record SettingsStep(Said Label, SettingsEdit Before, SettingsEdit After);

    /// <summary>The changes made, oldest first.</summary>
    private readonly List<SettingsStep> _settingsUndo = [];

    /// <summary>The changes taken back, the next to make again last.</summary>
    private readonly List<SettingsStep> _settingsRedo = [];

    /// <summary>The settings changed as of the last save.</summary>
    private SettingsEdit _savedSettings = SettingsEdit.None;

    /// <summary>The world's settings as it was read; null when its zone data could not be.</summary>
    public WorldSettings? SettingsRead => WorldSettings.Of(World, IsLive);

    /// <summary>The world's settings with the changes waiting; null when its zone data could not be read.</summary>
    public WorldSettings? Settings => SettingsRead is { } read ? Edits.Settings.On(read) : null;

    /// <summary>
    /// Why the settings can only be looked at, null when they can be changed: a running game has no way to take them from
    /// the editor, and without the game's own list of settings a key's place in the save is not known.
    /// </summary>
    public Said? SettingsFixed =>
        IsLive ? Said.Of("worldPage.hint.live")
        : World.Zones == null ? Said.Of("worldPage.hint.unread")
        : !WorldOptions.Current.Known ? Said.Of("worldPage.hint.unknownGame")
        : null;

    /// <summary>What the next undo takes back; null for nothing.</summary>
    public Said? SettingsUndoLabel => _settingsUndo.Count > 0 ? _settingsUndo[^1].Label : null;

    /// <summary>What the next redo makes again; null for nothing.</summary>
    public Said? SettingsRedoLabel => _settingsRedo.Count > 0 ? _settingsRedo[^1].Label : null;

    /// <summary>How many settings the next save changes, against the last one.</summary>
    private int SettingsPending => WorldChoices.Count(Edits.Settings, _savedSettings, WorldOptions.Current);

    /// <summary>Changes the world's settings (one step to undo); nothing when they are so already.</summary>
    /// <param name="settings">The change to have, of <see cref="WorldChoices"/>.</param>
    /// <param name="label">What it changes, for the user.</param>
    /// <returns>Whether something changed.</returns>
    /// <exception cref="InvalidOperationException">The settings can only be looked at (<see cref="SettingsFixed"/>).</exception>
    public bool ChangeSettings(SettingsEdit settings, Said label)
    {
        if (SettingsFixed is { } why)
        {
            throw new InvalidOperationException(why.English);
        }
        if (settings.Equals(Edits.Settings))
        {
            return false;
        }
        _settingsUndo.Add(new SettingsStep(label, Edits.Settings, settings));
        _settingsRedo.Clear();
        Edits.Settings = settings;
        return true;
    }

    /// <summary>Takes the last change of the settings back.</summary>
    /// <returns>What it was; null when there is none.</returns>
    public Said? UndoSettings() => Step(_settingsUndo, _settingsRedo, s => s.Before);

    /// <summary>Makes the last change taken back again.</summary>
    /// <returns>What it was; null when there is none.</returns>
    public Said? RedoSettings() => Step(_settingsRedo, _settingsUndo, s => s.After);

    /// <summary>Moves the last step of one list to the other, the settings as it says.</summary>
    private Said? Step(List<SettingsStep> from, List<SettingsStep> to, Func<SettingsStep, SettingsEdit> settings)
    {
        if (from.Count == 0)
        {
            return null;
        }
        var step = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(step);
        Edits.Settings = settings(step);
        return step.Label;
    }

    /// <summary>The settings' steps no longer match the world: it was read again, without them.</summary>
    private void ForgetSettings()
    {
        _settingsUndo.Clear();
        _settingsRedo.Clear();
    }

    /// <summary>
    /// After a save the world was read again from: the steps go on, against the save as it is now (the changes in it are
    /// not waiting any more, and undoing one waits again).
    /// </summary>
    /// <param name="was">The settings of the save the world was read from before; null: they could not be read.</param>
    /// <param name="saved">The changes the save has.</param>
    private void CarrySettings(WorldSettings? was, SettingsEdit saved)
    {
        if (was == null || SettingsRead is not { } now)
        {
            ForgetSettings();
            return;
        }
        foreach (var steps in new[] { _settingsUndo, _settingsRedo })
        {
            for (int i = 0; i < steps.Count; i++)
            {
                steps[i] = steps[i] with { Before = steps[i].Before.Onto(was, now, saved, waiting: false), After = steps[i].After.Onto(was, now, saved, waiting: false) };
            }
        }
    }

    /// <summary>The progress keys the world's rules were worked out with; null when its zone data could not be read.</summary>
    private IReadOnlyList<string>? _rulesKeys;

    /// <summary>
    /// Whether the world's rules may no longer be those of its keys: a world generation mod can grow some vegetation only
    /// once a boss is beaten (Expand World Data).
    /// </summary>
    public bool RulesBehind => !IsLive && World.Rules.Vegetation != null && Settings is { } now && !now.Loaded.SequenceEqual(_rulesKeys ?? []);

    /// <summary>
    /// Works the vegetation rules out again for the world's keys as they are now, so that Regrow nature gives what the game
    /// will; the rest of the rules does not follow the keys. A provider that fails is turned off (said in the log) and
    /// leaves the rules as they were.
    /// </summary>
    public async Task FollowKeys()
    {
        if (!RulesBehind)
        {
            return;
        }
        var (world, keys) = (World, Settings!.Loaded);
        var rules = await Task.Run(() => WorldRulesSource.ForWorld(world, null, keys));
        if (World == world && rules.Vegetation != null)
        {
            _rulesKeys = keys;
            World.Rules = World.Rules with { Vegetation = rules.Vegetation };
            Terrain.UseVegetation(rules.Vegetation);
        }
    }
}
