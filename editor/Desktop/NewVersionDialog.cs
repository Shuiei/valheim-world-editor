using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The pop-up that says a newer version of the editor is out (<see cref="VersionCheck"/>), with the pages to get it from:
/// the user downloads it, never the editor. It stays open after a page was opened, for the plugin's too; Not now (Enter,
/// Esc) closes it until the next start, Skip this version until the version after it.
/// </summary>
internal static class NewVersionDialog
{
    /// <summary>The editor's files on Nexus Mods.</summary>
    internal static readonly Uri NexusPage = new("https://www.nexusmods.com/valheim/mods/4348?tab=files");

    /// <summary>The plugin on Thunderstore and on Hexium, which have no editor.</summary>
    internal static readonly Uri ThunderstorePage = new("https://thunderstore.io/c/valheim/p/Tie/WorldEditorBridge/"), HexiumPage = new("https://valheim.hexium.gg/mods/Tie/WorldEditorBridge");

    /// <summary>Shows it, until it is closed.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="check">What found the newer version.</param>
    /// <param name="newer">That version.</param>
    /// <param name="open">Opens a web page with the system; false when it opened nothing.</param>
    public static async Task Show(Window owner, VersionCheck check, string newer, Func<Uri, Task<bool>> open)
    {
        var dialog = Dialogs.Modal(Lang.T("newVersion.title"), 480);
        var error = new SelectableTextBlock { Foreground = new SolidColorBrush(Color.FromRgb(224, 96, 75)), TextWrapping = TextWrapping.Wrap, FontSize = 12, IsVisible = false };
        Button Site(string name, Uri page)
        {
            var b = new Button { Content = name };
            b.Click += async (_, _) =>
            {
                error.IsVisible = !await open(page);
                error.Text = Lang.T("start.error.notOpened", page);
            };
            return b;
        }
        static StackPanel Row(params Control[] buttons)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.AddRange(buttons);
            return row;
        }
        var skip = new Button { Content = Lang.T("newVersion.label.skip") }.Tip("newVersion.skip");
        skip.Click += (_, _) => { check.Skip(); dialog.Close(); };
        var notNow = new Button { Content = Lang.T("newVersion.label.notNow"), IsDefault = true, IsCancel = true }.Tip("newVersion.notNow");
        notNow.Click += (_, _) => dialog.Close();
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = Lang.T("newVersion.msg.editor", newer, check.Current), TextWrapping = TextWrapping.Wrap, FontSize = 14, FontWeight = FontWeight.SemiBold },
                Row(Site("GitHub", new Uri($"{ReleaseFile.Releases}/tag/v{newer}")).Classed("primary").Tip("newVersion.github"), Site("Nexus Mods", NexusPage).Tip("newVersion.nexus")),
                new TextBlock { Text = Lang.T("newVersion.msg.bridge"), TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 6, 0, 0) },
                Row(Site("Thunderstore", ThunderstorePage).Tip("newVersion.thunderstore"), Site("Hexium", HexiumPage).Tip("newVersion.hexium")),
                error,
                Dialogs.ButtonRow(skip, notNow),
            },
        };
        dialog.Opened += (_, _) => notNow.Focus();
        await dialog.ShowDialog(owner);
    }
}
