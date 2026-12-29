using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Persistent events in a mod's tool's edit (ToolCommit) on a saved world: started and stopped ones as a step's entries,
/// what the area then lists, and what cannot be stopped left out; and the objects an edit names that are not there.
/// </summary>
public sealed class ToolCommitEventsTests
{
    /// <summary>The zone at the middle of a copy of the test world, saved with one persistent event in it.</summary>
    private static (EditSession S, ActiveEvent Saved) WithAnEvent(TempWorld world)
    {
        Assert.True(WorldWriter.Save(world.Load(), [], events: [new EventEdit(-1, false, 3, new Vector3(5, 46, 7), 80f, 0)]).Saved);
        var s = WorldScene.Load(world.Dir, 0, 0, 1).Session!;
        return (s, Assert.Single(s.Scene.World.Zones!.Events!));
    }

    private static SceneLayers.AreaView Area(EditSession s) => new(s.Scene);

    [Fact]
    public void AnEventIsStartedAndItsStartDropped()
    {
        using var world = new TempWorld();
        var (s, saved) = WithAnEvent(world);
        Assert.True(Area(s).CanEdit);
        Assert.Equal((saved.Id, 3, 80f, false), Area(s).Active.Select(e => (e.Id, e.Source, e.Radius, e.Pending)).Single());

        var plan = ToolCommit.Apply(s, "Start", new ToolEdit().StartEvent(1, new Vector3(2, 46, 2), 50f, 600));
        var (start, before, after) = Assert.Single(plan.Events);
        Assert.Equal((false, false, true), (start.Stop, before, after));
        Assert.Equal((1, new Vector3(2, 46, 2), 50f, 600d), (start.Source, start.Position, start.Radius, start.Duration));
        Assert.True(start.Id < 0);
        // The area lists it after the saved one, not saved yet.
        Assert.Equal([(saved.Id, false), (start.Id, true)], Area(s).Active.Select(e => (e.Id, e.Pending)));

        plan = ToolCommit.Apply(s, "Stop it", new ToolEdit().StopEvent(start.Id));
        Assert.Equal((start, true, false), Assert.Single(plan.Events));
        Assert.Empty(s.Edits.Events);
        Assert.Equal(0, plan.EventsSkipped);
        Assert.True(s.Undo());
        Assert.Equal([start], s.Edits.Events);
    }

    [Fact]
    public void ASavedEventIsStoppedOnce()
    {
        using var world = new TempWorld();
        var (s, saved) = WithAnEvent(world);

        var plan = ToolCommit.Apply(s, "Stop", new ToolEdit().StopEvent(saved.Id).StopEvent(saved.Id).StopEvent(saved.Id + 100).StopEvent(-50));
        var (stop, before, after) = Assert.Single(plan.Events);
        Assert.Equal((saved.Id, true, 3, false, true), (stop.Id, stop.Stop, stop.Source, before, after));
        Assert.Equal((saved.Position, saved.Radius), (stop.Position, stop.Radius));
        // Neither an event of the world's nor one started here: left out.
        Assert.Equal(2, plan.EventsSkipped);
        Assert.Empty(Area(s).Active);

        // Already stopped: nothing more to do.
        plan = ToolCommit.PlanOf(s, new ToolEdit().StopEvent(saved.Id));
        Assert.Equal((0, 1), (plan.Events.Count, plan.EventsSkipped));
    }

    [Fact]
    public void AWorldWithoutAnAreaOfItsOwnHasNoEvents()
    {
        var s = TestScenes.Flat(1);
        Assert.False(Area(s).CanEdit);
        Assert.Empty(Area(s).Active);
        Assert.False(new SceneLayers.AreaView(new WorldScene
        {
            World = new WorldSave { Directory = "none", SaveNumber = 1 },
            Name = "test",
            W = 65,
            H = 65,
            Heights = new float[65 * 65],
            Biomes = new int[65 * 65],
            Things = [],
            BiomeColor = new byte[65 * 65 * 4],
            Mask = new byte[65 * 65 * 4],
            OceanDepth = new float[65 * 65],
            Limit = new float[65 * 65],
        }).CanEdit);
    }

    [Fact]
    public void AnObjectNotInTheAreaIsLeftOutByName()
    {
        var s = TestScenes.Flat(1, TestScenes.Beech(4, new Vector3(1, 30, 1)));
        var gone = new ObjectView("Beech1", new Vector3(1, 30, 1), Vector3.Zero, new ZdoData { Prefab = StableHash.Of("Beech1") }) { Id = 99 };

        var plan = ToolCommit.PlanOf(s, new ToolEdit().Remove(gone).Remove(null!).Change(gone, c => c.SetInt("n", 1)).Add("wood_floor", new Vector3(6, 30, 6), Vector3.Zero));

        Assert.Equal(["", "Beech1", "Beech1"], plan.Skipped.Order());
        Assert.Empty(plan.RemoveThings);
        // What the build tools make is a building piece.
        Assert.Equal([true], plan.AddThings.Select(t => t.Item2));
    }

    [Fact]
    public void ASizeTheSameOnEveryAxisLeftAloneIsTheObjectsOwn()
    {
        var twice = new ZdoData { Prefab = StableHash.Of("Beech1") };
        twice.SetVec3(ZdoData.ScaleKey, new Vector3(2));
        var beech = new ObjectView("Beech1", new Vector3(1, 30, 1), Vector3.Zero, twice, 2) { Id = 4 };
        var s = TestScenes.Flat(1, TestScenes.Beech(4, new Vector3(1, 30, 1)));

        var kept = ToolCommit.PlanOf(s, new ToolEdit().Change(beech, c => c.SetInt("n", 1)));
        var bigger = ToolCommit.PlanOf(s, new ToolEdit().Change(beech, c => c.SetVector3("scale", new Vector3(3))));

        Assert.Equal(2, Assert.Single(kept.AddThings).Item1.Scale);
        Assert.Equal(0, Assert.Single(bigger.AddThings).Item1.Scale);
    }

    [Fact]
    public void TheAreaSaysWhichSeaIsFrozenAndWhichBurns()
    {
        using var world = new TempWorld();
        var s = WorldScene.Load(world.Dir, 0, 0, 1);
        var area = new SceneLayers.AreaView(s);
        var g = s.Terrain!.Generator;
        // At the world's middle neither; at its north and south ends as the game's generator says.
        Assert.False(area.IsDeepNorth(0, 0) || area.IsAshlands(0, 0));
        Assert.Equal(g.IsDeepnorth(0, 10000), area.IsDeepNorth(0, 10000));
        Assert.Equal(g.IsAshlands(0, -10000), area.IsAshlands(0, -10000));
        Assert.True(area.IsDeepNorth(0, 10000));
        Assert.True(area.IsAshlands(0, -10000));
    }
}
