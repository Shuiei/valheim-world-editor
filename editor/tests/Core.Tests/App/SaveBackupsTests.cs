using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The copy of a world's folder made before its first save of a session (SaveBackups): whole and opened as a world, listed
/// by Back to a backup, the newest few kept; one that cannot be made leaves nothing behind; and nothing is ever deleted
/// but a copy the editor made and nobody touched since.
/// </summary>
[Collection("DataDir")]
public sealed class SaveBackupsTests : AppSettingsTestBase
{
    /// <summary>The folders beside the world, without the world itself: their names, in order.</summary>
    private static List<string> Beside(TempWorld w) =>
        [.. Directory.GetDirectories(Path.GetDirectoryName(w.Dir)!).Where(d => d != w.Dir).Select(d => Path.GetFileName(d)).Order(StringComparer.Ordinal)];

    [Fact]
    public void TheCopyIsWholeAndListedAsTheEditors()
    {
        using var w = new TempWorld();

        string copy = SaveBackups.Make(w.Dir, 2);

        Assert.StartsWith(w.Dir + "_backup_terraineditor-", copy);
        Assert.Equal(Directory.GetFiles(w.Dir).Select(f => Path.GetFileName(f)).Order(), Directory.GetFiles(copy).Select(f => Path.GetFileName(f)).Order());
        Assert.All(Directory.GetFiles(w.Dir), f => Assert.Equal(File.ReadAllBytes(f), File.ReadAllBytes(Path.Combine(copy, Path.GetFileName(f)))), throwIfEmpty: true);
        Assert.Equal(w.Load().ObjectCount, WorldSave.Load(copy).ObjectCount);
        var listed = Assert.Single(Backups.Find(w.Dir));
        Assert.Equal((copy, "editor"), (listed.Path, listed.Kind));
    }

    [Fact]
    public void OnlyTheNewestAreKept()
    {
        using var w = new TempWorld();
        string first = SaveBackups.Make(w.Dir, 2), second = SaveBackups.Make(w.Dir, 2), third = SaveBackups.Make(w.Dir, 2);

        Assert.False(Directory.Exists(first));
        Assert.True(Directory.Exists(second) && Directory.Exists(third));
        // Fewer asked for since: the others go with the next copy, which always stays.
        string last = SaveBackups.Make(w.Dir, 0);
        Assert.Equal([Path.GetFileName(last)], Beside(w));
    }

    [Fact]
    public void AnotherWorldsCopiesAreNotCounted()
    {
        using var w = new TempWorld();
        string other = w.Dir + "2";
        TempWorld.CopyDir(w.Dir, other);
        string theirs = SaveBackups.Make(other, 1);

        SaveBackups.Make(w.Dir, 1);
        SaveBackups.Make(w.Dir, 1);

        Assert.True(Directory.Exists(theirs));
        Assert.Single(SaveBackups.Recorded(), c => c.World == Places.FolderKey(w.Dir));
    }

    // What the editor did not write down as its own stays, whatever its name: an older editor's copy, one made by hand.
    [Fact]
    public void ACopyTheEditorDidNotRecordIsNeverDeleted()
    {
        using var w = new TempWorld();
        string old = w.Dir + "_backup_terraineditor-20250101-120000";
        TempWorld.CopyDir(w.Dir, old);

        SaveBackups.Make(w.Dir, 1);
        SaveBackups.Make(w.Dir, 1);

        Assert.Equal(Directory.GetFiles(w.Dir).Length, Directory.GetFiles(old).Length);
        Assert.Equal(2, Beside(w).Count);
    }

    // A copy the user put something in, or played: not the editor's to delete any more.
    [Theory]
    [InlineData("notes.txt")]
    [InlineData("_main.2.db2")]
    public void ACopyChangedSinceIsNeverDeleted(string file)
    {
        using var w = new TempWorld();
        string touched = SaveBackups.Make(w.Dir, 1);
        File.AppendAllText(Path.Combine(touched, file), "mine");

        SaveBackups.Make(w.Dir, 1);

        Assert.True(File.Exists(Path.Combine(touched, file)));
        Assert.Equal(Directory.GetFiles(w.Dir).Length, Directory.GetFiles(touched).Count(f => Path.GetFileName(f) != "notes.txt"));
        Assert.DoesNotContain(SaveBackups.Recorded(), c => c.Path == touched);
    }

    [Fact]
    public void ACopyHoldingAFolderIsNeverDeleted()
    {
        using var w = new TempWorld();
        string touched = SaveBackups.Make(w.Dir, 1);
        Directory.CreateDirectory(Path.Combine(touched, "kept"));

        SaveBackups.Make(w.Dir, 1);

        Assert.True(Directory.Exists(Path.Combine(touched, "kept")));
        Assert.Equal(Directory.GetFiles(w.Dir).Length, Directory.GetFiles(touched).Length);
    }

    // The record is a file anyone can write: an entry naming the world itself, or a folder elsewhere, deletes nothing.
    [Fact]
    public void ARecordNamingAnotherFolderDeletesNothing()
    {
        using var w = new TempWorld();
        string elsewhere = Path.Combine(Data, Path.GetFileName(w.Dir) + "_backup_terraineditor-20250101-120000");
        TempWorld.CopyDir(w.Dir, elsewhere);
        var files = Directory.GetFiles(w.Dir).ToDictionary(f => Path.GetFileName(f), f => new FileInfo(f).Length);

        Assert.False(SaveBackups.IsOurs(new SaveBackups.Copy(Places.FolderKey(w.Dir), w.Dir, files), w.Dir));
        Assert.False(SaveBackups.IsOurs(new SaveBackups.Copy(Places.FolderKey(w.Dir), elsewhere, files), w.Dir));
        string copy = SaveBackups.Make(w.Dir, 1);
        Assert.True(SaveBackups.IsOurs(SaveBackups.Recorded().Single(c => c.Path == copy), w.Dir));
    }

