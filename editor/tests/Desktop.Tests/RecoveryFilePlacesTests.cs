using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The places of recovery files (RecoveryFile.Slot) when something is in their way: another world's file under this
/// one's name, a file gone, one that cannot be put aside, a lock that cannot be removed.
/// </summary>
[Collection("DataDir")]
public sealed class RecoveryFilePlacesTests
{
    /// <summary>A file left by a crash with the ground raised; its world's key.</summary>
    private static (string Path, string Key) LeftByACrash(RecoveryRun r)
    {
        using var world = WorldSession.Open(r.Dir);
        RaisedZone(world, 32, 32);
        RecoveryRun.Crash(world);
        return (Assert.Single(RecoveryRun.Files), HistoryFile.KeyOf(world));
    }

    // The names are short hashes of the keys: the key inside the file is what counts.
    [Fact]
    public void AnotherWorldsFileUnderThisOnesNameIsNotOffered()
    {
        using var r = new RecoveryRun();
        var (path, key) = LeftByACrash(r);
        string moved = Path.Combine(RecoveryFile.Folder, RecoveryFile.NameOf("another world") + "-1" + RecoveryFile.Extension);
        File.Move(path, moved);

        var (files, unreadable) = RecoveryFile.Find("another world");

        Assert.Empty(files);
        Assert.Empty(unreadable);
        // Left as it is, and let go.
        Assert.Equal([moved], Directory.GetFiles(RecoveryFile.Folder));
        Assert.Empty(RecoveryFile.Find(key).Files);
    }

    [Fact]
    public void AFileGoneMeanwhileIsNotTakenAndLeavesNoLock()
    {
        using var r = new RecoveryRun();
        var (path, _) = LeftByACrash(r);
        File.Delete(path);

        Assert.Null(RecoveryFile.Slot.Take(path));

        Assert.Empty(Directory.GetFiles(RecoveryFile.Folder));
    }

    [Fact]
    public void ADamagedFileThatCannotBePutAsideIsSaidWhereItIs()
    {
        using var r = new RecoveryRun();
        var (path, key) = LeftByACrash(r);
        File.WriteAllBytes(path, [1, 2, 3, 4, 5]);
        // The name it would be put aside under is taken by a folder.
        Directory.CreateDirectory(path + ".unreadable");

        var (files, unreadable) = RecoveryFile.Find(key);

        Assert.Empty(files);
        string said = Assert.Single(unreadable).English;
        Assert.EndsWith("It could not be put aside and is still at " + path + ".", said);
        Assert.Equal([1, 2, 3, 4, 5], File.ReadAllBytes(path));
    }

    [Fact]
    public void ALockThatCannotBeRemovedDoesNotHoldTheFile()
    {
        using var r = new RecoveryRun();
        var (path, _) = LeftByACrash(r);
        var slot = RecoveryFile.Slot.Take(path)!;
        string held = RecoveryFile.Slot.LockOf(path);
        File.Delete(held);
        Directory.CreateDirectory(held);

        slot.Dispose();

        Assert.True(File.Exists(path));
        Directory.Delete(held);
        using var next = RecoveryFile.Slot.Take(path);
        Assert.NotNull(next);
    }
}
