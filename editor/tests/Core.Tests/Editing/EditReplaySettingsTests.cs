using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static WorldEditor.Tests.EditReplayHelpers;

namespace WorldEditor.Tests;

/// <summary>
/// The world's settings changed, brought onto a save the game made after the editor read the world: what the game
/// changed stays, and so does its time when it is past the one asked for.
/// </summary>
public class EditReplaySettingsTests
{
    /// <summary>The game saves the world with another boss beaten, at this time.</summary>
    private static WorldSave GameBeat(TempWorld w, WorldSave read, double time)
    {
        var game = SettingsEdit.None.With(new KeyEdit("defeated_dragon", "defeated_dragon", Setting: false)).At(time);
        Assert.True(WorldWriter.Save(read, [], options: new WorldWriter.Options(KeepBase: true), settings: game).Saved);
        return w.Load();
    }

    [Theory]
    [InlineData(5000, 9000, 9000)]
    [InlineData(9500, 9000, 9500)]
    public void TheChangesWaitingGoOntoTheGamesSave(double game, double asked, double then)
    {
        using var w = new TempWorld();
        var read = w.Load();
        var edits = new EditStore(read)
        {
            Settings = SettingsEdit.None.With(new KeyEdit("nomap", "nomap", Setting: true)).With(new KeyEdit("defeated_eikthyr", "defeated_eikthyr", Setting: false)).At(asked),
        };
        var newer = GameBeat(w, read, game);

        var replay = EditReplay.Prepare(read, edits, EditReplay.Saved.None, newer);
        Assert.NotNull(replay.Apply(_ => true, edits, IdSource()));

        var now = edits.Settings.On(WorldSettings.Of(newer, live: false)!);
        Assert.Equal(["nomap"], now.Starting);
        Assert.Equal(["defeated_dragon", "defeated_eikthyr"], now.Loaded);
        Assert.Equal(then, now.Time);
    }
}
