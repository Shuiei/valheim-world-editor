using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.KeysAndMouseSetup;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The web editor's view features in the native app: the status bar's cursor readout (world x/z, the ground against the
/// original and the ±8 m limit, the zone), and the View panel's Look section (game look on/off, see-through buildings,
/// 3D resolution) and presets (Defaults, All, Ground).
/// </summary>
[Collection("World files")]
public class ViewFeaturesTests
{
    // ---- The cursor readout.

    [Fact]
    public void TheReadoutGivesWorldMetresTheGroundAndTheZone()
    {
        var s = TestScenes.Flat(2);
        // Grid (64, 64) of an area from zone (0, 0): world x = -32 + 64 = 32, in zone 1.
        Assert.Equal("x 32, z 32   ground 30.00 m (original 30.00, +0.00)   zone 1, 1", CursorReadout.Text(s.Scene, 64.4f, 63.6f));
        Assert.Equal("x -32, z -32   ground 30.00 m (original 30.00, +0.00)   zone 0, 0", CursorReadout.Text(s.Scene, 0, 0));
        // Zone edges: -32 is in zone 0, 31 still in it, 32 in the next.
        Assert.EndsWith("zone 0, 0", CursorReadout.Text(s.Scene, 63, 63));
        Assert.EndsWith("zone 1, 0", CursorReadout.Text(s.Scene, 64, 63));
    }

    [Fact]
    public void PointsOutsideTheAreaReadTheNearestEdge()
    {
        var s = TestScenes.Flat(2);
        Assert.StartsWith("x -32, z 96", CursorReadout.Text(s.Scene, -20, 500));
    }

    [Fact]
    public void RaisedLoweredAndLimitedGroundIsShownAgainstTheOriginal()
    {
        var s = TestScenes.Flat(2);
        var g = s.Ground;
        int p = 64 * s.Scene.W + 64;
        g.Mod[p] = 1;
        g.Level[p] = 2.5f;
        Assert.Contains("ground 32.50 m (original 30.00, +2.50)", CursorReadout.Text(s.Scene, 64, 64));
        g.Level[p] = -1.25f;
        Assert.Contains("ground 28.75 m (original 30.00, -1.25)", CursorReadout.Text(s.Scene, 64, 64));
        // At the game's limit: the height stops at 8 m, and the readout says so.
        g.Level[p] = 9;
        Assert.Contains("ground 38.00 m (original 30.00, +8.00, at the ±8 m limit)", CursorReadout.Text(s.Scene, 64, 64));
        g.Level[p] = -8;
        Assert.Contains("(original 30.00, -8.00, at the ±8 m limit)", CursorReadout.Text(s.Scene, 64, 64));
    }

    [Fact]
    public void TheReadoutUsesDotsWhateverTheLanguage()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            Assert.Contains("ground 30.00 m", CursorReadout.Text(TestScenes.Flat(1).Scene, 10, 10));
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }

    [Fact]
    public void AnAreaWithoutEditingShowsOnlyItsHeight()
    {
        var s = TestScenes.Flat(1).Scene;
        s.Session = null;
        Assert.Equal("x -22, z -12   ground 30.00 m   zone 0, 0", CursorReadout.Text(s, 10, 20));
    }

    /// <summary>
    /// A shown main window editing a flat 2 × 2 zone area with these objects, looking straight down; with the screen
    /// point of a grid point (on the ground at 30 m).
    /// </summary>
    [AvaloniaFact]
    public void TheStatusBarFollowsTheMouseOverTheGround()
    {
        var (w, s, screen) = Open();
        Assert.True(string.IsNullOrEmpty(w.CursorText.Text));
        w.MouseMove(screen(64, 64));
        Assert.StartsWith("x 32, z 32   ground 30.00 m", w.CursorText.Text);
        w.MouseMove(screen(10, 100));
        Assert.StartsWith("x -22, z 68", w.CursorText.Text);
        // The ground changes under a still mouse: shown again (after a stroke, for one).
        s.Ground.Mod[100 * s.Scene.W + 10] = 1;
        s.Ground.Level[100 * s.Scene.W + 10] = 1;
        w.ShowCursor(screen(10, 100));
        Assert.Contains("+1.00", w.CursorText.Text);
        // Off the view: nothing.
        w.ShowCursor(null);
        Assert.Equal("", w.CursorText.Text);
    }

    [AvaloniaFact]
    public void WithoutAnAreaTheReadoutStaysEmpty()
    {
        var w = new MainWindow(load: false) { Width = 1000, Height = 1000 };
        w.Show();
        w.ShowCursor(new Avalonia.Point(500, 500));
        Assert.Equal("", w.CursorText.Text);
    }

    // ---- View: Look.

    [AvaloniaFact]
    public void TheLookSwitchesReachTheView()
    {
        var (w, _, _) = Open();
        Assert.True(w.View.GameLookOn);
        Assert.True(w.GameLookBox.IsChecked);
        w.GameLookBox.IsChecked = false;
        Assert.False(w.View.GameLookOn);
        w.GameLookBox.IsChecked = true;
        Assert.True(w.View.GameLookOn);
        Assert.False(w.View.SeeThroughBuildings);
        w.SeeThroughBox.IsChecked = true;
        Assert.True(w.View.SeeThroughBuildings);
        w.SeeThroughBox.IsChecked = false;
        Assert.False(w.View.SeeThroughBuildings);
        // Without a copied game look in the tests, it is not loaded.
        Assert.False(w.View.GameLookLoaded);
    }

    [AvaloniaFact]
    public void TheTimeOfDayReachesTheViewAlone()
    {
        var (w, s, _) = Open();
        int before = s.Edits.Version;
        Assert.Equal(DayLight.NoonHour, w.View.Hour);
        Assert.Equal("12:00", w.HourText.Text);
        // The slider, then the quick choices.
        w.HourSlider.Value = 6.25;
        Assert.Equal(6.25f, w.View.Hour);
        Assert.Equal("06:15", w.HourText.Text);
        foreach (var (button, hour, shown) in new[] { (w.NightButton, 0f, "00:00"), (w.DuskButton, 17.5f, "17:30"), (w.DayButton, 12f, "12:00") })
        {
            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            Assert.Equal(hour, w.View.Hour);
            Assert.Equal(shown, w.HourText.Text);
        }
        // Nothing to save: the world's time is its own.
        Assert.Equal(before, s.Edits.Version);
    }

    [AvaloniaFact]
    public void TheResolutionIsChosenAndSaysItsPixels()
    {
        var (w, _, _) = Open();
        Assert.Equal(GlView.Resolution.Sharp, w.View.Resolution3D);
        var full = w.View.RenderSize();
        w.ResolutionBox.SelectedIndex = 2;
        Assert.Equal(GlView.Resolution.Fast, w.View.Resolution3D);
        var (width, h) = w.View.RenderSize();
        Assert.Equal((int)(w.View.Bounds.Width * 0.75), width);
        Assert.Equal((int)(w.View.Bounds.Height * 0.75), h);
        Assert.True(width < full.W);
        Assert.Equal($"3D resolution: Fast, {width}×{h} pixels.", w.MessageText.Text);
        w.ResolutionBox.SelectedIndex = 1;
        Assert.Equal(GlView.Resolution.Balanced, w.View.Resolution3D);
        Assert.StartsWith("3D resolution: Balanced, ", w.MessageText.Text);
        w.ResolutionBox.SelectedIndex = 0;
        Assert.Equal(full, w.View.RenderSize());
    }

    [Theory]
    [InlineData(GlView.Resolution.Sharp, 1, 1)]
    [InlineData(GlView.Resolution.Sharp, 2, 2)]
    [InlineData(GlView.Resolution.Balanced, 2, 1)]
    [InlineData(GlView.Resolution.Balanced, 0.8, 0.8)]
    [InlineData(GlView.Resolution.Fast, 2, 0.75)]
    [InlineData(GlView.Resolution.Fast, 1, 0.75)]
    [InlineData(GlView.Resolution.Fast, 0.8, 0.6)]
    public void EachResolutionDrawsSoManyPixelsPerPoint(GlView.Resolution r, double screen, double expected) => Assert.Equal(expected, GlView.PixelScale(r, screen), 6);

    [AvaloniaFact]
    public void AViewOfNoSizeStillDrawsAPixel()
    {
        var v = new GlView
        {
            Resolution3D = GlView.Resolution.Fast
        };
        Assert.Equal((1, 1), v.RenderSize());
    }

    [AvaloniaFact]
    public void SwitchingTheGameLookTwiceTheSameWayChangesNothing()
    {
        var v = new GlView
        {
            GameLookOn = true
        };
        Assert.True(v.GameLookOn);
        v.GameLookOn = false;
        v.GameLookOn = false;
        Assert.False(v.GameLookOn);
    }

    // ---- View: presets.

    [AvaloniaFact]
    public void PresetsShowEverythingOnlyTheGroundOrTheDefaults()
    {
        var (w, _, _) = Open();
        var boxes = w.KindBoxes.Values.Append(w.WaterBox).Concat(w.OverlayBoxes.Values).ToList();
        var defaults = boxes.Select(b => b.IsChecked == true).ToList();
        // Some on and some off by default.
        Assert.Contains(true, defaults);
        Assert.Contains(false, defaults);
        w.AllButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.All(boxes, b => Assert.True(b.IsChecked), throwIfEmpty: true);
        Assert.All(ObjectKinds.All, k => Assert.True(w.View.IsShown(k)), throwIfEmpty: true);
        Assert.True(w.View.ShowWater);
        Assert.All(w.OverlayBoxes.Keys, l => Assert.True(w.View.IsOverlayShown(l)), throwIfEmpty: true);
        w.GroundButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.All(boxes, b => Assert.False(b.IsChecked), throwIfEmpty: true);
        Assert.All(ObjectKinds.All, k => Assert.False(w.View.IsShown(k)), throwIfEmpty: true);
        Assert.False(w.View.ShowWater);
        w.DefaultsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(defaults, [.. boxes.Select(b => b.IsChecked == true)]);
    }

    [AvaloniaFact]
    public void PresetsLeaveTheLookAlone()
    {
        var (w, _, _) = Open();
        w.SeeThroughBox.IsChecked = true;
        w.SlopeBox.IsChecked = true;
        w.ShowPreset(MainWindow.ViewPreset.Ground);
        w.ShowPreset(MainWindow.ViewPreset.Defaults);
        Assert.True(w.GameLookBox.IsChecked);
        Assert.True(w.SeeThroughBox.IsChecked);
        Assert.True(w.SlopeBox.IsChecked);
    }

    [AvaloniaFact]
    public void TheLookSectionComesFirstInTheViewPanel()
    {
        var (w, _, _) = Open();
        var texts = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(w).OfType<TextBlock>().Select(t => t.Text).ToList();
        // The Place panel has an Objects section too: look for the View panel's headings after its LOOK.
        int look = texts.IndexOf("LOOK"), objects = texts.IndexOf("OBJECTS", look + 1), ground = texts.IndexOf("GROUND (GAME LOOK)", look + 1);
        Assert.True(look >= 0 && objects > look && ground > objects, $"{look} {objects} {ground}");
        Assert.Contains("3D resolution", texts);
    }
}
