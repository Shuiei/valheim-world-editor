using System.Text.Json;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>What the World page offers, as read from the game (the tests' copy of "world-options").</summary>
public class WorldOptionsTests
{
    /// <summary>The game's options, as the tests' copy has them.</summary>
    private static readonly WorldOptions Options = WorldOptions.Parse(File.ReadAllText(Path.Combine(Fixtures.Root, "world-options.json")));

    [Fact]
    public void TheGamesOptionsAreAllThere()
    {
        Assert.True(Options.Known);
        Assert.Equal(1800, Options.DayLength);
        Assert.Equal(["combat", "deathpenalty", "resources", "raids", "portals"], Options.Modifiers.Select(m => m.Id));
        Assert.All(Options.Modifiers, m => Assert.Contains(m.Choices, c => c.Keys.Count == 0), throwIfEmpty: true);
        Assert.Contains(Options.Bosses, b => b.Keys.Contains("defeated_fader"));
        Assert.Contains(Options.Bosses, b => b.Keys.Contains("defeated_queen"));
        Assert.All(Options.Bosses, b => Assert.NotEmpty(b.Name.English), throwIfEmpty: true);
        // Every key the game's dialog sets is one of its settings, and no boss's is.
        var dialog = Options.Modifiers.SelectMany(m => m.Names).Concat(Options.Switches.Select(s => s.Key)).Concat(Options.Presets.SelectMany(p => p.Keys).Select(TerrainEditor.Save.WorldSettings.NameOf));
        Assert.All(dialog, k => Assert.Contains(k, Options.SettingKeys), throwIfEmpty: true);
        Assert.All(Options.Bosses.SelectMany(b => b.Keys), k => Assert.Contains(k, Options.ProgressKeys), throwIfEmpty: true);
        Assert.Empty(Options.SettingKeys.Intersect(Options.ProgressKeys));
    }

    [Fact]
    public void ATextTheGameDoesNotHaveIsEnglishOrTheCodesName()
    {
        var fader = new WorldOptions.GameText(new Dictionary<string, string> { ["en"] = "The Elder", ["fr"] = "L'Aîné" });

        Assert.Equal("The Elder", fader.Said("boss_gdking").English);
        Assert.Equal("boss_new", WorldOptions.GameText.None.Said("boss_new").Shown);
    }

    [Fact]
    public void WithoutTheGamesListNothingIsKnown() => Assert.False(new WorldOptions().Known);

    [Fact]
    public void AnythingElseIsRefused()
    {
        Assert.ThrowsAny<JsonException>(() => WorldOptions.Parse("not json"));
        Assert.Throws<KeyNotFoundException>(() => WorldOptions.Parse("{}"));
    }
}
