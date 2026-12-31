using System.Numerics;
using Avalonia;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What the mods' extensions draw of the area's things (GlView.Shapes): each thing clicked, boxed and outlined by its own
/// triangles, a rope to another object by its anchor, and the stand-in box drawn only where nothing else is. Runs alone
/// (the extensions are shared).
/// </summary>
[Collection("DataDir")]
public sealed class GlViewShapesTests : IDisposable
{
    /// <summary>The kinds of the mod: sails, and anchors with a rope.</summary>
    private const string Sail = "zz_test_sail", Anchor = "zz_test_anchor";

    /// <summary>The data key of how wide a sail is.</summary>
    private const string Wide = "zz_test_wide";

    /// <summary>Its value for an anchor, which has a rope in place of a cloth.</summary>
    private const int Rope = -1;

    private readonly TempWorld _world = new();
    private readonly BareGlView _b;

    /// <summary>A sail 2 m wide 20 m west of the middle, one 12 m wide at it, one that is not woven yet, and an anchor to the south.</summary>
    private readonly int _small, _large, _bare, _anchor;

    public GlViewShapesTests()
    {
        var session = WorldScene.Load(_world.Dir, 0, 0, 1).Session!;
        // (After the world is opened, which puts the settings' extensions in use.)
        ModExtensions.UseForTests(("Sails", new Mod()));
        var at = session.Commit("The mod's objects", null, [],
        [
            (Object(Sail, new Vector3(-20, 46, 0), 2), true),
            (Object(Sail, new Vector3(0, 46, 0), 12), true),
            (Object(Sail, new Vector3(-20, 60, 8), 0), true),
            (Object(Anchor, new Vector3(0, 60, -12), Rope), true),
        ]);
        (_small, _large, _bare, _anchor) = (at[0], at[1], at[2], at[3]);
        _b = new BareGlView(session);
    }

    /// <summary>Puts no extension back in use, and deletes the world.</summary>
    public void Dispose()
    {
        ModExtensions.Forget();
        _world.Dispose();
    }

    private static NewObject Object(string prefab, Vector3 at, int wide)
    {
        var z = new ZdoData { Prefab = StableHash.Of(prefab) };
        z.IntList.Add((StableHash.Of(Wide), wide));
        return new NewObject(0, z.Prefab, at, Vector3.Zero, 0, Fresh: false, Raw: z.Serialize());
    }

    /// <summary>
    /// Draws a sail as a triangle lying 14 m over it (to the east and the north of it, as wide as its data says, none when
    /// that is 0), and from an anchor a rope 15 m to the east, in the world's frame.
    /// </summary>
    private sealed class Mod : IWorldEditorExtension, IShapeProvider
    {
        public void Register(IExtensionRegistry registry) => registry.AddShapes(this, Sail, Anchor);

        public IEnumerable<Shape> ShapesOf(IObjectView obj, IWorldView world)
        {
            if (!obj.TryGetInt(Wide, out int wide))
            {
                yield break;
            }
            if (wide == Rope)
            {
                var from = obj.Position;
                yield return new Shape([from, from + new Vector3(15, 0, 0), from + new Vector3(15, 0, 1)], [0, 2, 1], Vector4.One) { WorldSpace = true, BothSides = true };
            }
            else if (wide > 0)
            {
                yield return new Shape([new(0, 14, 0), new(wide, 14, 0), new(0, 14, wide)], [0, 2, 1], Vector4.One) { BothSides = true };
            }
        }
    }

    /// <summary>The things placed with their boxes as the first frame would, once their models were looked for (there are none).</summary>
    /// <returns>How many of each prefab the stand-in box is drawn for.</returns>
    private async Task<Dictionary<int, int>> Placed()
    {
        _b.V.ReadModels();
        int[] kinds = [StableHash.Of(Sail), StableHash.Of(Anchor)];
        for (int i = 0; i < 200 && kinds.Except(_b.V.ModelsWaiting.Select(w => w.Prefab)).Any(); i++)
        {
            await Task.Delay(50);
        }
        return _b.V.PlaceThings();
    }

    /// <summary>What a click there finds: a point of the view (x east, z south) at the sails' height.</summary>
    private int? Clicked(float x, float z)
    {
        _b.V.Pick(_b.At(x, 60, z), BareGlView.ViewSize, PickHow.Only);
        return _b.V.Selected.Count == 0 ? null : Assert.Single(_b.V.Selected);
    }

    [AvaloniaFact]
    public async Task AThingIsClickedAnywhereOnItsOwnShapesAndNowhereElse()
    {
        await Placed();

        Assert.Equal(_large, Clicked(0.5f, -0.5f));
        Assert.Equal(_large, Clicked(11, -0.5f));
        Assert.Equal(_large, Clicked(0.5f, -11));
        // In its box, beside the triangle.
        Assert.Null(Clicked(11, -11));
        Assert.Equal(_small, Clicked(-19.5f, -0.5f));
        // As far from the small one as the large one reaches.
        Assert.Null(Clicked(-9.5f, -0.5f));
    }

    [AvaloniaFact]
    public async Task ARopeSelectsTheObjectItIsOf()
    {
        await Placed();

        Assert.Equal(_anchor, Clicked(14.5f, 11.5f));
        Assert.Null(Clicked(14.5f, 8));
    }

    [AvaloniaFact]
    public async Task ABoxSelectionTakesWhatIsSeenOfTheShapes()
    {
        await Placed();

        Assert.Equal([_large], _b.V.SeenIn(new Rect(_b.At(9, 60, -2.5f), _b.At(11, 60, -0.2f)), BareGlView.ViewSize));
        Assert.Empty(_b.V.SeenIn(new Rect(_b.At(9, 60, -11.5f), _b.At(11.5f, 60, -9)), BareGlView.ViewSize));
    }

    [AvaloniaFact]
    public async Task TheStandInBoxIsDrawnWhereNothingElseIs()
    {
        var boxes = await Placed();

        // The sail not woven yet, and the anchor: a rope alone does not show where it is.
        Assert.Equal((1, 1), (boxes[StableHash.Of(Sail)], boxes[StableHash.Of(Anchor)]));
        Assert.Equal(_bare, _b.V.ObjectAt(_b.At(-20, 62, -8), BareGlView.ViewSize));
        // Selected, only what is not drawn yet is boxed: the others wait for their outline.
        _b.V.Select([_small, _large, _bare]);
        Assert.Equal([_bare], (List<int>)PrivateMethods.Call(typeof(GlView), "MakeOutlineParts", _b.V, _b.Scene)!);
    }

    [AvaloniaFact]
    public async Task AHiddenThingsShapesGoWithItAndComeBack()
    {
        await Placed();

        _b.V.Hide([_large]);
        _b.V.PlaceThings();
        Assert.Null(Clicked(0.5f, -0.5f));
        Assert.Equal(_small, Clicked(-19.5f, -0.5f));

        Assert.Equal(1, _b.V.ShowHidden());
        _b.V.PlaceThings();
        Assert.Equal(_large, Clicked(0.5f, -0.5f));
    }
}
