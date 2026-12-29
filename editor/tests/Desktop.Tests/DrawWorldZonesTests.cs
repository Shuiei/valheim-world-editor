using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.DrawWorldRun;
using static TerrainEditor.Desktop.Tests.NewWorldPageTests;
using K = TerrainEditor.App.MasterMap.Kind;
using T = TerrainEditor.Desktop.MasterMapCanvas.Tool;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The zones of a drawn world: named in their dialog, painted, filled and erased over the map, edited and removed.
/// </summary>
public class DrawWorldZonesTests
{
    /// <summary>The zone dialog's name box, icon list and colour list.</summary>
    private static (TextBox Name, ComboBox Icon, ComboBox Colour) Fields(Window dialog)
    {
        var lists = dialog.GetLogicalDescendants().OfType<ComboBox>().ToList();
        return (dialog.GetLogicalDescendants().OfType<TextBox>().First(), lists[0], lists[1]);
    }

    /// <summary>Makes a zone of this name with the New zone dialog, with the icon and the colour it offers.</summary>
    private static async Task Make(DrawWorldRun r, string name)
    {
        var made = r.P.NewZone();
        var dialog = TestWindows.Shown(r.W);
        Fields(dialog).Name.Text = name;
        Click(ButtonIn(dialog, "OK"));
        await made;
        Settle();
    }

    [AvaloniaFact]
    public async Task ANewZoneIsNamedInItsDialogAndChosenToPaint()
    {
        using var r = new DrawWorldRun();
        Assert.False(r.ButtonOf("Edit zone…").IsEnabled);
        Assert.False(r.ButtonOf("Paint zone").IsEnabled);
        var made = r.P.NewZone();
        var dialog = TestWindows.Shown(r.W);
        Assert.Equal("New zone", dialog.Title);
        var (name, icon, colour) = Fields(dialog);
        // The first colour of the palette for the first zone; no icon.
        Assert.Equal((0, 0), (icon.SelectedIndex, colour.SelectedIndex));
        // Without a name it stays open.
        Click(ButtonIn(dialog, "OK"));
        Assert.False(made.IsCompleted);
        name.Text = " Old wood ";
        icon.SelectedIndex = (int)MasterMap.NameIcon.House;
        colour.SelectedIndex = 5;
        Click(ButtonIn(dialog, "OK"));
        await made;
        Assert.Equal(new MasterMap.Zone("Old wood", MasterMap.NameIcon.House, MasterMap.ZoneColours[5].Colour), Assert.Single(r.Map.Zones));
        Assert.Equal((T.ZoneBrush, 1), (r.P.Canvas.Using, r.P.Canvas.Zoning));
        Assert.True(r.ButtonOf("Edit zone…").IsEnabled);
        Assert.True(r.P.Unsaved);
        // Undone: no zone, and the brush again, with nothing left to paint into.
        r.Press("Undo");
        Assert.Empty(r.Map.Zones);
        Assert.Equal(T.Brush, r.P.Canvas.Using);
    }

    [AvaloniaFact]
    public async Task CancelMakesNoZone()
    {
        using var r = new DrawWorldRun();
        var made = r.P.NewZone();
        var dialog = TestWindows.Shown(r.W);
        Fields(dialog).Name.Text = "Old wood";
        Click(ButtonIn(dialog, "Cancel"));
        await made;
        Assert.Empty(r.Map.Zones);
        Assert.False(r.P.UndoButton.IsEnabled);
        // No zone chosen either: editing asks nothing.
        await r.P.EditZone();
        Assert.Empty(r.W.OwnedWindows);
    }

