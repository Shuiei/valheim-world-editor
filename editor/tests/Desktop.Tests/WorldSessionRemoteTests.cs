using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A server's world open in the editor (WorldSession.Remote): each save goes up to the server, one that cannot stays on
/// this computer until the next, and a world saved there meanwhile takes the changes over instead of being lost.
/// </summary>
[Collection("World files")]
public sealed class WorldSessionRemoteTests : IDisposable
{
    private readonly StandInServer _server = new();
    private readonly string _copies = Path.Combine(Path.GetTempPath(), "vwe-copies-" + Guid.NewGuid().ToString("N")[..10]);

    private WorldSession Open()
    {
        var remote = new RemoteWorld("user@host:22", StandInServer.Folder, _server.Connect, _copies) { Server = "box" };
        remote.Look();
        remote.Prepare(goOn: false);
        return WorldSession.OpenRemote(remote);
    }

    private static int DeleteOne(EditSession s)
    {
        int index = s.Scene.Things.FindIndex(t => t.Id >= 0 && !t.Gone);
        s.Delete([index]);
        return s.Scene.Things[index].Id;
    }

    /// <summary>How many objects the server's world has.</summary>
    private int There => WorldSave.Load(_server.World).ObjectCount;

    [Fact]
    public void EachSaveGoesUpAndAnUndoneOneComesBack()
    {
        using var world = Open();
        int objects = There;
        var s = RaisedZone(world, 32, 32);
        DeleteOne(s);
        var o = world.SaveRemote(s.SaveOutcome);
        Assert.True(o.Done, o.Message);
        Assert.Contains("Uploaded to box and checked", o.Message);
        Assert.False(world.NotUploaded);
        Assert.Equal(objects - 1, There);
        Assert.True(s.Undo());
        o = world.SaveRemote(s.SaveOutcome);
        Assert.True(o.Done, o.Message);
        Assert.Equal(objects, There);
        Assert.Equal(WorldSave.CommittedSave(world.World.Directory), WorldSave.CommittedSave(_server.World));
    }

    [Fact]
    public void ASaveThatCannotGoUpStaysHereAndTheNextOneUploadsIt()
    {
        using var world = Open();
        int objects = There;
        var s = Zone(world);
        DeleteOne(s);
        _server.CutAfter = 2;
        var o = world.SaveRemote(s.SaveOutcome);
        Assert.True(o.Done, o.Message);
        Assert.Contains("Not uploaded to the server: The connection was lost.", o.Message);
        Assert.True(world.NotUploaded);
        Assert.Equal((0, 0, 0, 0), world.Pending);
        Assert.Equal(objects, There);
        // Still no server: nothing to write either, and it is said.
        o = world.SaveRemote(s.SaveOutcome);
        Assert.False(o.Done);
        Assert.True(world.NotUploaded);
        _server.Heal();
        o = world.SaveRemote(s.SaveOutcome);
        Assert.True(o.Done, o.Message);
        Assert.NotNull(o.Saved);
        Assert.False(world.NotUploaded);
        Assert.Equal(objects - 1, There);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWorldSavedOnTheServerMeanwhileTakesTheChangesOver(bool savedHereFirst)
    {
        using var world = Open();
        var s = RaisedZone(world, 32, 32);
        DeleteOne(s);
        if (savedHereFirst)
        {
            _server.CutAfter = 0;
            world.SaveRemote(s.SaveOutcome);
            Assert.True(world.NotUploaded);
            _server.Heal();
        }
        _server.GameSaves();
        int objects = There, game = WorldSave.CommittedSave(_server.World);
        var o = world.SaveRemote(s.SaveOutcome);
        Assert.False(o.Done);
        Assert.Equal(game, world.GameSaveSince());
        Assert.Equal(game, WorldSave.CommittedSave(_server.World));

        string copy = world.World.Directory;
        var plan = world.PrepareReplay();
        Assert.NotNull(plan);
        o = world.Replay(plan, _ => true);
        Assert.True(o.Done && o.Reloaded, o.Message);
        Assert.Equal(savedHereFirst, o.Message.Contains("kept among the world's backups"));
        Assert.Equal(copy, world.World.Directory);
        Assert.Equal((1, 1, 0, 0), world.Pending);
        Assert.Null(world.GameSaveSince());
        o = world.SaveRemote(world.Save);
        Assert.True(o.Done, o.Message);
        Assert.Equal(objects - 1, There);
        // The older copy is gone, or kept as a backup: nothing else is left beside the copy.
        Assert.All(Directory.GetDirectories(Path.GetDirectoryName(copy)!), d => Assert.True(d == copy || Path.GetFileName(d).StartsWith("CITest_backup_", StringComparison.Ordinal), d));
    }

    [Fact]
    public void ChangesMadeSinceTheReplayWasPreparedLeaveTheCopyInPlace()
    {
        using var world = Open();
        var s = Zone(world);
        DeleteOne(s);
        _server.GameSaves();
        world.SaveRemote(s.SaveOutcome);
        var plan = world.PrepareReplay()!;
        DeleteOne(s);
        string copy = world.World.Directory;
        var o = world.Replay(plan, _ => true);
        Assert.False(o.Done);
        Assert.Equal((copy, true), (world.World.Directory, Directory.Exists(copy)));
        Assert.Equal((0, 2, 0, 0), world.Pending);
    }

    // The session started from a save the server never got, and the server's world changed: the changes cannot be told
    // from the game's, so they are kept here and it is said; nothing goes up.
    [Fact]
    public void ChangesOnASaveTheServerNeverHadAreKeptHere()
    {
        using (var first = Open())
        {
            var s = Zone(first);
            DeleteOne(s);
            _server.CutAfter = 0;
            first.SaveRemote(s.SaveOutcome);
            _server.Heal();
        }
        var remote = new RemoteWorld("user@host:22", StandInServer.Folder, _server.Connect, _copies) { Server = "box" };
        remote.Look();
        remote.Prepare(goOn: true);
        using var world = WorldSession.OpenRemote(remote);
        Assert.True(world.NotUploaded);
        _server.GameSaves();
        int game = WorldSave.CommittedSave(_server.World);
        var z = Zone(world);
        DeleteOne(z);
        var o = world.SaveRemote(z.SaveOutcome);
        Assert.True(o.Done);
        Assert.Contains("a save the server never had", o.Message);
        Assert.Null(world.GameSaveSince());
        Assert.Equal(game, WorldSave.CommittedSave(_server.World));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.Dispose();
        if (Directory.Exists(_copies))
        {
            Directory.Delete(_copies, recursive: true);
        }
    }
}
