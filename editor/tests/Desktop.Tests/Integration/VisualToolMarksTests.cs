using System.Text.Json;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Pictures of what the tools mark over the real editor's view (OpenGL) while the mouse is down: the Select tool's box
/// on the screen and the Place tool's grid; and the zones marked for reset, on the world map.
/// </summary>
[Collection("Visual")]
[Trait("Category", "Visual")]
public sealed class VisualToolMarksTests(EditorProcess editor) : VisualEditorPictures(editor)
{
    /// <summary>The editor's state once it is so, asked for up to 2 seconds.</summary>
    private JsonElement Once(Func<JsonElement, bool> so)
    {
        var s = Editor.Send("state");
        for (int i = 0; i < 20 && !so(s); i++)
        {
            s = Editor.Send("wait 100");
        }
        Assert.True(so(s), s.ToString());
        return s;
    }

    [Fact]
    public void TheBoxOnTheScreenIsDrawnAndSelectsWhatIsSeenInIt()
    {
        Open();
        Do("area 0 0 3", "key E", "choose A box on the screen (what is seen)");
        Do("mouse down -40 -40", "mouse move 0 0", "mouse move 40 40");
        ShowsSomething(Picture("screen-box"));
        // Nothing is selected before the button is let go.
        Assert.Equal(0, Editor.Send("state").GetProperty("selected").GetInt32());
        Editor.Send("mouse up 40 40");
        Once(s => s.GetProperty("selected").GetInt32() > 0);
        Editor.Send("key Escape");
        Clean();
    }

    [Fact]
    public void TheGridBeingLaidIsDrawnAndPlacesItsTrees()
    {
        Open();
        Do("area 0 0 3", "key T", "click Grid", "mouse down -10 -10", "mouse move 0 0", "mouse move 10 10");
        ShowsSomething(Picture("place-grid"));
        Assert.Equal("Grid", Editor.Send("state").GetProperty("placeMode").GetString());
        // The grid stays once the button is let go; Enter places in its cells.
        Do("mouse up 10 10", "key Enter");
        Once(s => s.GetProperty("added").GetInt32() > 0);
        // The Brush again, for the next tests in this editor.
        Do("key Escape", "key Escape", "key T", "click Brush", "key Escape");
        Clean();
    }

    [Fact]
    public void ZonesMarkedForResetAreDrawnOnTheMap()
    {
        Open();
        Do("area 0 0 3", "key B", "click Box", "mouse down -20 -20", "mouse move 0 0", "mouse move 20 20", "mouse up 20 20",
            "click Recover", "choose Reset zones", "click Reset zones…", "click Reset when saving");
        Once(s => s.GetProperty("message").GetString()!.StartsWith("1 zone(s) marked", StringComparison.Ordinal));
        Assert.Equal("map", Editor.Send("map").GetProperty("page").GetString());
        // From 6 m a pixel no close-up is built for the picture.
        Editor.Send("mapview 0 0 7");
        ShowsSomething(Picture("map-reset"));
        Clean();
    }
}
