using Avalonia;

namespace TerrainEditor.Desktop;

/// <summary>
/// The maths of a map seen from above with north up (the seed map, Draw a world's canvas): a middle in world metres
/// and a zoom in metres a pixel, over a control of some size.
/// </summary>
internal static class PlanView
{
    /// <summary>Where a world point (x, z) is on the control, in pixels.</summary>
    public static Point ScreenOf(Size size, float centerX, float centerZ, float metersPerPixel, float x, float z) =>
        new(size.Width / 2 + (x - centerX) / metersPerPixel, size.Height / 2 - (z - centerZ) / metersPerPixel);

    /// <summary>The world point under a point of the control.</summary>
    public static (float X, float Z) WorldAt(Size size, float centerX, float centerZ, float metersPerPixel, Point p) =>
        (centerX + (float)(p.X - size.Width / 2) * metersPerPixel, centerZ - (float)(p.Y - size.Height / 2) * metersPerPixel);

    /// <summary>
    /// The zoom closer (factor &lt; 1) or farther, kept between least and most, and the middle moved so the world point
    /// under a screen point (the control's middle when null) stays under it.
    /// </summary>
    public static (float MetersPerPixel, float CenterX, float CenterZ) Zoom(Size size, float centerX, float centerZ,
        float metersPerPixel, double factor, Point? at, float least, float most)
    {
        var p = at ?? new Point(size.Width / 2, size.Height / 2);
        var (bx, bz) = WorldAt(size, centerX, centerZ, metersPerPixel, p);
        float zoom = Math.Clamp((float)(metersPerPixel * factor), least, most);
        var (ax, az) = WorldAt(size, centerX, centerZ, zoom, p);
        return (zoom, centerX + bx - ax, centerZ + bz - az);
    }
}
