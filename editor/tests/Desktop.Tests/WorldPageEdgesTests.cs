using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using TerrainEditor.App;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using static TerrainEditor.Desktop.Tests.StartPageRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The World page at its edges: its keys with nothing to undo or save and with nobody listening, a modifier set to a
/// value the game's menu does not have, what each kind of key is said to be, and boxes left empty.
/// </summary>
[Collection("DataDir")]
public sealed class WorldPageEdgesTests : IDisposable
{
    private readonly string _dir = Fixtures.CopyFixture();

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_dir)!, recursive: true);

    /// <summary>The test world opened, with these keys in its world file.</summary>
    private WorldSession Open(params string[] keys)
    {
        if (keys.Length > 0)
        {
            string file = Path.Combine(_dir, $"_main.{WorldSave.Load(_dir).SaveNumber}.fwl2");
            File.WriteAllBytes(file, WorldFile.WithKeys(File.ReadAllBytes(file), keys));
        }
        return WorldSession.Open(_dir);
    }

    [AvaloniaFact]
    public void ItsKeysAreTakenOnlyForWhatTheyDo()
    {
        using var world = Open();
        var p = new WorldPage(world);
        // Nothing done yet: undo and redo are the page's keys all the same, and say nothing.
        Assert.True(p.Press(Key.Z, KeyModifiers.Control));
        Assert.True(p.Press(Key.Y, KeyModifiers.Meta));
        Assert.Equal("", p.Message.Text);
        // Nothing to save, a letter without a use, or no Ctrl: left to others.
        Assert.False(p.Press(Key.S, KeyModifiers.Control));
        Assert.False(p.Press(Key.A, KeyModifiers.Control));
        Assert.False(p.Press(Key.Z, KeyModifiers.None));

        var noMap = p.Switches.Single(s => s.Switch.Key == "nomap").Box;
        noMap.IsChecked = true;
        // Nobody listens: nothing is saved.
        Assert.True(p.Press(Key.S, KeyModifiers.Control));
        Click(p.SaveButton);
        Click(p.DiscardButton);
        Click(p.BackButton);
        Assert.True(world.Pending.Any);
        var asked = new List<string>();
        p.SaveRequested += () => asked.Add("save");
        p.DiscardRequested += () => asked.Add("discard");
        p.BackRequested += () => asked.Add("back");
        Assert.True(p.Press(Key.S, KeyModifiers.Meta));
        Click(p.SaveButton);
        Click(p.DiscardButton);
        Click(p.BackButton);
        Assert.Equal(["save", "save", "discard", "back"], asked);
    }

    [AvaloniaFact]
    public void AChangeTakenBackByHandIsAStepOfItsOwn()
    {
        using var world = Open();
        var p = new WorldPage(world);
        var eikthyr = p.Bosses.Single(b => b.Boss.Keys.Contains("defeated_eikthyr")).Box;
        eikthyr.IsChecked = true;
        eikthyr.IsChecked = false;
        var noMap = p.Switches.Single(s => s.Switch.Key == "nomap").Box;
        noMap.IsChecked = true;
        noMap.IsChecked = false;
        Assert.False(world.Pending.Any);

        Click(p.UndoButton);
        Assert.Equal("Undone: No Map off", p.Message.Text);
        Assert.True(noMap.IsChecked);
        Click(p.UndoButton);
        Click(p.UndoButton);
        Assert.Equal("Undone: Eikthyr not defeated", p.Message.Text);
        Assert.True(eikthyr.IsChecked);
        Click(p.RedoButton);
        Assert.Equal("Done again: Eikthyr not defeated", p.Message.Text);
        Assert.False(eikthyr.IsChecked);
    }

    [AvaloniaFact]
    public void AValueTheGamesMenuDoesNotHaveIsShownAsItIs()
    {
        using var world = Open("playerdamage 77");
        var p = new WorldPage(world);
        var (combat, box, tip) = p.Modifiers.Single(m => m.Modifier.Id == "combat");
        Assert.Equal(-1, box.SelectedIndex);
        Assert.Equal("playerdamage 77", tip.Text);
        Assert.True(tip.IsVisible);
        Assert.Equal(Lang.T("worldPage.preset.mixed"), p.PresetLine.Text);
        // A preset sets it to one of the menu's.
        Click(p.Presets.Single(x => x.Preset.Id == "hard").Button);
        Assert.Equal("hard", combat.Choices[box.SelectedIndex].Id);
        Assert.Contains("playerdamage 85", world.Settings!.Starting);
        Assert.DoesNotContain("playerdamage 77", world.Settings!.Starting);
    }

    [AvaloniaFact]
    public void EachKeySaysWhatItIsAndAModsStays()
    {
        using var world = Open("worldlevel 2", "mod_lock 3");
        var p = new WorldPage(world);
        foreach (string key in new[] { "bosshildir1", "stonecircle", "mod_new" })
        {
            p.KeyBox.Text = key;
            Click(p.AddKey);
        }
        string texts = Texts(p.View);
        Assert.Contains("worldlevel 2 | A setting of the world", texts);
        Assert.Contains("bosshildir1 | Set once Brenna is defeated", texts);
        Assert.Contains("stonecircle | " + Lang.T("worldPage.key.progress"), texts);
        Assert.Contains("mod_new | " + Lang.T("worldPage.key.unknown"), texts);
        Assert.Contains("mod_lock 3 | " + Lang.T("worldPage.key.locked"), texts);
        // A mod's key in the world file: no way to take it out, nor to set it again.
        Assert.Null(p.Keys.Single(k => k.Name == "mod_lock").Remove);
        Assert.All(p.Keys.Where(k => k.Name != "mod_lock"), k => Assert.NotNull(k.Remove), throwIfEmpty: true);
        p.KeyBox.Text = "mod_lock 4";
        Click(p.AddKey);
        Assert.Equal(Lang.T("worldPage.error.lockedKey", "mod_lock"), p.Message.Text);
        Assert.Equal("mod_lock 4", p.KeyBox.Text);
    }

    [AvaloniaFact]
    public void BoxesLeftEmptyAreAskedToBeFilledOrTakenAsZero()
    {
        using var world = Open();
        var p = new WorldPage(world);
        var saved = (p.DayBox.Value, p.HourBox.Value, p.MinuteBox.Value);
        p.KeyBox.Text = null;
        Click(p.AddKey);
        Assert.Equal("Type a key first.", p.Message.Text);
        // Day 0 at midnight: before the time the world is saved at, which the boxes show again.
        (p.DayBox.Value, p.HourBox.Value, p.MinuteBox.Value) = (null, null, null);
        Click(p.SetTime);
        Assert.StartsWith("The world is saved at day 1", p.Message.Text, StringComparison.Ordinal);
        Assert.Equal(saved, (p.DayBox.Value, p.HourBox.Value, p.MinuteBox.Value));
        Assert.False(world.Pending.Any);
    }

    [AvaloniaFact]
    public void EnterInTheKeysBoxAddsIt()
    {
        using var world = Open();
        var p = new WorldPage(world);
        p.KeyBox.Text = "mod_new";
        p.KeyBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.A });
        Assert.False(world.Pending.Any);
        p.KeyBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
        Assert.Equal(["mod_new"], world.Settings!.Loaded);
        Assert.Equal("", p.KeyBox.Text);
    }
}
