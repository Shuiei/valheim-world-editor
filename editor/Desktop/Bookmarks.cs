using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Bookmarks, per world: places kept under a name, from the map or the 3D view. In bookmarks.json in the data folder, by
/// the world's name as saved selections are, so a world has the same ones saved and live; nothing goes into the world.
/// </summary>
public static class Bookmarks
{
    /// <summary>The 3D view's camera, turning round the bookmark's place.</summary>
    /// <param name="Yaw">Its turn, in radians.</param>
    /// <param name="Pitch">Its tilt, in radians (positive: looking down).</param>
    /// <param name="Distance">How far it is from the place, in metres.</param>
    public sealed record Camera(float Yaw, float Pitch, float Distance);

    /// <summary>A place kept.</summary>
    /// <param name="Name">Its name; several may have the same.</param>
    /// <param name="X">World x (east).</param>
    /// <param name="Y">World height; null when kept from the map: the ground's.</param>
    /// <param name="Z">World z (north).</param>
    /// <param name="View">The camera, when kept from the 3D view.</param>
    public sealed record Bookmark(string Name, float X, float? Y, float Z, Camera? View = null);

    /// <summary>Tests: another file, never the user's.</summary>
    internal static string? PathOverride { get; set; }

    /// <summary>bookmarks.json, a list of bookmarks for each world.</summary>
    private static readonly PerWorldFile<Bookmark> Kept = new("bookmarks.json", () => PathOverride ?? Path.Combine(AppSettings.DataDir, "bookmarks.json"), Whole);

    /// <summary>Whether a bookmark read from the file has a name and a place that is one.</summary>
    private static bool Whole(Bookmark b) => b.Name != null && float.IsFinite(b.X) && float.IsFinite(b.Z) && float.IsFinite(b.Y ?? 0)
        && (b.View == null || (float.IsFinite(b.View.Yaw) && float.IsFinite(b.View.Pitch) && float.IsFinite(b.View.Distance)));

    /// <summary>This world's bookmarks, oldest first; none when the file could not be read.</summary>
    /// <param name="world">The world's name.</param>
    /// <param name="trouble">What was wrong with the file, to be said.</param>
    internal static List<Bookmark> For(string world, out PerWorldFile<Bookmark>.Trouble trouble) =>
        Kept.Read(out trouble) is { } all && all.TryGetValue(world, out var list) ? list : [];

    /// <summary>Keeps a bookmark, last in the world's list. False when the file could not be read or written.</summary>
    public static bool Add(string world, Bookmark bookmark) => Change(world, list => list.Add(bookmark));

    /// <summary>Gives a bookmark another name, in its place in the list. False when the file could not be read or written.</summary>
    public static bool Rename(string world, Bookmark bookmark, string name) => Change(world, list =>
    {
        int i = list.IndexOf(bookmark);
        // Gone meanwhile (another editor deleted it): nothing to rename.
        if (i >= 0)
        {
            list[i] = bookmark with { Name = name };
        }
    });

    /// <summary>Deletes a bookmark (one gone already is fine). False when the file could not be read or written.</summary>
    public static bool Delete(string world, Bookmark bookmark) => Change(world, list => list.Remove(bookmark));

    /// <summary>Changes a world's list in the file as it is now (another editor may have written it).</summary>
    private static bool Change(string world, Action<List<Bookmark>> change)
    {
        if (Kept.Read(out _) is not { } all)
        {
            return false;
        }
        var list = all.TryGetValue(world, out var kept) ? kept : [];
        change(list);
        if (list.Count > 0)
        {
            all[world] = list;
        }
        else
        {
            all.Remove(world);
        }
        return Kept.Write(all);
    }
}
