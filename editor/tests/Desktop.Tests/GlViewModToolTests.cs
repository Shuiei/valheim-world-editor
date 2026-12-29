using System.Numerics;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;
using Xunit;
using Keyboard = Avalonia.Input.KeyModifiers;
using SdkKeys = ValheimWorldEditor.Sdk.KeyModifiers;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The pointer given to a mod's own tool in the 3D view: what it is over (the ground, an extension's mesh, an object with
/// its data, nothing), each press ended, the keys held; and the preview shapes that can be drawn. Runs alone (the
/// extensions are shared).
/// </summary>
[Collection("DataDir")]
public sealed class GlViewModToolTests : IDisposable
{
    /// <summary>Puts no extension back in use.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>A tool keeping what the pointer gave it, and drawing a layer when given one.</summary>
    private sealed class Listening(SceneLayer? layer) : IWorldEditorExtension, IEditorTool, ISceneProvider
    {
        public List<PointerInput> Given { get; } = [];

        public ToolInfo Info { get; } = new("listen", "Listen", "Keeps what it is told.");

        public IReadOnlyList<ToolControl> Controls => [];

        public void Register(IExtensionRegistry registry)
        {
            registry.AddTool(this);
            registry.AddScene(this);
        }

        public SceneLayer? Build(IAreaView area) => layer;

        public void OnChosen(IToolContext ctx)
        {
        }

        public void OnLeft(IToolContext ctx)
        {
        }

        public void OnPointer(IToolContext ctx, PointerInput input) => Given.Add(input);

        public bool OnKey(IToolContext ctx, string key, SdkKeys mods) => false;

        public void OnControl(IToolContext ctx, string id)
        {
        }
    }

    /// <summary>Puts the listening tool in use in a view.</summary>
    private static Listening Use(GlView v, SceneLayer? layer = null)
    {
        var tool = new Listening(layer);
        ModExtensions.UseForTests(("Listen", tool));
        v.ModTool = (Assert.Single(ModExtensions.Tools), new ModToolContext(v, new ModToolPanel(null), _ => { }));
        v.Mode = ToolMode.Mod;
        return tool;
    }

    private static void Near(Vector3 expected, Vector3 found) => Assert.True(Vector3.Distance(expected, found) < 0.3f, $"{found}, not {expected}");

    [AvaloniaFact]
    public void ThePointerOverTheGroundIsItsPointAndSlope()
    {
        var b = new BareGlView(TestScenes.Flat(2));
        var tool = Use(b.V);
        // View 5, 30, 5 is world 37, 30, 27 in this area.
        var from = b.At(5, 30, 5);
        b.W.MouseMove(from);
        b.W.MouseDown(from, MouseButton.Left, RawInputModifiers.Shift);
        b.W.MouseMove(b.At(8, 30, 5), RawInputModifiers.LeftMouseButton);
        b.W.MouseUp(b.At(8, 30, 5), MouseButton.Left);
        Assert.Equal([PointerAction.Move, PointerAction.Press, PointerAction.Drag, PointerAction.Release], tool.Given.Select(g => g.Action));
        Assert.All(tool.Given, g => Assert.Equal(PointerTarget.Ground, g.Target));
        Assert.Equal(SdkKeys.Shift, tool.Given[1].Modifiers);
        Near(new Vector3(37, 30, 27), tool.Given[0].Point);
        Near(new Vector3(40, 30, 27), tool.Given[3].Point);
        Near(Vector3.UnitY, tool.Given[0].Normal);
        // The ray goes through that point, in the world's frame.
        var first = tool.Given[0];
        Near(first.Point, first.Origin + first.Direction * Vector3.Distance(first.Origin, first.Point));
        Assert.Empty(b.V.Selected);
    }

    [AvaloniaFact]
    public void ThePointerOverAnExtensionsMeshIsItsPoint()
    {
        var b = new BareGlView(TestScenes.Flat(2));
        // A floor 4 m a side, 10 m over the area's middle (world 32, 32).
        Vector3[] corners = [new(30, 40, 30), new(30, 40, 34), new(34, 40, 34), new(34, 40, 30)];
        var layer = new SceneLayer();
        layer.Meshes.Add(new SceneMesh(corners, [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY], [0, 1, 2, 0, 2, 3]));
        var tool = Use(b.V, layer);
        SceneLayers.Refresh(b.Scene);
        b.W.MouseMove(b.At(0.5f, 40, 0.5f));
        var over = Assert.Single(tool.Given);
        Assert.Equal(PointerTarget.Scene, over.Target);
        Near(new Vector3(32.5f, 40, 31.5f), over.Point);
        Near(Vector3.UnitY, over.Normal);
    }

