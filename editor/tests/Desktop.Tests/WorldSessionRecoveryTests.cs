using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Work kept against a crash brought back into the world opened again (WorldSession.Recover): on the save it was made on
/// everything is pending as it was, with its history; on one written since, what changed there too is asked about; and
/// nothing goes into the world before a save.
/// </summary>
[Collection("DataDir")]
public sealed class WorldSessionRecoveryTests
{
    [Fact]
    public void EveryKindOfChangeIsPendingAgainWithItsHistory()
    {
        using var r = new RecoveryRun();
        Vector3 rock;
        int deleted;
        float raised;
        using (var world = WorldSession.Open(r.Dir))
        {
            var s = RaisedZone(world, 32, 32);
            raised = s.Scene.Heights[32 * s.Scene.W + 32];
            DeleteFirstObject(s);
            deleted = Assert.Single(world.Edits.Deleted);
            rock = RecoveryRun.PlaceRock(s);
            world.Edits.SetReset(new ZoneReset(5, 5, true, false), true);
            RecoveryRun.Crash(world);
        }
        var files = Directory.GetFiles(r.Dir).ToDictionary(f => f, File.ReadAllBytes);

        using var again = WorldSession.Open(r.Dir);
        var kept = RecoveryRun.Left(again);
        Assert.Equal((3, (1, 1, 1, 1)), (kept.Header.Steps, kept.Header.Pending));
        var work = again.PrepareRecovery(kept);
        Assert.True(work.Same);
        Assert.Empty(work.Plan.Clashes);
        Assert.Equal((0, 0, 0, 0), again.Pending);
        var o = again.Recover(work, _ => throw new InvalidOperationException("nothing clashes"));

        Assert.True(o.Done, o.Message);
        Assert.Equal((1, 1, 1, 1), again.Pending);
        Assert.Equal(deleted, Assert.Single(again.Edits.Deleted));
        Assert.Equal(rock, Assert.Single(again.Edits.Added).Position);
        Assert.Equal(new ZoneReset(5, 5, true, false), Assert.Single(again.Edits.Resets));
        // Nothing was written.
        Assert.Equal(files.Keys.Order(), Directory.GetFiles(r.Dir).Order());
        Assert.All(files, f => Assert.Equal(f.Value, File.ReadAllBytes(f.Key)), throwIfEmpty: true);
        // The area has the ground, and its steps as they were: not saved, and not from an earlier session.
        var zone = Zone(again);
        Assert.Equal(raised, zone.Scene.Heights[32 * zone.Scene.W + 32], 3);
        Assert.Equal(3, zone.UndoList.Count);
        Assert.All(zone.UndoList, c => Assert.False(c.Applied || c.Earlier), throwIfEmpty: true);
        Assert.True(zone.Undo());
        Assert.True(zone.Undo());
        Assert.Equal((1, 0, 0, 1), again.Pending);
        Assert.True(zone.Redo());
        Assert.True(zone.Redo());
        // Saved like any other change.
        var saved = again.Save();
        Assert.True(saved.Done, saved.Message);
        Assert.True(r.HasRock(rock));
    }

    // A step undone before the crash can be redone after it; one saved before stays saved.
    [Fact]
    public void SavedAndUndoneStepsAreAsTheyWere()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            var s = RaisedZone(world, 32, 32);
            // Saved from the area, as Save to world does there: its steps are marked saved.
            Assert.True(s.Save().Saved);
            s.Shape(20, 20, Formula.Compile("2", []), 3, 0, "second");
            RecoveryRun.PlaceRock(s);
            Assert.True(s.Undo());
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.True(work.Same);
        Assert.Equal(1, work.Kept.Header.Steps);
        Assert.True(again.Recover(work, _ => true).Done);

