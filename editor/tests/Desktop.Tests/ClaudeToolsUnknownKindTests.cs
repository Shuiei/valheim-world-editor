using System.Numerics;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.ClaudeRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Claude's tools on an object of a kind the game does not name (a mod's), beside the game's own: what it holds is read
/// and changed, it is listed without a name, and it cannot be stood on the ground, as nobody knows how low it reaches.
/// Also pieces and copies stood on the ground, the area's edges included, and a world whose files went away.
/// </summary>
[Collection("World files")]
public class ClaudeToolsUnknownKindTests
{
    /// <summary>The kind no prefab of the game has.</summary>
    private static readonly int Kind = StableHash.Of("vwe_no_such_kind");

    /// <summary>
    /// An object of the unknown kind put in the open area, holding a turn, a short text and one of 2,100 letters.
    /// </summary>
    private static int Unknown(ClaudeRun r, Vector3 at)
    {
        var z = ZdoData.Parse(ZdoBuilder.Blank(Kind, Terrain.PrefabCatalog.Get(StableHash.Of("Beech1"))!.Flags, at, Vector3.Zero, 0f));
        z.SetQuat(1001, new Quaternion(0.5f, 0.25f, 0.75f, 1));
        z.SetString(1002, "short");
        z.SetString(1003, new string('a', 2100));
        return r.W.Session!.Commit("A mod's object", null, [], [(new NewObject(0, Kind, at, Vector3.Zero, 0f, null, false, z.Serialize()), false)])[0];
    }

    /// <summary>The ground's height at a point of the world, in the open area.</summary>
    private static float Ground(ClaudeRun r, float x, float z)
    {
        var s = r.W.Session!.Scene;
        return Picking.HeightAt(s, x - s.Cx, -(z - s.Cz));
    }

    [AvaloniaFact]
    public async Task AnObjectWithoutANameIsListedAndRead()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        int id = Unknown(r, new Vector3(3, 50, 3));

        var got = J(await r.T.GetObject(id));
        Assert.Equal(JsonValueKind.Null, got.GetProperty("name").ValueKind);
        string Value(int key) => got.GetProperty("values").EnumerateArray().Single(v => v.GetProperty("key").GetString() == key.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .GetProperty("value").GetString()!;
        Assert.Equal("0.5 0.25 0.75 1", Value(1001));
        Assert.Equal("short", Value(1002));
        // A long text by its first 2,000 letters.
        Assert.Equal(new string('a', 2000) + "…", Value(1003));

        // Listed with the rest, but no word of a name finds it.
        Assert.Contains(J(await r.T.ListObjects(limit: 2000)).EnumerateArray(), o => o.GetProperty("id").GetInt32() == id);
        int pole = await r.PlaceUnsnapped("wood_pole", 5);
        var poles = J(await r.T.ListObjects(name: "wood_pole", limit: 2000)).EnumerateArray().Select(o => o.GetProperty("id").GetInt32()).ToList();
        Assert.Contains(pole, poles);
        Assert.DoesNotContain(id, poles);

        // The area counts it by its number.
        var names = J(await r.T.DescribeArea()).GetProperty("objectsByName").EnumerateArray().Select(n => n.GetProperty("name").GetString()).ToList();
        var things = r.W.Session!.Scene.Things.Where(t => !t.Gone).GroupBy(t => t.Prefab).ToList();
        Assert.Equal(Math.Min(40, things.Count), names.Count);
        if (things.Count <= 40)
        {
            Assert.Contains(Kind.ToString(System.Globalization.CultureInfo.InvariantCulture), names);
            Assert.Contains("wood_pole", names);
        }
    }

    [AvaloniaFact]
    public async Task AnObjectWithoutANameIsChangedAsAnyOther()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        int id = Unknown(r, new Vector3(3, 50, 3));
        int pole = await r.PlaceUnsnapped("wood_pole", 5);
        ClaudeTools.FieldSpec[] health = [new() { Section = "floats", Key = "health", Value = "5" }];
        Assert.StartsWith("Changed object; its id is now ", await r.T.SetObjectData(id, health));
        Assert.StartsWith("Changed wood_pole; its id is now ", await r.T.SetObjectData(pole, health));
        Assert.True(r.W.Session!.Scene.Things[id].Gone);

