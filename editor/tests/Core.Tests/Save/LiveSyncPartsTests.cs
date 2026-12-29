using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A very large change sent to the game in parts (LiveSync.Parts): a zone's objects together, what is made with what it
/// replaces, and a part that fails leaving the ones before it done and the rest to send.
/// </summary>
[Collection("Timed answers")]
public class LiveSyncPartsTests
{
    /// <summary>
    /// Adds a birch in the middle of each of these zones along x; their ids (-1, -2...).
    /// </summary>
    private static int[] AddTrees(LiveSyncRig t, int zones)
    {
        t.Edits.AddObjects([.. Enumerable.Range(1, zones).Select(i => new NewObject(-i, t.Tree.Prefab, InZone(i), Vector3.Zero, 0))]);
        return [.. Enumerable.Range(1, zones).Select(i => -i)];
    }

    /// <summary>The middle of a zone along x.</summary>
    private static Vector3 InZone(int x) => new(64 * x, 30, 0);

    [Fact]
    public async Task ALargeChangeGoesInParts()
    {
        using var t = new LiveSyncRig();
        t.Sync.PartSize = 2;
        int[] trees = AddTrees(t, 3);

        // One line for all of it.
        Assert.Equal("0 object(s) removed, 3 created", (await t.Apply()).Shown);
        Assert.Equal([(0, 2), (0, 1)], t.Bridge.ObjectCalls);

        t.Edits.SetDeleted(trees, true);
        Assert.Equal("3 object(s) removed, 0 created", (await t.Apply()).Shown);
        Assert.Equal([(0, 2), (0, 1), (2, 0), (1, 0)], t.Bridge.ObjectCalls);
        Assert.Equal((0, 0), t.Sync.Pending(t.Edits));
    }

    [Fact]
    public async Task AZonesObjectsStayTogether()
    {
        using var t = new LiveSyncRig();
        t.Sync.PartSize = 1;
        t.Edits.AddObjects([.. Enumerable.Range(1, 3).Select(i => new NewObject(-i, t.Tree.Prefab, InZone(1), Vector3.Zero, 0))]);

        await t.Apply();

        Assert.Equal([(0, 3)], t.Bridge.ObjectCalls);
    }

    [Fact]
    public async Task WhatReplacesAnObjectGoesInItsPart()
    {
        using var t = new LiveSyncRig(canMove: false);
        AddTrees(t, 2);
        await t.Apply();
        t.Bridge.ObjectCalls.Clear();
        t.Sync.PartSize = 2;

        // Each made again in the other's zone, as a move would.
        t.Edits.SetDeleted([-1, -2], true);
        t.Edits.AddObjects([new NewObject(-3, t.Tree.Prefab, InZone(2), Vector3.Zero, 0, Remakes: -1), new NewObject(-4, t.Tree.Prefab, InZone(1), Vector3.Zero, 0, Remakes: -2)]);
        await t.Apply();

        Assert.Equal([(1, 1), (1, 1)], t.Bridge.ObjectCalls);
    }

    [Fact]
    public async Task APartThatFailsLeavesTheOnesBeforeItDone()
    {
        using var t = new LiveSyncRig();
        t.Sync.PartSize = 1;
        int[] trees = AddTrees(t, 3);
        var told = new List<string>();
        // The game fails once the first part is in.
        t.Bridge.FailAfterObjectCalls = 1;

        await Assert.ThrowsAnyAsync<Exception>(() => t.Sync.Apply(t.World, t.Edits, t.Game, s => told.Add(s.Shown)));

        Assert.Equal("0 object(s) removed, 1 created", Assert.Single(told));
        Assert.Single(trees, t.Sync.IsLive);

        // Again: only the rest is sent.
        t.Bridge.FailAfterObjectCalls = null;
        Assert.Equal("0 object(s) removed, 2 created", (await t.Apply()).Shown);
        Assert.Equal([(0, 1), (0, 1), (0, 1)], t.Bridge.ObjectCalls);
        Assert.All(trees, id => Assert.True(t.Sync.IsLive(id)), throwIfEmpty: true);
    }

