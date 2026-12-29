using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What the tool rail tells: a new pattern, a stamp loaded or forgotten, and loading asked for, with nobody listening and
/// then with someone; and the keys of its tools. The stamps kept go to a file of its own.
/// </summary>
[Collection("DataDir")]
public sealed class ToolPanelToldTests : IDisposable
{
    private readonly KeptStamps _kept = new();

    /// <inheritdoc/>
    public void Dispose() => _kept.Dispose();

    [AvaloniaFact]
    public void AStampIsLoadedAndForgottenWhoeverListens()
    {
        var t = new ToolPanel();
        int builtIn = t.StampList.Count;
        float[] half = [.. Enumerable.Repeat(0.5f, Stamps.BuiltIn[0].Data.Length)];
        // The Circle: not a loaded stamp, so nothing to forget.
        t.ShapeBox.SelectedIndex = 0;
        Click(t.LoadStampButton);
        Click(t.ForgetStampButton);
        t.NewPattern(2);
        var first = t.AddStamp("dunes", half);
        Assert.Equal(4 + builtIn, t.ShapeBox.SelectedIndex);
        Assert.Equal(BrushShape.Stamp, t.Brush.Shape);
        Assert.True(t.ForgetStamp(first));
        Assert.Equal(0, t.ShapeBox.SelectedIndex);
        Assert.False(t.ForgetStamp(first));

        var said = new List<string>();
        int changed = 0, asked = 0;
        t.Message += m => said.Add(m.English);
        t.StampsChanged += () => changed++;
        t.LoadStampAsked += () => asked++;
        Click(t.LoadStampButton);
        Click(t.ForgetStampButton);
        t.NewPattern(3);
        var second = t.AddStamp("dunes", half, choose: false);
        Assert.Equal(0, t.ShapeBox.SelectedIndex);
        // Chosen and forgotten with its button: the first shape again.
        t.ShapeBox.SelectedIndex = 4 + builtIn;
        Assert.True(t.ForgetStampButton.IsVisible);
        Click(t.ForgetStampButton);
        Assert.DoesNotContain(second, t.StampList);
        Assert.Equal(0, t.ShapeBox.SelectedIndex);
        Assert.Equal((1, 2), (asked, changed));
        Assert.Equal([Said.Of("brush.msg.notLoaded").English, Said.Of("brush.msg.newPattern").English, Said.Of("brush.msg.stampLoaded", "dunes").English], said);
        Assert.Equal(builtIn, t.StampList.Count);
    }

    [AvaloniaFact]
    public void EachToolHasItsKey()
    {
        var t = new ToolPanel();
        foreach (var (key, mode) in new[]
        {
            ("E", ToolMode.Select), ("T", ToolMode.Place), ("B", ToolMode.Area), ("P", ToolMode.Path),
            ("G", ToolMode.Landform), ("M", ToolMode.Measure), ("H", ToolMode.View),
        })
        {
            Assert.True(t.Key(key));
            Assert.Equal(mode, t.Mode);
        }
        Assert.True(t.Key("O"));
        Assert.Equal(BrushTool.Erode, t.Tool);
        Assert.False(t.Key("F9"));
        Assert.True(t.Key("U"));
        Assert.Equal(ToolMode.Place, t.Mode);
        Assert.Null(t.Tool);
    }
}
