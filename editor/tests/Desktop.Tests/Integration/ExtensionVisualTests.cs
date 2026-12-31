using SkiaSharp;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The mods' extensions drawn by the real editor (OpenGL): the SDK's sample extension, run from a plugins folder the
/// settings name (ExtensionEditorProcess), draws its sail and its cable as shapes over the area, cuts the ground round
/// its pit and digs its canal as a layer in place of the ground, without an OpenGL error; the shapes are made again as
/// the area's things change; its own tool on the rail digs a canal where it is clicked, undone with the history.
/// </summary>
[Collection("Visual extensions")]
[Trait("Category", "Visual")]
public sealed class ExtensionVisualTests(ExtensionEditorProcess editor) : VisualPicturesTestBase("extension-pics")
{
    [Fact]
    public void TheSampleExtensionsShapesCutsAndToolWork()
    {
        Assert.SkipUnless(editor.Available, editor.Why ?? "");
        Directory.CreateDirectory(Dir);
        editor.Send($"world {ExtensionEditorProcess.World}");
        Assert.Equal("editor", editor.Send("area 0 0 1").GetProperty("page").GetString());
        Assert.Contains("extension ExampleVehicles (ExampleVehicles.WorldEditor.dll): running.", Log());
        editor.Send("camera 0 0 0 60 120");
        var look = Picture("shapes");
        // The canal's layer: its trench drawn in place of the ground, seen along it.
        editor.Send("camera -2 -14 90 12 18");
        var canal = Picture("canal");
        Assert.True(canal.Spread > 4, $"the canal's picture is flat (brightness spread {canal.Spread:0.0})");
        editor.Send("camera 0 0 0 60 120");
        Assert.True(look.Spread > 4, $"the picture is flat (brightness spread {look.Spread:0.0})");
        Assert.True(look.Colours > 20, $"the picture has few colours ({look.Colours})");
        // The sail close up, dyed red: the game's cloth, tinted, so its dark bands show between the red ones (one flat red
        // until the material is read, on a worker). The rope's material the game lacks: said once, drawn plain.
        // A mod's objects are among the other objects, hidden until the View panel shows them.
        editor.Send("click All");
        editor.Send("camera 5.5 4 0 5 9 64");
        var (red, dark) = (0.0, 0.0);
        for (int i = 0; i < 50 && (red < 0.01 || dark < 0.01); i++)
        {
            editor.Send("wait 200");
            (red, dark) = Sail("sail");
        }
        Assert.True(red > 0.01, $"the sail's red is not seen ({red:0.000} of the picture)");
        Assert.True(dark > 0.01, $"the cloth's dark bands are not seen ({dark:0.000} of the picture)");
        Assert.Single(Log().Split('\n'), l => l.Contains("No material is named \"cart_rope\"", StringComparison.Ordinal));
        // The game's look off: the sail in its plain red.
        editor.Send("look game off");
        editor.Send("wait 500");
        Assert.True(Sail("sail-plain").Dark < dark / 2, "the sail is still textured with the game's look off");
        editor.Send("look game on");
        editor.Send("click Defaults");
        editor.Send("camera 0 0 0 60 120");
        // The ground raised under them: the area's things are sent again, and the shapes with them.
        Assert.True(editor.Send("stroke raise 32 32 5").GetProperty("pending").GetInt32() >= 1);
        Picture("shapes-again");
        // The sail deleted (selected through the driver, in the Select tool): the shapes are made again without it, the
        // pit's cut cleared from the ground first and marked anew.
        int before = editor.Send("state").GetProperty("objects").GetInt32();
        Assert.Equal(1, editor.Send("inspect example_sail").GetProperty("selected").GetInt32());
        // (Outlined by what the extension draws of it.)
        Picture("sail-outlined");
        editor.Send("key Delete");
        Assert.Equal(before - 1, editor.Send("wait 100").GetProperty("objects").GetInt32());
        Picture("shapes-fewer");
        editor.Send("key Escape");
        // The sample's own tool on the rail: two points clicked, Enter digs a canal there (one new data holder),
        // undone with the history.
        int added = editor.Send("state").GetProperty("added").GetInt32();
        editor.Send("click Canals");
        editor.Send("mouse down -10 14");
        editor.Send("mouse up -10 14");
        editor.Send("mouse down 6 14");
        editor.Send("mouse up 6 14");
        editor.Send("key Enter");
        Assert.Equal(added + 1, editor.Send("wait 500").GetProperty("added").GetInt32());
        editor.Send("camera 0 14 0 70 60");
        Picture("canal-tool");
        editor.Send("key Z ctrl");
        Assert.Equal(added, editor.Send("wait 500").GetProperty("added").GetInt32());
        Assert.Equal(0, editor.Send("state").GetProperty("glErrors").GetInt32());
        editor.Send("map");
    }

    /// <summary>
    /// The shares of a picture of the 3D view that are the sail's red, and that are the dark bands of its cloth tinted
    /// red: nearly black, more red than anything else.
    /// </summary>
    private (double Red, double Dark) Sail(string name)
    {
        Picture(name);
        using var bmp = SKBitmap.Decode(Path.Combine(Dir, name + ".png"));
        Assert.NotNull(bmp);
        var pixels = bmp.Pixels;
        return (pixels.Count(p => p.Red > 80 && p.Green < 40 && p.Blue < 40) / (double)pixels.Length,
            pixels.Count(p => p.Red < 60 && p.Green < 25 && p.Blue < 25) / (double)pixels.Length);
    }

    /// <summary>What the editor said so far: its log in its data folder (its console goes there too).</summary>
    private string Log() => File.ReadAllText(Path.Combine(editor.Data, "ValheimWorldEditor.log"));

    /// <summary>A picture of the 3D view, measured.</summary>
    private PictureLook Picture(string name)
    {
        string path = Path.Combine(Dir, name + ".png");
        editor.Send($"picture {path}");
        return PictureLook.Of(path);
    }
}