    [AvaloniaFact]
    public void ThePointerOverAnObjectGivesTheObject()
    {
        using var world = new TempWorld();
        var scene = WorldScene.Load(world.Dir, 0, 0, 1);
        var session = scene.Session!;
        var sail = new ZdoData { Prefab = StableHash.Of("example_sail") };
        sail.IntList.Add((StableHash.Of("ExampleVehicles_Corners"), 4));
        var at = session.Commit("Two objects", null, [],
        [
            (new NewObject(0, StableHash.Of("Beech1"), new Vector3(0, 46, 0), Vector3.Zero, 2), false),
            (new NewObject(0, sail.Prefab, new Vector3(10, 46, 0), new Vector3(0, 90, 0), 0, Fresh: false, Raw: sail.Serialize()), true),
        ]);
        var b = new BareGlView(session);
        // Each in a box of its own, high over the ground: one at the view's middle, one 10 m east of it.
        b.V.SetBoxes([(at[0], new Vector3(-1, 60, -1), new Vector3(1, 62, 1)), (at[1], new Vector3(9, 60, -1), new Vector3(11, 62, 1))]);
        var tool = Use(b.V);
        b.W.MouseMove(b.At(0, 62, 0));
        b.W.MouseMove(b.At(10, 62, 0));
        Assert.All(tool.Given, g => Assert.Equal((PointerTarget.Thing, Vector3.UnitY), (g.Target, g.Normal)));
        var beech = tool.Given[0].Thing!;
        Assert.Equal(("Beech1", 2f, new Vector3(0, 46, 0)), (beech.Prefab, beech.Scale, tool.Given[0].Point));
        // A kind the game does not name, at its own size, with its data.
        var other = tool.Given[1].Thing!;
        Assert.Equal(("", 1f, new Vector3(0, 90, 0)), (other.Prefab, other.Scale, other.Rotation));
        Assert.True(other.TryGetInt("ExampleVehicles_Corners", out int n));
        Assert.Equal(4, n);
        Assert.Equal(scene.Things[at[1]].Id, Assert.IsType<ObjectView>(other).Id);
    }

    [AvaloniaFact]
    public void AnObjectWithoutDataIsStillWhatThePointerIsOver()
    {
        // The made-up area's world holds no object of that id.
        var b = new BareGlView(TestScenes.Flat(2, new WorldScene.Thing(1, StableHash.Of("wood_wall_half"), new Vector3(37, 30, 37), Vector3.Zero, 0, true)));
        b.V.SetBoxes([(0, new Vector3(4.5f, 30, -5.5f), new Vector3(5.5f, 32, -4.5f))]);
        var tool = Use(b.V);
        b.W.MouseMove(b.At(5, 31.9f, -5));
        var over = Assert.Single(tool.Given);
        Assert.Equal((PointerTarget.Thing, new Vector3(37, 30, 37)), (over.Target, over.Point));
        Assert.Null(over.Thing);
    }

    [AvaloniaFact]
    public void ThePointerOverTheSkyIsOverNothing()
    {
        var b = new BareGlView(TestScenes.Flat(2));
        var tool = Use(b.V);
        b.V.SetCamera(new Vector3(0, 100, 1), new Vector3(0, 200, 0), (float)(BareGlView.ViewSize.Width / BareGlView.ViewSize.Height));
        b.W.MouseMove(new Point(400, 300));
        var over = Assert.Single(tool.Given);
        Assert.Equal((PointerTarget.None, Vector3.Zero), (over.Target, over.Point));
        Assert.True(over.Direction.Y > 0.9f, $"the ray goes {over.Direction}");
        // No tool any more: the pointer is given to none.
        b.V.ModTool = null;
        b.W.MouseMove(new Point(410, 300));
        Assert.Single(tool.Given);
    }

