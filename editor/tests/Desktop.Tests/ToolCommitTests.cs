using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Save;
using TerrainEditor.Terrain;
using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A mod's tool's edit made a step of an area's history (ToolCommit): data holders added and changed as hidden objects,
/// other objects as things, a change a copy of the object with the tool's values (its source the old one, or for a copy
/// a change made and not applied yet, what that came from), an object the editor did not hand over left alone and said.
/// </summary>
public sealed class ToolCommitTests
{
    [Fact]
    public void AnEditBecomesOneStep()
    {
        var s = TestScenes.Flat(1, TestScenes.Beech(4, new Vector3(1, 30, 1)));
        var holder = new ZdoData { Prefab = StableHash.Of(ExampleMod.Fleet) };
        holder.IntList.Add((StableHash.Of("n"), 1));
        var fleet = new ObjectView(ExampleMod.Fleet, new Vector3(5, 30, 5), Vector3.Zero, holder) { Id = 12 };
        var beech = new ObjectView("Beech1", new Vector3(1, 30, 1), Vector3.Zero, new ZdoData { Prefab = StableHash.Of("Beech1") }) { Id = 4 };
        var stranger = new ObjectView("Beech1", default, default, new ZdoData());
        var edit = new ToolEdit()
            .Add(ExampleMod.Fleet, new Vector3(3, 30, 3), Vector3.Zero, c => c.SetInt("n", 5))
            .Add("Beech1", new Vector3(6, 30, 6), Vector3.Zero)
            .Change(fleet, c => c.SetInt("n", 2))
            .Remove(beech)
            .Remove(stranger);

        var plan = ToolCommit.PlanOf(s, edit);
        Assert.Equal([12], plan.RemoveHidden);
        Assert.Equal([0], plan.RemoveThings);
        Assert.Single(plan.AddThings);
        Assert.Equal(2, plan.AddHidden.Count);
        var changed = plan.AddHidden[1];
        Assert.Equal((12, false, new Vector3(5, 30, 5)), (changed.SourceId, changed.Fresh, changed.Position));
        Assert.Equal(2, ZdoData.Parse(changed.Raw!).GetInt(StableHash.Of("n")));
        Assert.Equal(5, ZdoData.Parse(plan.AddHidden[0].Raw!).GetInt(StableHash.Of("n")));
        // A data holder the game does not list is kept by the game (persistent); an object of the game's, as the game
        // makes it.
        Assert.Equal(0x100, ZdoData.Parse(plan.AddHidden[0].Raw!).BaseFlags);
        var (tree, _) = Assert.Single(plan.AddThings);
        Assert.Equal(PrefabCatalog.Details(StableHash.Of("Beech1"))!.Flags, ZdoData.Parse(tree.Raw!).BaseFlags);
        Assert.Equal(["Beech1"], plan.Skipped);

        ToolCommit.Apply(s, "Tool", edit);
        var step = Assert.Single(s.UndoList);
        Assert.Equal(("Tool", 2, 3), (step.Label, step.Things.Length, step.Hidden.Length));
    }

    [Fact]
    public void AChangeOfAnUnappliedCopyComesFromWhatThatCameFrom()
    {
        var s = TestScenes.Flat(1);
        var holder = new ZdoData { Prefab = StableHash.Of(ExampleMod.Fleet) };
        var fleet = new ObjectView(ExampleMod.Fleet, new Vector3(5, 30, 5), Vector3.Zero, holder) { Id = 12 };
        ToolCommit.Apply(s, "First", new ToolEdit().Change(fleet, c => c.SetInt("n", 1)));
        var first = Assert.Single(s.Edits.Added);
        Assert.Equal(12, first.SourceId);

        // Changed again before an apply: still a change of the world's object (the game never had the first copy).
        Assert.Equal(12, new LiveSync().SourceOf(s.Edits, first.Id));
        // The world's own and an unknown one stand for themselves.
        Assert.Equal(12, new LiveSync().SourceOf(s.Edits, 12));
        Assert.Equal(-999, new LiveSync().SourceOf(s.Edits, -999));
    }

