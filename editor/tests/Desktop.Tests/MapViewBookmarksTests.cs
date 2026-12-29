using System.Numerics;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The bookmarks' marks on the map: a ribbon standing on each place, the same size on screen at every zoom.
/// </summary>
public class MapViewBookmarksTests
{
    [Theory]
    [InlineData(1f)]
    [InlineData(20f)]
    public void ARibbonStandsOnEachPlaceAtTheSameSizeOnScreen(float metresPerPixel)
    {
        float[] shapes = MapView.BookmarkShapes([new Vector2(100, -50), new Vector2(0, 0)], metresPerPixel);

        // Two ribbons, dark and light, of two quads of 6 corners (6 floats each) for each place.
        Assert.Equal(2 * 2 * 2 * 6 * 6, shapes.Length);
        var corners = shapes.Chunk(6).Take(24).Select(c => new Vector2(c[0], c[1])).ToList();
        Assert.Equal(11 * metresPerPixel, corners.Max(c => c.X) - corners.Min(c => c.X), 2);
        Assert.Equal(100, (corners.Max(c => c.X) + corners.Min(c => c.X)) / 2, 2);
        Assert.Equal(-50 + 15.5f * metresPerPixel, corners.Max(c => c.Y), 2);
        Assert.Equal(-50 - 2.5f * metresPerPixel, corners.Min(c => c.Y), 2);
    }

    [Fact]
    public void NoBookmarksDrawNothing() => Assert.Empty(MapView.BookmarkShapes([], 1));
}
