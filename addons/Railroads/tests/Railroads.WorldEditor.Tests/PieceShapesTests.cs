using System.Numerics;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace Railroads.WorldEditor.Tests;

/// <summary>
/// The mod's pieces drawn from their models: each part in the game's material the mod gives it (in a plain colour by an
/// editor that has none), in the piece's own frame; a vehicle's
/// wheels under each axle (the locomotive's small ones and its big driving wheels) and its couplers where its model says;
/// the old station's legs unless it was built without; the hand cart's pump handle leaning as it was left; the
/// drawbridge's leaves, chains and weights lowered or raised; the crossing barrier's arm raised, the crossing lights'
/// lamps unlit; nothing without the model.
/// </summary>
public sealed class PieceShapesTests : IDisposable
{
    private readonly ModFolder _mod = new();
    private readonly List<string> _log = [];
    private readonly ModelLibrary _models;

    public PieceShapesTests()
    {
        _models = new ModelLibrary(new FakeHost { Plugin = _mod.Plugin }, _log.Add);
    }

    public void Dispose() => _mod.Dispose();

    private static RailPiece Piece(string prefab) => RailroadsMod.Pieces.Single(p => p.Prefab == prefab);

    /// <summary>What an object is drawn with; <paramref name="materials"/> false: by an editor before 1.151.0.</summary>
    private List<Shape> Shapes(string prefab, FakeObject? obj = null, bool materials = true) =>
        [.. new PieceShapes(Piece(prefab), _models, materials).ShapesOf(obj ?? new FakeObject(prefab), new NoWorld())];

    private static readonly string Wood = Finish.Wood.Material!, Stone = Finish.Stone.Material!, Iron = Finish.Iron.Material!;

    /// <summary>The colour of what the mod paints without a texture.</summary>
    private static Vector4 Paint(Vector4 colour) => Finish.Painted(colour).Tint;

    [Fact]
    public void TrackIsDrawnInTheGamesMaterials()
    {
        _mod.Put("track_straight_8", ModelBytes.Write([
            ("wood", [Vector3.Zero, Vector3.UnitZ, Vector3.UnitX], [0, 1, 2]),
            ("stone", [Vector3.UnitY, new Vector3(0, 1, 1), new Vector3(1, 1, 0)], [0, 1, 2]),
        ]));

        var shapes = Shapes("bf_track_straight_8");

        Assert.Equal([Wood, Stone], shapes.Select(s => s.Material));
        Assert.Equal([Finish.Wood.Plain, Finish.Stone.Plain], shapes.Select(s => s.PlainColor));
        Assert.Equal([Vector3.UnitY, new Vector3(0, 1, 1), new Vector3(1, 1, 0)], shapes[1].Vertices);
        Assert.All(shapes, s =>
        {
            Assert.False(s.WorldSpace || s.BothSides);
            Assert.Equal(Vector4.One, s.Color);
            Assert.Equal(Enumerable.Repeat(ModelBytes.Normal, 3), s.Normals);
            Assert.Equal(Enumerable.Repeat(ModelBytes.Uv, 3), s.Uvs);
            Assert.Null(s.Picture);
        }, throwIfEmpty: true);
        Assert.Equal(Finish.Iron, Finish.Of("iron"));
        Assert.Empty(_log);
    }

    // An editor before 1.151.0 has no materials for shapes: the add-on gives it what it always took.
    [Fact]
    public void AnOlderEditorIsGivenPlainColours()
    {
        _mod.Put("wagon", ModelBytes.Triangle("wood", Vector3.Zero));
        var red = new FakeObject("bf_wagon");
        red.Ints[RailroadsMod.Keys.Paint] = 1;

        var plain = Assert.Single(Shapes("bf_wagon", materials: false));
        var painted = Assert.Single(Shapes("bf_wagon", red, materials: false));

        Assert.Equal(Finish.Wood.Plain, plain.Color);
        Assert.Equal(VehicleLook.WoodOf(red, () => null).Plain, painted.Color);
        Assert.All([plain, painted], s => Assert.True(s.Material == null && s.Normals == null && s.Uvs == null && s.PlainColor == null), throwIfEmpty: true);
    }

    [Fact]
    public void WithoutItsModelAPieceHasNoShape()
    {
        Assert.Empty(Shapes("bf_track_loop"));
        Assert.Contains("track_loop.bfm", Assert.Single(_log), StringComparison.Ordinal);
    }

