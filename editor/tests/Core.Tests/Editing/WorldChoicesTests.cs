using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The World page's choices on the game's own options (the tests' copy): what a world has chosen, what each choice
/// changes, what a key may be, and the time, which only goes on.
/// </summary>
public class WorldChoicesTests
{
    /// <summary>The game's options, as the tests' copy has them.</summary>
    private static readonly WorldOptions Options = WorldOptions.Parse(File.ReadAllText(Path.Combine(Fixtures.Root, "world-options.json")));

    /// <summary>A save's settings, at 7:00 on day 3.</summary>
    private static WorldSettings Save(string[] starting, string[]? loaded = null) => new(starting, loaded ?? [], WorldClock.Time(3, 420, Options.DayLength));

    /// <summary>A modifier by the game's name for it.</summary>
    private static WorldOptions.Modifier Modifier(string id) => Options.Modifiers.Single(m => m.Id == id);

    /// <summary>What a world has chosen of each modifier ("" for a choice of its own).</summary>
    private static Dictionary<string, string> Chosen(WorldSettings s) =>
        Options.Modifiers.ToDictionary(m => m.Id, m => WorldChoices.Chosen(m, WorldChoices.Settings(s, Options))?.Id ?? "");

    [Fact]
    public void AWorldWithoutKeysIsOnTheGamesDefaults()
    {
        Assert.All(Chosen(Save([])), c => Assert.Equal("default", c.Value), throwIfEmpty: true);
        Assert.Equal("default", WorldChoices.Preset(WorldChoices.Settings(Save([]), Options), Options)!.Id);
    }

    [Fact]
    public void EverySettingChosenIsTheOneRead()
    {
        var save = Save(["Mod_Size 12000", "nomap"]);
        foreach (var m in Options.Modifiers)
        {
            foreach (var c in m.Choices)
            {
                var now = WorldChoices.Choose(save, SettingsEdit.None, Options, m, c).On(save);

                Assert.Equal(c.Id, WorldChoices.Chosen(m, WorldChoices.Settings(now, Options))!.Id);
                // The others stay, the mod's key first where it was.
                Assert.Equal(["Mod_Size 12000", "nomap"], now.Starting.Take(2));
                Assert.Equal(2 + c.Keys.Count, now.Starting.Count);
                Assert.Empty(now.Loaded);
            }
        }
    }

    [Fact]
    public void KeysSetByHandAreNoneOfTheSettings()
    {
        var chosen = Chosen(Save(["playerdamage 42", "eventrate 0"]));

        Assert.Equal(("", "none", "default"), (chosen["combat"], chosen["raids"], chosen["portals"]));
        Assert.Null(WorldChoices.Preset(WorldChoices.Settings(Save(["playerdamage 42"]), Options), Options));
    }

    [Fact]
    public void EveryPresetChosenIsTheOneReadAndReplacesTheModifiersAndSwitches()
    {
        var save = Save(["Mod_Size 12000", "nomap", "resourcerate 300", "staminarate 50"]);
        foreach (var p in Options.Presets)
        {
            var now = WorldChoices.ChoosePreset(save, SettingsEdit.None, Options, p).On(save);

            Assert.Equal(p.Id, WorldChoices.Preset(WorldChoices.Settings(now, Options), Options)!.Id);
            // What the game's dialog does not have stays.
            Assert.Contains("Mod_Size 12000", now.Starting);
            Assert.Contains("staminarate 50", now.Starting);
        }
    }

    // The game sets a remembered preset's keys over the others at every load: a change writes them out, without it.
    [Theory]
    [InlineData("preset hard", "hard")]
    [InlineData("preset combat_hard:raids_none", "hard")]
    public void ARememberedPresetIsPlayedAndGoesWithTheFirstChange(string preset, string combat)
    {
        var save = Save(["playerdamage 125", preset]);
        Assert.Equal(combat, Chosen(save)["combat"]);
        string raids = Chosen(save)["raids"];

        var edit = WorldChoices.Turn(save, SettingsEdit.None, Options, "nomap", on: true);
        var now = edit.On(save);

        Assert.DoesNotContain(now.Starting, k => WorldSettings.NameOf(k) == WorldChoices.PresetKey);
        Assert.Contains("nomap", now.Starting);
        Assert.Equal((combat, raids), (Chosen(now)["combat"], Chosen(now)["raids"]));
        // Turned back: the save's file is left as it is, preset included.
        Assert.True(WorldChoices.Turn(save, edit, Options, "nomap", on: false).IsEmpty);
    }

    [Fact]
    public void ABossOfSeveralPhasesIsBeatenOnceAllAre()
    {
        var boss = Options.Bosses.First(b => b.Keys.Count > 1);
        Assert.False(WorldChoices.Beaten(Save([]), boss));
        Assert.Null(WorldChoices.Beaten(Save([], [boss.Keys[0]]), boss));

        var save = Save([], ["ZZ_mod", boss.Keys[0]]);
        var all = WorldChoices.Beat(save, SettingsEdit.None, boss, beaten: true);
        Assert.True(WorldChoices.Beaten(all.On(save), boss));
        Assert.Equal(1, WorldChoices.Count(all, SettingsEdit.None, Options));
        var none = WorldChoices.Beat(save, all, boss, beaten: false);
        Assert.False(WorldChoices.Beaten(none.On(save), boss));
        Assert.Equal(["ZZ_mod"], none.On(save).Loaded);
    }

    [Fact]
    public void AModsKeysAreListedAndThoseOfTheWorldFileStay()
    {
        var save = Save(["Mod_Size 12000", "playerdamage 85", "staminarate 50"], ["mod_seen 3", "killedtroll", "defeated_eikthyr"]);

        Assert.Equal([("killedtroll", false), ("mod_seen 3", false), ("Mod_Size 12000", false), ("staminarate 50", true)], WorldChoices.OtherKeys(save, Options));
        Assert.True(WorldChoices.Locked(save, Options, "mod_size"));
        Assert.False(WorldChoices.Locked(save, Options, "mod_seen"));
        var (kept, why) = WorldChoices.Remove(save, SettingsEdit.None, Options, "mod_size");
        Assert.True(kept.IsEmpty);
        Assert.Contains("mod_size", why!.English);
        var (gone, no) = WorldChoices.Remove(save, SettingsEdit.None, Options, "mod_seen");
        Assert.Null(no);
        Assert.Equal(["killedtroll", "defeated_eikthyr"], gone.On(save).Loaded);
        Assert.Equal(save.Starting, gone.On(save).Starting);
    }

    [Fact]
    public void AKeyAddedGoesWhereTheGameLooksForIt()
    {
        var save = Save([], []);

        var progress = WorldChoices.Add(save, SettingsEdit.None, Options, "  KilledTroll ").Edit.On(save);
        Assert.Equal((0, "killedtroll"), (progress.Starting.Count, progress.Loaded.Single()));
        var setting = WorldChoices.Add(save, SettingsEdit.None, Options, "StaminaRate   50").Edit.On(save);
        Assert.Equal((0, "staminarate 50"), (setting.Loaded.Count, setting.Starting.Single()));
        // A value typed again takes the first's place.
        var (first, _) = WorldChoices.Add(save, SettingsEdit.None, Options, "my_key 1");
        Assert.Equal(["my_key 2"], WorldChoices.Add(save, first, Options, "my_key 2").Edit.On(save).Loaded);
    }

    [Theory]
    [InlineData("", "worldPage.error.noKey")]
    [InlineData("   ", "worldPage.error.noKey")]
    [InlineData("preset hard", "worldPage.error.presetKey")]
    [InlineData("a\u0001b", "worldPage.error.badKey")]
    [InlineData("Mod_Size 5", "worldPage.error.lockedKey")]
    public void AKeyThatCannotBeIsRefused(string typed, string error)
    {
        var (edit, refused) = WorldChoices.Add(Save(["Mod_Size 12000"]), SettingsEdit.None, Options, typed);

        Assert.True(edit.IsEmpty);
        Assert.StartsWith(Lang.English[error].Split('{')[0], refused!.English);
    }

    [Fact]
    public void TheTimeOnlyGoesOn()
    {
        var save = Save([]);

        var (later, no) = WorldChoices.SetTime(save, SettingsEdit.None, Options, 5, 360);
        Assert.Null(no);
        Assert.Equal((5, 360), WorldClock.At(later.On(save).Time, Options.DayLength));
        Assert.Equal(1, WorldChoices.Count(later, SettingsEdit.None, Options));
        // Earlier than the save's: refused, what was asked before stays.
        var (kept, why) = WorldChoices.SetTime(save, later, Options, 3, 419);
        Assert.Equal(later, kept);
        Assert.Contains("day 3, 7:00", why!.English);
        // The save's own minute: as it is.
        Assert.True(WorldChoices.SetTime(save, later, Options, 3, 420).Edit.IsEmpty);
        Assert.NotNull(WorldChoices.SetTime(save, SettingsEdit.None, Options, WorldChoices.LastDay + 1, 0).Refused);
        Assert.NotNull(WorldChoices.SetTime(save, SettingsEdit.None, new WorldOptions(), 5, 0).Refused);
    }

    [Fact]
    public void AModifierCountsAsOneThingHoweverManyKeysItTakes()
    {
        var save = Save(["preset hard"]);
        var hard = Modifier("combat");

        var edit = WorldChoices.Choose(save, SettingsEdit.None, Options, hard, hard.Choices.Single(c => c.Id == "easy"));

        // The preset gone and its raids' key written out go with it.
        Assert.Equal(2, WorldChoices.Count(edit, SettingsEdit.None, Options));
        Assert.Equal(0, WorldChoices.Count(edit, edit, Options));
    }
}
