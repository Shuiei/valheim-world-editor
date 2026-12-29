using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// When work is kept against a crash (RecoveryKeeper): once the editing pauses, or has gone on for a while, never during
/// a stroke; the file goes when nothing waits any more; a write that fails is said once and tried again.
/// </summary>
[Collection("DataDir")]
public sealed class RecoveryKeeperTests
{
    /// <summary>A keeper of a world whose ground is raised, with what it asks answered by the test.</summary>
    private sealed class Run : IDisposable
    {
        private readonly RecoveryRun _files = new();
        private readonly WorldSession _world;

        public bool Busy { get; set; }
        public bool Waiting { get; set; } = true;
        public int Version { get; set; } = 1;
        public Exception? Fails { get; set; }
        public List<string> Said { get; } = [];
        public int Taken { get; private set; }
        public RecoveryKeeper Keeper { get; }
        public DateTime Start { get; } = DateTime.Now;

        public Run()
        {
            _world = WorldSession.Open(_files.Dir);
            RaisedZone(_world, 32, 32);
            Keeper = new RecoveryKeeper(new RecoveryKeeper.Source(HistoryFile.KeyOf(_world), () => Busy, () => Waiting, () => Version, cache =>
            {
                Taken++;
                return Fails != null ? throw Fails : _world.TakeRecovery(cache);
            }), s => Said.Add(s.English));
        }

        /// <summary>One look, so many seconds after the start, and what it writes written.</summary>
        public async Task At(double seconds)
        {
            Keeper.Tick(Start.AddSeconds(seconds));
            await Keeper.Writing;
        }

        /// <summary>A snapshot is written, after a pause.</summary>
        public async Task Kept()
        {
            await At(0);
            await At(2);
            Assert.Single(RecoveryRun.Files);
        }

        public void Dispose()
        {
            Keeper.Leave();
            _world.Dispose();
            _files.Dispose();
        }
    }

    [Fact]
    public async Task ItIsWrittenOnceTheEditingPauses()
    {
        using var r = new Run();
        await r.At(0);
        r.Version++;
        await r.At(0.9);
        await r.At(1.8);
        Assert.Equal(0, r.Taken);
        await r.At(2);
        Assert.Equal(1, r.Taken);
        Assert.Single(RecoveryRun.Files);
        // Nothing changed since: nothing is taken again, however long it goes on.
        await r.At(1000);
        Assert.Equal(1, r.Taken);
        r.Version++;
        await r.At(2000);
        await r.At(2002);
        Assert.Equal(2, r.Taken);
        Assert.Single(RecoveryRun.Files);
    }

    [Fact]
    public async Task EditingThatGoesOnIsKeptAfterAWhile()
    {
        using var r = new Run();
        for (double t = 0; t < RecoveryKeeper.AtMost.TotalSeconds; t += 0.5)
        {
            r.Version++;
            await r.At(t);
        }
        Assert.Equal(0, r.Taken);
        r.Version++;
        await r.At(RecoveryKeeper.AtMost.TotalSeconds);
        Assert.Equal(1, r.Taken);
    }

    [Fact]
    public async Task NothingIsTakenDuringAStroke()
    {
        using var r = new Run { Busy = true };
        await r.At(0);
        await r.At(100);
        Assert.Equal(0, r.Taken);
        r.Busy = false;
        await r.At(101);
        await r.At(103);
        Assert.Equal(1, r.Taken);
    }

    // Undone down to the saved world: the file goes, without a save.
    [Fact]
    public async Task TheFileGoesWhenNothingWaitsAnyMore()
    {
        using var r = new Run();
        await r.Kept();
        r.Waiting = false;
        r.Version++;
        await r.At(1000);
        await r.At(1002);
        Assert.Empty(RecoveryRun.Files);
        Assert.Equal(1, r.Taken);
    }

    [Fact]
    public async Task AFailureIsSaidOnceAndTriedAgain()
    {
        using var r = new Run { Fails = new IOException("No space left on device") };
        await r.At(0);
        await r.At(2);
        Assert.Equal(Said.Of("recovery.cannotKeep", "No space left on device").English, Assert.Single(r.Said));
        await r.At(10);
        Assert.Equal(1, r.Taken);
        await r.At(40);
        await r.At(42);
        Assert.Equal(2, r.Taken);
        Assert.Single(r.Said);
        r.Fails = null;
        await r.At(1000);
        await r.At(1002);
        Assert.Single(RecoveryRun.Files);
    }

    [Fact]
    public async Task LeavingRemovesTheFileAndEndingWithoutAskingKeepsIt()
    {
        using (var left = new Run())
        {
            await left.Kept();
            left.Keeper.Leave();
            Assert.Empty(Directory.GetFiles(RecoveryFile.Folder));
        }
        using var ended = new Run();
        // Before the first look: written now.
        ended.Keeper.KeepAndLeave();
        Assert.Equal(1, ended.Taken);
        Assert.Single(RecoveryRun.Files);
        // And let go: the next editor is offered it.
        Assert.False(File.Exists(RecoveryFile.Slot.LockOf(RecoveryRun.Files[0])));
    }
}