    // The pointer let go where no ray can be made (no area shown any more): the tool is told all the same, so each press
    // it is given ends.
    [AvaloniaFact]
    public void AReleaseIsGivenWithoutAnArea()
    {
        var v = new GlView();
        var tool = Use(v);
        PrivateMethods.Call(typeof(GlView), "PointMod", v, PointerAction.Drag, default(Point), Keyboard.None);
        Assert.Empty(tool.Given);
        PrivateMethods.Call(typeof(GlView), "PointMod", v, PointerAction.Release, default(Point), Keyboard.Alt);
        var end = Assert.Single(tool.Given);
        Assert.Equal((PointerAction.Release, PointerTarget.None, SdkKeys.Alt, Vector3.Zero), (end.Action, end.Target, end.Modifiers, end.Direction));
    }

    [Theory]
    [InlineData(Keyboard.None, SdkKeys.None)]
    [InlineData(Keyboard.Shift, SdkKeys.Shift)]
    [InlineData(Keyboard.Control, SdkKeys.Ctrl)]
    [InlineData(Keyboard.Meta, SdkKeys.Ctrl)]
    [InlineData(Keyboard.Control | Keyboard.Alt | Keyboard.Shift, SdkKeys.Ctrl | SdkKeys.Alt | SdkKeys.Shift)]
    public void TheKeysHeldAreTheSdks(Keyboard held, SdkKeys given) => Assert.Equal(given, GlView.Keys(held));

    [AvaloniaFact]
    public void APreviewKeepsOnlyTheShapesThatCanBeDrawn()
    {
        var b = new BareGlView(TestScenes.Flat(2));
        Vector3[] corners = [new(32, 31, 32), new(33, 31, 32), new(32, 31, 33)];
        var red = new Vector4(1, 0, 0, 0.5f);
        Vector3[] With(Vector3 bad) => [corners[0], corners[1], bad];
        b.V.SetModPreview(b.Scene,
        [
            null!,
            new Shape(null!, [0, 1, 2], red),
            new Shape(corners, null!, red),
            new Shape(corners, [0, 1], red),
            new Shape(corners, [0, 1, 3], red),
            new Shape(corners, [0, 1, -1], red),
            new Shape(With(new Vector3(float.NaN, 0, 0)), [0, 1, 2], red),
            new Shape(With(new Vector3(0, float.PositiveInfinity, 0)), [0, 1, 2], red),
            new Shape(With(new Vector3(0, 0, float.NaN)), [0, 1, 2], red),
            new Shape(corners, [0, 1, 2], red),
        ]);
        var (color, triangles) = Assert.Single(((Vector4, float[])[])PrivateMember.Get(b.V, "_modPreview")!);
        Assert.Equal(red, color);
        // In the view's frame: from the area's middle (32, 32), north as -z.
        Assert.Equal([0, 31, 0, 1, 31, 0, 0, 31, -1], triangles);
        b.V.SetModPreview(b.Scene, []);
        Assert.Empty(((Vector4, float[])[])PrivateMember.Get(b.V, "_modPreview")!);
    }

    // Those with more than a colour are drawn lit and textured (ShapeMesh.IsRich), apart from the flat ones; checked alike.
    [AvaloniaFact]
    public void APreviewsTexturedShapesAreKeptApart()
    {
        var b = new BareGlView(TestScenes.Flat(2));
        Vector3[] corners = [new(32, 31, 32), new(33, 31, 32), new(32, 31, 33)];
        var wooden = new Shape(corners, [0, 1, 2], Vector4.One) { Material = "wood" };

        b.V.SetModPreview(b.Scene, [new Shape(corners, [0, 1, 2], Vector4.One), wooden, new Shape(corners, [0, 1, 2], Vector4.One) { Normals = [Vector3.UnitY] }]);

        Assert.Single(((Vector4, float[])[])PrivateMember.Get(b.V, "_modPreview")!);
        object rich = PrivateMember.Get(b.V, "_modRich")!;
        Assert.Same(wooden, Assert.Single((Shape[])rich.GetType().GetProperty("Shapes")!.GetValue(rich)!));
        b.V.SetModPreview(b.Scene, []);
        Assert.Null(PrivateMember.Get(b.V, "_modRich"));
    }
}
