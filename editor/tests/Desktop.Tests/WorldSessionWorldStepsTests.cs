using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.HistoryFileSetup;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Changes across the whole world as steps of its history (WorldSession.CommitWorld): undone from the map or in any
/// area, never over a later step that changed the same objects, taken out of the history, and undone after the world is
/// saved and opened again.
/// </summary>
[Collection("World files")]
public class WorldSessionWorldStepsTests
{
    private static readonly int Beech = StableHash.Of("Beech1"), Health = StableHash.Of("health");

    /// <summary>
    /// Runs the test on its own copy of the test world opened with no area, deleted after.
    /// </summary>
    private static void WithWorld(Action<string, WorldSession> test)
    {
        string dir = Fixtures.CopyFixture();
        try
        {
            using var world = WorldSession.Open(dir);
            test(dir, world);
        }
        finally
        {
            Done(dir);
        }
    }

    /// <summary>The world's birches as they are now, by id.</summary>
    private static List<int> Beeches(WorldSession w)
    {
        var gone = w.Edits.Deleted;
        return [.. w.World.Objects.Where(o => o.Prefab == Beech && !gone.Contains(o.Id)).Select(o => o.Id), .. w.Edits.Added.Where(n => n.Prefab == Beech).Select(n => n.Id)];
    }

    /// <summary>Gives every birch this health, as the map's Change a value does.</summary>
    private static void SetHealth(WorldSession w, string value)
    {
        var plan = BulkEdits.Edit(w.World, w.Edits, null, Beeches(w), BulkEdits.SetValues([new("floats", Health, value, Everywhere: true)]));
        Assert.True(w.CommitWorld("Health " + value, plan.Remove, plan.Add));
    }