        int again = Unknown(r, new Vector3(6, 50, 6));
        int post = await r.PlaceUnsnapped("wood_pole", 7);
        Assert.Equal(" is not a sign: only signs take a text.", await r.T.SetContents(again, text: "Hello"));
        Assert.Equal("wood_pole is not a sign: only signs take a text.", await r.T.SetContents(post, text: "Hello"));
    }

    [AvaloniaFact]
    public async Task OnlyAKnownKindIsStoodOnTheGround()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        int id = Unknown(r, new Vector3(3, 50, 3));
        int pole = await r.PlaceUnsnapped("wood_pole", 5);
        var scene = r.W.Session!.Scene;
        var area = ClaudeTools.Bounds(scene);
        (Vector3 Position, Vector3 Rotation, float Scale) Plan(ClaudeTools.TransformSpec o)
        {
            var (move, problem) = r.T.PlanTransform(scene, o, area);
            Assert.Null(problem);
            return (move!.Value.Position, move.Value.Rotation, move.Value.Scale);
        }
        // Its height kept: how low it reaches is not known.
        Assert.Equal(new Vector3(9, 50, 3), Plan(new() { Id = id, X = 9, OnGround = true }).Position);
        // A turned pole of its own size, then one twice as large.
        var (turnedAt, turned, _) = Plan(new() { Id = pole, X = 9, Pitch = 90, Yaw = 370, Roll = -10, OnGround = true });
        Assert.Equal(new Vector3(90, 10, 350), turned);
        Assert.Equal(Ground(r, 9, 0) - Hammer.Bottom("wood_pole", BlueprintFormats.FromEuler(turned)), turnedAt.Y, 3);
        var (largeAt, straight, size) = Plan(new() { Id = pole, Scale = 2, OnGround = true });
        Assert.Equal((2f, scene.Things[pole].Rotation), (size, straight));
        Assert.Equal(Ground(r, 5, 0) - Hammer.Bottom("wood_pole", Quaternion.Identity, 2), largeAt.Y, 3);
        // A height given, or neither: that, or its own.
        Assert.Equal(44, Plan(new() { Id = pole, Y = 44, OnGround = true }).Position.Y);
        Assert.Equal(scene.Things[pole].Position.Y, Plan(new() { Id = pole, X = 9 }).Position.Y);
    }

    // The area's own edges are part of it: a piece put there stands on the edge's ground.
    [AvaloniaFact]
    public async Task PiecesStandOnTheGroundUpToTheAreasEdges()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        Assert.StartsWith("Nothing put down: none was given.", await r.T.PlacePieces([]));
        (float X, float Z)[] spots = [(0, 0), (32, 0), (-32, 0), (0, 32), (0, -32)];
        var placed = J(await r.T.PlacePieces([.. spots.Select(p => new ClaudeTools.PieceSpec { Prefab = "wood_pole", X = p.X, Z = p.Z, Snap = false })])).GetProperty("placed");
        Assert.Equal(spots.Length, placed.GetArrayLength());
        float below = Hammer.Bottom("wood_pole", Quaternion.Identity);
        for (int k = 0; k < spots.Length; k++)
        {
            var t = r.W.Session!.Scene.Things[placed[k].GetProperty("id").GetInt32()];
            Assert.Equal(Ground(r, spots[k].X, spots[k].Z) - below, t.Position.Y, 3);
        }
    }

    // Moved, copied and replaced: at their own heights, or as high above the ground as they were.
    [AvaloniaFact]
    public async Task ObjectsFollowTheGroundWhenAsked()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        var s = r.W.Session!;
        // A slope across the area's middle, so that the ground differs from place to place.
        await r.T.ShapeGround("raise", 6, -8, 20, 8, amount: 4, edge: 0);
        Assert.NotEqual(Ground(r, 0, 0), Ground(r, 12, 0), 1);
        float Above(int id) => s.Scene.Things[id].Position.Y - Ground(r, s.Scene.Things[id].Position.X, s.Scene.Things[id].Position.Z);

        int pole = await r.PlaceUnsnapped("wood_pole", 0);
        float height = s.Scene.Things[pole].Position.Y, above = Above(pole);
        int Id(string answer, string list) => J(answer).GetProperty(list)[0].GetProperty("id").GetInt32();
        Assert.Equal(height, s.Scene.Things[Id(await r.T.CopyObjects([pole], dx: 12), "copied")].Position.Y, 3);
        Assert.Equal(above, Above(Id(await r.T.CopyObjects([pole], dx: 12, ground: true), "copied")), 3);
        pole = Id(await r.T.MoveObjects([pole], dx: 12), "moved");
        Assert.Equal(height, s.Scene.Things[pole].Position.Y, 3);
        pole = Id(await r.T.MoveObjects([pole], dx: -12, ground: true), "moved");
        Assert.Equal(height + Ground(r, 0, 0) - Ground(r, 12, 0), s.Scene.Things[pole].Position.Y, 3);

        // Another kind in its place: at its height, or on the ground, in its own size.
        int beam = Id(await r.T.ReplaceObjects([pole], "wood_beam"), "replaced");
        Assert.Equal(height + Ground(r, 0, 0) - Ground(r, 12, 0), s.Scene.Things[beam].Position.Y, 3);
        beam = Id(await r.T.ReplaceObjects([beam], "wood_beam", onGround: true), "replaced");
        Assert.Equal(-Hammer.Bottom("wood_beam", Quaternion.Identity), Above(beam), 3);
        beam = Id(await r.T.SetTransform([new ClaudeTools.TransformSpec { Id = beam, Scale = 2 }]), "placed");
        int tree = Id(await r.T.ReplaceObjects([beam], "Beech1", onGround: true), "replaced");
        Assert.Equal((2f, false), (s.Scene.Things[tree].Scale, s.Scene.Things[tree].Piece));
        Assert.Equal(-Hammer.Bottom("Beech1", Quaternion.Identity, 2), Above(tree), 3);
    }

    // A blueprint in the Workshop: where asked, or at the plot's middle.
    [AvaloniaFact]
    public async Task ABlueprintIsAddedToThePlotWhereAsked()
    {
        using var r = new ClaudeRun();
        r.Hut("Hut", "A small wooden hut", "house");
        await r.T.OpenWorkshop();
        var scene = r.W.Session!.Scene;
        Vector2 Floor() => scene.Things.Where(t => !t.Gone && t.Prefab == StableHash.Of("wood_floor")).Select(t => new Vector2(t.Position.X, t.Position.Z)).Last();
        await r.T.AddBlueprint("Hut");
        var middle = Floor();
        await r.T.AddBlueprint("Hut", 8, 6);
        Assert.Equal(2, scene.Things.Count(t => !t.Gone && t.Prefab == StableHash.Of("wood_floor")));
        var asked = Floor();
        Assert.Equal(8 - scene.Cx, asked.X - middle.X, 2);
        Assert.Equal(6 - scene.Cz, asked.Y - middle.Y, 2);
    }

    [AvaloniaFact]
    public async Task ThePaintNeedsAWholeRectangleOrCircle()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        const string Neither = "Give a rectangle (x0, z0, x1, z1) or a circle (x, z, radius).";
        Assert.Equal(Neither, await r.T.PaintArea("dirt"));
        Assert.Equal(Neither, await r.T.PaintArea("dirt", x0: 0));
        Assert.Equal(Neither, await r.T.PaintArea("dirt", 0, 0));
        Assert.Equal(Neither, await r.T.PaintArea("dirt", 0, 0, 4));
        Assert.Equal(Neither, await r.T.PaintArea("dirt", x: 0));
        Assert.Equal(Neither, await r.T.PaintArea("dirt", x: 0, z: 0));
        Assert.StartsWith("painted 25 points", await r.T.PaintArea("dirt", 0, 0, 4, 4));
        // A circle of 1 m: its middle and the four points beside it.
        Assert.StartsWith("painted 5 points", await r.T.PaintArea("paved", x: 10, z: 10, radius: 1));
    }

    // The world's files gone (moved, or a drive taken out): the search and the object say so; one added since is read.
    [AvaloniaFact]
    public async Task WithTheWorldsFilesGoneItIsSaid()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        int pole = await r.PlaceUnsnapped("wood_pole", 5);
        var things = r.W.Session!.Scene.Things;
        int saved = Enumerable.Range(0, things.Count).First(i => !things[i].Gone && !things[i].Runestone && things[i].Id >= 0);
        Assert.True(J(await r.T.GetObject(saved)).TryGetProperty("values", out _));
        // A copy of it, which is made from the file as well.
        Assert.StartsWith("{\"copied\":", await r.T.CopyObjects([saved], dy: 1));
        foreach (string chunk in Directory.GetFiles(r.Dir, "*.chunk", SearchOption.AllDirectories))
        {
            File.Delete(chunk);
        }
        var got = J(await r.T.GetObject(saved));
        Assert.Equal("Its values cannot be read.", got.GetProperty("note").GetString());
        Assert.False(got.TryGetProperty("values", out _));
        Assert.True(J(await r.T.GetObject(pole)).TryGetProperty("values", out _));
        Assert.StartsWith("The search failed: ", await r.T.SearchWorld("home", "texts"));
    }
}
