using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The copy of the world's folder made before the first save of a session (WorldSession.Save, SaveBackups): once, only
/// when there is something to save and Settings asks for it; when it cannot be made nothing is written, unless the user
/// chose to go without.
/// </summary>
[Collection("DataDir")]
public sealed class WorldSessionBackupTests : IDisposable
{
    private readonly RecoveryRun _run = new();
    private readonly int _kept = SaveBackups.Kept;

    public WorldSessionBackupTests() => SaveBackups.Kept = 2;

    /// <inheritdoc/>
    public void Dispose()
    {
        SaveBackups.Kept = _kept;
        _run.Dispose();
    }

    /// <summary>Something to save.</summary>
    private static void Change(WorldSession world, int zone) => world.Edits.SetReset(new ZoneReset(zone, 5, true, false), true);

    [Fact]
    public void OnlyTheFirstSaveOfASessionCopiesTheWorldAsItWas()
    {
        using var world = WorldSession.Open(_run.Dir);
        int number = world.World.SaveNumber;
        // Nothing to save: no copy.
        world.Save();
        Assert.Empty(Backups.Find(_run.Dir));

        Change(world, 5);
        var first = world.Save();
        Assert.True(first.Done, first.Message);
        var copy = Assert.Single(Backups.Find(_run.Dir));
        Assert.EndsWith(Said.Of("save.backup.made", Path.GetFileName(copy.Path)).English, first.Report.English);
        Assert.Equal(number, WorldSave.Load(copy.Path).SaveNumber);

        Change(world, 6);
        Assert.True(world.Save().Done);
        Assert.Single(Backups.Find(_run.Dir));
        // The next session makes its own.
        using var next = WorldSession.Open(_run.Dir);
        Change(next, 7);
        Assert.True(next.Save().Done);
        Assert.Equal(2, Backups.Find(_run.Dir).Count);
    }

    // Each download of a server's world is kept already: the working copy is not copied again before its first save.
    [Fact]
    public void AServersWorldIsNotCopiedAgain()
    {
        using var server = new StandInServer();
        var remote = new RemoteWorld("user@host:22", StandInServer.Folder, server.Connect, Path.Combine(_run.Data, "copies")) { Server = "box" };
        remote.Look();
        remote.Prepare(goOn: false);
        using var world = WorldSession.OpenRemote(remote);
        Change(world, 5);

        var o = world.SaveRemote(world.Save);

        Assert.True(o.Done, o.Message);
        Assert.Contains("_backup_server-", Assert.Single(Backups.Find(world.World.Directory)).Path);
    }

    // World settings are something to save as well: with nothing else waiting, the world is copied too.
    [Fact]
    public void ASaveOfWorldSettingsAloneCopiesTheWorld()
    {
        using var world = WorldSession.Open(_run.Dir);
        Assert.True(world.ChangeSettings(SettingsEdit.None.With(new KeyEdit("nomap", "nomap", Setting: true)), Said.Raw("nomap")));

        var o = world.Save();

        Assert.True(o.Done, o.Message);
        var copy = Assert.Single(Backups.Find(_run.Dir));
        Assert.DoesNotContain("nomap", WorldSave.Load(copy.Path).StartingGlobalKeys);
        Assert.Contains("nomap", WorldSave.Load(_run.Dir).StartingGlobalKeys);
    }

    // Generating zones writes into the world too: with no change waiting, it is copied first all the same.
    [Fact]
    public void GeneratingZonesAloneCopiesTheWorld()
    {
        Fixtures.UseLocations();
        using var world = WorldSession.Open(_run.Dir);
        int number = world.World.SaveNumber;
        var plan = world.PlanZones([(6, 6)]);
        Assert.Single(plan.Zones);
        Assert.Equal((0, 0, 0, 0), world.Pending);

        var o = world.Save(plan);

        Assert.True(o.Done, o.Message);
        var copy = Assert.Single(Backups.Find(_run.Dir));
        Assert.EndsWith(Said.Of("save.backup.made", Path.GetFileName(copy.Path)).English, o.Report.English);
        Assert.Equal(number, WorldSave.Load(copy.Path).SaveNumber);
        Assert.DoesNotContain(((short)6, (short)6), WorldSave.Load(copy.Path).Zones!.Generated);
        Assert.Contains(((short)6, (short)6), WorldSave.Load(_run.Dir).Zones!.Generated);
    }

    [Fact]
    public void TurnedOffNoneIsMade()
    {
        SaveBackups.Kept = 0;
        using var world = WorldSession.Open(_run.Dir);
        Change(world, 5);

        Assert.True(world.Save().Done);

        Assert.Empty(Backups.Find(_run.Dir));
    }

    [Fact]
    public void WhenItCannotBeMadeNothingIsWrittenUntilToldToGoWithout()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
        {
            return;
        }
        using var world = WorldSession.Open(_run.Dir);
        Change(world, 5);
        var before = Directory.GetFiles(_run.Dir).ToDictionary(f => f, File.ReadAllBytes);
        string parent = Path.GetDirectoryName(_run.Dir)!;
        File.SetUnixFileMode(parent, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var o = world.Save();
            Assert.True(o is { Done: false, NoBackup: true }, o.Message);
            Assert.StartsWith("Nothing was saved", o.Message);
            Assert.Equal(before.Keys.Order(), Directory.GetFiles(_run.Dir).Order());
            Assert.All(before, f => Assert.Equal(f.Value, File.ReadAllBytes(f.Key)), throwIfEmpty: true);
            Assert.Equal((0, 0, 0, 1), world.Pending);

            world.WithoutBackup = true;
            Assert.True(world.Save().Done);
        }
        finally
        {
            File.SetUnixFileMode(parent, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        Assert.Empty(Backups.Find(_run.Dir));
    }
}