    /// <summary>The healths the birches have now, each once.</summary>
    private static string?[] Healths(WorldSession w) =>
        [.. Beeches(w).Select(id => ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(w.World, w.Edits, id)!), "floats", Health)).Distinct()];

    [AvaloniaFact]
    public void AStepIsUndoneAndRedoneWithNoAreaOpen()
    {
        WithWorld((_, w) =>
        {
            var before = Beeches(w);
            Assert.False(w.CommitWorld("Nothing", [], []));
            Assert.Null(w.NextUndo);

            SetHealth(w, "5");
            Assert.Equal(["5"], Healths(w));
            Assert.Equal("Health 5", w.NextUndo!.Label);

            w.UndoWorld();
            Assert.Equal(before, Beeches(w));
            Assert.Null(w.NextUndo);
            w.RedoWorld();
            Assert.Equal(["5"], Healths(w));
            // A new step leaves nothing to redo.
            w.UndoWorld();
            SetHealth(w, "6");
            Assert.Null(w.NextRedo);
        });
    }

    [AvaloniaFact]
    public void AStepIsUndoneInAnArea()
    {
        WithWorld((_, w) =>
        {
            int all = Beeches(w).Count;
            Assert.True(w.CommitWorld("All birches", Beeches(w), []));

            var s = WorldScene.Load(w, 0, 0, 1).Session!;
            Assert.DoesNotContain(s.Scene.Things, t => t.Prefab == Beech && !t.Gone);
            Assert.True(s.Undo());

            // Those of the area are back in its scene, which read the world without them.
            Assert.Equal(all, s.Scene.Things.Count(t => t.Prefab == Beech && !t.Gone));
            Assert.Equal(all, Beeches(w).Count);
            Assert.True(s.Redo());
            Assert.DoesNotContain(s.Scene.Things, t => t.Prefab == Beech && !t.Gone);
        });
    }

    [AvaloniaFact]
    public void AnAreasStepOnTheSameObjectsIsUndoneFirst()
    {
        WithWorld((_, w) =>
        {
            SetHealth(w, "5");
            var s = WorldScene.Load(w, 0, 0, 1).Session!;
            int one = s.Scene.Things.FindIndex(t => t.Prefab == Beech && !t.Gone);
            s.Delete([one]);
            w.History = s.Export();
            w.Area = null;

            // The deleted birch is one of the step's: undoing it now would leave its old self beside nothing to redo.
            Assert.Null(w.NextUndo);

            // One that shares nothing with it can be undone, past it.
            Assert.True(w.CommitWorld("Fence", [], [new NewObject(0, StableHash.Of("wood_fence"), new Vector3(3, 45, 3), Vector3.Zero, 0)]));
            Assert.Equal("Fence", w.NextUndo!.Label);
        });
    }

    [AvaloniaFact]
    public void AStepUnderAnotherAreasStepOnItsObjectsWaitsForIt()
    {
        WithWorld((_, w) =>
        {
            SetHealth(w, "5");
            var s = WorldScene.Load(w, 0, 0, 1).Session!;
            s.Delete([s.Scene.Things.FindIndex(t => t.Prefab == Beech && !t.Gone)]);
            w.History = s.Export();

            // Another area: the deletion stays aside, and so does the change under it.
            var far = WorldScene.Load(w, 3, 3, 1).Session!;
            Assert.Empty(far.UndoList);
            Assert.Equal(2, far.Shelved);

            // Back where the deletion was made, both are there, in order.
            w.History = far.Export();
            var back = WorldScene.Load(w, 0, 0, 1).Session!;
            Assert.Equal(["Health 5"], back.UndoList.Take(1).Select(c => c.Label));
            Assert.Equal(2, back.UndoList.Count);
        });
    }

    [AvaloniaFact]
    public void TakingAStepOutOfTheHistoryLeavesWhatWasChangedSince()
    {
        WithWorld((_, w) =>
        {
            int all = Beeches(w).Count;
            SetHealth(w, "5");
            SetHealth(w, "6");
            var s = WorldScene.Load(w, 0, 0, 1).Session!;

            // The older of the two: its objects were changed again, so bringing the ones before it back would double them.
            Assert.Equal(Lang.T("history.msg.takenLater"), s.RemoveChange(s.UndoList[0]).Shown);
            Assert.Equal(["6"], Healths(w));
            Assert.Equal(all, Beeches(w).Count);
        });
    }

    [AvaloniaFact]
    public void AStepIsUndoneAfterTheWorldIsOpenedAgain()
    {
        string dir = Fixtures.CopyFixture();
        try
        {
            var original = WorldSave.Load(dir);
            var bytes = original.Objects.Where(o => o.Prefab == Beech).Select(o => Convert.ToHexString(original.ObjectBytes(o.Id))).Order().ToList();
            string?[] were;
            using (var w = WorldSession.Open(dir))
            {
                were = Healths(w);
                SetHealth(w, "5");
                Assert.True(w.Save().Done);
            }

            using (var again = WorldSession.Open(dir))
            {
                Assert.Equal(["5"], Healths(again));
                Assert.True(again.NextUndo!.Earlier);
                again.UndoWorld();
                Assert.Equal(were, Healths(again));
                Assert.Equal(bytes.Count, Beeches(again).Count);
                // Buildings and trees changed in place are still on the map.
                Assert.Empty(MapView.Gone(again.World, again.Edits));
                Assert.True(again.Save().Done);
            }

            // Byte for byte as before the change.
            var after = WorldSave.Load(dir);
            Assert.Equal(bytes, [.. after.Objects.Where(o => o.Prefab == Beech).Select(o => Convert.ToHexString(after.ObjectBytes(o.Id))).Order()]);
        }
        finally
        {
            Done(dir);
        }
    }

    // One save writes the change and new zones, whose own birches are not the step's.
    [AvaloniaFact]
    public void AStepSavedWithGeneratedZonesIsUndoneWithoutThem()
    {
        Fixtures.UseLocations();
        WithWorld((_, w) =>
        {
            int changed = Beeches(w).Count;
            int With5() => Beeches(w).Count(id => ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(w.World, w.Edits, id)!), "floats", Health) == "5");
            SetHealth(w, "5");
            var plan = w.PlanZones([(6, 6), (7, 6)]);
            Assert.NotEmpty(plan.Zones);

            var o = w.Save(plan);

            Assert.True(o.Done, o.Message);
            int all = Beeches(w).Count;
            Assert.Equal(changed, With5());
            w.UndoWorld();
            Assert.Equal((all, 0), (Beeches(w).Count, With5()));
            w.RedoWorld();
            Assert.Equal((all, changed), (Beeches(w).Count, With5()));
            // Undone and saved again: the zones stay generated.
            w.UndoWorld();
            Assert.True(w.Save().Done);
            Assert.All(plan.Zones, z => Assert.Contains(((short)z.X, (short)z.Z), w.World.Zones!.Generated));
            Assert.Equal((all, 0), (Beeches(w).Count, With5()));
        });
    }

    [AvaloniaFact]
    public void TheMapKeepsWhatWasChangedInPlace()
    {
        WithWorld((_, w) =>
        {
            SetHealth(w, "5");
            Assert.Empty(MapView.Gone(w.World, w.Edits));
            int birch = Beeches(w)[0];
            w.CommitWorld("One less", [birch], []);
            Assert.Single(MapView.Gone(w.World, w.Edits));
        });
    }
}
