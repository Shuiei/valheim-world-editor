using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The list of bookmarks the map and the 3D editor show: keeping a place under a name, going to one, renaming and
/// deleting it, and what is said when their file is damaged or cannot be written.
/// </summary>
[Collection("Bookmarks")]
public sealed class BookmarkListTests : BookmarksFolder
{
    private static readonly Bookmark Here = new("", 812, null, -260);

    /// <summary>A list for the world Midgard, keeping <see cref="Here"/> under the name offered.</summary>
    private static BookmarkList List() => new(new Button()) { WorldName = () => "Midgard", Here = () => Here };

    private static string[] Names(BookmarkList list) => [.. list.All.Select(b => b.Name)];

    /// <summary>The buttons of a row: go, rename, delete.</summary>
    private static Button[] Buttons(BookmarkList list, int row) => [.. list.Rows.Children[row].GetLogicalChildren().OfType<Button>()];

    [AvaloniaFact]
    public void AnEmptyNameGetsTheOneOffered()
    {
        var list = List();
        int changed = 0;
        list.Changed += () => changed++;
        list.Refresh();
        Assert.Equal(Lang.T("bookmarks.msg.none"), list.Info.Text);

        Click(list.KeepButton);
        list.AskName = _ => Task.FromResult<string?>("  ");
        Click(list.KeepButton);
        list.AskName = _ => Task.FromResult<string?>("  The camp ");
        Click(list.KeepButton);
        // Cancelled: nothing kept.
        list.AskName = _ => Task.FromResult<string?>(null);
        Click(list.KeepButton);

        Assert.Equal(["Place 1", "Place 2", "The camp"], Names(list));
        Assert.All(list.All, b => Assert.Equal(Here, b with { Name = "" }), throwIfEmpty: true);
        Assert.Equal(3, list.Rows.Children.Count);
        Assert.False(list.Info.IsVisible);
        Assert.Equal(4, changed);
    }

    [AvaloniaFact]
    public void ARowGoesRenamesAndDeletes()
    {
        Assert.True(Bookmarks.Add("Midgard", Here with { Name = "Camp" }) && Bookmarks.Add("Midgard", Here with { Name = "Tower" }));
        var list = List();
        list.Refresh();
        Click(Buttons(list, 1)[0]);
        List<string> gone = [], offered = [], asked = [];
        list.Chosen += b => gone.Add(b.Name);
        Click(Buttons(list, 1)[0]);
        Assert.Equal(["Tower"], gone);

        // Rename: the name it has is offered, and kept when emptied or cancelled.
        string? answer = "";
        list.AskName = name => { offered.Add(name); return Task.FromResult<string?>(answer); };
        Click(Buttons(list, 0)[1]);
        answer = null;
        Click(Buttons(list, 0)[1]);
        Assert.Equal(["Camp", "Tower"], Names(list));
        answer = "Old camp";
        Click(Buttons(list, 0)[1]);
        Assert.Equal(["Camp", "Camp", "Camp"], offered);
        Assert.Equal(["Old camp", "Tower"], Names(list));

        // Delete asks first.
        bool sure = false;
        list.Confirm = text => { asked.Add(text); return Task.FromResult(sure); };
        Click(Buttons(list, 0)[2]);
        Assert.Equal(["Old camp", "Tower"], Names(list));
        sure = true;
        Click(Buttons(list, 0)[2]);
        Assert.Equal(["Tower"], Names(list));
        Assert.Equal(Enumerable.Repeat(Lang.T("bookmarks.ask.delete.text", "Old camp"), 2), asked);
    }

    [AvaloniaFact]
    public async Task WithoutAWorldOrAPlaceNothingIsKept()
    {
        var bookmark = Here with { Name = "Camp" };
        Assert.True(Bookmarks.Add("Midgard", bookmark));
        // As made: no world, no place.
        var list = new BookmarkList(new Button());
        Click(list.KeepButton);
        await list.Keep(bookmark);
        await list.Rename(bookmark);
        await list.Delete(bookmark);
        list.Refresh();
        Assert.Empty(list.All);

        list.WorldName = () => "Midgard";
        list.Refresh();
        Click(list.KeepButton);
        Assert.Equal(["Camp"], Names(list));
        // With nobody to ask, Delete goes ahead.
        await list.Delete(bookmark);
        Assert.Empty(list.All);
    }

    [AvaloniaFact]
    public void ADamagedFileIsSaid()
    {
        File.WriteAllText(FilePath, "not json");
        var list = List();
        list.Refresh();
        Assert.Equal(Lang.T("bookmarks.msg.putAside"), list.Info.Text);
        Assert.True(list.Info.IsVisible);
        // The next one kept makes the file whole again.
        Click(list.KeepButton);
        Assert.False(list.Info.IsVisible);
        Assert.Equal(["Place 1"], Names(list));
    }

    [AvaloniaFact]
    public void AFileThatCannotBeReadOrWrittenIsSaid()
    {
        MakeUnreadable();
        var list = List();
        list.Refresh();
        Assert.Equal(Lang.T("bookmarks.msg.unread"), list.Info.Text);
        Click(list.KeepButton);
        Assert.Equal(Lang.T("bookmarks.msg.notKept"), list.Info.Text);
        Assert.Empty(list.All);
    }
}
