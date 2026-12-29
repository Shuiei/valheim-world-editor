using Avalonia.Headless.XUnit;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Claude's Area tool ground actions, regrowing nature and reading the ground (ClaudeTools.Ground): what each refuses,
/// a rectangle raised and restored, smoothed and eroded as one step each, only the kinds asked regrown inside the
/// rectangle, the ground's height at points, rivers and caves along a line, stamps and heightmaps, all within a mask
/// when given; and the helpers they use (GroundActions, Paints, BoxOver, PathActions, LineOver, MaskOf, StampsOffered).
/// </summary>
[Collection("World files")]
public class ClaudeToolsGroundTests
{
    // The actions by the names Claude gives, whatever the case.
    [Fact]
    public void TheActionsAreKnownByName()
    {
        Assert.Equal(AreaTool.GroundAction.Natural, ClaudeTools.GroundActions["Naturalize"]);
        Assert.Equal(AreaTool.GroundAction.Erode, ClaudeTools.GroundActions["erode"]);
        Assert.Equal(AreaTool.GroundAction.Paint, ClaudeTools.GroundActions["paint"]);
        Assert.Equal(7, ClaudeTools.GroundActions.Count);
        Assert.Equal(BrushTool.PaintPaved, ClaudeTools.Paints["Paved"]);
        Assert.Equal(4, ClaudeTools.Paints.Count);
    }

