using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The keeper of unsaved work (RecoveryKeeper) when its file cannot be written or deleted, when it goes on with an
/// earlier session's file, and when the app ends.
/// </summary>
[Collection("DataDir")]
public sealed class RecoveryKeeperFailuresTests : IDisposable
{
    private readonly RecoveryRun _files = new();
    private readonly WorldSession _world;
    private readonly RecoveryKeeper _keeper;
    private readonly DateTime _start = DateTime.Now;
    private readonly List<string> _said = [];
    private Exception? _fails;
    private int _version = 1, _taken;

    public RecoveryKeeperFailuresTests()
    {
        _world = WorldSession.Open(_files.Dir);
        RaisedZone(_world, 32, 32);
        _keeper = new RecoveryKeeper(new RecoveryKeeper.Source(HistoryFile.KeyOf(_world), () => false, () => true, () => _version, cache =>
        {
            _taken++;
            return _fails != null ? throw _fails : _world.TakeRecovery(cache);
        }), s => _said.Add(s.English));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _keeper.Leave();
        _world.Dispose();
        _files.Dispose();
    }

    /// <summary>Two looks, a pause apart, so many seconds after the start, and what they write written.</summary>
    private async Task LookFrom(double seconds)
    {
        _keeper.Tick(_start.AddSeconds(seconds));
        await _keeper.Writing;
        _keeper.Tick(_start.AddSeconds(seconds + 2));
        await _keeper.Writing;
    }

    [Fact]
    public async Task AWriteThatFailsIsSaidAndTriedAgain()
    {
        await LookFrom(0);
        string path = Assert.Single(RecoveryRun.Files);
        // A folder where the file is written anew.
        Directory.CreateDirectory(path + ".new");
        _version++;
        await LookFrom(1000);
        Assert.Equal((2, 1), (_taken, _said.Count));
        Directory.Delete(path + ".new");

        // Nothing was edited since: it is written all the same.
        await LookFrom(2000);

        Assert.Equal((3, 1), (_taken, _said.Count));
        Assert.Equal([path], RecoveryRun.Files);
    }

    [Fact]
    public async Task WhatWasSavedAndIsNotAnyMoreIsKeptAgain()
    {
        await LookFrom(0);
        await LookFrom(1000);
        Assert.Equal(1, _taken);

        _keeper.LookAgain();
        await LookFrom(2000);

        Assert.Equal(2, _taken);
    }

    [Fact]
    public async Task ItGoesOnWithTheFileOfAnEarlierSession()
    {
        await LookFrom(0);
        string own = Assert.Single(RecoveryRun.Files);
        RecoveryRun.Crash(_world);
        var left = Assert.Single(RecoveryFile.Find(HistoryFile.KeyOf(_world)).Files);

        _keeper.Adopt(left.Slot);

        // Its own goes, with its lock; the earlier one stays until the next write.
        Assert.False(File.Exists(own) || File.Exists(RecoveryFile.Slot.LockOf(own)));
        Assert.Equal([left.Slot.Path], RecoveryRun.Files);
        await LookFrom(1000);
        Assert.Equal(2, _taken);
        Assert.Equal([left.Slot.Path], RecoveryRun.Files);
    }

    [Fact]
    public async Task AFileThatCannotBeDeletedDoesNotStopTheWorldFromClosing()
    {
        await LookFrom(0);
        string path = Assert.Single(RecoveryRun.Files);
        File.Delete(path);
        Directory.CreateDirectory(path);

        _keeper.Leave();

        Assert.True(Directory.Exists(path));
        Assert.False(File.Exists(RecoveryFile.Slot.LockOf(path)));
    }

    [Fact]
    public async Task TheFileWrittenBeforeStaysWhenTheAppEndsAndItCannotBeWrittenAgain()
    {
        await LookFrom(0);
        string path = Assert.Single(RecoveryRun.Files);
        byte[] before = File.ReadAllBytes(path);
        _fails = new IOException("No space left on device");

        _keeper.KeepAndLeave();
        // Told to end twice: nothing more is taken.
        _keeper.KeepAndLeave();

        Assert.Equal(2, _taken);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.False(File.Exists(RecoveryFile.Slot.LockOf(path)));
    }
}