    [Fact]
    public async Task AnObjectChangedInPlaceKeepsItsIdentity()
    {
        using var t = new LiveSyncRig();
        t.Bridge.Features.Add("update");
        int health = StableHash.Of("health");

        var plan = BulkEdits.Edit(t.World, t.Edits, t.Sync, [t.Tree.Id], BulkEdits.SetValues([new("floats", health, "5", Everywhere: true)]));
        t.Edits.SetDeleted(plan.Remove, true);
        t.Edits.AddObjects([plan.Add[0] with { Id = -1 }]);
        await t.Apply();

        // Not destroyed and made again: the game's object with new data, under its own id.
        Assert.Equal((0, 0), Assert.Single(t.Bridge.ObjectCalls));
        var (user, id, _, _, _, _) = Assert.Single(t.Bridge.Moves);
        Assert.Equal(t.TreeZdo, (user, id));
        Assert.True(Assert.Single(t.Bridge.MoveData));
        Assert.Equal("5", ObjectData.TextOf(ZdoData.Parse(Assert.Single(t.Bridge.MoveBytes)), "floats", health));
    }

    [Fact]
    public void APlanWorkedOutBeforeTheGameChangedAnObjectIsNotCurrent()
    {
        using var t = new LiveSyncRig();
        var plan = BulkEdits.Edit(t.World, t.Edits, t.Sync, [t.Tree.Id], BulkEdits.SetValues([new("floats", 1, "5", Everywhere: true)]));
        Assert.True(plan.Current(t.World, t.Edits));

        t.World.Vanished.Add(t.Tree.Id);

        Assert.False(plan.Current(t.World, t.Edits));
    }

    [Fact]
    public async Task ObjectsMovedInTwoZonesGoInTwoParts()
    {
        using var t = new LiveSyncRig();
        t.Bridge.Features.Add("update");
        t.Sync.PartSize = 1;
        t.MoveTree(-1, new Vector3(4, 0, 2));
        var (id, prefab, position, rotation, _) = t.World.Objects.First(o => TerrainEditor.Terrain.PrefabCatalog.Get(o.Prefab) != null && !t.World.Links.ContainsKey(o.Id)
            && ChunkMath.SectorOf(o.Position.X, o.Position.Z) != ChunkMath.SectorOf(t.Tree.Position.X, t.Tree.Position.Z));
        t.Edits.SetDeleted([id], true);
        t.Edits.AddObjects([new NewObject(-2, prefab, position + new Vector3(3, 0, 1), rotation, 0f, id, Fresh: false)]);

        await t.Apply();

        Assert.Equal([(0, 0), (0, 0)], t.Bridge.ObjectCalls);
        Assert.Equal(2, t.Bridge.Moves.Count);
        Assert.Equal((0, 0), t.Sync.Pending(t.Edits));
    }

    [Fact]
    public async Task ADeletionUndoneAndAnAdditionUndoneGoInPartsToo()
    {
        using var t = new LiveSyncRig();
        t.Sync.PartSize = 1;
        int[] trees = AddTrees(t, 2);
        t.Edits.SetDeleted([t.Tree.Id], true);
        Assert.Equal("1 object(s) removed, 2 created", (await t.Apply()).Shown);
        t.Bridge.ObjectCalls.Clear();

        t.Edits.SetDeleted([t.Tree.Id], false);
        t.Edits.SetDeleted([trees[0]], true);
        Assert.Equal("1 object(s) removed, 1 created", (await t.Apply()).Shown);

        Assert.Equal((1, 1), (t.Bridge.ObjectCalls.Sum(c => c.Destroy), t.Bridge.ObjectCalls.Sum(c => c.Create)));
        Assert.Equal((false, true), (t.Sync.IsLive(trees[0]), t.Sync.IsLive(trees[1])));
        Assert.Equal((0, 0), t.Sync.Pending(t.Edits));
    }
}
