using System.Text.Json;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// An object only a mod's extension draws, copied and pasted in the real editor (OpenGL): its preview is asked of the
/// extension without the object's data, and drawn without an OpenGL error; a click puts it there.
/// </summary>
[Collection("Visual extensions")]
[Trait("Category", "Visual")]
public sealed class ExtensionPasteVisualTests(ExtensionEditorProcess editor) : VisualPicturesTestBase("extension-paste")
{
    [Fact]
    public void AnExtensionsObjectIsPreviewedAndPasted()
    {
        Assert.SkipUnless(editor.Available, editor.Why ?? "");
        Directory.CreateDirectory(Dir);
        editor.Send($"world {ExtensionEditorProcess.World}");
        editor.Send("area 0 0 1");
        Assert.Equal(1, editor.Send("inspect example_sail").GetProperty("selected").GetInt32());
        Assert.StartsWith("Copied ", editor.Send("key C ctrl").GetProperty("message").GetString());
        editor.Send("camera 0 0 0 60 120");
        editor.Send("key V ctrl");
        Assert.Equal("Paste", editor.Send("mouse move 12 12").GetProperty("mode").GetString());
        string path = Path.Combine(Dir, "paste.png");
        editor.Send($"picture {path}");
        Assert.True(PictureLook.Of(path).Spread > 4);
        int before = editor.Send("state").GetProperty("added").GetInt32();
        editor.Send("mouse down 12 12");
        var s = editor.Send("mouse up 12 12");
        for (int i = 0; i < 20 && Added(s) == before; i++)
        {
            s = editor.Send("wait 100");
        }
        Assert.Equal(before + 1, Added(s));
        editor.Send("key Z ctrl");
        editor.Send("key Escape");
        Assert.Equal(0, editor.Send("state").GetProperty("glErrors").GetInt32());
        editor.Send("map");
    }

    /// <summary>How many objects the world's edits add.</summary>
    private static int Added(JsonElement state) => state.GetProperty("added").GetInt32();
}
