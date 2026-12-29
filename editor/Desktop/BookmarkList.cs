using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;

namespace TerrainEditor.Desktop;

/// <summary>
/// A world's bookmarks as a list, shown by the map's side panel and by the 3D editor's Bookmarks panel: the button that
/// keeps a place, then each bookmark with its name (press it to go there), Rename and Delete.
/// </summary>
public sealed class BookmarkList
{
    /// <summary>The button, the list and what there is to say of them.</summary>
    public Control View { get; }
    /// <summary>Keeps the place its host gives (<see cref="Here"/>) under a name.</summary>
    internal Button KeepButton { get; }
    /// <summary>One row per bookmark, in the order they were kept.</summary>
    internal StackPanel Rows { get; } = new() { Spacing = 2 };
    /// <summary>What went wrong, or that there are none yet; hidden while empty.</summary>
    internal TextBlock Info { get; } = Ui.Hint("");
    /// <summary>The bookmarks listed.</summary>
    internal IReadOnlyList<Bookmark> All { get; private set; } = [];
    /// <summary>Whether the bookmarks' file was damaged or could not be read, which <see cref="Info"/> says.</summary>
    internal bool Troubled { get; private set; }

    /// <summary>Asks before a bookmark is deleted.</summary>
    internal Func<string, Task<bool>> Confirm { get; set; } = _ => Task.FromResult(true);
    /// <summary>The name of the world whose bookmarks these are; null when none is open.</summary>
    internal Func<string?> WorldName { get; set; } = () => null;
    /// <summary>The place to keep, its name still empty; null when there is none, and why is said by the host.</summary>
    internal Func<Bookmark?> Here { get; set; } = () => null;
    /// <summary>Asks for a name, given the one to start from; null when cancelled.</summary>
    internal Func<string, Task<string?>> AskName { get; set; } = Task.FromResult<string?>;

    /// <summary>A bookmark pressed: go there.</summary>
    public event Action<Bookmark>? Chosen;
    /// <summary>The list was read again.</summary>
    public event Action? Changed;

    /// <summary>The list, empty until <see cref="Refresh"/>.</summary>
    /// <param name="keep">The button that keeps a place, worded for the host.</param>
    public BookmarkList(Button keep)
    {
        KeepButton = keep;
        keep.Click += async (_, _) => await KeepHere();
        View = new StackPanel { Spacing = 6, Children = { keep, new ScrollViewer { MaxHeight = 260, Content = Rows }, Info } };
        Say("");
    }

    /// <summary>Reads the world's bookmarks again and lists them, saying so when their file is damaged.</summary>
    internal void Refresh()
    {
        var trouble = PerWorldFile<Bookmark>.Trouble.None;
        All = WorldName() is { } world ? Bookmarks.For(world, out trouble) : [];
        Troubled = trouble != PerWorldFile<Bookmark>.Trouble.None;
        Rows.Children.Clear();
        Rows.Children.AddRange(All.Select(Row));
        Say(trouble switch
        {
            PerWorldFile<Bookmark>.Trouble.PutAside => Lang.T("bookmarks.msg.putAside"),
            PerWorldFile<Bookmark>.Trouble.Unread => Lang.T("bookmarks.msg.unread"),
            _ => All.Count == 0 ? Lang.T("bookmarks.msg.none") : "",
        });
        Changed?.Invoke();
    }

    /// <summary>Shows a line under the list; none when empty.</summary>
    internal void Say(string text)
    {
        Info.Text = text;
        Info.IsVisible = text.Length > 0;
    }

    /// <summary>Keeps the host's place under a name asked for.</summary>
    private Task KeepHere() => Here() is { } here ? Keep(here) : Task.CompletedTask;

    /// <summary>Keeps a place under a name asked for: "Place 3" is offered, and given when the name is left empty.</summary>
    /// <param name="place">The place, whatever its name.</param>
    internal async Task Keep(Bookmark place)
    {
        if (WorldName() is not { } world)
        {
            return;
        }
        string offered = Lang.T("bookmarks.defaultName", All.Count + 1);
        if (await AskName(offered) is { } name)
        {
            Written(Bookmarks.Add(world, place with { Name = Named(name, offered) }));
        }
    }

    /// <summary>Gives a bookmark another name, asked for; left empty, it keeps the one it has.</summary>
    internal async Task Rename(Bookmark bookmark)
    {
        if (WorldName() is { } world && await AskName(bookmark.Name) is { } name)
        {
            Written(Bookmarks.Rename(world, bookmark, Named(name, bookmark.Name)));
        }
    }

    /// <summary>Deletes a bookmark, once confirmed.</summary>
    internal async Task Delete(Bookmark bookmark)
    {
        if (WorldName() is { } world && await Confirm(Lang.T("bookmarks.ask.delete.text", bookmark.Name)))
        {
            Written(Bookmarks.Delete(world, bookmark));
        }
    }

    /// <summary>A name as typed without the spaces round it, or the other one when nothing is left.</summary>
    private static string Named(string typed, string otherwise) => typed.Trim() is { Length: > 0 } name ? name : otherwise;

    /// <summary>After a change: the list as it is now, and that it was not kept when it was not.</summary>
    private void Written(bool kept)
    {
        Refresh();
        if (!kept)
        {
            Say(Lang.T("bookmarks.msg.notKept"));
        }
    }

    /// <summary>One bookmark's row: its name and place (press to go there), Rename, Delete.</summary>
    private Grid Row(Bookmark bookmark)
    {
        var go = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(6, 3),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 8,
                Children =
                {
                    new TextBlock { Text = bookmark.Name, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis },
                    Ui.Col(new TextBlock { Text = Coordinates.Write(bookmark.X, bookmark.Z), FontSize = 11, Foreground = Ui.Muted, VerticalAlignment = VerticalAlignment.Center }, 1),
                },
            },
        }.Classed("ghost").Tip("bookmarks.go");
        go.Click += (_, _) => Chosen?.Invoke(bookmark);
        var rename = Small("rename").Tip("bookmarks.rename");
        rename.Click += async (_, _) => await Rename(bookmark);
        var delete = Small("trash").Tip("bookmarks.delete");
        delete.Click += async (_, _) => await Delete(bookmark);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Children = { go, Ui.Col(rename, 1), Ui.Col(delete, 2) } };
    }

    /// <summary>A row's small button, an icon alone.</summary>
    private static Button Small(string icon) => new Button { Content = Icons.Make(icon, 14), Padding = new Thickness(5), VerticalAlignment = VerticalAlignment.Center }.Classed("ghost");
}
