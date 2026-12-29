using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The world's global keys as the game takes them from its two lists: which one of a name counts, and a list changed in
/// one name only.
/// </summary>
public class WorldSettingsTests
{
    [Theory]
    [InlineData("defeated_eikthyr", "defeated_eikthyr", "")]
    [InlineData("PlayerDamage 85", "playerdamage", "85")]
    [InlineData("  Mod_Key  some value ", "mod_key", "some value")]
    [InlineData("", "", "")]
    public void AKeyIsANameAndItsValue(string line, string name, string value) =>
        Assert.Equal((name, value), (WorldSettings.NameOf(line), WorldSettings.ValueOf(line)));

    // The settings come from the world file and then the zone data, the other keys the other way round: the last added counts.
    [Fact]
    public void WhichListsKeyCountsIsAsTheGameLoadsThem()
    {
        var s = new WorldSettings(["eventrate 0", "defeated_dragon 1"], ["eventrate 60", "defeated_dragon 2", "killedtroll"], 0);

        Assert.Equal("eventrate 60", s.Line("eventrate", setting: true));
        Assert.Equal("defeated_dragon 1", s.Line("defeated_dragon", setting: false));
        Assert.Equal("killedtroll", s.Line("killedtroll", setting: false));
        Assert.Null(s.Line("nomap", setting: true));
        Assert.Equal(["eventrate", "defeated_dragon", "killedtroll"], s.Names);
    }

    [Fact]
    public void OnlyTheKeysOfOneNameChangeAndTheRestKeepTheirOrder()
    {
        string[] keys = ["Mod_B 1", "nomap", "Mod_A", "NoMap 2"];

        Assert.Equal(["Mod_B 1", "nomap 3", "Mod_A"], WorldSettings.With(keys, "nomap", "nomap 3"));
        Assert.Equal(["Mod_B 1", "Mod_A"], WorldSettings.With(keys, "nomap", null));
        Assert.Equal([.. keys, "killedtroll"], WorldSettings.With(keys, "killedtroll", "killedtroll"));
        Assert.Equal(keys, WorldSettings.With(keys, "killedtroll", null));
    }

    // A running game's list has its settings too: the world file's is not looked at.
    [Fact]
    public void AWorldReadGivesBothListsAndALiveOneTheGamesAlone()
    {
        using var w = new TempWorld();
        string file = Path.Combine(w.Dir, $"_main.{w.Load().SaveNumber}.fwl2");
        File.WriteAllBytes(file, WorldFile.WithKeys(File.ReadAllBytes(file), ["nomap"]));
        var world = w.Load();
        world.Zones!.GlobalKeys.Add("killedtroll");

        var saved = WorldSettings.Of(world, live: false)!;
        var live = WorldSettings.Of(world, live: true)!;

        Assert.Equal(["nomap"], saved.Starting);
        Assert.Equal(["killedtroll"], saved.Loaded);
        Assert.Equal(world.Zones.NetTime, saved.Time);
        Assert.Empty(live.Starting);
        Assert.Equal(["killedtroll"], live.Loaded);
        Assert.Null(WorldSettings.Of(new WorldSave { Directory = "none", SaveNumber = 1, SaveVersion = WorldVersion.Latest }, live: false));
    }
}
