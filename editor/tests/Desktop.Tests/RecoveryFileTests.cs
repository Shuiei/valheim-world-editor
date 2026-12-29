using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The files work is kept in against a crash (RecoveryFile): one that is damaged, cut short or written by a newer editor
/// is said and never read as something else; two editors never offer or take each other's; what a crash leaves beside
/// them is cleared away.
/// </summary>
[Collection("DataDir")]
public sealed class RecoveryFileTests
{
    /// <summary>A file left by a crash with the ground raised, an object deleted and one placed; its world's key.</summary>
    private static (string Path, string Key) LeftByACrash(RecoveryRun r)
    {
        using var world = WorldSession.Open(r.Dir);
        var s = RaisedZone(world, 32, 32);
        DeleteFirstObject(s);
        RecoveryRun.PlaceRock(s);
        RecoveryRun.Crash(world);
        return (Assert.Single(RecoveryRun.Files), HistoryFile.KeyOf(world));
    }

    [Fact]
    public void AFileCutShortAnywhereIsUnreadableNotHalfRead()
    {
        using var r = new RecoveryRun();
        var (path, _) = LeftByACrash(r);
        byte[] raw = HistoryFileSetup.Unzip(path);
        using var world = WorldSession.Open(r.Dir);

        for (int length = 0; length < raw.Length; length += Math.Max(1, raw.Length / 60))
        {
            HistoryFileSetup.Zip(path, raw[..length]);
            using var from = File.OpenRead(path);
            var ex = Assert.ThrowsAny<Exception>(() => RecoveryFile.Read(from, world.RecoveryFit()));
            Assert.True(RecoveryFile.Unreadable(ex), $"{length}: {ex}");
        }
    }

    [Fact]
    public void ADamagedFileIsPutAsideAndSaidOnce()
    {
        using var r = new RecoveryRun();
        var (path, key) = LeftByACrash(r);
        File.WriteAllBytes(path, [1, 2, 3, 4, 5]);

        var (files, unreadable) = RecoveryFile.Find(key);

        Assert.Empty(files);
        Assert.Contains(path + ".unreadable", Assert.Single(unreadable).English);
        Assert.Equal([1, 2, 3, 4, 5], File.ReadAllBytes(path + ".unreadable"));
        (files, unreadable) = RecoveryFile.Find(key);
        Assert.Empty(files);
        Assert.Empty(unreadable);
    }

    [Fact]
    public void ADamagedFileThatCannotBePutAsideIsSaidToBeWhereItIs()
    {
        using var r = new RecoveryRun();
        var (path, key) = LeftByACrash(r);
        File.WriteAllBytes(path, [1, 2, 3, 4, 5]);
        // The name it would be put aside under is taken by a folder.
        Directory.CreateDirectory(path + ".unreadable");

        var (files, unreadable) = RecoveryFile.Find(key);

        Assert.Empty(files);
        Assert.EndsWith("It could not be put aside and is still at " + path + ".", Assert.Single(unreadable).English);
        Assert.Equal([1, 2, 3, 4, 5], File.ReadAllBytes(path));
    }

    [Fact]
    public void AFileOfANewerEditorIsLeftForIt()
    {
        using var r = new RecoveryRun();
        var (path, key) = LeftByACrash(r);
        byte[] raw = HistoryFileSetup.Unzip(path);
        BitConverter.GetBytes(RecoveryFile.Version + 1).CopyTo(raw, sizeof(int));
        HistoryFileSetup.Zip(path, raw);
        byte[] before = File.ReadAllBytes(path);

        var (files, unreadable) = RecoveryFile.Find(key);

        Assert.Empty(files);
        Assert.Equal(Said.Of("recovery.newer", path).English, Assert.Single(unreadable).English);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    // Of two editors open at once, neither is offered what the other is keeping; once that one is gone, it is.
    [Fact]
    public void AFileInUseIsNotOffered()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        RaisedZone(world, 32, 32);
        string key = HistoryFile.KeyOf(world);
        var slot = RecoveryFile.Slot.New(key);
        using (var s = world.TakeRecovery(new RecoveryFile.Cache()))
        {
            slot.Write(s);
        }

        Assert.Empty(RecoveryFile.Find(key).Files);
        Assert.Null(RecoveryFile.Slot.Take(slot.Path));
        Assert.True(File.Exists(slot.Path) && File.Exists(RecoveryFile.Slot.LockOf(slot.Path)));

        slot.Dispose();
        var left = Assert.Single(RecoveryFile.Find(key).Files);
        Assert.Equal(slot.Path, left.Slot.Path);
        // Offered to one of them only.
        Assert.Empty(RecoveryFile.Find(key).Files);
        left.Slot.Dispose();
    }

