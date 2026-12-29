using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using TerrainEditor.App;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;

namespace TerrainEditor.Desktop;

// The world's bookmarks in the 3D editor: their panel, going to one (the area moved when it is outside), and the place the
// map went to, looked at once its area opens.
public sealed partial class MainWindow
{
    /// <summary>The world's bookmarks, in their panel.</summary>
    internal BookmarkList BookmarkRows { get; } = new(new Button { Content = Icons.With("bookmark", Lang.T("bookmarks.label.keepView"), 14), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Left }.Tip("bookmarks.keepView"));

    /// <summary>The Bookmarks panel, one of the right-hand panels.</summary>
    internal Border BookmarksCard { get; private set; } = null!;

    /// <summary>Shows and hides the Bookmarks panel; beside the area's controls, so only a world has it.</summary>
    internal Button BookmarksButton { get; } = new Button { Content = Icons.Make("bookmark", 16) }.Classed("ghost").Tip("top.bookmarks");

    /// <summary>Builds the Bookmarks panel and wires it to the view.</summary>
    private Border BuildBookmarksCard()
    {
        BookmarkRows.WorldName = () => SelectPanel.WorldName();
        BookmarkRows.Here = View.KeptView;
        BookmarkRows.Chosen += async b => await GoToBookmark(b);
        WireBookmarkDialogs(BookmarkRows);
        BookmarksButton.Click += (_, _) => ShowRight(BookmarksCard.IsVisible ? null : BookmarksCard);
        return Ui.AsCard(new Border
        {
            IsVisible = false,
            Child = new StackPanel { Width = 280, Spacing = 6, Children = { Ui.Title(Lang.T("bookmarks.title"), HelpTopics.Bookmarks), BookmarkRows.View } },
        });
    }

    /// <summary>A list of bookmarks asks for names, and before deleting, in this window's dialogs.</summary>
    private void WireBookmarkDialogs(BookmarkList list)
    {
        list.AskName = initial => Dialogs.AskText(this, Lang.T("bookmarks.ask.name.title"), Lang.T("bookmarks.ask.name.text"), initial);
        list.Confirm = text => Dialogs.Ask(this, Lang.T("bookmarks.title"), text, Lang.T("common.delete"));
    }

    /// <summary>Shows the Bookmarks panel, its list read again (the map may have changed it), or hides it.</summary>
    private void ShowBookmarksCard(bool on)
    {
        if (on && !BookmarksCard.IsVisible)
        {
            BookmarkRows.Refresh();
        }
        BookmarksCard.IsVisible = on;
        BookmarksButton.Classes.Set("on", on);
    }

    /// <summary>Goes to a bookmark: right here when it is in the area, else the area moves around it.</summary>
    internal async Task GoToBookmark(Bookmark b)
    {
        if (View.Scene is { } s && await BringIntoArea(s, b.Name, b.X, b.Z))
        {
            View.LookAt(b);
            Msg("live.msg.lookingAt", b.Name);
        }
    }

    /// <summary>The coordinates or the bookmark the map went to, looked at when the area was opened around its zone.</summary>
    /// <param name="spot">The map's chosen zone the area was opened around, if it was.</param>
    private void LookAtMapGoal((int X, int Z)? spot)
    {
        if (spot != null && MapPage?.Goal is { } goal && MapPage.Spot == spot)
        {
            View.LookAt(goal);
        }
    }

    /// <summary>The map's own keys, not under the busy veil nor while typing: Ctrl+C copies the coordinates under the pointer.</summary>
    /// <returns>Whether it took the key.</returns>
    private bool MapKey(KeyEventArgs e)
    {
        if (!MapShown || IsBusy || e.Source is TextBox || e.Key != Key.C || e.KeyModifiers is not (KeyModifiers.Control or KeyModifiers.Meta) || !MapPage!.CopyPointer())
        {
            return false;
        }
        e.Handled = true;
        return true;
    }
}