    [AvaloniaFact]
    public async Task ZonesArePaintedFilledAndErasedWithoutChangingTheLand()
    {
        using var r = new DrawWorldRun();
        r.ClickMap(0, 0);
        await Make(r, "Old wood");
        await Make(r, "Far shore");
        Assert.Equal(2, r.P.Canvas.Zoning);
        // The land a click has drawn, filled as a whole into the second zone.
        r.Press("Fill area");
        r.ClickMap(0, 0);
        Assert.Equal((2, 2, 0), (r.ZoneAt(0, 0), r.ZoneAt(300, 0), r.ZoneAt(1000, 0)));
        // The first zone chosen in the list keeps the fill; the brush of the zones paints over.
        r.Press("Old wood");
        Assert.Equal((T.ZoneFill, 1), (r.P.Canvas.Using, r.P.Canvas.Zoning));
        r.Press("Paint zone");
        r.Drag((2000, 0), (3000, 0));
        Assert.Equal((1, 1, 1), (r.ZoneAt(2000, 0), r.ZoneAt(2500, 0), r.ZoneAt(3000, 0)));
        r.Press("Erase zone");
        r.ClickMap(3000, 0);
        Assert.Equal((1, 0), (r.ZoneAt(2000, 0), r.ZoneAt(3000, 0)));
        Assert.Equal((K.Meadows, K.DeepSea), (r.KindAt(0, 0), r.KindAt(2000, 0)));
        // Each its own step.
        r.P.Undo();
        Assert.Equal(1, r.ZoneAt(3000, 0));
        r.P.Undo();
        Assert.Equal(0, r.ZoneAt(2000, 0));
        // A kind chosen goes back to painting the land.
        r.Press("Plains");
        Assert.Equal(T.Brush, r.P.Canvas.Using);
    }

    [AvaloniaFact]
    public void WithNoZoneChosenTheZoneToolsPaintNothing()
    {
        using var r = new DrawWorldRun();
        foreach (var tool in new[] { T.ZoneBrush, T.ZoneFill, T.ZoneErase })
        {
            r.P.Canvas.Using = tool;
            r.ClickMap(0, 0);
        }
        Assert.Null(r.Map.ZoneCells);
        Assert.False(r.P.UndoButton.IsEnabled);
    }

    [AvaloniaFact]
    public async Task AZoneIsRenamedThenRemoved()
    {
        using var r = new DrawWorldRun();
        await Make(r, "Old wood");
        r.ClickMap(0, 0);
        await Make(r, "Far shore");
        r.ClickMap(4000, 0);
        r.Press("Old wood");
        int colour = r.Map.Zones[0].Colour;
        var edited = r.P.EditZone();
        var dialog = TestWindows.Shown(r.W);
        Assert.Equal("Edit zone", dialog.Title);
        var (name, icon, _) = Fields(dialog);
        Assert.Equal("Old wood", name.Text);
        name.Text = "Dark wood";
        icon.SelectedIndex = (int)MasterMap.NameIcon.Fire;
        Click(ButtonIn(dialog, "OK"));
        await edited;
        // Its colour was not touched, and is kept.
        Assert.Equal(new MasterMap.Zone("Dark wood", MasterMap.NameIcon.Fire, colour), r.Map.Zones[0]);
        Assert.Equal("Far shore", r.Map.Zones[1].Text);
        // Cancelled: as it was.
        edited = r.P.EditZone();
        Click(ButtonIn(TestWindows.Shown(r.W), "Cancel"));
        await edited;
        Assert.Equal("Dark wood", r.Map.Zones[0].Text);
        // Removed: its cells are in no zone, and the other moves down one.
        edited = r.P.EditZone();
        Click(ButtonIn(TestWindows.Shown(r.W), "Remove"));
        await edited;
        Assert.Equal("Far shore", Assert.Single(r.Map.Zones).Text);
        Assert.Equal((0, 1), (r.ZoneAt(0, 0), r.ZoneAt(4000, 0)));
        Assert.Equal(1, r.P.Canvas.Zoning);
    }

    [AvaloniaFact]
    public async Task PastTheMostZonesAWorldKeepsNoneIsAsked()
    {
        using var r = new DrawWorldRun();
        r.Map.Zones = [.. Enumerable.Range(1, DrawnWorlds.DrawnLand.MaxZones).Select(i => new MasterMap.Zone($"Zone {i}", MasterMap.NameIcon.None, 0))];
        await r.P.NewZone();
        Assert.Empty(r.W.OwnedWindows);
        Assert.Equal("A drawn world keeps at most 100 zones: remove one to add another.", r.P.NoteText.Text);
        Assert.True(r.P.NoteText.IsVisible);
        Assert.Equal(DrawnWorlds.DrawnLand.MaxZones, r.Map.Zones.Count);
    }
}
