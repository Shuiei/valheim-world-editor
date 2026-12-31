using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The game look drawn by the real editor from a made-up Valheim's files (GameLookEditorProcess): the terrain shader
/// linked with the view's lighting, its textures, the sky and the water; the View panel's slope colours and limit marks
/// on it, a brush stroke sending the changed rows again, and another area setting it up anew. And the game's models drawn
/// for the objects that have one (a see-through chest, a cut-out tree, a plain rock), the object under the pointer picked
/// by its mesh, the models' boxes and a benchmark run through the driver.
/// </summary>
[Collection("Visual game look")]
[Trait("Category", "Visual")]
public sealed class GameLookVisualTests(GameLookEditorProcess editor) : VisualPicturesTestBase("look-pics")
{
    [Fact]
    public void TheGamesLookIsReadFromItsFilesAndDrawn()
    {
        StartWithTheMadeUpGame();
        OpenMapThenArea();
        WaitForGameLook(editor);
        editor.Send("camera 32 32 30 35 120");
        AssertDrawn(Picture("look"));
        // A picture that cannot be saved (its folder is not there): the error comes back to the driver.
        Assert.StartsWith("@@ error ", editor.Answer($"picture {Path.Combine(Dir, "nowhere", "x.png")}"));
        // The 2100 fir trees north of the middle: more than one model draws at once, all in one of the area's cells.
        editor.Send("camera 0 12 0 50 90");
        AssertDrawn(Picture("trees"));
        // The Place tool, with the chest chosen: its model's box is worked out for the panel's fit hint.
        Assert.Equal("Place", editor.Send("click Place").GetProperty("mode").GetString());
        editor.Send("key Escape");
        // The models of the game's files: drawn (the picture waits for them), the chest see-through over what is behind
        // it, in the usual view and with the buildings see-through; the chest picked by its mesh under the pointer.
        Assert.True(editor.Send("state").GetProperty("models").GetBoolean());
        // The camera on the chest's ground point, 30 m off and 45° down; the pointer 1.5 m up the chest's square.
        editor.Send("camera -11.5 -23.5 0 45 30");
        AssertDrawn(Picture("models"));
        editor.Send("look seethrough on");
        AssertDrawn(Picture("models-seethrough"));
        editor.Send("look seethrough off");
        editor.Send("key E");
        editor.Send("mouse3 move -11.5 1.5 -23.5");
        AssertDrawn(Picture("models-hover"));
        editor.Send("key Escape");
        // The models' boxes, by their meshes: the square's 3 m, none for a kind without a model.
        JsonElement boxes = editor.Send("bounds piece_chest_wood Nothing");
        float[] chest = [.. boxes.GetProperty("piece_chest_wood").EnumerateArray().Select(v => v.GetSingle())];
        Assert.Equal([-1.5f, 0f, 0f, 1.5f, 3f, 0f], chest);
        Assert.Equal(JsonValueKind.Null, boxes.GetProperty("Nothing").ValueKind);
        // A short benchmark: frames drawn for a second, reported.
        Assert.False(string.IsNullOrWhiteSpace(editor.Send("bench 1").GetProperty("bench").GetString()));
        editor.Send("camera 32 32 30 35 120");
        // The View panel's slope colours on, the limit marks off, then back.
        editor.Send("panel view");
        editor.Send("check Slope colours|on");
        editor.Send("check Limit marks|off");
        AssertDrawn(Picture("slope"));
        editor.Send("check Slope colours|off");
        editor.Send("check Limit marks|on");
        // A stroke: the changed rows' mask and heights go to the graphics card again.
        Assert.True(editor.Send("stroke raise 32 32 5").GetProperty("pending").GetInt32() >= 1);
        AssertDrawn(Picture("stroke"));
        // Another area: the last one's look goes, a new one is set up for it.
        editor.Send("area 0 0 1");
        WaitForGameLook(editor);
        AssertDrawn(Picture("another"));
        Assert.Equal(0, editor.Send("state").GetProperty("glErrors").GetInt32());
        Assert.Contains("Game look loaded.", Log(editor));
        editor.Send("panel none");
        BackToStart(editor);
    }