    // A tool may turn what it adds or changes (ICopy.SetTurn): it is made with that turn.
    [Fact]
    public void ATurnSetByTheToolIsKept()
    {
        var s = TestScenes.Flat(1);
        var holder = new ZdoData { Prefab = StableHash.Of(ExampleMod.Fleet) };
        var fleet = new ObjectView(ExampleMod.Fleet, new Vector3(5, 30, 5), new Vector3(0, 45, 0), holder) { Id = 12 };
        var quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var edit = new ToolEdit()
            .Add(ExampleMod.Fleet, new Vector3(3, 30, 3), Vector3.Zero, c => c.SetTurn(quarter))
            .Change(fleet, c => c.SetTurn(Quaternion.Identity));

        var plan = ToolCommit.PlanOf(s, edit);

        Assert.Equal(90, plan.AddHidden[0].Rotation.Y, 3);
        Assert.Equal(Vector3.Zero, plan.AddHidden[1].Rotation);
    }

    [Fact]
    public void EventEditsAreLeftOutWhereTheWorldHoldsNoEvents()
    {
        // A scene of no saved world (as the Workshop's): its events cannot be edited, the objects still are.
        var s = TestScenes.Flat(1);
        var edit = new ToolEdit().StartEvent(0, new Vector3(4, 30, 4), 100f).StopEvent(3).Add("Beech1", new Vector3(6, 30, 6), Vector3.Zero);

        var plan = ToolCommit.Apply(s, "Tool", edit);

        Assert.False(ToolCommit.CanEditEvents(s));
        Assert.Equal((2, 0), (plan.EventsSkipped, plan.Events.Count));
        Assert.Empty(s.Edits.Events);
        Assert.Empty(Assert.Single(s.UndoList).Events);
    }

    [Fact]
    public void AStepsEventsAreUndoneRedoneAndTakenOut()
    {
        var s = TestScenes.Flat(1);
        var start = new TerrainEditor.Editing.EventEdit(s.Edits.NewEventId(), false, 1, new Vector3(4, 30, 4), 100f, 0);
        var stop = new TerrainEditor.Editing.EventEdit(7, true, 0, default, 50f, 0);

        s.Commit("Events", null, [], [], events: [(start, false, true), (stop, false, true)]);
        Assert.Equal([start, stop], s.Edits.Events);
        var step = Assert.Single(s.UndoList);
        Assert.Equal(2, step.Events.Length);

        Assert.True(s.Undo());
        Assert.Empty(s.Edits.Events);
        Assert.True(s.Redo());
        Assert.Equal(2, s.Edits.EventCount);

        // Taken out: both go back, as a step of its own that undo brings back.
        s.RemoveChange(step);
        Assert.Empty(s.Edits.Events);
        Assert.True(s.Undo());
        Assert.Equal(2, s.Edits.EventCount);
    }

    [Fact]
    public void ASizeTheToolSetsByAxisIsKeptAsItsDataHasIt()
    {
        var flat = new Vector3(0.01f, 1, 1);
        var block = new ObjectView("Beech1", new Vector3(1, 30, 1), Vector3.Zero, new ZdoData { Prefab = StableHash.Of("Beech1") }) { Id = 4 };
        var flattened = new ZdoData { Prefab = StableHash.Of("Beech1") };
        flattened.SetVec3(ZdoData.ScaleKey, flat);
        var already = new ObjectView("Beech1", new Vector3(2, 30, 2), Vector3.Zero, flattened, 0.01f) { Id = 5 };
        var s = TestScenes.Flat(1, TestScenes.Beech(4, new Vector3(1, 30, 1)), TestScenes.Beech(5, new Vector3(2, 30, 2)));

        var plan = ToolCommit.PlanOf(s, new ToolEdit()
            .Add("Beech1", new Vector3(6, 30, 6), Vector3.Zero, c => c.SetVector3("scale", flat))
            .Add("Beech1", new Vector3(7, 30, 7), Vector3.Zero)
            .Change(block, c => c.SetVector3("scale", flat))
            .Change(already, c => c.SetInt("n", 1)));

        // Scale 0: written with its data's size, not one size on every axis; an object given none keeps the editor's.
        Assert.Equal([0f, 1f, 0f, 0f], plan.AddThings.Select(t => t.Item1.Scale));
        foreach (int i in (int[])[0, 2, 3])
        {
            Assert.Contains((ZdoData.ScaleKey, flat), ZdoData.Parse(plan.AddThings[i].Item1.Raw!).Vec3List);
        }
    }
}
