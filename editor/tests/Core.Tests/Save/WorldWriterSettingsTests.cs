using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static WorldEditor.Tests.WorldWriterTestHelpers;

namespace WorldEditor.Tests;

/// <summary>
/// A save with changed world settings: the settings in the world file, the progress in the zone data, the time, every
/// other key where it was and as it was written; and what is refused, with the world left as it is.
/// </summary>
public class WorldWriterSettingsTests
{
    /// <summary>The test world with these keys in its two lists.</summary>
    private static WorldSave With(TempWorld w, string[] starting, string[] loaded)
    {
        string main = Path.Combine(w.Dir, $"_main.{w.Load().SaveNumber}");
        File.WriteAllBytes(main + ".fwl2", WorldFile.WithKeys(File.ReadAllBytes(main + ".fwl2"), starting));
        var db = ZoneDb.Load(main + ".db2");
        db.GlobalKeys.Clear();
        db.GlobalKeys.AddRange(loaded);
        db.Save(main + ".db2");
        return w.Load();
    }

    /// <summary>A setting changed.</summary>
    private static KeyEdit Setting(string name, string? line) => new(name, line, Setting: true);

    /// <summary>A key of the world's progress changed.</summary>
    private static KeyEdit Progress(string name, string? line) => new(name, line, Setting: false);

    [Fact]
    public void EachKeyGoesToItsListAndTheOthersStayInTheirPlace()
    {
        using var w = new TempWorld();
        var world = With(w, ["Mod_Size 12000", "playerdamage 85", "nomap", "Mod_Rule A b"], ["ZZ_mod", "defeated_eikthyr", "Another 1"]);
        double time = world.Zones!.NetTime;
        var edit = SettingsEdit.None.With(Setting("playerdamage", "playerdamage 125")).With(Setting("nomap", null)).With(Progress("defeated_eikthyr", null)).With(Progress("defeated_gdking", "defeated_gdking"));

        var saved = WorldWriter.Save(world, [], settings: edit);

        Assert.True(saved.Saved, saved.Message);
        var after = w.Load();
        Assert.Equal(["Mod_Size 12000", "playerdamage 125", "Mod_Rule A b"], after.StartingGlobalKeys);
        Assert.Equal(["ZZ_mod", "Another 1", "defeated_gdking"], after.Zones!.GlobalKeys);
        Assert.Equal(time, after.Zones.NetTime);
        Assert.Equal(world.ObjectCount, after.ObjectCount);
        // The world's name, seed and generator are the file's, untouched.
        Assert.Equal((world.Name, world.SeedName, world.Seed), (after.Name, after.SeedName, after.Seed));
    }

    // The world file's other keys are added to the progress at every load: a boss there would be beaten again.
    [Fact]
    public void ABossInTheWorldFileTooIsTakenOutOfBoth()
    {
        using var w = new TempWorld();
        var world = With(w, ["defeated_dragon", "nomap"], ["defeated_dragon"]);

        Assert.True(WorldWriter.Save(world, [], settings: SettingsEdit.None.With(Progress("defeated_dragon", null))).Saved);

        var after = w.Load();
        Assert.Equal(["nomap"], after.StartingGlobalKeys);
        Assert.Empty(after.Zones!.GlobalKeys);
    }

    [Fact]
    public void TheTimeAloneLeavesTheWorldFileAsItIs()
    {
        using var w = new TempWorld();
        var world = With(w, ["Mod_Size 12000"], ["ZZ_mod"]);
        byte[] file = File.ReadAllBytes(Path.Combine(w.Dir, $"_main.{world.SaveNumber}.fwl2"));

        var saved = WorldWriter.Save(world, [], settings: SettingsEdit.None.At(123456.789));

        Assert.True(saved.Saved, saved.Message);
        var after = w.Load();
        Assert.Equal(123456.789, after.Zones!.NetTime);
        Assert.Equal(["ZZ_mod"], after.Zones.GlobalKeys);
        Assert.Equal(file, File.ReadAllBytes(Path.Combine(w.Dir, $"_main.{after.SaveNumber}.fwl2")));
        Assert.Contains("1 world setting(s) changed", saved.Message);
    }

    [Fact]
    public void WithoutChangesThereIsNothingToSave()
    {
        using var w = new TempWorld();
        var world = w.Load();
        var before = Files(w.Dir);

        Assert.False(WorldWriter.Save(world, [], settings: SettingsEdit.None).Saved);

        AssertSame(before, w.Dir);
    }

    [Fact]
    public void AWorldWhoseZoneDataCannotBeReadIsRefused()
    {
        var world = new WorldSave { Directory = "none", SaveNumber = 1, SaveVersion = WorldVersion.Latest };

        var refused = WorldWriter.Save(world, [], settings: SettingsEdit.None.At(1));

        Assert.False(refused.Saved);
        Assert.Equal(Said.Of("save.writer.noSettings").Shown, refused.Message);
    }

    // The world file damaged since the world was read: nothing is written, and the files are as they were.
    [Fact]
    public void ADamagedWorldFileLeavesTheWorldAsItIs()
    {
        using var w = new TempWorld();
        var world = w.Load();
        string file = Path.Combine(w.Dir, $"_main.{world.SaveNumber}.fwl2");
        File.WriteAllBytes(file, File.ReadAllBytes(file)[..12]);
        var before = Files(w.Dir);

        var refused = WorldWriter.Save(world, [], settings: SettingsEdit.None.With(Setting("nomap", "nomap")));

        Assert.False(refused.Saved);
        AssertSame(before, w.Dir);
    }
}
