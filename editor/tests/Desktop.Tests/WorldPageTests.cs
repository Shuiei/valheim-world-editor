using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TerrainEditor.App;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The World page in the window: opened from the map and left for it, each control changing what it says, refusals told
/// on the page, its keys, Save and Discard from it, a control with a tip each, and a running game's settings shown
/// without a way to change them.
/// </summary>
[Collection("DataDir")]
public sealed class WorldPageTests
{
    /// <summary>A window with its own copy of the test world on the World page.</summary>
    private static async Task<(WorldWindowRun Run, WorldPage Page)> Opened()
    {
        var r = new WorldWindowRun();
        await r.W.OpenWorld(() => Task.Run(() => WorldSession.Open(r.Dir)), "Opening…");
        Click(r.W.MapPage!.SettingsButton);
        return (r, r.W.WorldPage!);
    }

    /// <summary>Clicks a button.</summary>
    private static void Click(Button b)
    {
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Presses a key with Ctrl on the window; whether it was taken.</summary>
    private static bool Ctrl(MainWindow w, Key key, KeyModifiers more = KeyModifiers.None)
    {
        var e = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = KeyModifiers.Control | more, Source = w };
        w.RaiseEvent(e);
        Dispatcher.UIThread.RunJobs();
        return e.Handled;
    }

    /// <summary>The page's box of the boss with this key.</summary>
    private static CheckBox Boss(WorldPage p, string key) => p.Bosses.Single(b => b.Boss.Keys.Contains(key)).Box;

    [AvaloniaFact]
    public async Task TheMapOpensThePageAndBackLeavesIt()
    {
        var (r, p) = await Opened();
        using var run = r;
        Assert.True(r.W.WorldPageShown);
        Assert.False(r.W.MapShown);
        Assert.Equal(HelpTopics.WorldSettings, r.W.HelpTopic());
        Assert.False(p.SaveButton.IsEnabled);
        Assert.False(p.UndoButton.IsEnabled);

        Click(p.BackButton);

        Assert.True(r.W.MapShown);
        Assert.False(r.W.WorldPageShown);
    }

    [AvaloniaFact]
    public async Task EachControlChangesWhatItSays()
    {
        var (r, p) = await Opened();
        using var run = r;
        var world = r.W.World!;

        Boss(p, "defeated_eikthyr").IsChecked = true;
        p.Switches.Single(s => s.Switch.Key == "nomap").Box.IsChecked = true;
        var (combat, box, _) = p.Modifiers.Single(m => m.Modifier.Id == "combat");
        box.SelectedIndex = combat.Choices.ToList().FindIndex(c => c.Id == "hard");
        p.KeyBox.Text = "Mod_Key 5";
        Click(p.AddKey);

        Assert.Equal("", p.KeyBox.Text);
        Assert.Equal(4, world.Pending.Settings);
        Assert.Contains("4 world setting(s)", p.Pending.Text);
        var now = world.Settings!;
        Assert.Equal(["defeated_eikthyr", "mod_key 5"], now.Loaded);
        Assert.Contains("nomap", now.Starting);
        Assert.Contains("playerdamage 85", now.Starting);
        // The key's own Remove.
        Click(p.Keys.Single(k => k.Name == "mod_key").Remove!);
        Assert.Equal(["defeated_eikthyr"], world.Settings!.Loaded);
        // Reset puts the others back to normal: the page follows.
        Click(p.ResetButton);
        Assert.Empty(world.Settings!.Starting);
        Assert.False(p.Switches.Single(s => s.Switch.Key == "nomap").Box.IsChecked);
        Assert.Equal("default", combat.Choices[box.SelectedIndex].Id);
    }

