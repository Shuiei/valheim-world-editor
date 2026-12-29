using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A world session (WorldSession) where something is not as usual: a change across the world with an area open, a
/// live world told to drop its changes, a backup that cannot be made, a game that does not answer, an object whose
/// data is gone, changes without a history.
/// </summary>
[Collection("DataDir")]
public sealed class WorldSessionRefusalsTests
{
    [Fact]
    public void WithAnAreaOpenAChangeAcrossTheWorldIsOneOfItsSteps()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        var s = Zone(world);
        int id = world.World.Objects[0].Id;

        Assert.True(world.CommitWorld("Clear", [id], []));

        Assert.Equal("Clear", Assert.Single(s.UndoList).Label);
        Assert.Equal((0, 1, 0, 0), world.Pending);
        // The area's own Undo has it, not the map's.
        Assert.Null(world.NextUndo);
        Assert.Null(world.UndoWorld());
        // Gone already: nothing to do.
        Assert.False(world.CommitWorld("Again", [id], []));
        Assert.Single(s.UndoList);
        Assert.True(s.Undo());
        Assert.Equal((0, 0, 0, 0), world.Pending);
    }

    [Fact]
    public async Task ALiveWorldIsNotDiscardedFromFiles()
    {
        using var r = new RecoveryRun();
        using var game = new FakeGame();
        using var world = await OpenLive(game);
        RaisedZone(world, 32, 32);

        Assert.Throws<InvalidOperationException>(world.Discard);

        Assert.Equal((1, 0, 0, 0), world.Pending);
    }

    [Fact]
    public async Task AGameThatCannotSayItsPluginsHasNoKnownVersion()
    {
        using var game = new FakeGame { Plugins = [("test.plugin", "Test", "1.0.0")] };
        using var live = new LiveBridge(game.Url, game.Token);
        Assert.Equal("1.0.0", await WorldSession.GamePluginVersion(live, "test.plugin"));

        game.Fail["/plugins"] = 500;

        Assert.Null(await WorldSession.GamePluginVersion(live, "test.plugin"));
    }

    [Fact]
    public void ABackupThatCannotBeWholeStopsTheSave()
    {
        // A link to nowhere is a file that cannot be copied.
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        using var r = new RecoveryRun();
        int kept = SaveBackups.Kept;
        SaveBackups.Kept = 2;
        try
        {
            using var world = WorldSession.Open(r.Dir);
            world.Edits.SetReset(new ZoneReset(5, 5, true, false), true);
            int number = world.World.SaveNumber;
            string lost = Path.Combine(r.Dir, "lost");
            File.CreateSymbolicLink(lost, Path.Combine(r.Data, "nowhere"));

            var o = world.Save();

            Assert.True(o is { Done: false, NoBackup: true }, o.Message);
            Assert.Equal(o.Message, o.Saved!.Message);
            Assert.StartsWith("Nothing was saved", o.Message);
            Assert.Equal((0, 0, 0, 1), world.Pending);
            Assert.Equal(number, WorldSave.CommittedSave(r.Dir));
            // Nothing is left of the copy.
            Assert.Equal([r.Dir], Directory.GetDirectories(Path.GetDirectoryName(r.Dir)!));

            File.Delete(lost);
            Assert.True(world.Save().Done);
        }
        finally
        {
            SaveBackups.Kept = kept;
        }
    }

    // The save the changes were made on was removed before the crash: the object deleted is asked about, its data not
    // being there to tell whether the game changed it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnObjectWhoseDataWasNotKeptIsAskedAbout(bool keepMine)
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            DeleteFirstObject(Zone(world));
            var files = Directory.GetFiles(r.Dir).ToDictionary(f => f, File.ReadAllBytes);
            foreach (string file in files.Keys)
            {
                File.Delete(file);
            }
            RecoveryRun.Crash(world);
            foreach (var (file, bytes) in files)
            {
                File.WriteAllBytes(file, bytes);
            }
        }

        using var again = WorldSession.Open(r.Dir);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.False(work.Same);
        Assert.Equal(ReplayClash.Changed, Assert.Single(work.Plan.Clashes).Kind);
        var o = again.Recover(work, _ => keepMine);

        Assert.True(o.Done, o.Message);
        Assert.Contains(Lang.T("replay.unread", 1), o.Message);
        Assert.Equal((0, keepMine ? 1 : 0, 0, 0), again.Pending);
        Assert.Equal(!keepMine, o.Message.Contains(Lang.T("replay.gameKept", 0, 1), StringComparison.Ordinal));
    }

    [Fact]
    public void ChangesWithoutAHistoryGoOntoTheGamesSave()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        world.Edits.SetReset(new ZoneReset(5, 5, true, false), true);
        Assert.True(WorldWriter.Save(WorldSave.Load(r.Dir), [], [world.World.Objects[0].Id], options: new WorldWriter.Options(KeepBase: true)).Saved);

        var o = world.Replay(world.PrepareReplay()!, _ => throw new InvalidOperationException("nothing clashes"));

        Assert.True(o.Done, o.Message);
        Assert.Null(world.History);
        Assert.Null(world.Restored);
        Assert.Equal((0, 0, 0, 1), world.Pending);
    }

    // Edited after the question was asked: nothing is brought over.
    [Fact]
    public void ChangesMadeWhileAskedAboutAreNotBroughtOver()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        world.Edits.SetReset(new ZoneReset(5, 5, true, false), true);
        int number = world.World.SaveNumber;
        Assert.True(WorldWriter.Save(WorldSave.Load(r.Dir), [], [world.World.Objects[0].Id], options: new WorldWriter.Options(KeepBase: true)).Saved);
        var plan = world.PrepareReplay()!;
        world.Edits.SetReset(new ZoneReset(6, 6, true, false), true);

        var o = world.Replay(plan, _ => true);

        Assert.False(o.Done);
        Assert.Equal(Lang.T("replay.stale"), o.Message);
        Assert.Equal(number, world.World.SaveNumber);
        Assert.Equal((0, 0, 0, 2), world.Pending);
    }
}