    /// <summary>
    /// The editor on the start page, ready for a test of the made-up game's look (skipped without the editor, or off
    /// Linux, where the made-up game is not found).
    /// </summary>
    private void StartWithTheMadeUpGame()
    {
        Assert.SkipUnless(editor.Available, editor.Why ?? "");
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the made-up game is found in the home's Steam library only on Linux");
        Directory.CreateDirectory(Dir);
        BackToStart(editor);
    }

    /// <summary>
    /// The area three zones across around the middle open from the start page, drawn with the made-up game's look.
    /// </summary>
    private void OpenAreaWithTheGamesLook()
    {
        StartWithTheMadeUpGame();
        OpenArea(editor, 3);
        WaitForGameLook(editor);
    }

    /// <summary>
    /// The world's map first, drawn with the game's map textures (the made-up game's one-pixel ones), then the area two
    /// zones across around the middle, with the 2100 fir trees in it.
    /// </summary>
    private void OpenMapThenArea()
    {
        editor.Send($"world {editor.World}");
        string map = Path.Combine(Dir, "map.png");
        Assert.Equal("map", editor.Send($"picture {map}").GetProperty("page").GetString());
        Assert.True(File.Exists(map));
        JsonElement opened = editor.Send("area 0 0 2");
        Assert.Equal("editor", opened.GetProperty("page").GetString());
        Assert.True(opened.GetProperty("objects").GetInt32() >= 2100, "the fir trees are in the area");
    }

    /// <summary>
    /// Back on the start page from wherever the last test left the editor (the edits left pending are dropped).
    /// </summary>
    internal static void BackToStart(EditorProcess editor)
    {
        string page = editor.Send("state").GetProperty("page").GetString()!;
        if (page == "editor")
        {
            page = editor.Send("map").GetProperty("page").GetString()!;
        }
        if (page == "map" && editor.Send("click Worlds").GetProperty("page").GetString() == "map")
        {
            // Something pending: the question whether to leave anyway.
            editor.Send("click Leave anyway");
        }
        DirectVisualTests.WaitForPage(editor, "start");
    }

    // A dungeon of the game's own rooms generated into the area: each room has a model in the made-up game, so they are
    // drawn solid (as the locations' parts are), 5000 m up where the dungeon goes.
    [Fact]
    public void TheGamesRoomsAreDrawnWithTheirModels()
    {
        OpenAreaWithTheGamesLook();
        editor.Send("camera 0 0 0 60 120");
        editor.Send("click Dungeon");
        // No dungeon in the area (the world copy is fresh, and leaving drops what the other test left): Generate is open,
        // the game's rooms chosen. Place in the world waits for the dungeon to be made (the button is off until then).
        Assert.StartsWith("@@ ok ", editor.Answer("choose The game's own rooms"));
        string placed = "";
        for (int i = 0; i < 600 && !placed.StartsWith("@@ ok ", StringComparison.Ordinal); i++)
        {
            Thread.Sleep(100);
            placed = editor.Answer("click Place in the world");
        }
        Assert.StartsWith("@@ ok ", placed);
        editor.Send("camera 0 0 0 45 80 5000");
        AssertDrawn(Picture("rooms"));
        // At night a dungeon has the light of its rooms' lamps alone.
        double red = PictureLook.Of(Path.Combine(Dir, "rooms.png")).Red;
        editor.Send("look hour 0");
        Picture("rooms-night");
        Assert.True(PictureLook.Of(Path.Combine(Dir, "rooms-night.png")).Red > red);
        editor.Send("look hour 12");
        // Pointed at where the dungeon went (5000 m over the view's middle): what is under the pointer is marked.
        editor.Send("mouse3 move 0 5000 0");
        AssertDrawn(Picture("rooms-hover"));
        // Clicked from the middle outwards until a room is picked: which room or joint lies where is not the same from
        // one run to the next, and a joint clicked on the way gets a door (drawn in the colour of a joint with one).
        var (x, z) = PickARoom();
        AssertDrawn(Picture("rooms-picked"));
        // Deleted, the room leaves the openings where it met the rooms next to it free, marked in their turn.
        Assert.StartsWith("Removed ", editor.Send("key Delete").GetProperty("message").GetString());
        editor.Send($"mouse3 move {x} 5000 {z}");
        AssertDrawn(Picture("rooms-open-ends"));
        Assert.Equal(0, editor.Send("state").GetProperty("glErrors").GetInt32());
        editor.Send("key Escape");
        BackToStart(editor);
    }