    // As the game writes them: a preset's keys, those of a modifier alone, and a preset only remembered by name.
    [AvaloniaFact]
    public async Task ThePageOpensOnWhatTheWorldIsSetTo()
    {
        var (r, p) = await Opened();
        using var run = r;
        Assert.Equal(Lang.En("worldPage.preset.normal"), p.PresetLine.Text);
        Assert.False(p.ResetButton.IsEnabled);
        Assert.All(p.Modifiers, m => Assert.Equal("default", Chosen(m)), throwIfEmpty: true);
        Assert.DoesNotContain(p.Presets, x => x.Button.Classes.Contains("on"));
        Assert.DoesNotContain(p.Presets, x => x.Preset.Id == "default");

        p = await With(r, [.. WorldOptions.Current.Presets.Single(x => x.Id == "hardcore").Keys]);
        Assert.Equal("hardcore", Assert.Single(p.Presets, x => x.Button.Classes.Contains("on")).Preset.Id);
        Assert.Equal("This world is on the preset Hardcore.", p.PresetLine.Text);
        Assert.Equal(("veryhard", "hardcore", "default"), (Combat("combat"), Combat("deathpenalty"), Combat("resources")));
        Assert.True(p.ResetButton.IsEnabled);

        p = await With(r, ["playerdamage 85", "enemydamage 150", "enemyspeedsize 110", "enemyleveluprate 120"]);
        Assert.Equal(("hard", "default"), (Combat("combat"), Combat("raids")));
        Assert.DoesNotContain(p.Presets, x => x.Button.Classes.Contains("on"));
        Assert.Equal(Lang.En("worldPage.preset.mixed"), p.PresetLine.Text);

        p = await With(r, ["preset hammer"]);
        Assert.Equal("hammer", Assert.Single(p.Presets, x => x.Button.Classes.Contains("on")).Preset.Id);
        Assert.Equal("none", Combat("raids"));
        Assert.True(p.Switches.Single(s => s.Switch.Key == "nobuildcost").Box.IsChecked);

        string Combat(string id) => Chosen(p.Modifiers.Single(m => m.Modifier.Id == id));
    }

    /// <summary>The setting a modifier's list shows.</summary>
    private static string Chosen((WorldOptions.Modifier Modifier, ComboBox Box, TextBlock Tip) m) => m.Modifier.Choices[m.Box.SelectedIndex].Id;

    /// <summary>The page of the run's world, opened again with these keys in its world file.</summary>
    private static async Task<WorldPage> With(WorldWindowRun r, string[] keys)
    {
        string file = Path.Combine(r.Dir, $"_main.{WorldSave.Load(r.Dir).SaveNumber}.fwl2");
        await File.WriteAllBytesAsync(file, WorldFile.WithKeys(await File.ReadAllBytesAsync(file), keys));
        await r.W.OpenWorld(() => Task.Run(() => WorldSession.Open(r.Dir)), "Opening…");
        Click(r.W.MapPage!.SettingsButton);
        return r.W.WorldPage!;
    }

    [AvaloniaFact]
    public async Task TheTimeGoesOnAndNeverBack()
    {
        var (r, p) = await Opened();
        using var run = r;
        var world = r.W.World!;
        // The test world is at 5:20 on day 1.
        Click(p.NextMorning);
        Assert.Equal((1, 360), WorldClock.At(world.Settings!.Time, WorldOptions.Current.DayLength));
        Click(p.NextMorning);
        Assert.Equal((2, 360), WorldClock.At(world.Settings!.Time, WorldOptions.Current.DayLength));

        p.DayBox.Value = 0;
        Click(p.SetTime);

        Assert.StartsWith("The world is saved at day 1", p.Message.Text);
        // The boxes show the world's again.
        Assert.Equal(2, p.DayBox.Value);
        Assert.Equal((2, 360), WorldClock.At(world.Settings!.Time, WorldOptions.Current.DayLength));
    }

    [AvaloniaFact]
    public async Task AKeyRefusedStaysInItsBoxWithTheReason()
    {
        var (r, p) = await Opened();
        using var run = r;

        p.KeyBox.Text = "preset hard";
        Click(p.AddKey);

        Assert.Equal("preset hard", p.KeyBox.Text);
        Assert.Equal(Lang.En("worldPage.error.presetKey"), p.Message.Text);
        Assert.False(r.W.World!.Pending.Any);
    }

