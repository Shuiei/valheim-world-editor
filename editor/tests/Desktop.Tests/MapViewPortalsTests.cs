using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The portals' shapes over the map: a disc in a darker one for each, hollow when alone, and a line between the two of a
/// pair, all of the same size on screen however far the map is zoomed.
/// </summary>
public class MapViewPortalsTests
{
    /// <summary>The floats of a corner: its x and z, then its colour.</summary>
    private const int Corner = 6;

    /// <summary>The floats of a disc: twelve triangles.</summary>
    private const int Disc = 12 * 3 * Corner;

    /// <summary>The floats of a line: two triangles.</summary>
    private const int Line = 2 * 3 * Corner;

    private static PortalMap.Portal Portal(int id, float x, float z) => new(id, "portal_wood", x, 30, z, "", null);

    /// <summary>How far the corners from <paramref name="start"/> reach from a point, at most.</summary>
    private static float Reach(float[] shapes, int start, int count, Vector2 from) =>
        Enumerable.Range(0, count / Corner).Max(k => Vector2.Distance(from, new Vector2(shapes[start + k * Corner], shapes[start + k * Corner + 1])));

    [AvaloniaFact]
    public void APairIsJoinedAndAPortalAloneIsHollow()
    {
        var map = new MapView();
        map.LookAt(0, 0, 2);
        var portals = new PortalMap.Result([Portal(1, 0, 0), Portal(2, 100, 0), Portal(3, 0, 200)], [(0, 1)]);
        float[] shapes = map.PortalShapes(portals);
        // The line, two discs for each portal, and the hole of the one alone.
        Assert.Equal(Line + 2 * Disc + 2 * Disc + 3 * Disc, shapes.Length);
        // Two pixels wide (2 m a pixel), from the one to the other.
        for (int k = 0; k < Line; k += Corner)
        {
            Assert.True(shapes[k] is 0 or 100, $"{shapes[k]}");
            Assert.Equal(2f, MathF.Abs(shapes[k + 1]), 4);
        }
        // The discs: 7 pixels dark, 5.5 violet, and 3 dark again in the one alone.
        Assert.Equal(14f, Reach(shapes, Line, Disc, Vector2.Zero), 3);
        Assert.Equal(11f, Reach(shapes, Line + Disc, Disc, Vector2.Zero), 3);
        Assert.Equal(14f, Reach(shapes, Line + 2 * Disc, Disc, new Vector2(100, 0)), 3);
        int hole = shapes.Length - Disc;
        Assert.Equal(6f, Reach(shapes, hole, Disc, new Vector2(0, 200)), 3);
        Assert.Equal(shapes[(Line + 2)..(Line + Corner)], shapes[(hole + 2)..(hole + Corner)]);
        Assert.NotEqual(shapes[(Line + 2)..(Line + Corner)], shapes[(Line + Disc + 2)..(Line + Disc + Corner)]);
    }

    [AvaloniaFact]
    public void ThePairAtOneSpotHasNoLine()
    {
        var map = new MapView();
        float[] shapes = map.PortalShapes(new PortalMap.Result([Portal(1, 50, 50), Portal(2, 50, 50)], [(0, 1)]));
        Assert.Equal(4 * Disc, shapes.Length);
    }

    // Asked every frame: made again only for other portals or another zoom.
    [AvaloniaFact]
    public void TheShapesAreKeptUntilThePortalsOrTheZoomChange()
    {
        var map = new MapView();
        map.LookAt(0, 0, 2);
        var portals = new PortalMap.Result([Portal(1, 0, 0)], []);
        float[] first = map.PortalShapes(portals);
        map.LookAt(500, 0, 2);
        Assert.Same(first, map.PortalShapes(portals));
        map.LookAt(500, 0, 4);
        float[] far = map.PortalShapes(portals);
        Assert.Equal(28f, Reach(far, 0, Disc, Vector2.Zero), 3);
        Assert.Empty(map.PortalShapes(new PortalMap.Result([], [])));
    }
}
