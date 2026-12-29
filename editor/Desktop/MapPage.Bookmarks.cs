using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;
using Vector2 = System.Numerics.Vector2;

namespace TerrainEditor.Desktop;

/// <summary>
/// The world's bookmarks on the map: their marks and names, their list in the side panel, and going to one.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>How far left of the map a bookmark's name may still show (it runs right of the mark), in pixels.</summary>
    private const double BookmarkNameRoom = 300;

    /// <summary>The bookmarks' names' colour (the marks').</summary>
    private static readonly IBrush BookmarkName = new SolidColorBrush(Color.FromRgb(255, 240, 200));

    /// <summary>Show the bookmarks; remembered between runs (the window binds it).</summary>
    internal CheckBox BookmarksBox { get; } = new CheckBox { Content = Lang.T("map.label.bookmarks"), IsChecked = true, FontSize = 12 }.Tip("map.bookmarks");

    /// <summary>The world's bookmarks.</summary>
    internal BookmarkList BookmarkRows { get; } = new(new Button { Content = Icons.With("bookmark", Lang.T("bookmarks.label.keep"), 14), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Left }.Tip("bookmarks.keep"));

    /// <summary>The bookmarks' section, its header carrying their count.</summary>
    private Expander _bookmarkSection = null!;

    /// <summary>The place picked: the point clicked, gone to or found, or the middle of the zone picked; null when none is.</summary>
    internal (float X, float Z)? Place { get; private set; }

    /// <summary>
    /// What Edit in 3D looks at once the area opens around the zone picked: the coordinates or the bookmark gone to. Null
    /// for a spot picked otherwise.
    /// </summary>
    internal Bookmark? Goal { get; private set; }

    /// <summary>Builds the bookmarks' section and wires the marks' switch.</summary>
    private Expander BuildBookmarks()
    {
        BookmarksBox.IsCheckedChanged += (_, _) => { Map.ShowBookmarks = BookmarksBox.IsChecked == true; PlaceLabels(); Map.RequestNextFrameRendering(); };
        BookmarkRows.WorldName = () => _session?.World.Name;
        BookmarkRows.Here = PickedPlace;
        BookmarkRows.Chosen += b => { SayGo(""); LookAtPlace(b); };
        BookmarkRows.Changed += ShowBookmarks;
        return _bookmarkSection = Section(Lang.T("bookmarks.title"), false, BookmarkRows.View);
    }

    /// <summary>
    /// The picked place as a bookmark without a name yet, with the height gone to if any; null, and why said, when none is
    /// picked.
    /// </summary>
    private Bookmark? PickedPlace()
    {
        if (Place is var (x, z))
        {
            return Refused(x, z) ? null : new Bookmark("", x, Goal?.Y, z);
        }
        BookmarkRows.Say(Lang.T("bookmarks.msg.pickFirst"));
        return null;
    }

    /// <summary>Keeps a point of the map as a bookmark, under a name asked for; the list is opened to show it.</summary>
    internal async Task KeepPlace(float x, float z)
    {
        if (!Refused(x, z))
        {
            _bookmarkSection.IsExpanded = true;
            await BookmarkRows.Keep(new Bookmark("", x, null, z));
        }
    }

    /// <summary>The marks, the names and the count follow the list, opened when there is trouble with its file to read.</summary>
    private void ShowBookmarks()
    {
        Map.Bookmarks = [.. BookmarkRows.All.Select(b => new Vector2(b.X, b.Z))];
        ((TextBlock)_bookmarkSection.Header!).Text = BookmarkRows.All.Count == 0 ? Lang.T("bookmarks.title") : Lang.T("bookmarks.titleCount", BookmarkRows.All.Count);
        _bookmarkSection.IsExpanded |= BookmarkRows.Troubled;
        PlaceLabels();
        Map.RequestNextFrameRendering();
    }

    /// <summary>The map on a place, its zone picked, and Edit in 3D ready to look at it as it was kept.</summary>
    private void LookAtPlace(Bookmark place)
    {
        Map.LookAt(place.X, place.Z, MathF.Min(Map.MetersPerPixel, PlaceZoom));
        var (zx, zz) = Save.ChunkMath.SectorOf(place.X, place.Z);
        Pick(zx, zz);
        PickedAt(place.X, place.Z);
        Goal = place;
        if (place.Name.Length > 0)
        {
            PickTitle.Text = Lang.T("map.label.hit", place.Name, place.X, place.Z, zx, zz);
        }
    }

    /// <summary>The point picked in the zone just picked: what a bookmark kept now keeps.</summary>
    private void PickedAt(float x, float z) => Place = (x, z);

    /// <summary>The bookmarks' names beside their marks, those off the map left out.</summary>
    private void PlaceBookmarkNames()
    {
        if (!Map.ShowBookmarks)
        {
            return;
        }
        foreach (var b in BookmarkRows.All)
        {
            var at = Map.ScreenOf(b.X, b.Z);
            if (at.X >= -BookmarkNameRoom && at.X <= Map.Bounds.Width && at.Y >= -16 && at.Y <= Map.Bounds.Height + 24)
            {
                Label(b.Name, b.X, b.Z, BookmarkName, up: 8);
            }
        }
    }
}