    [Fact]
    public void AWagonStandsOnAWheelSetUnderEachAxle()
    {
        _mod.Put("wagon", ModelBytes.Triangle("wood", new Vector3(0, 1, 0), axles: [new Vector3(0, 0.4f, -1.5f), new Vector3(0, 0.4f, 1.5f)]));
        _mod.Put("axle", ModelBytes.Triangle("iron", Vector3.Zero));

        var shapes = Shapes("bf_wagon");

        Assert.Equal(3, shapes.Count);
        Assert.Equal(new Vector3(0, 0.4f, -1.5f), shapes[1].Vertices[0]);
        Assert.Equal(new Vector3(0, 0.4f, 1.5f), shapes[2].Vertices[0]);
        Assert.Equal(Iron, shapes[2].Material);
    }

    [Fact]
    public void TheLocomotiveHasSmallWheelsAndItsDrivingWheels()
    {
        _mod.Put("locomotive", ModelBytes.Triangle("iron", new Vector3(0, 2, 0), axles: [new Vector3(0, 0.4f, 2)]));
        _mod.Put("axle", ModelBytes.Triangle("wood", Vector3.Zero));
        _mod.Put("axle_small", ModelBytes.Triangle("stone", Vector3.Zero));
        _mod.Put("axle_big", ModelBytes.Triangle("iron", Vector3.Zero));

        var shapes = Shapes(RailroadsMod.Locomotive);

        Assert.Equal(3, shapes.Count);
        Assert.Equal((new Vector3(0, 0.4f, 2), Stone), (shapes[1].Vertices[0], shapes[1].Material));
        Assert.Equal(RailroadsMod.BigAxleAt, shapes[2].Vertices[0]);
    }

    // Railroads 0.6.4 on: the models say where the driving wheels and the bells are.
    [Fact]
    public void TheLocomotivesPartsStandWhereItsModelsSay()
    {
        var axle = new Vector3(0, 1.5f, -2.5f);
        Vector3[] bells = [new(-1, 2.7f, -2), new(1, 2.7f, -2)];
        Vector3[] corners = [new(0, 2, 0), new(0, 2, 1), new(1, 2, 0)];
        _mod.Put("locomotive", ModelBytes.Write([("wood", corners, [0, 1, 2])], places: [("big_axle", axle)]));
        _mod.Put("axle_big", ModelBytes.Triangle("stone", Vector3.Zero));
        _mod.Put(RailroadsMod.BellArms, ModelBytes.Write([("iron", corners, [0, 1, 2])], places: [("bell0", bells[0]), ("bell1", bells[1])]));
        _mod.Put(RailroadsMod.Bell, ModelBytes.Triangle("iron", Vector3.Zero));
        var belled = new FakeObject(RailroadsMod.Locomotive);
        belled.Ints[RailroadsMod.Keys.UpgradeBells] = 1;

        var shapes = Shapes(RailroadsMod.Locomotive, belled);

        Assert.Equal(axle, Assert.Single(shapes, s => s.Material == Stone).Vertices[0]);
        Assert.Equal(bells, shapes.Where(s => s.Color == Paint(RailroadsMod.BellColour)).Select(s => s.Vertices[0]));
        Assert.Empty(_log);
    }

    [Fact]
    public void TheOldStationHasItsLegsUnlessBuiltWithout()
    {
        _mod.Put("station", ModelBytes.Triangle("wood", new Vector3(2, 1, 0)));
        _mod.Put("station_legs", ModelBytes.Triangle("wood", new Vector3(2, 0, 0)));
        var bare = new FakeObject(RailroadsMod.OldStation);
        bare.Ints[RailroadsMod.Keys.Bare] = 1;

        Assert.Equal(2, Shapes(RailroadsMod.OldStation).Count);
        Assert.Single(Shapes(RailroadsMod.OldStation, bare));
    }

    [Fact]
    public void TheHandCartsPumpHandleLeansAsLeft()
    {
        _mod.Put("handcart", ModelBytes.Triangle("wood", new Vector3(0, 1, 0)));
        _mod.Put("handcart_beam", ModelBytes.Write([("wood", [Vector3.Zero, new Vector3(0, 0, 1), Vector3.UnitX], [0, 1, 2])]));
        var leaning = new FakeObject(RailroadsMod.Handcart);
        leaning.Floats[RailroadsMod.Keys.Beam] = 7.5f;

        var level = Shapes(RailroadsMod.Handcart)[1].Vertices;
        var leant = Shapes(RailroadsMod.Handcart, leaning)[1].Vertices;

        Assert.Equal(RailroadsMod.BeamAt + Vector3.UnitZ, level[1]);
        // 7.5 × 12° = 90° about x: the handle's end turned from forward to down (Unity's turn, as the game's).
        Assert.Equal(RailroadsMod.BeamAt.Y - 1, leant[1].Y, 4);
        Assert.Equal(RailroadsMod.BeamAt.Z, leant[1].Z, 4);
    }

