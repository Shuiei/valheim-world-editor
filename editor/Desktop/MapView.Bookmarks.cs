using Avalonia.OpenGL.Controls;
using Silk.NET.OpenGL;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace TerrainEditor.Desktop;

/// <summary>
/// The world's bookmarks over the map: a small ribbon standing on each place, the same size at every zoom.
/// </summary>
public sealed partial class MapView : OpenGlControlBase, IDisposable
{
    /// <summary>The bookmarks' places (x east, z north).</summary>
    public IReadOnlyList<Vector2> Bookmarks { get; set => field = [.. value]; } = [];

    /// <summary>Show the bookmarks.</summary>
    public bool ShowBookmarks { get; set; } = true;

    /// <summary>Draws the bookmarks' ribbons, when they are shown.</summary>
    private void DrawBookmarks()
    {
        if (ShowBookmarks)
        {
            Fill(BookmarkShapes(Bookmarks, MetersPerPixel), PrimitiveType.Triangles);
        }
    }

    /// <summary>The ribbons as triangles (x, z then RGBA per corner), each with a dark edge.</summary>
    /// <param name="places">Where they stand.</param>
    /// <param name="mpp">Metres per pixel.</param>
    internal static float[] BookmarkShapes(IReadOnlyList<Vector2> places, float mpp)
    {
        // Two ribbons of two quads of 6 corners a place, 6 floats a corner.
        var data = new List<float>(places.Count * 4 * 6 * 6);
        var dark = new Vector4(30 / 255f, 15 / 255f, 5 / 255f, 0.95f);
        var cream = new Vector4(1, 240 / 255f, 200 / 255f, 1);
        foreach (var p in places)
        {
            Ribbon(data, p, 5.5f * mpp, -2.5f * mpp, 2 * mpp, 15.5f * mpp, dark);
            Ribbon(data, p, 4 * mpp, 0.5f * mpp, 4 * mpp, 14 * mpp, cream);
        }
        return [.. data];
    }

    /// <summary>Adds a ribbon: its two halves, each from a tail's tip up to the notch between them and to the top.</summary>
    /// <param name="to">Where the corners go.</param>
    /// <param name="at">The place it stands on.</param>
    /// <param name="half">Half its width, in metres.</param>
    /// <param name="tail">How high its tails' tips are over the place.</param>
    /// <param name="notch">How high the notch is.</param>
    /// <param name="top">How high its top is.</param>
    /// <param name="colour">Its colour.</param>
    private static void Ribbon(List<float> to, Vector2 at, float half, float tail, float notch, float top, Vector4 colour)
    {
        foreach (float side in (float[])[-half, half])
        {
            Quad(to, at + new Vector2(side, tail), at + new Vector2(0, notch), at + new Vector2(0, top), at + new Vector2(side, top), colour);
        }
    }
}
