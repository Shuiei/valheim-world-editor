using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.NewWorldPageTests;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A Draw a world page in a shown window, with a world folder of its own (temporary, deleted when disposed), used as a
/// player does: its buttons by what they show, its map with the mouse at world points.
/// </summary>
internal sealed class DrawWorldRun : IDisposable
{
    public DrawWorldPage P { get; }
    public Window W { get; }
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "vwe-drawworld-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>The map as it is drawn now.</summary>
    public MasterMap Map => P.Canvas.Map;

    public DrawWorldRun()
    {
        Fixtures.UseLocations();
        Directory.CreateDirectory(Root);
        // Made on the window's thread, as the app makes it: its background work comes back there.
        DrawWorldPage? page = null;
        OnUi(() => page = new DrawWorldPage([Root]));
        P = page!;
        W = new Window { Width = 1600, Height = 1000, Content = P.View };
        W.Show();
        Settle();
    }

    /// <summary>A file of the run's own folder.</summary>
    public string PathOf(string name) => Path.Combine(Root, name);

    /// <summary>The page's button that shows this text.</summary>
    public Button ButtonOf(string text) => ButtonIn(P.View, text);

    /// <summary>The button under a control that shows this text, alone or beside a picture.</summary>
    public static Button ButtonIn(Control c, string text) =>
        c.GetLogicalDescendants().OfType<Button>().First(b => b.Content as string == text
            || (b.Content is Control inside && inside.GetSelfAndLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == text)));

    /// <summary>Clicks the page's button that shows this text.</summary>
    public void Press(string text) => Click(ButtonOf(text));

    /// <summary>Where a world point of the drawing is in the window.</summary>
    public Point At(float x, float z) => P.Canvas.TranslatePoint(P.Canvas.ScreenOf(x, z), W)!.Value;

    /// <summary>Clicks the drawing at a world point.</summary>
    public void ClickMap(float x, float z)
    {
        W.MouseDown(At(x, z), MouseButton.Left);
        W.MouseUp(At(x, z), MouseButton.Left);
        Settle();
    }

    /// <summary>Drags over the drawing from a world point to another, in one move of the mouse.</summary>
    public void Drag((float X, float Z) from, (float X, float Z) to)
    {
        W.MouseDown(At(from.X, from.Z), MouseButton.Left);
        W.MouseMove(At(to.X, to.Z));
        W.MouseUp(At(to.X, to.Z), MouseButton.Left);
        Settle();
    }

    /// <summary>The kind drawn at a world point.</summary>
    public MasterMap.Kind KindAt(float x, float z)
    {
        var (column, row) = MasterMap.CellOf(x, z);
        return Map.At(column, row);
    }

    /// <summary>The number of the zone drawn at a world point (0: none).</summary>
    public int ZoneAt(float x, float z)
    {
        var (column, row) = MasterMap.CellOf(x, z);
        return Map.ZoneAt(column, row);
    }

    /// <summary>
    /// Checks that a cell is the one clicked at a world point, to a cell (the pointer's place goes through the window's
    /// pixels and back).
    /// </summary>
    public static void AssertCell(float x, float z, (int Column, int Row)? cell)
    {
        var (column, row) = MasterMap.CellOf(x, z);
        Assert.NotNull(cell);
        Assert.InRange(cell.Value.Column, column - 1, column + 1);
        Assert.InRange(cell.Value.Row, row - 1, row + 1);
    }

    /// <summary>Waits until the page's checks show this text.</summary>
    public Task ChecksSay(string text) => TestWindows.Until(() => Texts(P.Checks).Contains(text, StringComparison.Ordinal), SeedWait);

    /// <summary>Leaves the page as the app does: it is not shown any more, then its pictures are freed.</summary>
    public void Leave()
    {
        W.Content = null;
        P.Dispose();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Leave();
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, true);
        }
    }
}
