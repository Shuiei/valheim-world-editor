using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A change across the whole world (WorldSession.CommitWorld) among the work kept against a crash: it waits again as it
/// was, and is still one step to undo, with no area open.
/// </summary>
[Collection("DataDir")]
public sealed class WorldSessionWorldStepsRecoveryTests
{
    private static readonly int Beech = StableHash.Of("Beech1"), Health = StableHash.Of("health");

    /// <summary>The health of each of the world's birches as they are now; null for one that has none written.</summary>
    private static List<string?> Healths(WorldSession w)
    {
        var gone = w.Edits.Deleted;
        var ids = w.World.Objects.Where(o => o.Prefab == Beech && !gone.Contains(o.Id)).Select(o => o.Id).Concat(w.Edits.Added.Where(n => n.Prefab == Beech).Select(n => n.Id));
        return [.. ids.Select(id => ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(w.World, w.Edits, id)!), "floats", Health))];
    }

    [Fact]
    public void AChangeOfManyObjectsIsBackAndStillOneStep()
    {
        using var r = new RecoveryRun();
        List<string?> before;
        (int, int, int, int) pending;
        using (var world = WorldSession.Open(r.Dir))
        {
            before = Healths(world);
            Assert.NotEmpty(before);
            var plan = BulkEdits.Edit(world.World, world.Edits, null, [.. world.World.Objects.Where(o => o.Prefab == Beech).Select(o => o.Id)],
                BulkEdits.SetValues([new("floats", Health, "5", Everywhere: true)]));
            Assert.True(world.CommitWorld("Health 5", plan.Remove, plan.Add));
            pending = world.Pending;
            RecoveryRun.Crash(world);
        }

        using var again = WorldSession.Open(r.Dir);
        Assert.Equal(before, Healths(again));
        var work = again.PrepareRecovery(RecoveryRun.Left(again));
        Assert.True(work.Same);
        var o = again.Recover(work, _ => throw new InvalidOperationException("nothing clashes"));

        Assert.True(o.Done, o.Message);
        Assert.Equal(pending, again.Pending);
        Assert.Equal(Enumerable.Repeat("5", before.Count), Healths(again));
        Assert.Equal("Health 5", again.NextUndo!.Label);
        again.UndoWorld();
        Assert.Equal(before.Order(), Healths(again).Order());
        Assert.Equal((0, 0, 0, 0), again.Pending);
        again.RedoWorld();
        Assert.Equal(Enumerable.Repeat("5", before.Count), Healths(again));
    }
}
