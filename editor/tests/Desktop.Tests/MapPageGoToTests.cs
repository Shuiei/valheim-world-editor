using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The map's Go to box and copied coordinates: a place typed is centred and its zone picked, what is no place or outside
/// the world is refused, and Ctrl+C and the right click's menu copy the point under the pointer.
/// </summary>
[Collection("World files")]
public class MapPageGoToTests
{
    /// <summary>Raises a key on a control.</summary>
    private static void Press(Control on, Key key, KeyModifiers mods = KeyModifiers.None)
    {
        on.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = mods, Source = on });
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task APlaceTypedIsCentredAndItsZonePicked()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = r.M;
        m.GoBox.Text = "(812, 34, -260)";
        Press(m.GoBox, Key.A);
        Assert.Null(m.Spot);

        Press(m.GoBox, Key.Enter);

        Assert.Equal(new System.Numerics.Vector2(812, -260), m.Map.Center);
        Assert.Equal(2, m.Map.MetersPerPixel);
        Assert.Equal((13, -4), m.Spot);
        Assert.Equal((812f, -260f), m.Place);
        Assert.Equal((812f, 34f, -260f), (m.Goal!.X, m.Goal.Y, m.Goal.Z));
        Assert.StartsWith("Zone 13, -4", m.PickTitle.Text);
        Assert.False(m.GoInfo.IsVisible);

        // Closer in already: the zoom stays. Another spot picked is looked at as before.
        m.Map.LookAt(0, 0, 0.5f);
        m.GoBox.Text = "10 20";
        Click(m.GoButton);
        Assert.Equal(0.5f, m.Map.MetersPerPixel);
        m.Pick(1, 1);
        Assert.Null(m.Goal);
        Assert.Equal((64f, 64f), m.Place);
    }

    [AvaloniaFact]
    public async Task WhatIsNoPlaceOrOutsideTheWorldIsRefused()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = r.M;
        var centre = m.Map.Center;
        foreach (var (text, said) in new[] { ("the camp", Lang.T("map.error.goTo")), ("9000, -9000", Lang.T("map.error.outside", 9000f, -9000f, 10500f)) })
        {
            m.GoBox.Text = text;
            Click(m.GoButton);
            Assert.Equal(said, m.GoInfo.Text);
            Assert.True(m.GoInfo.IsVisible);
            Assert.Null(m.Spot);
            Assert.Equal(centre, m.Map.Center);
        }
        // An empty box asks for nothing.
        m.GoBox.Text = " ";
        Click(m.GoButton);
        Assert.Equal(Lang.T("map.error.outside", 9000f, -9000f, 10500f), m.GoInfo.Text);
        // A bookmark there is refused too.
        await m.KeepPlace(9000, -9000);
        Assert.Empty(m.BookmarkRows.All);
    }

    [AvaloniaFact]
    public async Task CtrlCCopiesThePointUnderThePointer()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = r.M;
        // No point yet.
        Press(r.W, Key.C, KeyModifiers.Control);
        Assert.Equal("", m.GoInfo.Text);
        m.HoverAt(812.3f, -260.4f);
        // Not C alone, nor while typing.
        Press(r.W, Key.C);
        Press(m.GoBox, Key.C, KeyModifiers.Control);
        Assert.Equal("", m.GoInfo.Text);

        Press(r.W, Key.C, KeyModifiers.Control);

        await TestWindows.Until(() => m.GoInfo.Text == Lang.T("map.msg.copied", "812, -260"));
        Assert.Equal("812, -260", await r.W.Clipboard!.TryGetTextAsync());
        // What was copied is a place the box takes.
        m.GoBox.Text = "812, -260";
        m.GoTo();
        Assert.Equal((13, -4), m.Spot);
    }

    [AvaloniaFact]
    public async Task ACopyThatFailsIsSaid()
    {
        using var r = new MapPageRun();
        await r.Open();
        r.M.CopyText = _ => Task.FromException(new InvalidOperationException("held by another program"));
        await r.M.CopyPlace(1, 2);
        Assert.Equal(Lang.T("map.msg.copyFailed", "held by another program"), r.M.GoInfo.Text);

        // A page in no window has no clipboard; without a world there is no point nor place.
        using var alone = new MapPage();
        await alone.CopyPlace(1, 2);
        Assert.Equal(Lang.T("map.msg.copyFailed", "no clipboard"), alone.GoInfo.Text);
        alone.GoBox.Text = "1, 2";
        alone.GoTo();
        Assert.Null(alone.Spot);
        Assert.False(alone.CopyPointer());
    }

    [AvaloniaFact]
    public async Task ARightClickOffersThePointsCoordinatesAndABookmark()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = r.M;
        string? copied = null;
        m.CopyText = t => { copied = t; return Task.CompletedTask; };
        m.BookmarkRows.AskName = _ => Task.FromResult<string?>(null);
        m.Map.LookAt(812, -260, 1);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        // Clear of the side panel, and of the line in the middle while the map is drawn.
        var at = m.Map.TranslatePoint(new Point(m.Map.Bounds.Width / 2 + 100, m.Map.Bounds.Height / 2 + 150), r.W)!.Value;
        r.W.MouseDown(at, MouseButton.Right);
        r.W.MouseUp(at, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(m.PointMenu);
        var items = m.PointMenu.Items.Cast<MenuItem>().ToArray();
        Assert.Equal([Lang.T("map.menu.copy", "912, -410"), Lang.T("map.menu.keep")], items.Select(i => (string)i.Header!));
        Assert.Null(m.Spot);
        foreach (var item in items)
        {
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("912, -410", copied);
        m.PointMenu.Hide();

        // A drag with the right button opens nothing new.
        var menu = m.PointMenu;
        r.W.MouseDown(at, MouseButton.Right);
        r.W.MouseMove(at + new Point(40, 0));
        r.W.MouseUp(at + new Point(40, 0), MouseButton.Right);
        Assert.Same(menu, m.PointMenu);
    }
}
