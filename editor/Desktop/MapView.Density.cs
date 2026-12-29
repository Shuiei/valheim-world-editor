using Avalonia.Media;
using Avalonia.OpenGL.Controls;
using Silk.NET.OpenGL;
using Vector4 = System.Numerics.Vector4;

namespace TerrainEditor.Desktop;

/// <summary>
/// The object density over the map: each zone filled in the colour of its step, under the buildings and the lines.
/// </summary>
public sealed partial class MapView : OpenGlControlBase, IDisposable
{
    /// <summary>
    /// The steps' colours, from few objects to many: seven taken evenly along matplotlib's "magma" (public domain, CC0),
    /// which rises evenly in lightness, so the order shows to colour-blind players and in greys too.
    /// </summary>
    private static readonly Color[] DensityColors =
        [Color.FromRgb(41, 17, 90), Color.FromRgb(95, 24, 127), Color.FromRgb(152, 45, 128), Color.FromRgb(211, 67, 110), Color.FromRgb(248, 118, 92), Color.FromRgb(254, 187, 129), Color.FromRgb(252, 253, 191)];

    /// <summary>How much of the map a zone's colour covers: the land still shows through.</summary>
    private const float DensityAlpha = 0.78f;

    /// <summary>The colour of a step.</summary>
    /// <param name="step">The step, from 0 (the fewest objects).</param>
    /// <param name="steps">How many steps the scale has: fewer than seven are spread over the same colours, the last one always the brightest.</param>
    internal static Color DensityColor(int step, int steps) =>
        DensityColors[steps < 2 ? DensityColors.Length - 1 : (int)Math.Round(step * (DensityColors.Length - 1) / (double)(steps - 1))];

    /// <summary>The zones to colour by their objects, with the colour of each; empty: none.</summary>
    public IReadOnlyList<(int X, int Z, Color Color)> Density
    {
        get;
        set
        {
            field = value;
            _densityFills = null;
        }
    } = [];

    /// <summary>The fills of <see cref="Density"/>, made when first drawn.</summary>
    private float[]? _densityFills;

    /// <summary>Draws the zones' colours.</summary>
    private void DrawDensity() => Fill(_densityFills ??= DensityFills(Density), PrimitiveType.Triangles);

    /// <summary>The zones as filled squares: x, z then RGBA for each corner.</summary>
    /// <param name="zones">The zones, with the colour of each.</param>
    internal static float[] DensityFills(IReadOnlyList<(int X, int Z, Color Color)> zones)
    {
        var data = new List<float>(zones.Count * 36);
        foreach (var (x, z, c) in zones)
        {
            float x0 = x * 64 - 32, z0 = z * 64 - 32;
            Quad(data, new(x0, z0), new(x0 + 64, z0), new(x0 + 64, z0 + 64), new(x0, z0 + 64), new Vector4(c.R / 255f, c.G / 255f, c.B / 255f, DensityAlpha));
        }
        return [.. data];
    }
}
