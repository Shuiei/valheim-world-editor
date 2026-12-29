using Avalonia.Controls;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Coordinates on the map: the Go to box, and copying those of the point under the pointer (Ctrl+C, or the menu a right
/// click opens there).
/// </summary>
public sealed partial class MapPage
{
    /// <summary>The zoom going to a place comes to from farther out, in metres a pixel.</summary>
    private const float PlaceZoom = 2f;

    /// <summary>Where to go: coordinates typed or pasted (<see cref="Coordinates.Read"/>).</summary>
    internal TextBox GoBox { get; } = new TextBox { PlaceholderText = Lang.T("map.hint.goTo"), FontSize = 12 }.Tip("map.goTo");
    /// <summary>Goes to the place in the box.</summary>
    internal Button GoButton { get; } = new Button { Content = Lang.T("live.label.go"), FontSize = 12.5 }.Tip("map.go");
    /// <summary>Why a place cannot be gone to, or what was copied; hidden while empty.</summary>
    internal TextBlock GoInfo { get; } = new() { FontSize = 11, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap, IsVisible = false };

    /// <summary>Puts a text on the clipboard (tests take it instead).</summary>
    internal Func<string, Task> CopyText { get; set; }

    /// <summary>The menu the last right click opened; null before one.</summary>
    internal MenuFlyout? PointMenu { get; private set; }

    /// <summary>Builds the Go to box, its button and the line under them.</summary>
    private StackPanel BuildGoTo()
    {
        GoButton.Click += (_, _) => GoTo();
        GoBox.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { GoTo(); } };
        return new StackPanel { Spacing = 4, Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6, Children = { GoBox, Ui.Col(GoButton, 1) } }, GoInfo } };
    }

    /// <summary>
    /// Goes to the coordinates in the box: the map centred there and the zone picked, Edit in 3D looking at the place. A
    /// text that is no place, or a place outside the world, is refused and why is said.
    /// </summary>
    internal void GoTo()
    {
        if (_session == null || string.IsNullOrWhiteSpace(GoBox.Text))
        {
            return;
        }
        if (Coordinates.Read(GoBox.Text) is not { } at)
        {
            SayGo(Lang.T("map.error.goTo"), error: true);
        }
        else if (!Refused(at.X, at.Z))
        {
            SayGo("");
            LookAtPlace(new Bookmarks.Bookmark("", at.X, at.Y, at.Z));
        }
    }

    /// <summary>Whether a place is outside the world shown, which is then said.</summary>
    private bool Refused(float x, float z)
    {
        if (_session?.World.Rules.TotalRadius is not { } edge || !Coordinates.IsOutside(x, z, edge))
        {
            return false;
        }
        SayGo(Lang.T("map.error.outside", x, z, edge), error: true);
        return true;
    }

    /// <summary>The line under the Go to box.</summary>
    /// <param name="text">What it says; empty hides it.</param>
    /// <param name="error">Whether something was refused or failed.</param>
    private void SayGo(string text, bool error = false)
    {
        GoInfo.Text = text;
        GoInfo.Foreground = error ? Ui.Warn : Ui.Muted;
        GoInfo.IsVisible = text.Length > 0;
    }

    /// <summary>Ctrl+C on the map: copies the coordinates of the point the pointer is on, or was last on.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool CopyPointer()
    {
        if (_session == null || _hovered is not var (x, z))
        {
            return false;
        }
        _ = CopyPlace(x, z);
        return true;
    }

    /// <summary>Copies a point's coordinates, "812, -260", and says so.</summary>
    internal async Task CopyPlace(float x, float z)
    {
        string text = Coordinates.Write(x, z);
        try
        {
            await CopyText(text);
            SayGo(Lang.T("map.msg.copied", text));
        }
        catch (Exception ex)
        {
            // The clipboard is the system's, another program may hold it: whatever it throws ends here, said and logged.
            Log.Caught(ex, "copying coordinates from the map");
            SayGo(Lang.T("map.msg.copyFailed", ex.Message), error: true);
        }
    }

    /// <summary>The window's clipboard given a text.</summary>
    private Task ToClipboard(string text) => TopLevel.GetTopLevel(View)?.Clipboard is { } clipboard
        ? Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(clipboard, text)
        : Task.FromException(new InvalidOperationException("no clipboard"));

    /// <summary>The menu of a point right-clicked: its coordinates copied, or the place kept as a bookmark.</summary>
    /// <param name="surface">The control over the map that takes the mouse: the menu opens at the pointer.</param>
    /// <param name="x">World x.</param>
    /// <param name="z">World z.</param>
    private void OpenPointMenu(Control surface, float x, float z)
    {
        if (_session == null)
        {
            return;
        }
        var copy = new MenuItem { Header = Lang.T("map.menu.copy", Coordinates.Write(x, z)), InputGesture = new Avalonia.Input.KeyGesture(Avalonia.Input.Key.C, Avalonia.Input.KeyModifiers.Control) };
        copy.Click += async (_, _) => await CopyPlace(x, z);
        var keep = new MenuItem { Header = Lang.T("map.menu.keep") };
        keep.Click += async (_, _) => await KeepPlace(x, z);
        PointMenu = new MenuFlyout { Items = { copy, keep } };
        PointMenu.ShowAt(surface, showAtPointer: true);
    }
}