    [Fact]
    public void TheLastWrittenIsOfferedFirstAndOtherWorldsAreNot()
    {
        using var r = new RecoveryRun();
        using var other = new TempWorld();
        using (var world = WorldSession.Open(other.Dir))
        {
            RaisedZone(world, 32, 32);
            RecoveryRun.Crash(world);
        }
        using var mine = WorldSession.Open(r.Dir);
        var s = RaisedZone(mine, 32, 32);
        RecoveryRun.Crash(mine);
        DeleteFirstObject(s);
        RecoveryRun.Crash(mine);

        var files = RecoveryFile.Find(HistoryFile.KeyOf(mine)).Files;

        Assert.Equal([2, 1], files.Select(f => f.Header.Steps));
        files.ForEach(f => f.Slot.Dispose());
        Assert.Equal(3, RecoveryRun.Files.Length);
    }

    [Fact]
    public void WhatACrashLeavesBesideIsClearedAway()
    {
        using var r = new RecoveryRun();
        var (path, key) = LeftByACrash(r);
        // Killed while writing the file anew, and another editor killed before it had anything to keep.
        File.WriteAllText(RecoveryFile.Slot.LockOf(path), "");
        File.WriteAllText(path + ".new", "half");
        string none = Path.Combine(RecoveryFile.Folder, RecoveryFile.NameOf(key) + "-none" + RecoveryFile.Extension);
        File.WriteAllText(RecoveryFile.Slot.LockOf(none), "");
        File.WriteAllText(none + ".new", "half");

        var left = Assert.Single(RecoveryFile.Find(key).Files);
        left.Slot.Dispose();

        Assert.Equal([path], Directory.GetFiles(RecoveryFile.Folder));
    }

    // The disk is full, as it were: the file written before stays whole.
    [Fact]
    public void AWriteThatFailsLeavesTheFileThereWas()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        RaisedZone(world, 32, 32);
        using var slot = RecoveryFile.Slot.New(HistoryFile.KeyOf(world));
        var cache = new RecoveryFile.Cache();
        using (var s = world.TakeRecovery(cache))
        {
            slot.Write(s);
        }
        byte[] before = File.ReadAllBytes(slot.Path);
        Directory.CreateDirectory(slot.Path + ".new");

        using (var s = world.TakeRecovery(cache))
        {
            Assert.Throws<UnauthorizedAccessException>(() => slot.Write(s));
        }

        Assert.Equal(before, File.ReadAllBytes(slot.Path));
    }

    // Saved while the file was being written, and the world left: the write that ends after does not put it back.
    [Fact]
    public void AFileNotWantedAnyMoreIsNotPutBack()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        RaisedZone(world, 32, 32);
        var slot = RecoveryFile.Slot.New(HistoryFile.KeyOf(world));
        slot.Delete();
        slot.Dispose();

        using var s = world.TakeRecovery(new RecoveryFile.Cache());
        slot.Write(s);

        Assert.Empty(Directory.GetFiles(RecoveryFile.Folder));
    }

    // A long history: the newest steps are kept, and all that is pending.
    [Fact]
    public void OnlyTheNewestStepsOfALongHistoryAreKept()
    {
        using var r = new RecoveryRun();
        long most = RecoveryFile.StepBytes;
        try
        {
            using (var world = WorldSession.Open(r.Dir))
            {
                var s = RaisedZone(world, 32, 32);
                RecoveryRun.PlaceRock(s);
                RecoveryFile.StepBytes = s.UndoList[^1].Bytes;
                RecoveryRun.Crash(world);
            }
            using var again = WorldSession.Open(r.Dir);
            var kept = RecoveryRun.Left(again);

            Assert.Equal("Place", Assert.Single(kept.History.Undo).Label);
            Assert.True(again.Recover(again.PrepareRecovery(kept), _ => true).Done);
            Assert.Equal((1, 0, 1, 0), again.Pending);
        }
        finally
        {
            RecoveryFile.StepBytes = most;
        }
    }

    // A removal keeps the step it took out, in the redo list too: redone after the crash, it takes that one out again.
    [Fact]
    public void ARemovalUndoneBeforeTheCrashFindsItsStepAgain()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            var s = RaisedZone(world, 32, 32);
            RecoveryRun.PlaceRock(s);
            s.RemoveChange(s.UndoList[0]);
            Assert.True(s.Undo());
            RecoveryRun.Crash(world);
        }
        using var again = WorldSession.Open(r.Dir);

        var history = RecoveryRun.Left(again).History;

        Assert.Same(history.Undo[0], Assert.Single(history.Redo).RevertOf);
        Assert.False(history.Undo[0].Removed);
    }
}
