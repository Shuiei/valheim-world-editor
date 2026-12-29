using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using ModelContextProtocol.Protocol;
using SkiaSharp;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.ClaudeRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What Claude's tools answer when they do nothing: no area open, one coordinate without the other, a biome there is
/// not, ground nothing passes the mask of, ids of nothing; and that nothing is changed then.
/// </summary>
[Collection("World files")]
public class ClaudeToolsRefusalsTests
{
    private const string NoArea = "No area is open: open_area (a world) or open_workshop first.";

    /// <summary>Ground higher than any there is: nothing passes.</summary>
    private static ClaudeTools.MaskSpec Nothing => new() { HeightMin = 5000 };

    private static ClaudeTools.MaskSpec NoSuchBiome => new() { Biomes = ["Nowhere"] };

    /// <summary>A 4 x 4 greyscale PNG, black in one corner to white in the other, in the folder.</summary>
    private static string Picture(string dir)
    {
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "Slope.png");
        using var bmp = new SKBitmap(4, 4);
        for (int k = 0; k < 16; k++)
        {
            byte v = (byte)(k * 17);
            bmp.SetPixel(k % 4, k / 4, new SKColor(v, v, v));
        }
        using var png = SKImage.FromBitmap(bmp).Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(file, png.ToArray());
        return file;
    }

    [AvaloniaFact]
    public async Task WithNoAreaOpenEachChangeSaysToOpenOne()
    {
        using var r = new ClaudeRun();
        Assert.Equal(NoArea, await r.T.RegrowNature(0, 0, 10, 10));
        Assert.Equal(NoArea, await r.T.ImportHeightmap("none.png", 0, 0, 10, 10));
        Assert.Equal(NoArea, await r.T.ReplaceObjects([0], "Birch1"));
        Assert.Equal(NoArea, await r.T.DigPath("river", [[0f, 0f], [5f, 5f]]));
        Assert.Equal(NoArea, await r.T.ShapeGround("smooth", 0, 0, 10, 10));
        Assert.Equal(NoArea, await r.T.ResetZones(0, 0, 10, 10));
        Assert.Equal(NoArea, await r.T.GenerateDungeon());
        Assert.Equal(NoArea, await r.T.AddDungeonRoom(0, 0, "cave_new_corridor03"));
        Assert.Equal(NoArea, await r.T.RemoveDungeonRoom(0, 0));
        Assert.Equal(NoArea, await r.T.CloseDungeonEnds(0));
        Assert.Equal(NoArea, await r.T.SetDungeonDoor(0, 0));
        Assert.Equal(NoArea, await r.T.Undo());
        Assert.Equal(NoArea, await r.T.Redo());
        Assert.Equal(NoArea, await r.T.BuildFloor(0, 0, 4, 4));
        Assert.StartsWith("Dungeons are listed in a world's area", await r.T.ListDungeons());
        Assert.StartsWith("No area is open", await r.T.DescribeArea());
        Assert.Equal("No area is open.", await r.T.GetSelection());
        Assert.Equal("No area is open.", await r.T.SelectObjects([0]));
        Assert.Equal("The support check is the Workshop's: open_workshop first.", await r.T.SupportCheck());
        var map = await r.T.AreaMap();
        Assert.True(map.IsError);
        Assert.Equal("No area is open.", Assert.IsType<TextContentBlock>(Assert.Single(map.Content)).Text);
        // With one, each answers of it.
        await r.OpenArea();
        Assert.Equal("Nothing to undo.", await r.T.Undo());
        Assert.Equal("Nothing to redo.", await r.T.Redo());
        Assert.Equal("[]", await r.T.ListDungeons());
        Assert.Equal("No dungeon with id 0 in the area (list_dungeons).", await r.T.RemoveDungeonRoom(0, 0));
        Assert.True(J(await r.T.DescribeArea()).TryGetProperty("ground", out _));
        Assert.Contains("wood_floor", await r.T.BuildFloor(0, 0, 4, 4));
        // Its map, with its objects drawn and without.
        async Task<byte[]> Picture(bool objects) => (await r.T.AreaMap(objects: objects)).Content.OfType<ImageContentBlock>().Single().Data.ToArray();
        Assert.NotEqual(await Picture(true), await Picture(false));
    }

    [AvaloniaFact]
    public async Task OneCoordinateWithoutTheOtherIsRefused()
    {
        using var r = new ClaudeRun();
        const string OnlyX = "Give x and z together, or neither: only x was given.";
        Assert.Equal(OnlyX, await r.T.SearchWorld("Beech1", x: 5));
        Assert.Equal(OnlyX, await r.T.ListLocations(x: 5));
        var shot = await r.T.Screenshot(z: 5);
        Assert.True(shot.IsError);
        Assert.Equal("Give x and z together, or neither: only z was given.", Assert.IsType<TextContentBlock>(Assert.Single(shot.Content)).Text);
    }

    [AvaloniaFact]
    public async Task GroundNothingPassesTheMaskOfIsLeftAlone()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        string picture = Picture(r.Homestead);
        const string Biomes = "Nowhere: the biomes are ";
        Assert.StartsWith(Biomes, await r.T.ImportHeightmap(picture, -10, -10, 10, 10, mask: NoSuchBiome));
        Assert.StartsWith(Biomes, await r.T.DigPath("raise", [[-10f, 0f], [10f, 0f]], mask: NoSuchBiome));
        Assert.StartsWith(Biomes, await r.T.ShapeGround("raise", -10, -10, 10, 10, mask: NoSuchBiome));

        Assert.Equal("The rectangle holds no ground of the open area.", await r.T.ImportHeightmap(picture, -10, -10, 10, 10, mask: Nothing));
        Assert.StartsWith("Nothing changed along the line.", await r.T.DigPath("raise", [[-10f, 0f], [10f, 0f]], mask: Nothing));
        Assert.Equal("Nothing changed.", await r.T.Stamp("Mesa", 0, 0, mask: Nothing));
        Assert.Equal(0, r.W.World!.Pending.Zones);
    }

    // The game keeps ground within 8 m of the generated: more than that asked is held there, and said.
    [AvaloniaFact]
    public async Task GroundTakenPastTheGamesLimitIsSaid()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        Assert.Contains("part of it reached the game's ±8 m limit", await r.T.Stamp("Mesa", 0, 0, radius: 15, height: 60));
        Assert.Contains("Part of it reached the game's ±8 m limit.", await r.T.DigPath("raise", [[-20f, 20f], [20f, 20f]], amount: 60));
        // A picture without heights of its own, from 10 m to 200 m: over the ground's 8 m both ways.
        string imported = await r.T.ImportHeightmap(Picture(r.Homestead), -10, -10, 10, 10, lowest: 10, highest: 200, edge: 0);
        Assert.StartsWith("Imported 4 × 4 into ", imported);
        Assert.Contains(" m, 10 to 200 m: ", imported);
        Assert.Contains("kept from their height by the game's ±8 m. Now pending: 1 zone(s) of ground", imported);
        // None given: black is the lowest ground there now, white the highest.
        await r.T.ShapeGround("restore", -32, -32, 32, 32, edge: 0);
        var s = r.W.Session!;
        var heights = Enumerable.Range(0, s.Ground.W * s.Ground.H).Select(s.Ground.HeightOf).ToList();
        var (low, high) = (heights.Min(), heights.Max());
        string own = await r.T.ImportHeightmap(Picture(r.Homestead), -32, -32, 32, 32, edge: 0);
        Assert.Contains($" m, {low:0.##} to {high:0.##} m: ", own);
    }

    [AvaloniaFact]
    public async Task IdsOfNothingAreSaidAndChangeNothing()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        int far = r.W.Session!.Scene.Things.Count + 1000;
        Assert.Equal($"Nothing replaced: {far}: not an object of the area", await r.T.ReplaceObjects([far], "Birch1"));
        Assert.Equal("Nothing replaced: none was given.", await r.T.ReplaceObjects([], "wood_floor"));
        Assert.Equal("no_such_kind is not an object the game has (find_prefabs).", await r.T.ReplaceObjects([0], "no_such_kind"));
        Assert.Equal($"{far}: not an object of the area", await r.T.SetObjectData(far, [new ClaudeTools.FieldSpec { Key = "health", Section = "floats", Value = "5" }]));
        Assert.False(r.W.World!.Pending.Any);

        int post = await r.PlaceUnsnapped("wood_pole", 5);
        Assert.Equal($"Selected 1 (1 id(s) were not objects of the area).", await r.T.SelectObjects([post, far, post]));
        Assert.Equal([post], r.W.View.Selected);
        Assert.StartsWith("Took 1 away (1 id(s) were not objects of the area). Now pending: ", await r.T.RemoveObjects([post, far]));
        Assert.Equal("[]", await r.T.GetSelection());

        // A runestone is a location the game builds: it is only taken away.
        r.W.Session.Commit("Place", null, [], [(new NewObject(0, StableHash.Of("Runestone_Meadows"), new Vector3(3, 30, 3), Vector3.Zero, 0f), false)]);
        int stone = J(await r.T.ListObjects(name: "Runestone_Meadows"))[0].GetProperty("id").GetInt32();
        Assert.Equal($"Nothing replaced: {stone}: a runestone, which the game builds from its location: it can only be taken away", await r.T.ReplaceObjects([stone], "Birch1"));

        r.W.Session.Scene.Reads++;
        Assert.StartsWith("The ids are from before the world was read again", await r.T.SelectObjects([stone]));
    }

    [AvaloniaFact]
    public async Task NatureWithNothingToGrowSaysSo()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        Assert.Equal("Choose a smaller area: regrow works on up to 16 zones (256 x 256 m) at once.", await r.T.RegrowNature(-400, -400, 400, 400));
        // A centimetre of ground, where the start temple stands.
        Assert.Equal("Nothing to regrow: the game grows none of those kinds here, or it all still stands.", await r.T.RegrowNature(0, 0, 0.01f, 0.01f));
        Assert.False(r.W.World!.Pending.Any);
    }

    [AvaloniaFact]
    public async Task ZonesAreMarkedWithTheirBuildingsAndGround()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        Assert.StartsWith("Marked 1 zone(s) for reset when saved (0, 0), the players' buildings too, their ground edits undone.", await r.T.ResetZones(0, 0, 10, 10, keepBuildings: false, ground: true));
        var reset = Assert.Single(r.W.Session!.Resets);
        Assert.Equal((0, 0), (reset.X, reset.Z));
    }

    // A world is not left with changes not saved, nor made without a name or in a folder that is not the game's.
    [AvaloniaFact]
    public async Task AWorldThatCannotBeMadeIsSaid()
    {
        using var r = new ClaudeRun();
        r.T.WorldFolders = () => [];
        string root = Path.Combine(Path.GetTempPath(), "vwe-claude-none-" + Guid.NewGuid().ToString("N")[..8]);
        Assert.Equal($"{root} is not one of the game's worlds folders: there is none yet (leave folder out).", await r.T.CreateWorld("Fresh", "abc", root));
        Assert.StartsWith("Give the world a name that can be a file name", await r.T.CreateWorld(" ", "abc"));
        r.T.WorldFolders = () => [root];
        Assert.StartsWith("Give the world a name that can be a file name", await r.T.CreateWorld("a/b", "abc"));
        Assert.Null(r.W.World);
        await r.OpenArea();
        await r.PlaceUnsnapped("wood_pole", 5);
        Assert.StartsWith("The open world has changes not saved (0 zone(s), 1 added", await r.T.CreateWorld("Fresh", "abc"));
        Assert.False(Directory.Exists(root));
    }

    // A blueprint another program holds is said, with why; kinds the game does not know are left out by name.
    [AvaloniaFact]
    public async Task ABlueprintThatCannotBeReadIsSaid()
    {
        using var r = new ClaudeRun();
        r.Hut("Hut", "A hut");
        await r.OpenArea();
        using (new FileStream(Path.Combine(r.Homestead, Homestead.FileName("Hut")), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.StartsWith("Could not read that blueprint: ", await r.T.AddBlueprint("Hut", 5, 5));
        }
        Assert.False(r.W.World!.Pending.Any);

        static System.Text.Json.Nodes.JsonObject Piece(string name, float x) => new() { ["name"] = name, ["dx"] = x, ["dy"] = 0, ["dz"] = 0, ["rx"] = 0, ["ry"] = 0, ["rz"] = 0, ["scale"] = 0 };
        var clip = new System.Text.Json.Nodes.JsonObject { ["objects"] = new System.Text.Json.Nodes.JsonArray(Piece("wood_floor", 0), Piece("no_such_piece", 2)) };
        File.WriteAllText(Path.Combine(r.Homestead, Homestead.FileName("Mixed")), Homestead.Write(clip, "Mixed", "Tester", null, DateTime.UnixEpoch));
        Assert.Contains("Added 1 piece(s) of \"Mixed\", ids ", await r.T.AddBlueprint("Mixed"));
        Assert.Contains("Left out (unknown kinds): no_such_piece.", await r.T.AddBlueprint("Mixed", 10, 10));
    }

    [AvaloniaFact]
    public async Task ADungeonNotLaidOutOrANameItCannotTakeIsSaid()
    {
        using var r = await ClaudeToolsDungeonsTests.WithCave();
        Assert.StartsWith("No dungeon biome \"Forest\": ", await r.T.GenerateDungeon("Forest"));
        int cave = StableHash.Of("DG_Cave");
        var at = new Vector3(-10, 5100, -10);
        byte[] blank = ZdoBuilder.Blank(cave, Terrain.PrefabCatalog.Get(cave)!.Flags, at, Vector3.Zero, 0f);
        int id = r.W.Session!.Commit("Another", null, [], [(new NewObject(0, cave, at, Vector3.Zero, 0, null, false, blank), false)])[0];
        var listed = J(await r.T.ListDungeons()).EnumerateArray().Single(d => d.GetProperty("id").GetInt32() == id);
        const string NotLaidOut = "The game has not laid this dungeon out yet (nobody has been near it).";
        Assert.Equal((0, NotLaidOut), (listed.GetProperty("openEnds").GetInt32(), listed.GetProperty("problem").GetString()));
        Assert.Equal(NotLaidOut, await r.T.DungeonRoomList(id));
        Assert.Equal(NotLaidOut, await r.T.CloseDungeonEnds(id));
    }

    // Two rooms joined: the joint is listed with whether a door is in it.
    [AvaloniaFact]
    public async Task AJointIsListedWithItsDoor()
    {
        using var r = await ClaudeToolsDungeonsTests.WithCave();
        int id = ClaudeToolsDungeonsTests.NewId(await r.T.AddDungeonRoom(await ClaudeToolsDungeonsTests.Id(r), 0, "cave_new_corridor03", contents: false, doors: false));
        async Task<(int, bool)> Joint()
        {
            var joint = Assert.Single(J(await r.T.DungeonRoomList(id)).GetProperty("doorJoints").EnumerateArray());
            return (joint.GetProperty("index").GetInt32(), joint.GetProperty("door").GetBoolean());
        }
        Assert.Equal((0, false), await Joint());
        await r.T.SetDungeonDoor(id, 0);
        Assert.Equal((0, true), await Joint());
    }

    [AvaloniaFact]
    public void AGreyedOutControlIsNotSet()
    {
        using var r = new ClaudeRun();
        var box = new CheckBox { IsEnabled = false };
        Assert.Equal("snap is greyed out now (the editor does not allow it in this state).", r.T.Set(new ClaudeTools.Ctl("snap", "switch", "Snap", box), "true", false));
        Assert.False(box.IsChecked);
    }

    [AvaloniaFact]
    public void AControlsValueIsWhatTheUserReads()
    {
        Assert.Equal(false, ClaudeTools.ValueOf(new CheckBox()));
        Assert.Null(ClaudeTools.ValueOf(new CheckBox { IsChecked = null }));
        Assert.Equal(true, ClaudeTools.ValueOf(new RadioButton { IsChecked = true }));
        Assert.Equal(true, ClaudeTools.ValueOf(new Avalonia.Controls.Primitives.ToggleButton { IsChecked = true }));
        Assert.Null(ClaudeTools.ValueOf(new Avalonia.Controls.Primitives.ToggleButton { IsChecked = null }));
        Assert.Null(ClaudeTools.ValueOf(new ComboBox { Items = { "Fast" } }));
        Assert.Equal("Fast", ClaudeTools.ValueOf(new ComboBox { Items = { "Fast" }, SelectedIndex = 0 }));
        Assert.Equal("short", ClaudeTools.ValueOf(new TextBox { Text = "short" }));
        Assert.Null(ClaudeTools.ValueOf(new TextBox { Text = null }));
        // A long text by its first 300 characters.
        Assert.Equal(new string('a', 300) + "…", ClaudeTools.ValueOf(new TextBox { Text = new string('a', 301) }));
    }

    // The controls listed: all, only those shown, and those with a word of their tip.
    [AvaloniaFact]
    public async Task ControlsAreFoundByAWordOfTheirTipAndWhetherShown()
    {
        using var r = new ClaudeRun();
        await r.OpenArea();
        var all = J(await r.T.ListControls(limit: 2000));
        var controls = all.GetProperty("controls").EnumerateArray().ToList();
        Assert.Equal(all.GetProperty("count").GetInt32(), controls.Count);
        Assert.Contains(controls, c => c.GetProperty("kind").GetString() == "slider" && c.GetProperty("range").GetArrayLength() == 2);
        Assert.Contains(controls, c => c.GetProperty("kind").GetString() == "dropdown" && c.GetProperty("options").GetArrayLength() > 0);

        var shown = J(await r.T.ListControls(shownOnly: true, limit: 2000)).GetProperty("controls").EnumerateArray().ToList();
        Assert.NotEmpty(shown);
        Assert.All(shown, c => Assert.True(c.GetProperty("shown").GetBoolean()));
        Assert.True(shown.Count < controls.Count);

        // A word that is only in a control's tip finds it.
        static bool OnlyInTip(System.Text.Json.JsonElement c, string word) => !c.GetProperty("id").GetString()!.Contains(word, StringComparison.OrdinalIgnoreCase)
            && !c.GetProperty("label").GetString()!.Contains(word, StringComparison.OrdinalIgnoreCase);
        var (id, tipWord) = controls.Where(c => c.TryGetProperty("tip", out var tip) && tip.ValueKind == System.Text.Json.JsonValueKind.String)
            .SelectMany(c => c.GetProperty("tip").GetString()!.Split(' ').Where(w => w.Length > 6 && w.All(char.IsAsciiLetter) && OnlyInTip(c, w)).Select(w => (c.GetProperty("id").GetString(), w)))
            .First();
        var found = J(await r.T.ListControls(tipWord, limit: 2000)).GetProperty("controls").EnumerateArray().ToList();
        Assert.Contains(found, c => c.GetProperty("id").GetString() == id);
        Assert.True(found.Count < controls.Count);
        Assert.Equal(0, J(await r.T.ListControls("zzqx")).GetProperty("count").GetInt32());
    }

    // The landmarks on a seed's picture: the start white, a trader yellow, a boss's altar red.
    [Fact]
    public void ASeedsPictureMarksItsLandmarks()
    {
        var p = SeedPreview.Make("abc", 32, cancel: TestContext.Current.CancellationToken) with
        {
            Landmarks = [new("The start", "start", 0, 0, false), new("Haldor", "trader", 5000, 0, false), new("Eikthyr", "boss", 0, 5000, true)],
        };
        using var bitmap = SKBitmap.Decode(ClaudeTools.SeedPicture(p));
        SKColor At(float x, float z) => bitmap.GetPixel((int)((x + p.Radius) * 640 / (2 * p.Radius)), (int)(640 - (z + p.Radius) * 640 / (2 * p.Radius)));
        var (start, trader, boss) = (At(0, 0), At(5000, 0), At(0, 5000));
        Assert.True(start is { Red: > 200, Green: > 200, Blue: > 200 }, $"{start}");
        Assert.True(trader is { Red: > 180, Green: > 140, Blue: < 130 }, $"{trader}");
        Assert.True(boss is { Red: > 160, Green: < 110, Blue: < 110 }, $"{boss}");
    }
}