    [AvaloniaFact]
    public async Task ThePagesKeysUndoRedoAndSave()
    {
        var (r, p) = await Opened();
        using var run = r;
        Boss(p, "defeated_eikthyr").IsChecked = true;

        Assert.True(Ctrl(r.W, Key.Z));
        Assert.False(Boss(p, "defeated_eikthyr").IsChecked);
        Assert.StartsWith("Undone: Eikthyr", p.Message.Text);
        Assert.True(Ctrl(r.W, Key.Z, KeyModifiers.Shift));
        Assert.True(Boss(p, "defeated_eikthyr").IsChecked);
        Ctrl(r.W, Key.Z);
        Assert.True(Ctrl(r.W, Key.Y));

        Assert.True(Ctrl(r.W, Key.S));
        await TestWindows.Until(() => r.Told.Count > 0);

        Assert.Equal(["defeated_eikthyr"], WorldSave.Load(r.Dir).Zones!.GlobalKeys);
        Assert.False(p.SaveButton.IsEnabled);
        // The step is still there: undone, it waits again.
        Assert.True(p.UndoButton.IsEnabled);
        Click(p.UndoButton);
        Assert.True(p.SaveButton.IsEnabled);
    }

    [AvaloniaFact]
    public async Task DiscardAsksAndThePageShowsTheSavesSettings()
    {
        var (r, p) = await Opened();
        using var run = r;
        Boss(p, "defeated_eikthyr").IsChecked = true;
        r.Answers.Enqueue(true);

        await r.W.DiscardWorld();

        Assert.Contains("1 world setting(s)", Assert.Single(r.Asked));
        Assert.False(Boss(p, "defeated_eikthyr").IsChecked);
        Assert.False(p.DiscardButton.IsEnabled);
    }

    [AvaloniaFact]
    public async Task EveryControlHasATip()
    {
        var (r, p) = await Opened();
        using var run = r;
        p.KeyBox.Text = "mod_key";
        Click(p.AddKey);
        var missing = new HashSet<string>();
        TipChecks.Check(missing, p.View);
        TipChecks.NoneMissing(missing);
    }

    // The page's words are the catalogue's; the game's own (its bosses, modifiers and their texts) and the keys are data.
    [AvaloniaFact]
    public async Task ThePageShowsOnlyCatalogueTexts()
    {
        using var pseudo = new PseudoLang();
        var (r, p) = await Opened();
        using var run = r;
        p.KeyBox.Text = "mod_key 5";
        Click(p.AddKey);
        p.KeyBox.Text = "";
        var o = WorldOptions.Current;
        var texts = o.Bosses.Select(b => b.Name).Concat(o.Switches.Select(s => s.Name)).Concat(o.Switches.Select(s => s.Tip))
            .Concat(o.Presets.Concat(o.Modifiers.SelectMany(m => m.Choices)).SelectMany(c => new[] { c.Name, c.Tip }))
            .Concat(o.Modifiers.SelectMany(m => new[] { m.Name, m.Tip }));

        Assert.Empty(PseudoLang.Untranslated(p.View, [r.W.World!.World.Name, "mod_key 5", .. o.SettingKeys, .. o.ProgressKeys, .. texts.Select(t => t.English).Where(t => t.Length > 0)]));
    }

    [AvaloniaFact]
    public async Task ARunningGamesSettingsAreShownWithoutAWayToChangeThem()
    {
        using var game = new FakeGame();
        using var r = new WorldWindowRun();
        await r.W.OpenWorld(() => WorldSession.OpenLive(new LiveBridge(game.Url, game.Token), FakeGame.Label()), "Connecting…");
        r.W.ShowWorldPage();
        var p = r.W.WorldPage!;

        Assert.True(p.Fixed.IsVisible);
        Assert.All(p.Bosses, b => Assert.False(b.Box.IsEnabled), throwIfEmpty: true);
        Assert.All(p.Modifiers, m => Assert.False(m.Box.IsEnabled), throwIfEmpty: true);
        Assert.All(p.Presets, x => Assert.False(x.Button.IsEnabled), throwIfEmpty: true);
        Assert.False(p.ResetButton.IsEnabled);
        Assert.False(((Grid)p.AddKey.Parent!).IsVisible);
        Assert.False(Ctrl(r.W, Key.Z));
        Click(p.BackButton);
        r.W.MapPage!.Stop();
    }
}