    // What is see-through hides nothing drawn after it: the sea behind the glass must be drawn before it, or it covers it.
    [Fact]
    public void GlassShowsBeforeTheSea()
    {
        OpenAreaWithTheGamesLook();
        // From 8 m before the glass square (3 m wide, seen from its front only), looking 10° down at the sea far behind it.
        editor.Send($"camera 0 0 180 10 8 {GameLookEditorProcess.GlassHeight + 1.5}");
        try
        {
            AssertGlassInTheMiddle("glass-sea");
            editor.Send("look seethrough on");
            AssertGlassInTheMiddle("glass-sea-seethrough");
        }
        finally
        {
            editor.Send("look seethrough off");
        }
        Assert.Equal(0, editor.Send("state").GetProperty("glErrors").GetInt32());
        BackToStart(editor);
    }

    /// <summary>The picture's middle has the orange of the glass, which the sea beside it at the same height has not.</summary>
    private void AssertGlassInTheMiddle(string name)
    {
        Picture(name);
        using var bmp = SkiaSharp.SKBitmap.Decode(Path.Combine(Dir, name + ".png"));
        var glass = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2);
        var sea = bmp.GetPixel(bmp.Width / 20, bmp.Height / 2);
        Assert.True(glass.Red > sea.Red + 15 && glass.Blue < sea.Blue - 15, $"{name}: glass {glass}, sea {sea}");
    }

    // The fir trees in two of the cells of an area three zones across (2160 of one model, more than are drawn at once):
    // only the cells in view are drawn, the two next to each other at once when both show.
    [Fact]
    public void TheTreesAreDrawnByTheCellsInView()
    {
        OpenAreaWithTheGamesLook();
        // Over the whole area: every tree.
        editor.Send("camera 0 12 0 50 90");
        AssertDrawn(Picture("cells-both"));
        var (both, all) = DrawnInstances();
        Assert.True(both >= 2160, $"{both} of {all} instances drawn");
        // From east of the row 60 m east, looking further east: the other cell's 2100 trees are out of view, left out.
        editor.Send("camera 70 0 270 15 25");
        Picture("cells-east");
        var (east, _) = DrawnInstances();
        Assert.True(east > 0 && east < both - 2000, $"{east} of {all} instances drawn");
        BackToStart(editor);
    }

    // The time of day: night is darker than day, and the chest's red lamp lights the ground around it then, not by day nor
    // when its kind is hidden. And the plain look follows the hour too.
    [Fact]
    public void NightIsDarkAndLitByTheLampsOfTheObjectsShown()
    {
        OpenAreaWithTheGamesLook();
        editor.Send("camera -11.5 -23.5 0 60 14");
        PictureLook day = Look("hour-day");
        editor.Send("look hour 0");
        PictureLook night = Look("hour-night");
        Assert.True(night.Mean < day.Mean - 10, $"night {night}, day {day}");
        // The chest's kind is off at first: every kind on, its lamp lights the ground; the ground alone, no lamp again.
        editor.Send("panel view");
        editor.Send("click All");
        PictureLook lit = Look("hour-lit");
        editor.Send("click Ground");
        PictureLook unlit = Look("hour-unlit");
        Assert.True(lit.Red > unlit.Red + 2, $"lit {lit}, unlit {unlit}");
        editor.Send("click Defaults");
        editor.Send("panel none");
        // The simpler look, by night and by day.
        editor.Send("look game off");
        PictureLook plain = Look("hour-plain-night");
        editor.Send("look hour 12");
        Assert.True(plain.Mean < Look("hour-plain-day").Mean - 10);
        editor.Send("look game on");
        Assert.Equal(0, editor.Send("state").GetProperty("glErrors").GetInt32());
        BackToStart(editor);
    }

    /// <summary>What a picture of the 3D view shows.</summary>
    private PictureLook Look(string name)
    {
        Picture(name);
        return PictureLook.Of(Path.Combine(Dir, name + ".png"));
    }

    /// <summary>
    /// Clicks the dungeon 5000 m up at points from the view's middle outwards, 4 m apart, until one picks a room.
    /// </summary>
    /// <returns>The point that picked it.</returns>
    private (int X, int Z) PickARoom()
    {
        var points = from x in Enumerable.Range(-6, 13)
                     from z in Enumerable.Range(-6, 13)
                     orderby (x * x) + (z * z)
                     select (X: x * 4, Z: z * 4);
        var said = new List<string>();
        foreach (var (x, z) in points)
        {
            editor.Send($"mouse3 move {x} 5000 {z}");
            editor.Send($"mouse3 down {x} 5000 {z}");
            string message = editor.Send($"mouse3 up {x} 5000 {z}").GetProperty("message").GetString() ?? "";
            if (message.EndsWith(": Delete removes it.", StringComparison.Ordinal))
            {
                return (x, z);
            }
            said.Add(message);
        }
        Assert.Fail("no room picked; the clicks said: " + string.Join(" | ", said.Distinct()));
        return default;
    }

    /// <summary>
    /// How many object instances the last frame drew, and how many there are (from a benchmark of no time).
    /// </summary>
    private (int Drawn, int All) DrawnInstances()
    {
        string bench = editor.Send("bench 0").GetProperty("bench").GetString()!;
        var m = Regex.Match(bench, @"(\S+) of (\S+) instances drawn");
        Assert.True(m.Success, bench);
        static int Count(string n) => int.Parse(new string([.. n.Where(char.IsAsciiDigit)]), System.Globalization.CultureInfo.InvariantCulture);
        return (Count(m.Groups[1].Value), Count(m.Groups[2].Value));
    }

    /// <summary>
    /// The copy of the test world opened, and its area at zone 0, 0 this many zones across in the 3D view.
    /// </summary>
    internal static void OpenArea(GameLookEditorProcess editor, int size)
    {
        editor.Send($"world {editor.World}");
        Assert.Equal("editor", editor.Send($"area 0 0 {size}").GetProperty("page").GetString());
    }

    /// <summary>
    /// Waits for the view to have the game look set up (its files read, then sent to the graphics card at a frame).
    /// </summary>
    private static void WaitForGameLook(EditorProcess editor)
    {
        var watch = Stopwatch.StartNew();
        while (!editor.Send("wait 200").GetProperty("gameLook").GetBoolean())
        {
            if (watch.Elapsed > TimeSpan.FromMinutes(3))
            {
                Assert.Fail("the game look was not set up: " + string.Join(" / ", Log(editor).Split('\n').Where(l => l.Contains("ame look", StringComparison.Ordinal))));
            }
        }
    }

    /// <summary>
    /// What the editor said so far (its log in its data folder).
    /// </summary>
    private static string Log(EditorProcess editor) => File.ReadAllText(Path.Combine(editor.Data, "ValheimWorldEditor.log"));

    /// <summary>
    /// A picture of the 3D view; its share of near-black pixels, every third pixel each way.
    /// </summary>
    private double Picture(string name)
    {
        string path = Path.Combine(Dir, name + ".png");
        JsonElement s = editor.Send($"picture {path}");
        Assert.Equal("editor", s.GetProperty("page").GetString());
        return PictureLook.Of(path).Dark;
    }

    /// <summary>
    /// Fails when most of the picture is black (nothing drawn: the sky alone fills what the ground does not).
    /// </summary>
    private static void AssertDrawn(double dark) => Assert.True(dark < 0.5, $"{dark:P0} of the picture is black");
}