        Assert.Equal((1, 0, 0, 0), again.Pending);
        var zone = Zone(again);
        Assert.Equal([true, false], zone.UndoList.Select(c => c.Applied));
        Assert.True(zone.Redo());
        Assert.Equal((1, 0, 1, 0), again.Pending);
    }

    // The game saved the world after the crash, an object the editor moved gone from it: asked about, and the steps are
    // marked as from before the world changed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnASaveTheGameMadeSinceClashesAreAskedAbout(bool keepMine)
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            TestScenes.MovedThenRemovedByTheGame(RaisedZone(world, 32, 32), r.Dir);
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.False(work.Same);
        Assert.Equal(ReplayClash.Removed, Assert.Single(work.Plan.Clashes).Kind);
        Assert.True(again.Recover(work, _ => keepMine).Done);

        Assert.Equal((1, 0, keepMine ? 1 : 0, 0), again.Pending);
        Assert.Equal(!keepMine, again.History == null);
        if (keepMine)
        {
            Assert.True(again.EarlierMayDiffer);
            Assert.All(Zone(again).UndoList, c => Assert.True(c.Earlier), throwIfEmpty: true);
        }
    }

    // The crash came between the save and the removal of what was kept: the world has it all already, nothing is made twice.
    [Fact]
    public void WhatTheSaveHadAlreadyIsNotAddedTwice()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            var s = Zone(world);
            DeleteFirstObject(s);
            RecoveryRun.PlaceRock(s);
            RecoveryRun.Crash(world);
            Assert.True(world.Save().Done);
        }

        using var again = WorldSession.Open(r.Dir);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.False(work.Same);
        var o = again.Recover(work, _ => true);

        Assert.True(o.Done);
        Assert.StartsWith("Your work is in the world already", o.Message);
        Assert.Equal((0, 0, 0, 0), again.Pending);
    }

    [Fact]
    public void NoLimitGroundComesBackAsItWas()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            LiftZone(world, 20);
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        Assert.True(again.Recover(again.PrepareRecovery(RecoveryRun.Left(again)), _ => true).Done);

        Assert.All(again.Edits.Get(0, 0)!.Lift, l => Assert.Equal(20, l, 3), throwIfEmpty: true);
    }

    // Something is being edited already: refused, and nothing of what is there is touched.
    [Fact]
    public void WorkIsNotBroughtBackOverOtherChanges()
    {
        using var r = new RecoveryRun();
        using (var world = WorldSession.Open(r.Dir))
        {
            RaisedZone(world, 32, 32);
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        again.Edits.SetReset(new ZoneReset(5, 5, true, false), true);

        Assert.False(again.Recover(work, _ => true).Done);
        Assert.Equal((0, 0, 0, 1), again.Pending);
    }

    // A live world: the game went on, so it is as on a changed save; Apply live sends what is back.
    [Fact]
    public async Task OnALiveWorldTheWorkWaitsForApplyLive()
    {
        using var r = new RecoveryRun();
        using var game = new FakeGame();
        // The same place both times, as a server or the player's game keeps its label: it is part of the world's key.
        string label = FakeGame.Label();
        using (var world = await OpenLive(game, label))
        {
            DeleteFirstObject(RaisedZone(world, 32, 32));
            RecoveryRun.Crash(world);
        }

        using var again = await OpenLive(game, label);
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.False(work.Same);
        Assert.Null(work.Kept.Header.Stamp);
        Assert.Empty(work.Plan.Clashes);
        Assert.True(again.Recover(work, _ => true).Done);

        Assert.Equal((1, 1, 0, 0), again.Pending);
        var o = await again.ApplyLive();
        Assert.True(o.Done, o.Message);
        Assert.Equal(0, again.Edits.ChangedZoneCount);
    }

    // Settled is what removes the file: a save that went through and changes thrown away raise it, a refused save does not.
    [Fact]
    public void ASaveAndADiscardSettleWhatWasPending()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        bool settled = false;
        world.Settled += () => settled = true;
        world.Edits.SetReset(new ZoneReset(5, 5, true, false), true);
        Assert.True(world.Save().Done);
        Assert.True(settled);

        settled = false;
        world.Edits.SetReset(new ZoneReset(5, 5, true, false), true);
        world.Discard();
        Assert.True(settled);

        settled = false;
        world.Edits.SetReset(new ZoneReset(5, 5, true, false), true);
        int other = world.World.Objects.First(o => MathF.Abs(o.Position.X) < 200 && MathF.Abs(o.Position.Z) < 200).Id;
        Assert.True(WorldWriter.Save(WorldSave.Load(r.Dir), [], [other], options: new WorldWriter.Options(KeepBase: true)).Saved);
        Assert.False(world.Save().Done);
        Assert.False(settled);
    }
}
