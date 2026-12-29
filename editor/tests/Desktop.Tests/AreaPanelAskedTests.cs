using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Area panel on its own, with no window round it: the clipboard's buttons with nobody listening and then with
/// someone, the average height with and without ground selected, each paint's name, and a heightmap picture fitted to the
/// selection or the whole area, with the heights it carries or the ground's.
/// </summary>
[Collection("World files")]
public sealed class AreaPanelAskedTests : WorldsFolder
{
    public AreaPanelAskedTests() : base("vwe-area-asked-") => Directory.CreateDirectory(Dir);

    /// <summary>A panel over a view, on this session's area (none yet when it gives null).</summary>
    private static AreaPanel Panel(GlView view, Func<EditSession?> session) => new(view, session, Terrain.PrefabCatalog.DisplayName, new Brush());

    /// <summary>A panel on a flat area at 30 m, shown in its view.</summary>
    private static (AreaPanel P, EditSession S) OnFlat()
    {
        var s = TestScenes.Flat(2);
        var view = new GlView();
        view.Show(s.Scene, null);
        return (Panel(view, () => s), s);
    }

    /// <summary>Selects the box between two grid points.</summary>
    private static void Select(AreaPanel p, float x0, float z0, float x1, float z1)
    {
        p.Area.Points.Clear();
        p.Area.Points.AddRange([new Vector2(x0, z0), new Vector2(x1, z1)]);
        p.Area.Notify();
    }

    [AvaloniaFact]
    public void TheClipboardsButtonsAskWhoeverListens()
    {
        var p = Panel(new GlView(), () => null);
        Avalonia.Controls.Button[] buttons = [p.CopyButton, p.CutButton, p.PasteButton, p.SaveBlueprintButton, p.LibraryButton];
        foreach (var b in buttons)
        {
            Click(b);
        }
        var asked = new List<string>();
        p.CopyAsked += () => asked.Add("copy");
        p.CutAsked += () => asked.Add("cut");
        p.PasteAsked += () => asked.Add("paste");
        p.SaveBlueprintAsked += () => asked.Add("save");
        p.LibraryAsked += () => asked.Add("library");
        foreach (var b in buttons)
        {
            Click(b);
        }
        Assert.Equal(["copy", "cut", "paste", "save", "library"], asked);
    }

    [AvaloniaFact]
    public void TheAverageIsOfTheGroundSelected()
    {
        EditSession? open = null;
        var p = Panel(new GlView(), () => open);
        p.HeightBox.Value = 12;
        Click(p.AverageButton);
        Assert.Equal(12, p.HeightBox.Value);
        open = TestScenes.Flat(2);
        // Nothing selected yet.
        Click(p.AverageButton);
        Assert.Equal(12, p.HeightBox.Value);
        Select(p, 40, 40, 50, 50);
        Click(p.AverageButton);
        Assert.Equal(30, p.HeightBox.Value);
    }

    [AvaloniaTheory]
    [InlineData(0, "path.action.paintDirt")]
    [InlineData(1, "path.action.paintCultivated")]
    [InlineData(2, "path.action.paintPaved")]
    [InlineData(3, "area.paintAct.clear")]
    public async Task EachPaintIsNamedInWhatIsSaid(int paint, string key)
    {
        var (p, s) = OnFlat();
        string said = "";
        p.Message += m => said = m.English;
        Select(p, 40, 40, 50, 50);
        p.Choose(AreaPanel.Act.Paint);
        p.PaintBox.SelectedIndex = paint;
        await p.Apply();
        Assert.StartsWith(Said.Of(key).English + " applied to ", said);
        Assert.Contains(Lang.T(key), s.UndoLabel);
    }

    [AvaloniaTheory]
    [InlineData(true, true, "area.picture.selectionHeights")]
    [InlineData(true, false, "area.picture.selection")]
    [InlineData(false, true, "area.picture.wholeHeights")]
    [InlineData(false, false, "area.picture.whole")]
    public void APictureIsFittedWithItsHeightsOrTheGrounds(bool selection, bool heights, string text)
    {
        var (p, s) = OnFlat();
        string file = Path.Combine(Dir, "picture.png");
        // Two points wide: 20 m and 40.5 m, or no heights written in it.
        File.WriteAllBytes(file, heights ? Heightmaps.Encode(2, 2, [20, 40.5f, 20, 40.5f], "here", out _, out _) : Png.WriteGray16(2, 2, [0, 65535, 0, 65535], new Dictionary<string, string>()));
        var (w, h) = (s.Ground.W, s.Ground.H);
        if (selection)
        {
            Select(p, 40, 40, 50, 44);
            (w, h) = (11, 5);
        }
        p.LoadPicture(file);
        Assert.Equal(Lang.T(text, 2, 2, w, h), p.PictureInfo.Text);
        Assert.Equal(heights ? (20m, 40.5m) : (30m, 30m), (p.LowestBox.Value, p.HighestBox.Value));
    }

    [AvaloniaFact]
    public void APictureTheMaskLeavesNoGroundForHasNoHeights()
    {
        var (p, s) = OnFlat();
        s.Mask.On = true;
        s.Mask.HeightMin = 100;
        string file = Path.Combine(Dir, "picture.png");
        File.WriteAllBytes(file, Png.WriteGray16(2, 2, [0, 65535, 0, 65535], new Dictionary<string, string>()));
        p.LoadPicture(file);
        Assert.Equal((0m, 0m), (p.LowestBox.Value, p.HighestBox.Value));
    }
}
