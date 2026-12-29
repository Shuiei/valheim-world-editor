using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;
using Vector2 = System.Numerics.Vector2;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The bookmarks on the map: marks and names that can be switched off (remembered), the picked place kept, and one gone
/// to; saved and live alike.
/// </summary>
[Collection("Bookmarks")]
public sealed class MapPageBookmarksTests : BookmarksFolder
{
    /// <summary>The texts written over the map.</summary>
    private static string[] Labels(MapPage m) => [.. m.Labels.Children.OfType<TextBlock>().Select(t => t.Text!)];

    [AvaloniaFact]
    public async Task ThePickedPlaceIsKeptMarkedAndNamed()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = r.M;
        m.BookmarkRows.AskName = _ => Task.FromResult<string?>("Camp");
        Click(m.BookmarkRows.KeepButton);
        Assert.Equal(Lang.T("bookmarks.msg.pickFirst"), m.BookmarkRows.Info.Text);

        m.GoBox.Text = "100, 200";
        m.GoTo();
        Click(m.BookmarkRows.KeepButton);

        Assert.Equal(new Bookmark("Camp", 100, null, 200), Assert.Single(m.BookmarkRows.All));
        Assert.Equal([new Vector2(100, 200)], m.Map.Bookmarks);
        Assert.Contains("Camp", Labels(m));
        // Off the map: no name.
        m.Map.LookAt(5000, 5000, 1);
        Assert.DoesNotContain("Camp", Labels(m));
        m.Map.LookAt(100, 200, 1);
        Assert.Contains("Camp", Labels(m));

        // Another one, where the map was right-clicked.
        m.BookmarkRows.AskName = _ => Task.FromResult<string?>("Mine");
        await m.KeepPlace(120, 210);
        Assert.Equal(["Camp", "Mine"], m.BookmarkRows.All.Select(b => b.Name));

        m.BookmarksBox.IsChecked = false;
        Assert.False(m.Map.ShowBookmarks);
        Assert.Empty(Labels(m));
        // Remembered: the next window's map has it off, and the list all the same.
        var w = new MainWindow(load: false, prefs: r.W.Prefs) { Width = 1200, Height = 900 };
        w.Show();
        await w.OpenWorld(() => Task.Run(() => WorldSession.Open(r.Dir)), "Opening…");
        Assert.False(w.MapPage!.BookmarksBox.IsChecked);
        Assert.False(w.MapPage.Map.ShowBookmarks);
        Assert.Equal(2, w.MapPage.BookmarkRows.All.Count);
    }

    [AvaloniaFact]
    public async Task ABookmarkPressedIsGoneTo()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = r.M;
        var tower = new Bookmark("Tower", -130, 40, 70, new(1, 0.5f, 30));
        Assert.True(Bookmarks.Add(r.W.World!.World.Name, tower));
        r.W.ShowMap();
        Assert.Equal([tower], m.BookmarkRows.All);

        Click((Button)((Grid)m.BookmarkRows.Rows.Children[0]).Children[0]);

        Assert.Equal(new Vector2(-130, 70), m.Map.Center);
        Assert.Equal((-2, 1), m.Spot);
        Assert.Equal(tower, m.Goal);
        Assert.Equal(Lang.T("map.label.hit", "Tower", -130f, 70f, -2, 1), m.PickTitle.Text);

        // The world left: its marks go.
        m.Forget();
        Assert.Empty(m.Map.Bookmarks);
        Assert.Empty(m.BookmarkRows.All);
    }

    // The list is closed at first: what happened to its file would not be seen.
    [AvaloniaFact]
    public async Task ADamagedFileOpensTheListThatSaysSo()
    {
        File.WriteAllText(FilePath, "not json");
        using var r = new MapPageRun();
        await r.Open();
        var list = r.M.BookmarkRows;
        Assert.True(list.Troubled);
        Assert.Equal(Lang.T("bookmarks.msg.putAside"), list.Info.Text);
        Assert.True(list.View.FindLogicalAncestorOfType<Expander>()!.IsExpanded);
    }

    // The same world, by its name, open live: the same bookmarks.
    [AvaloniaFact]
    public async Task ALiveWorldHasTheBookmarksOfItsName()
    {
        using var game = new FakeGame();
        using var world = await WorldSessionRun.OpenLive(game);
        Assert.True(Bookmarks.Add(world.World.Name, new Bookmark("Camp", 1, null, 2)));
        using var m = new MapPage();
        m.Show(world);
        m.Stop();
        Assert.Equal(["Camp"], m.BookmarkRows.All.Select(b => b.Name));
    }
}
