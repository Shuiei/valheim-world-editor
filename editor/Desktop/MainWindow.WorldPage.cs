using Avalonia.Input;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public sealed partial class MainWindow
{
    /// <summary>The World page of the open world; null when it is not shown.</summary>
    internal WorldPage? WorldPage { get; private set; }

    /// <summary>Whether the World page is the page shown.</summary>
    internal bool WorldPageShown => WorldPage != null && _pages.Content == WorldPage.View;

    /// <summary>Shows the World page of the open world (from its map).</summary>
    internal void ShowWorldPage()
    {
        if (World is not { } world || IsBusy)
        {
            return;
        }
        // Another page now: an area still loading is not shown over it.
        _navigation++;
        MapPage?.Stop();
        var page = WorldPage = new WorldPage(world);
        page.BackRequested += ShowMap;
        page.SaveRequested += async () => await SaveWorld();
        page.DiscardRequested += async () => await DiscardWorld();
        Title = $"{Lang.T("worldPage.head.title", world.World.Name)} · Valheim World Editor {BuildInfo.Version}";
        _pages.Content = page.View;
    }

    /// <summary>The map and the World page as the world now stands (saved, discarded or read again).</summary>
    /// <param name="w">The world.</param>
    private void ShowAgain(WorldSession w)
    {
        MapPage?.Show(w);
        if (WorldPageShown)
        {
            WorldPage!.Refresh();
        }
    }

    /// <summary>The World page's keys, when it is shown and not under the busy veil.</summary>
    /// <returns>Whether it took the key.</returns>
    private bool WorldPageKey(KeyEventArgs e)
    {
        if (!WorldPageShown || IsBusy || e.Source is Avalonia.Controls.TextBox || !WorldPage!.Press(e.Key, e.KeyModifiers))
        {
            return false;
        }
        e.Handled = true;
        return true;
    }
}
