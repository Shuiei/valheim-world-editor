using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The pop-up that says a newer version of the editor is out (<see cref="VersionCheck"/>): Update now puts it in place
/// (<see cref="EditorUpdate"/>) and starts the editor again, and below are the pages to download it from by hand (only
/// those, when this editor cannot update itself). It stays open after a page was opened, for the plugin's too. Not now
/// (Enter, Esc) closes it until the next start, Skip this version until the version after it.
/// </summary>
internal sealed class NewVersionDialog
{
    /// <summary>The editor's files on Nexus Mods.</summary>
    internal static readonly Uri NexusPage = new("https://www.nexusmods.com/valheim/mods/4348?tab=files");

    /// <summary>The plugin on Thunderstore and on Hexium, which have no editor.</summary>
    internal static readonly Uri ThunderstorePage = new("https://thunderstore.io/c/valheim/p/Tie/WorldEditorBridge/"), HexiumPage = new("https://valheim.hexium.gg/mods/Tie/WorldEditorBridge");

    /// <summary>The window.</summary>
    private readonly Window _dialog = Dialogs.Modal(Lang.T("newVersion.title"), 500);

    /// <summary>What Update now does; while it goes on, how far it is.</summary>
    private readonly TextBlock _says = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Text = Lang.T("newVersion.msg.update") };

    /// <summary>How far the update is (0..1).</summary>
    private readonly ProgressBar _bar = new() { Minimum = 0, Maximum = 1, Height = 6, MinHeight = 6, IsVisible = false };

    /// <summary>What went wrong.</summary>
    private readonly SelectableTextBlock _error = new() { Foreground = new SolidColorBrush(Color.FromRgb(224, 96, 75)), TextWrapping = TextWrapping.Wrap, FontSize = 12, IsVisible = false };

    /// <summary>Updates, stops the update, skips the version, closes.</summary>
    private readonly Button _update = new Button { Content = Lang.T("newVersion.label.update"), HorizontalAlignment = HorizontalAlignment.Left }.Classed("primary").Tip("newVersion.update"),
        _stop = new Button { Content = Lang.T("newVersion.label.stop"), HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false }.Tip("newVersion.stop"),
        _skip = new Button { Content = Lang.T("newVersion.label.skip") }.Tip("newVersion.skip"),
        _notNow = new Button { Content = Lang.T("newVersion.label.notNow"), IsDefault = true, IsCancel = true }.Tip("newVersion.notNow");

    /// <summary>The newer version.</summary>
    private readonly string _newer;

    /// <summary>Opens a web page with the system; false when it opened nothing.</summary>
    private readonly Func<Uri, Task<bool>> _open;

    /// <summary>Stops the update going on; null when none is.</summary>
    private CancellationTokenSource? _running;

    /// <summary>Whether the new version is in place.</summary>
    private bool _updated;

    /// <summary>Builds it.</summary>
    /// <param name="check">What found the newer version.</param>
    /// <param name="newer">That version.</param>
    /// <param name="open">Opens a web page with the system.</param>
    private NewVersionDialog(VersionCheck check, string newer, Func<Uri, Task<bool>> open)
    {
        _newer = newer;
        _open = open;
        _skip.Click += (_, _) => { check.Skip(); _dialog.Close(); };
        _notNow.Click += (_, _) => _dialog.Close();
        _stop.Click += (_, _) => _running?.Cancel();
        // Closed by its window's own button: as Stop.
        _dialog.Closed += (_, _) => _running?.Cancel();
        _dialog.Opened += (_, _) => _notNow.Focus();
        var lines = new StackPanel { Margin = new Thickness(18), Spacing = 10 };
        lines.Children.Add(new TextBlock { Text = Lang.T("newVersion.msg.editor", newer, check.Current), TextWrapping = TextWrapping.Wrap, FontSize = 14, FontWeight = FontWeight.SemiBold });
        if (check.Update is { } update)
        {
            _update.Click += async (_, _) => await Update(update);
            lines.Children.AddRange([_says, _bar, _update, _stop, _error, new Separator()]);
        }
        lines.Children.AddRange([
            Text("newVersion.msg.manual"),
            Row(Site("GitHub", new Uri($"{ReleaseFile.Releases}/tag/v{newer}"), "newVersion.github"), Site("Nexus Mods", NexusPage, "newVersion.nexus")),
            Text("newVersion.msg.bridge"),
            Row(Site("Thunderstore", ThunderstorePage, "newVersion.thunderstore"), Site("Hexium", HexiumPage, "newVersion.hexium")),
        ]);
        if (check.Update == null)
        {
            lines.Children.Add(_error);
        }
        lines.Children.Add(Dialogs.ButtonRow(_skip, _notNow));
        _dialog.Content = lines;
    }

    /// <summary>Shows it, until it is closed.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="check">What found the newer version.</param>
    /// <param name="newer">That version.</param>
    /// <param name="open">Opens a web page with the system; false when it opened nothing.</param>
    /// <returns>Whether the new version was put in place: the editor is to be started again.</returns>
    public static async Task<bool> Show(Window owner, VersionCheck check, string newer, Func<Uri, Task<bool>> open)
    {
        var shown = new NewVersionDialog(check, newer, open);
        await shown._dialog.ShowDialog(owner);
        return shown._updated;
    }

    /// <summary>A line of text.</summary>
    /// <param name="key">Its key in the catalogue.</param>
    private static TextBlock Text(string key) => new() { Text = Lang.T(key), TextWrapping = TextWrapping.Wrap, FontSize = 13 };

    /// <summary>Buttons side by side.</summary>
    /// <param name="buttons">The buttons.</param>
    private static StackPanel Row(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.AddRange(buttons);
        return row;
    }

    /// <summary>A button that opens a site's page, which is named when nothing opens it.</summary>
    /// <param name="name">The site's name.</param>
    /// <param name="page">The page.</param>
    /// <param name="tip">Its tip's key.</param>
    private Button Site(string name, Uri page, string tip)
    {
        var b = new Button { Content = name }.Tip(tip);
        b.Click += async (_, _) => Wrong(await _open(page) ? null : Lang.T("start.error.notOpened", page));
        return b;
    }

    /// <summary>Says what went wrong; null: nothing.</summary>
    /// <param name="what">What.</param>
    private void Wrong(string? what)
    {
        _error.Text = what;
        _error.IsVisible = what != null;
    }

    /// <summary>
    /// Puts the new version in place, then closes the pop-up for the editor to start again. Stopped, or failed (which it
    /// says): the buttons are back.
    /// </summary>
    /// <param name="update">What does it.</param>
    private async Task Update(EditorUpdate update)
    {
        using var run = new CancellationTokenSource();
        _running = run;
        Wrong(null);
        Busy(true);
        var progress = new Progress<UpdateProgress>(Say);
        try
        {
            await Task.Run(() => update.Install(_newer, progress, run.Token));
            _updated = true;
        }
        catch (OperationCanceledException ex)
        {
            Log.CaughtBrief(ex, "updating the editor (stopped)");
        }
        catch (EditorUpdateException ex)
        {
            Log.Caught(ex, "updating the editor");
            Wrong(ex.Message);
        }
        finally
        {
            _running = null;
            Busy(false);
        }
        if (_updated)
        {
            _dialog.Close();
        }
    }

    /// <summary>Shows how far the update is.</summary>
    /// <param name="at">How far.</param>
    private void Say(UpdateProgress at)
    {
        // Reports are posted: the last may come once it has ended.
        if (_running == null)
        {
            return;
        }
        bool all = at.Had >= at.Size;
        _bar.IsIndeterminate = all;
        _bar.Value = (double)at.Had / at.Size;
        _says.Text = all ? Lang.T("newVersion.msg.installing", _newer) : Lang.T("newVersion.msg.downloading", _newer, at.Had / 1_000_000, (at.Size + 500_000) / 1_000_000);
    }

    /// <summary>While the update goes on, only Stop; its offer again after.</summary>
    /// <param name="busy">Whether it goes on.</param>
    private void Busy(bool busy)
    {
        _bar.IsVisible = _stop.IsVisible = busy;
        _update.IsVisible = !busy;
        _skip.IsEnabled = _notNow.IsEnabled = !busy;
        if (!busy)
        {
            _bar.Value = 0;
            _bar.IsIndeterminate = false;
            _says.Text = Lang.T("newVersion.msg.update");
        }
    }
}