    // BoxOver: a world rectangle given corner to corner either way becomes the Area tool's box in grid points, with
    // its soft edge (none below 0).
    [AvaloniaFact]
    public async Task ARectangleBecomesTheAreaToolsBox()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        var box = ClaudeTools.BoxOver(r.W.Session!.Scene, 10, 5, -10, -5, -2);
        Assert.Equal(0, box.Soft);
        Assert.Equal([new(22, 27), new(42, 27), new(42, 37), new(22, 37)], box.Polygon()!);
    }

    // A wrong action and a rectangle outside the area are said; raised then restored, the ground is back where it
    // was; smoothing and eroding are each one step named for Claude.
    [AvaloniaFact]
    public async Task GroundIsRaisedRestoredSmoothedAndEroded()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        var s = r.W.Session!;
        Assert.Equal("The action is smooth, naturalize, erode, restore, raise, lower or paint.", await r.T.ShapeGround("melt", 0, 0, 4, 4));
        Assert.Equal("The paint is dirt, cultivated, paved or clear.", await r.T.ShapeGround("paint", 0, 0, 4, 4, paint: "lava"));
        Assert.StartsWith("The rectangle is outside the open area", await r.T.ShapeGround("smooth", 100, 100, 120, 120));
        Assert.Equal((0, 0, 0, 0), r.W.World!.Pending);

        float H() => s.Ground.HeightOf(32 * s.Ground.W + 32);
        float was = H();
        Assert.StartsWith("Raise: ", await r.T.ShapeGround("raise", -10, -10, 10, 10, edge: 0, amount: 3));
        Assert.Equal(was + 3, H(), 2);
        Assert.Equal("Claude: raise", s.UndoLabel);
        // Restored: the ground the game generated (the test world's own ground there was edited already).
        await r.T.ShapeGround("restore", -10, -10, 10, 10, edge: 0);
        Assert.Equal(s.Ground.Original(32 * s.Ground.W + 32), H(), 2);
        Assert.Equal("Claude: restore the ground", s.UndoLabel);

        Assert.StartsWith("Smooth: ", await r.T.ShapeGround("smooth", -20, -20, 20, 20));
        Assert.Equal("Claude: smooth", s.UndoLabel);
        // A steep block, 6 m high: its sides settle.
        await r.T.ShapeGround("raise", -2, -2, 2, 2, edge: 0, amount: 6);
        Assert.StartsWith("Erode: ", await r.T.ShapeGround("erode", -12, -12, 12, 12, edge: 0, restAngle: 20, seed: 4));
        Assert.Equal("Claude: erode", s.UndoLabel);
    }

    // The Workshop and a wrong kind are said; trees taken away come back as trees only, inside the rectangle.
    [AvaloniaFact]
    public async Task OnlyTheKindsAskedRegrowInside()
    {
        using var w = new ClaudeRun();
        await w.T.OpenWorkshop();
        Assert.Equal("Nature regrows in a world, not on the Workshop's plot.", await w.T.RegrowNature(0, 0, 10, 10));
        await w.OpenArea();
        Assert.Equal("Houses: the kinds are Trees, Rocks, Bushes and Pickables.", await w.T.RegrowNature(0, 0, 10, 10, ["Houses"]));
        int[] trees = [.. ClaudeRun.J(await w.T.ListObjects(kind: "Trees", limit: 2000)).EnumerateArray().Select(t => t.GetProperty("id").GetInt32())];
        Assert.NotEmpty(trees);
        await w.T.RemoveObjects(trees);
        int before = w.W.Session!.Scene.Things.Count;

        // West of the ground the start temple keeps clear.
        Assert.StartsWith("Regrew ", await w.T.RegrowNature(-32, -32, -23, 0, ["trees"]));
        var grown = w.W.Session.Scene.Things.Skip(before).ToList();
        Assert.All(grown, t => Assert.Equal(TerrainEditor.App.ObjectKind.Trees, TerrainEditor.App.ObjectKinds.Of(Terrain.PrefabCatalog.DisplayName(t.Prefab), false)), throwIfEmpty: true);
        Assert.All(grown, t => Assert.True(t.Position.X is >= -32 and <= -23 && t.Position.Z is >= -32 and <= 0), throwIfEmpty: true);
        Assert.StartsWith("Claude: regrew", w.W.Session.UndoLabel);
    }

    // ground_at: no area, no points or too many are said; a point outside is named; inside, the height now (2 m
    // higher after a raise of 2 m) and the generated one (unchanged), and the biome.
    [AvaloniaFact]
    public async Task TheGroundIsReadAtPoints()
    {
        using var r = new ClaudeRun();
        Assert.StartsWith("No area is open", await r.T.GroundAtPoints([[0f, 0f]]));
        await r.OpenArea();
        Assert.Equal("Give 1 to 500 points, each [x, z].", await r.T.GroundAtPoints([]));
        Assert.Equal("Give 1 to 500 points, each [x, z].", await r.T.GroundAtPoints([[0f]]));
        var before = ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f]]))[0];
        await r.T.ShapeGround("raise", -5, -5, 5, 5, edge: 0, amount: 2);
        var at = ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f], [500f, 0f]]));
        var p = at[0];
        // Raised 2 m from where it was; the generated height stays the generator's.
        Assert.Equal(before.GetProperty("height").GetSingle() + 2, p.GetProperty("height").GetSingle(), 2);
        Assert.Equal(before.GetProperty("original").GetSingle(), p.GetProperty("original").GetSingle(), 3);
        Assert.Equal(r.W.Session!.Ground.Original(32 * r.W.Session.Ground.W + 32), p.GetProperty("original").GetSingle(), 2);
        Assert.False(string.IsNullOrEmpty(p.GetProperty("biome").GetString()));
        Assert.True(p.GetProperty("water").GetSingle() >= 0);
        Assert.Equal("outside the area", at[1].GetProperty("error").GetString());
    }

    // The Path tool's actions by the names Claude gives; painting is not one of them.
    [Fact]
    public void ThePathActionsAreKnownByName()
    {
        Assert.Equal(PathTool.Action.River, ClaudeTools.PathActions["River"]);
        Assert.False(ClaudeTools.PathActions.ContainsKey("cave"));
        Assert.False(ClaudeTools.PathActions.ContainsKey("paintdirt"));
        Assert.Equal(PathTool.Action.Naturalize, ClaudeTools.PathActions["naturalize"]);
        Assert.Equal(PathTool.Action.Erode, ClaudeTools.PathActions["erode"]);
        Assert.Equal(PathTool.Action.Restore, ClaudeTools.PathActions["restore"]);
        Assert.Equal(9, ClaudeTools.PathActions.Count);
    }

    // LineOver: the world points in grid points; a ramp from the ground at its ends unless one height is given; a
    // river's depth is the default.
    [AvaloniaFact]
    public async Task ALineBecomesThePathTool()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        var scene = r.W.Session!.Scene;
        float[][] line = [[-10f, 0f], [10f, 5f]];
        var ramp = ClaudeTools.LineOver(scene, line, PathTool.Action.Ramp, 6, 2, null, null, 2, false, true);
        Assert.Equal([new(22, 32), new(42, 37)], ramp.Points);
        Assert.Equal(ClaudeRun.J(await r.T.GroundAtPoints(line))[0].GetProperty("height").GetSingle(), ramp.Start, 0);
        Assert.Equal((6f, 2f), (ramp.Width, ramp.Soft));
        var level = ClaudeTools.LineOver(scene, line, PathTool.Action.Ramp, 6, 2, null, 40, 2, false, true);
        Assert.Equal((40f, 40f), (level.Start, level.End));
        var river = ClaudeTools.LineOver(scene, line, PathTool.Action.River, 6, 2, null, null, 2, false, true);
        Assert.Equal(2, river.Depth);
    }

    // dig_path: wrong actions and lines are said (a cave is no longer one); a river bed is dug down, one step
    // named for Claude.
    [AvaloniaFact]
    public async Task RiversAreDugAlongALine()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        var s = r.W.Session!;
        float[][] line = [[-20f, 0f], [20f, 0f]];
        Assert.Equal("The action is river, ramp, flatten, raise, lower, smooth, naturalize, erode or restore.", await r.T.DigPath("paint", line));
        Assert.Equal("The action is river, ramp, flatten, raise, lower, smooth, naturalize, erode or restore.", await r.T.DigPath("cave", line));
        Assert.Equal("A line needs at least 2 points, each [x, z].", await r.T.DigPath("river", [[0f, 0f]]));
        Assert.StartsWith("(500, 0) is outside the open area", await r.T.DigPath("river", [[0f, 0f], [500f, 0f]]));
        Assert.Equal((0, 0, 0, 0), r.W.World!.Pending);

        float before = ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f]]))[0].GetProperty("height").GetSingle();
        Assert.Contains("Now pending:", await r.T.DigPath("river", line, width: 6, depth: 3));
        Assert.Equal("Claude: river along a line", s.UndoLabel);
        float dug = ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f]]))[0].GetProperty("height").GetSingle();
        Assert.True(dug < before);
        // The river's bed goes back towards the generated ground along the same line.
        Assert.Contains("Now pending:", await r.T.DigPath("restore", line, width: 6));
        Assert.Equal("Claude: restore the ground along a line", s.UndoLabel);
        Assert.True(ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f]]))[0].GetProperty("height").GetSingle() > dug);
    }

    // MaskOf: no spec, no mask; wrong biomes and paints, and settings that let nothing through, are said; heights
    // and biomes pass or stop each point (the flat test ground is at 30 m).
    [Fact]
    public void AMaskSpecBecomesTheMask()
    {
        var s = TestScenes.Flat(1);
        Assert.Equal((null, null), ClaudeTools.MaskOf(null, s));
        Assert.StartsWith("Lava: the biomes are Meadows, Black Forest", ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { Biomes = ["Lava"] }, s).Problem);
        Assert.StartsWith("The mask's paint is any", ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { Paint = "wet" }, s).Problem);
        Assert.StartsWith("The mask lets nothing through: Height min is above max", ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { HeightMin = 40, HeightMax = 20 }, s).Problem);
        Assert.Equal(1, ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { HeightMax = 35 }, s).Mask!(100));
        Assert.Equal(0, ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { HeightMin = 35 }, s).Mask!(100));
        // 30 m is a quarter into a soft edge of 4 m up to 31 m, and flat ground passes a slope's in full.
        Assert.Equal(0.15625f, ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { HeightMax = 31, HeightSoft = 4 }, s).Mask!(100), 5);
        Assert.Equal(1, ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { SlopeMax = 20, SlopeSoft = 10 }, s).Mask!(100));
        // A Black Forest point: found by the biome's name, spaces and case aside.
        s.Scene.Biomes[100] = 8;
        Assert.Equal(1, ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { Biomes = ["blackforest"] }, s).Mask!(100));
        Assert.Equal(0, ClaudeTools.MaskOf(new ClaudeTools.MaskSpec { Biomes = ["Meadows"] }, s).Mask!(100));
    }

    // Painting a rectangle: with a mask that stops all of it, nothing changes; without, one step named for Claude.
    [AvaloniaFact]
    public async Task GroundIsPaintedWhereTheMaskLetsIt()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        Assert.Equal("Nothing changed.", await r.T.ShapeGround("paint", -5, -5, 5, 5, paint: "paved", mask: new ClaudeTools.MaskSpec { HeightMin = 5000 }));
        Assert.StartsWith("Paint: ", await r.T.ShapeGround("paint", -5, -5, 5, 5, paint: "paved"));
        Assert.Equal("Claude: paint paved", r.W.Session!.UndoLabel);
    }

    // StampsOffered: the built-in stamps first.
    [Fact]
    public void TheBuiltInStampsComeFirst()
    {
        Assert.Equal(Stamps.BuiltIn.Select(st => st.Name), ClaudeTools.StampsOffered().Take(Stamps.BuiltIn.Length).Select(st => st.Name));
    }

    // stamp: an unknown stamp and a point outside are said; a mountain stamped raises the ground at its middle, one
    // step named for Claude.
    [AvaloniaFact]
    public async Task AStampIsPressedIntoTheGround()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        Assert.StartsWith("No stamp \"Volcano\": Rough hill, ", await r.T.Stamp("Volcano", 0, 0));
        Assert.StartsWith("(500, 0) is outside the open area", await r.T.Stamp("Mountain", 500, 0));
        async Task<float> H() => ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f]]))[0].GetProperty("height").GetSingle();
        float before = await H();
        Assert.StartsWith("Stamped ", await r.T.Stamp("mountain", 0, 0, radius: 15, height: 5));
        Assert.True(await H() > before + 2);
        Assert.Equal("Claude: stamp mountain", r.W.Session!.UndoLabel);
    }

    // import_heightmap: a file that is not there is said; an exported heightmap of the area, put back after the
    // ground was raised, brings it down again.
    [AvaloniaFact]
    public async Task AHeightmapIsImported()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        Assert.StartsWith("That picture cannot be used: ", await r.T.ImportHeightmap(Path.Combine(r.Homestead, "none.png"), -20, -20, 20, 20));
        var scene = r.W.Session!.Scene;
        float before = ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f]]))[0].GetProperty("height").GetSingle();
        byte[] png = TerrainEditor.App.Heightmaps.Encode(scene.W, scene.H, scene.Heights, "test", out _, out _);
        string path = Path.Combine(Path.GetTempPath(), $"vwe-heightmap-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(path, png, TestContext.Current.CancellationToken);
        try
        {
            await r.T.ShapeGround("raise", -10, -10, 10, 10, edge: 0, amount: 4);
            Assert.StartsWith("Imported ", await r.T.ImportHeightmap(path, -32, -32, 32, 32, edge: 0));
            Assert.Equal("Claude: heightmap import", r.W.Session.UndoLabel);
            Assert.Equal(before, ClaudeRun.J(await r.T.GroundAtPoints([[0f, 0f]]))[0].GetProperty("height").GetSingle(), 1);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
