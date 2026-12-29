using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The world's settings changed for the whole world (WorldSession): waiting like any change, taken back and made again
/// without an area, across a save too, dropped by Discard, carried onto the game's newer save, and only looked at in a
/// running game.
/// </summary>
[Collection("World files")]
public sealed class WorldSessionSettingsTests
{
    /// <summary>Marks a boss as beaten, or not, as the page does.</summary>
    private static void Beat(WorldSession world, string key, bool beaten = true)
    {
        var boss = WorldOptions.Current.Bosses.Single(b => b.Keys.Contains(key));
        Assert.True(world.ChangeSettings(WorldChoices.Beat(world.SettingsRead!, world.Edits.Settings, boss, beaten), Said.Raw(key)));
    }

    /// <summary>The progress keys of the world on disk.</summary>
    private static List<string> OnDisk(TempWorld w) => w.Load().Zones!.GlobalKeys;

    [Fact]
    public void AChangeWaitsAndIsTakenBackAndMadeAgain()
    {
        using var w = new TempWorld();
        using var world = WorldSession.Open(w.Dir);
        Assert.Null(world.SettingsFixed);
        Assert.Null(world.SettingsUndoLabel);
        Assert.Null(world.UndoSettings());

        Beat(world, "defeated_eikthyr");
        Beat(world, "defeated_gdking");

        Assert.Equal(new PendingChanges(0, 0, 0, 0, 2), world.Pending);
        Assert.True(world.Pending.Any);
        Assert.Equal("defeated_gdking", world.UndoSettings()!.English);
        Assert.Equal(["defeated_eikthyr"], world.Settings!.Loaded);
        Assert.Equal("defeated_gdking", world.RedoSettings()!.English);
        Assert.Equal(["defeated_eikthyr", "defeated_gdking"], world.Settings!.Loaded);
        // The same again is no change; a change after an undo leaves nothing to make again.
        Assert.False(world.ChangeSettings(world.Edits.Settings, Said.Raw("same")));
        world.UndoSettings();
        Beat(world, "defeated_dragon");
        Assert.Null(world.SettingsRedoLabel);
        // Nothing written before the save.
        Assert.Empty(OnDisk(w));
    }

    [Fact]
    public void ASavedChangeIsTakenBackByTheNextSave()
    {
        using var w = new TempWorld();
        using var world = WorldSession.Open(w.Dir);
        Beat(world, "defeated_eikthyr");
        Assert.True(world.Save().Done);
        Assert.Equal(["defeated_eikthyr"], OnDisk(w));
        Assert.False(world.Pending.Any);

        Assert.NotNull(world.UndoSettings());
        Assert.Equal(1, world.Pending.Settings);
        var o = world.Save();
        Assert.True(o.Done, o.Message);
        Assert.Empty(OnDisk(w));
        Assert.False(world.Pending.Any);
    }

    [Fact]
    public void AChangeUndoneBeforeTheSaveLeavesNothingToSave()
    {
        using var w = new TempWorld();
        using var world = WorldSession.Open(w.Dir);
        var files = Directory.GetFiles(w.Dir).ToDictionary(f => f, File.ReadAllBytes);
        Beat(world, "defeated_eikthyr");
        world.UndoSettings();

        Assert.False(world.Pending.Any);
        Assert.False(world.Save().Done);
        Assert.Equal(files.Keys.Order(), Directory.GetFiles(w.Dir).Order());
        Assert.All(files, f => Assert.True(f.Value.AsSpan().SequenceEqual(File.ReadAllBytes(f.Key)), f.Key), throwIfEmpty: true);
    }

    [Fact]
    public void DiscardDropsTheChangesAndTheirSteps()
    {
        using var w = new TempWorld();
        using var world = WorldSession.Open(w.Dir);
        Beat(world, "defeated_eikthyr");

        world.Discard();

        Assert.False(world.Pending.Any);
        Assert.Null(world.SettingsUndoLabel);
        Assert.Empty(world.Settings!.Loaded);
    }

    // The game saved since, with a boss of its own beaten: both are there after the next save.
    [Fact]
    public void AChangeGoesOntoTheGamesNewerSave()
    {
        using var w = new TempWorld();
        using var world = WorldSession.Open(w.Dir);
        Beat(world, "defeated_eikthyr");
        var game = SettingsEdit.None.With(new KeyEdit("defeated_dragon", "defeated_dragon", Setting: false));
        Assert.True(WorldWriter.Save(w.Load(), [], options: new WorldWriter.Options(KeepBase: true), settings: game).Saved);
        Assert.False(world.Save().Done);

        var o = world.Replay(world.PrepareReplay()!, _ => true);

        Assert.True(o.Done, o.Message);
        Assert.Equal(1, world.Pending.Settings);
        Assert.Null(world.SettingsUndoLabel);
        Assert.True(world.Save().Done);
        Assert.Equal(["defeated_dragon", "defeated_eikthyr"], OnDisk(w));
    }

    [Fact]
    public async Task ARunningGamesSettingsAreOnlyLookedAt()
    {
        using var game = new FakeGame();
        using var world = await OpenLive(game);

        Assert.NotNull(world.SettingsFixed);
        Assert.Throws<InvalidOperationException>(() => world.ChangeSettings(SettingsEdit.None.At(1), Said.Raw("time")));
        Assert.False(world.Pending.Any);
    }
}
