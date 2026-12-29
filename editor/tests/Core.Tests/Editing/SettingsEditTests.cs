using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A change of the world's settings: what it makes of a save's, what is left of it against that save, and the same
/// change brought onto another save of the world.
/// </summary>
public class SettingsEditTests
{
    /// <summary>The save the changes are made on.</summary>
    private static readonly WorldSettings Save = new(["nomap", "Mod_Size 5"], ["defeated_eikthyr", "ZZ_mod"], 1000);

    /// <summary>A setting changed.</summary>
    private static KeyEdit Setting(string name, string? line) => new(name, line, Setting: true);

    /// <summary>A key of the world's progress changed.</summary>
    private static KeyEdit Progress(string name, string? line) => new(name, line, Setting: false);

    [Fact]
    public void AChangeThatLeavesTheSaveAsItIsIsNone()
    {
        var edit = SettingsEdit.None.With(Setting("nomap", "nomap")).With(Progress("defeated_eikthyr", "defeated_eikthyr")).With(Progress("killedtroll", null)).At(1000);

        Assert.False(edit.IsEmpty);
        Assert.True(edit.Against(Save).IsEmpty);
        Assert.Equal(SettingsEdit.None, edit.Against(Save));
        Assert.Equal(Save, SettingsEdit.None.On(Save));
    }

    // A setting a game's bug or a mod left in the zone data counts over the world file's: it goes from there.
    [Fact]
    public void ASettingLeavesTheZoneData()
    {
        var save = new WorldSettings(["eventrate 0"], ["eventrate 60", "killedtroll"], 0);

        var now = SettingsEdit.None.With(Setting("eventrate", "eventrate 20")).On(save);

        Assert.Equal(["eventrate 20"], now.Starting);
        Assert.Equal(["killedtroll"], now.Loaded);
    }

    [Fact]
    public void TwoChangesDifferInTheirNamesAndTheTime()
    {
        var a = SettingsEdit.None.With(Setting("nomap", null)).With(Progress("killedtroll", "killedtroll"));
        var b = a.With(Progress("killedtroll", null)).At(2000);

        Assert.Equal(["killedtroll", ""], a.Differing(b));
        Assert.Empty(a.Differing(SettingsEdit.None.With(Progress("killedtroll", "killedtroll")).With(Setting("nomap", null))));
        Assert.Equal(a, b.With(Progress("killedtroll", "killedtroll")).At(null));
        Assert.Equal(a.GetHashCode(), b.With(Progress("killedtroll", "killedtroll")).At(null).GetHashCode());
        Assert.NotEqual(a, b);
        Assert.False(a.Equals(null));
    }

    // The change saved, then the world read again from that save: nothing is changed any more, and the step before it is
    // a change back.
    [Fact]
    public void AfterASaveTheChangeInItIsNoneAndTheOneBeforeItGoesBack()
    {
        var saved = SettingsEdit.None.With(Setting("nomap", null)).With(Progress("defeated_gdking", "defeated_gdking")).At(5000);
        var now = saved.On(Save);

        Assert.True(saved.Onto(Save, now, saved, waiting: false).IsEmpty);
        var before = SettingsEdit.None.Onto(Save, now, saved, waiting: false);
        var back = before.On(now);
        Assert.Equal(Save.Loaded, back.Loaded);
        Assert.Equal(Save.Time, back.Time);
        Assert.Equal(Save.Starting.Order(), back.Starting.Order());
    }

    // Onto a save the game made since: only what still waits is made again, the rest is the game's.
    [Fact]
    public void OntoTheGamesSaveOnlyWhatWaitsGoes()
    {
        var saved = SettingsEdit.None.With(Setting("nomap", null));
        var edit = saved.With(Progress("defeated_gdking", "defeated_gdking"));
        // The game turned the map off again and beat a boss of its own.
        var game = new WorldSettings(["nomap", "Mod_Size 5"], ["defeated_eikthyr", "ZZ_mod", "defeated_bonemass"], 3000);

        var now = edit.Onto(Save, game, saved, waiting: true).On(game);

        Assert.Equal(["nomap", "Mod_Size 5"], now.Starting);
        Assert.Equal(["defeated_eikthyr", "ZZ_mod", "defeated_bonemass", "defeated_gdking"], now.Loaded);
        Assert.Equal(3000, now.Time);
    }
}