    [Fact]
    public void AVehiclesCouplersStandOutWhereItsModelSays()
    {
        // Railroads 0.3.0 on: a coupler's box at each end of the wagon, a box of another size besides.
        _mod.Put("wagon", ModelBytes.Write([("wood", [new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 0)], [0, 1, 2])],
            given: [new(new Vector3(0, 1.14f, 1.83f), RailroadsMod.CouplerBox), new(new Vector3(0, 1.14f, -1.83f), RailroadsMod.CouplerBox)]));
        _mod.Put("coupler", ModelBytes.Triangle("iron", Vector3.Zero));

        var shapes = Shapes("bf_wagon");

        Assert.Equal(3, shapes.Count);
        // Each from its box's inner end outwards, 0.45 m: forward at the front, turned half round at the back.
        Assert.True(Vector3.Distance(new Vector3(0, 1.14f, 1.605f), shapes[1].Vertices[0]) < 1e-5f, shapes[1].Vertices[0].ToString());
        Assert.Equal(1.605f + 1, shapes[1].Vertices[1].Z, 4);
        Assert.True(Vector3.Distance(new Vector3(0, 1.14f, -1.605f), shapes[2].Vertices[0]) < 1e-5f, shapes[2].Vertices[0].ToString());
        Assert.Equal(-1.605f - 1, shapes[2].Vertices[1].Z, 4);
        Assert.All(shapes.Skip(1), s => Assert.Equal(Iron, s.Material), throwIfEmpty: true);
    }

    [Fact]
    public void AnOlderVehicleHasItsCouplersOnItsBody()
    {
        // Railroads before 0.3.0: no coupler's box, the body has them; the coupler's model is not even looked for.
        _mod.Put("wagon", ModelBytes.Triangle("wood", new Vector3(0, 1, 0)));

        Assert.Single(Shapes("bf_wagon"));
        Assert.Empty(_log);
    }

    [Fact]
    public void TheDrawbridgesLeavesStandUpWhenItIsRaised()
    {
        PutBridge();
        var raised = new FakeObject(RailroadsMod.Drawbridge);
        raised.Ints[RailroadsMod.Keys.BridgeUp] = 1;

        var down = Shapes(RailroadsMod.Drawbridge);
        var up = Shapes(RailroadsMod.Drawbridge, raised);

        // The towers, then one shape a material of the moving parts: the leaves' stone, the iron of the rest.
        Assert.Equal([Wood, Stone, Iron], down.Select(s => s.Material));
        Assert.All(down, s => Assert.True(s.Normals!.Length == s.Vertices.Length && s.Uvs!.Length == s.Vertices.Length), throwIfEmpty: true);
        // Raised, a leaf's planks face along the bridge where they faced up.
        Assert.Equal(1, Vector3.Dot(up[1].Normals![0], -Vector3.UnitZ), 4);
        // A leaf's far end, 8 m along it from its hinge: in the middle of the bridge lowered, 8 m up raised.
        Assert.Equal(0.34f, down[1].Vertices.Max(v => v.Y), 4);
        Assert.Equal(8.34f, up[1].Vertices.Max(v => v.Y), 4);
        Assert.Contains(down[1].Vertices, v => Vector3.Distance(v, new Vector3(0, 0.34f, 8)) < 1e-4f);
        // 4 sheaves, 4 pinions, 4 weights and 4 chains of 58 links, a triangle each.
        Assert.Equal(3 * (4 + 4 + 4 + (4 * 58)), down[2].Triangles.Length);
    }

    [Fact]
    public void ADrawbridgeWithoutItsChainsModelIsDrawnWithout()
    {
        PutBridge(links: false);

        var shapes = Shapes(RailroadsMod.Drawbridge);

        Assert.Equal(3 * (4 + 4 + 4), shapes[2].Triangles.Length);
        Assert.Contains("track_drawbridge_link.bfm", Assert.Single(_log), StringComparison.Ordinal);
    }

    /// <summary>The drawbridge's models: its towers in wood, its leaves in stone, the rest one iron triangle each.</summary>
    private void PutBridge(bool links = true)
    {
        _mod.Put("track_drawbridge", ModelBytes.Triangle("wood", new Vector3(3, 0, 0)));
        _mod.Put(DrawbridgeParts.Leaf, ModelBytes.Write([("stone", [Vector3.Zero, new Vector3(0, 0, 8), Vector3.UnitX], [0, 1, 2])]));
        foreach (string part in DrawbridgeParts.Models.Where(m => m != DrawbridgeParts.Leaf && (links || m != DrawbridgeParts.Link)))
        {
            _mod.Put(part, ModelBytes.Triangle("iron", Vector3.Zero));
        }
    }

    // What the train workshop did to a vehicle (Railroads 0.5.7 on).
    [Fact]
    public void AVehiclesWoodIsPainted()
    {
        _mod.Put("wagon", ModelBytes.Write([
            ("wood", [Vector3.Zero, Vector3.UnitZ, Vector3.UnitX], [0, 1, 2]),
            ("iron", [Vector3.Zero, Vector3.UnitZ, Vector3.UnitX], [0, 1, 2]),
        ]));
        var red = new FakeObject("bf_wagon");
        red.Ints[RailroadsMod.Keys.Paint] = 1;

        var shapes = Shapes("bf_wagon", red);

        // The paint tints the wood, whose grain stays; the iron keeps its own look.
        Assert.Equal([Wood, Iron], shapes.Select(s => s.Material));
        Assert.Equal([VehicleLook.WoodOf(red, () => null).Tint, Vector4.One], shapes.Select(s => s.Color));
        Assert.NotEqual(Vector4.One, shapes[0].Color);
        Assert.Equal(Vector4.One, Shapes("bf_wagon")[0].Color);
    }

    [Fact]
    public void AVehicleCoveredWithIronHasTheModsPictureOfPlates()
    {
        _mod.Put("wagon", ModelBytes.Triangle("wood", Vector3.Zero, axles: [Vector3.UnitY]));
        _mod.Put("axle", ModelBytes.Triangle("wood", Vector3.Zero));
        _mod.PutPlates([1, 2, 3]);
        var iron = new FakeObject("bf_wagon");
        iron.Ints[RailroadsMod.Keys.WoodLook] = 2;

        var shapes = Shapes("bf_wagon", iron);

        Assert.Equal(2, shapes.Count);
        Assert.Equal([1, 2, 3], shapes[0].Picture!.File);
        // One picture for every part and every redraw: the editor reads it once.
        Assert.Same(shapes[0].Picture, shapes[1].Picture);
        Assert.Same(shapes[0].Picture, Shapes("bf_wagon", iron)[0].Picture);
        // Laid as the mod lays it, a little over once a place.
        Assert.All(shapes, s => Assert.Equal(ModelBytes.Uv * new Vector2(1.12f, 1.095f), s.Uvs![0]), throwIfEmpty: true);
        Assert.Empty(_log);
    }

    [Fact]
    public void ALocomotiveShowsWhatWasBoughtForIt()
    {
        _mod.Put("locomotive", ModelBytes.Triangle("wood", Vector3.Zero));
        foreach (string part in new[] { "axle", "axle_small", "axle_big", RailroadsMod.Catcher, RailroadsMod.BellArms, RailroadsMod.Bell })
        {
            _mod.Put(part, ModelBytes.Triangle("iron", Vector3.Zero));
        }
        var bought = new FakeObject(RailroadsMod.Locomotive);
        int plain = Shapes(RailroadsMod.Locomotive, bought).Count;

        bought.Ints[RailroadsMod.Keys.UpgradeCatcher] = 2;
        Assert.Equal(plain + 1, Shapes(RailroadsMod.Locomotive, bought).Count);

        bought.Ints[RailroadsMod.Keys.UpgradeBells] = 1;
        var shapes = Shapes(RailroadsMod.Locomotive, bought);
        Assert.Equal(RailroadsMod.BellsAt, shapes.Where(s => s.Color == Paint(RailroadsMod.BellColour)).Select(s => s.Vertices[0]));
        Assert.Equal(8, RailroadsMod.BellsAt.Distinct().Count());
        Assert.Empty(_log);
    }

    [Theory]
    [InlineData("bf_wagon", "wagon")]
    [InlineData("bf_wagon_flat", "flatbed")]
    public void StringLightsHaveTheirWireAndTheirColouredBulbs(string prefab, string model)
    {
        _mod.Put(model, ModelBytes.Triangle("wood", Vector3.Zero));
        _mod.Put($"lights_{model}", ModelBytes.Triangle("wood", Vector3.Zero));
        for (int i = 0; i < 4; i++)
        {
            _mod.Put($"lights_{model}_{i}", ModelBytes.Triangle("iron", Vector3.Zero));
        }
        var lit = new FakeObject(prefab);
        lit.Ints[RailroadsMod.Keys.UpgradeLights] = 1;

        var shapes = Shapes(prefab, lit);
        Assert.Equal([Vector4.One, Paint(RailroadsMod.WireColour), .. RailroadsMod.BulbColours], shapes.Select(s => s.Color));
        // The wire and the bulbs are painted without a texture, but shaded.
        Assert.All(shapes.Skip(1), s => Assert.True(s.Material == null && s.Uvs == null && s.Normals != null), throwIfEmpty: true);
        Assert.Single(Shapes(prefab));
        Assert.Empty(_log);
    }

    // The fitted track: the 1 m straight bent along its line; without a far end, its own model as the game shows it.
    [Fact]
    public void AFittedTrackIsDrawnBentAlongItsLine()
    {
        _mod.Put("track_fit", ModelBytes.Write([("iron", [Vector3.Zero, Vector3.UnitZ, Vector3.UnitX], [0, 1, 2])]));
        _mod.Put(FittedTrack.RailModelName, ModelBytes.Write([("stone", [new Vector3(0.7f, 0.3f, 0), new Vector3(0.7f, 0.3f, 1), new Vector3(0.7f, 0.4f, 0)], [0, 1, 2])]));
        var fit = new FakeObject(RailroadsMod.FittedTrack);

        Assert.Equal([Iron], Shapes(RailroadsMod.FittedTrack, fit).Select(s => s.Material));

        fit.Vectors[RailroadsMod.Keys.FitEnd] = new Vector3(0, 0, 6);
        var shape = Assert.Single(Shapes(RailroadsMod.FittedTrack, fit));
        Assert.Equal(Stone, shape.Material);
        Assert.Equal(3 * 6, shape.Vertices.Length);
        Assert.Equal(6, shape.Vertices.Max(v => v.Z), 3);
    }

    // The crossing barrier (Railroads 0.4.7): its arm along z from its pin, raised upright with its stripes, as with no train coming.
    [Fact]
    public void TheCrossingBarriersArmStandsRaisedWithItsRedStripes()
    {
        _mod.Put("crossing_barrier", ModelBytes.Triangle("wood", Vector3.Zero));
        _mod.Put(RailroadsMod.CrossingArm, ModelBytes.Write([("wood", [Vector3.Zero, new Vector3(0, 0, 4.3f), new Vector3(0, 0.1f, 0)], [0, 1, 2])]));
        _mod.Put(RailroadsMod.CrossingStripes, ModelBytes.Write([("iron", [new Vector3(0, 0, 0.64f), new Vector3(0, 0, 4.24f), new Vector3(0, 0.1f, 1)], [0, 1, 2])]));

        var shapes = Shapes(RailroadsMod.CrossingBarrier);

        Assert.Equal([Wood, Wood, null], shapes.Select(s => s.Material));
        Assert.Equal(Paint(RailroadsMod.StripesColour), shapes[2].Color);
        // The arm's tip, 4.3 m along it: straight above its pin, 1.45 m up.
        Assert.True(Vector3.Distance(new Vector3(0, 1.45f + 4.3f, 0), shapes[1].Vertices[1]) < 1e-4f, shapes[1].Vertices[1].ToString());
        Assert.True(Vector3.Distance(new Vector3(0, 1.45f + 4.24f, 0), shapes[2].Vertices[1]) < 1e-4f, shapes[2].Vertices[1].ToString());
        Assert.Empty(_log);
    }

    [Fact]
    public void TheCrossingLightsHaveTwoUnlitLamps()
    {
        _mod.Put("crossing_lights", ModelBytes.Triangle("wood", Vector3.Zero));
        _mod.Put(RailroadsMod.CrossingLamp, ModelBytes.Triangle("iron", Vector3.Zero));

        var shapes = Shapes(RailroadsMod.CrossingLights);

        Assert.Equal([Wood, null, null], shapes.Select(s => s.Material));
        Assert.All(shapes.Skip(1), s => Assert.Equal(Paint(RailroadsMod.LampColour), s.Color), throwIfEmpty: true);
        Assert.Equal([new Vector3(0, 1.9f, -0.55f), new Vector3(0, 1.9f, 0.55f)], shapes.Skip(1).Select(s => s.Vertices[0]));
    }
}
