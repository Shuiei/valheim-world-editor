using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The world's settings among the work kept against a crash (WorldSession.TakeRecovery and Recover): what was not saved
/// waits again, against the save as it is now, and what was saved stays as it is.
/// </summary>
[Collection("DataDir")]
public sealed class WorldSessionSettingsRecoveryTests
{
    /// <summary>Sets a key of the world, or takes it away (no line), as the page does.</summary>
    private static void Set(WorldSession world, string name, string? line, bool setting) =>
        Assert.True(world.ChangeSettings(world.Edits.Settings.With(new KeyEdit(name, line, setting)), Said.Raw(name)));

    [Fact]
    public void SettingsAloneAreKeptAndWaitAgain()
    {
        using var r = new RecoveryRun();
        double time;
        using (var world = WorldSession.Open(r.Dir))
        {
            Set(world, "nomap", "nomap", setting: true);
            Set(world, "defeated_eikthyr", "defeated_eikthyr", setting: false);
            time = world.SettingsRead!.Time + 1800;
            Assert.True(world.ChangeSettings(world.Edits.Settings.At(time), Said.Raw("time")));
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        var kept = RecoveryRun.Left(again);
        Assert.Equal(new PendingChanges(0, 0, 0, 0, 3), kept.Header.Pending);
        var work = again.PrepareRecovery(kept);
        Assert.True(work.Same);
        var o = again.Recover(work, _ => throw new InvalidOperationException("nothing clashes"));

        Assert.True(o.Done, o.Message);
        Assert.Contains("World settings changed: 3.", o.Report.English);
        Assert.Equal(new PendingChanges(0, 0, 0, 0, 3), again.Pending);
        Assert.Contains("nomap", again.Settings!.Starting);
        Assert.Contains("defeated_eikthyr", again.Settings.Loaded);
        Assert.Equal(time, again.Settings.Time);
        // Not in the world before a save, and in it after.
        Assert.DoesNotContain("nomap", WorldSave.Load(r.Dir).StartingGlobalKeys);
        Assert.True(again.Save().Done);
        var saved = WorldSave.Load(r.Dir);
        Assert.Contains("nomap", saved.StartingGlobalKeys);
        Assert.Contains("defeated_eikthyr", saved.Zones!.GlobalKeys);
        Assert.Equal(time, saved.Zones.NetTime);
    }

    // One setting saved, then taken back, and another changed: against the save made, both wait, and nothing else does.
    [Fact]
    public void WhatWasSavedBeforeTheCrashIsNotWaitingAgain()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            Set(world, "nomap", "nomap", setting: true);
            Set(world, "noportals", "noportals", setting: true);
            Assert.True(world.Save().Done);
            Assert.False(world.Pending.Any);
            // The save has it: taken away again.
            Assert.NotNull(world.UndoSettings());
            Set(world, "defeated_eikthyr", "defeated_eikthyr", setting: false);
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.True(work.Same);
        Assert.True(again.Recover(work, _ => true).Done);

        Assert.Equal(["defeated_eikthyr", "noportals"], again.Edits.Settings.Keys.Select(k => k.Name));
        Assert.True(again.Save().Done);
        var saved = WorldSave.Load(r.Dir);
        Assert.Contains("nomap", saved.StartingGlobalKeys);
        Assert.DoesNotContain("noportals", saved.StartingGlobalKeys);
        Assert.Contains("defeated_eikthyr", saved.Zones!.GlobalKeys);
    }

    // The crash came between the save and the removal of what was kept: the world has the settings already.
    [Fact]
    public void SettingsTheSaveHasAlreadyAreNotWaiting()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            Set(world, "nomap", "nomap", setting: true);
            RecoveryRun.Crash(world);
            Assert.True(world.Save().Done);
        }

        using var again = WorldSession.Open(r.Dir);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.False(work.Same);
        var o = again.Recover(work, _ => true);

        Assert.True(o.Done, o.Message);
        Assert.False(again.Pending.Any);
        Assert.Contains("already", o.Report.English);
    }

    [Fact]
    public void WithTheGroundEachIsAsItWas()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            RaisedZone(world, 32, 32);
            Set(world, "nomap", "nomap", setting: true);
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        Assert.True(again.Recover(again.PrepareRecovery(RecoveryRun.Left(again)), _ => true).Done);

        Assert.Equal(new PendingChanges(1, 0, 0, 0, 1), again.Pending);
        Assert.Single(Zone(again).UndoList);
    }
}