    [Fact]
    public void ALinkInACopysPlaceIsNotFollowed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs rights on Windows");
        using var w = new TempWorld();
        string copy = SaveBackups.Make(w.Dir, 1);
        string moved = Path.Combine(Data, "moved");
        TempWorld.CopyDir(copy, moved);
        Directory.Delete(copy, true);
        Directory.CreateSymbolicLink(copy, moved);

        SaveBackups.Make(w.Dir, 1);

        Assert.Equal(Directory.GetFiles(w.Dir).Length, Directory.GetFiles(moved).Length);
        Directory.Delete(copy);
    }

    [Fact]
    public void ACopyCutShortByACrashGoesWithTheNext()
    {
        using var w = new TempWorld();
        string copy = SaveBackups.Make(w.Dir, 3);
        // As a crash in the middle leaves it: under its unfinished name, its last file cut short.
        string partial = copy + SaveBackups.Unfinished;
        Directory.Move(copy, partial);
        string db = Path.Combine(partial, "_main.2.db2");
        File.WriteAllBytes(db, File.ReadAllBytes(db)[..100]);
        File.WriteAllText(SaveBackups.RecordPath, File.ReadAllText(SaveBackups.RecordPath).Replace(Path.GetFileName(copy), Path.GetFileName(partial), StringComparison.Ordinal));
        // Not offered as a backup meanwhile.
        Assert.Empty(Backups.Find(w.Dir));

        string next = SaveBackups.Make(w.Dir, 3);

        Assert.Equal([Path.GetFileName(next)], Beside(w));
        Assert.Equal(next, Assert.Single(SaveBackups.Recorded()).Path);
    }

    // The place cannot be written: said by the exception, and nothing is left of the copy nor in the record.
    [Fact]
    public void ACopyThatCannotBeMadeLeavesNothing()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
        {
            return;
        }
        using var w = new TempWorld();
        string parent = Path.GetDirectoryName(w.Dir)!;
        File.SetUnixFileMode(parent, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => SaveBackups.Make(w.Dir, 2));
        }
        finally
        {
            LockedFolders.Unlock(parent);
        }
        Assert.Empty(Beside(w));
        Assert.Empty(SaveBackups.Recorded());
    }

    // One file that cannot be read stops the copy half way: the files copied before it are cleared away.
    [Fact]
    public void ACopyThatFailsHalfWayIsClearedAway()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
        {
            return;
        }
        using var w = new TempWorld();
        string kept = SaveBackups.Make(w.Dir, 1);
        File.SetUnixFileMode(Path.Combine(w.Dir, "_main.2.db2"), UnixFileMode.None);

        Assert.Throws<UnauthorizedAccessException>(() => SaveBackups.Make(w.Dir, 1));

        // The one made before is still there: the oldest go only once the new one is whole.
        Assert.Equal([Path.GetFileName(kept)], Beside(w));
        Assert.Equal(kept, Assert.Single(SaveBackups.Recorded()).Path);
    }

    // A record that cannot be read names no copy: none is deleted, and new ones are made as ever.
    [Fact]
    public void ADamagedRecordLeavesTheCopiesThere()
    {
        using var w = new TempWorld();
        string before = SaveBackups.Make(w.Dir, 1);
        File.WriteAllText(SaveBackups.RecordPath, "{ not a list");

        string after = SaveBackups.Make(w.Dir, 1);

        Assert.True(Directory.Exists(before) && Directory.Exists(after));
        Assert.Equal(after, Assert.Single(SaveBackups.Recorded()).Path);
    }

    [Fact]
    public void TheSettingsKeepTwoCopiesUntilToldOtherwise()
    {
        Assert.Equal(2, new AppSettings().BackupsToKeep);
        Assert.Equal(5, new AppSettings { BackupsKept = 5 }.BackupsToKeep);
        Assert.Equal(0, new AppSettings { BackupBeforeSave = false, BackupsKept = 5 }.BackupsToKeep);
        Assert.Equal(1, new AppSettings { BackupsKept = 0 }.BackupsToKeep);
    }

    [Fact]
    public void AWorldThatIsADrivesRootHasNoRoomBesideIt()
    {
        string root = Path.GetPathRoot(Path.GetTempPath())!;
        Assert.Equal($"{root} has no folder beside it.", Assert.Throws<IOException>(() => SaveBackups.Make(root, 1)).Message);
    }

    [Fact]
    public void ACopyThereIsNoRoomForIsRefused()
    {
        // Two copies' worth: no drive has two exabytes free.
        var ex = Assert.Throws<IOException>(() => PrivateMember.Call(typeof(SaveBackups), "NeedRoom", null, Data, 1L << 60));
        // What is asked for, in megabytes (however the language groups the digits).
        Assert.Contains("2199023255552", new string([.. ex.Message.Where(char.IsAsciiDigit)]), StringComparison.Ordinal);
    }

    [Fact]
    public void ADriveThatDoesNotSayItsRoomIsTried()
    {
        using var log = Log.Listen();
        // No path at all: there is no drive to ask.
        PrivateMember.Call(typeof(SaveBackups), "NeedRoom", null, "", 1L << 60);
        Assert.Contains(log.Lines, l => l.Contains("asking how much room is left for a world's backup", StringComparison.Ordinal));
    }

    [Fact]
    public void ARecordOfNothingNamesNoCopy()
    {
        Assert.Empty(SaveBackups.Recorded());
        File.WriteAllText(SaveBackups.RecordPath, "null");
        Assert.Empty(SaveBackups.Recorded());
    }
}
