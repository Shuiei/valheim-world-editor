namespace TerrainEditor.Desktop;

/// <summary>
/// The mask's answer for one ground point: 1 where it passes, 0 where it does not, between the two within a soft edge.
/// </summary>
internal sealed partial class MaskJudge
{
    /// <summary>Judges one ground point by the biome, height, slope and paint settings.</summary>
    /// <param name="p">The ground point index.</param>
    /// <returns>
    /// How much the point may change: 1 where it passes, 0 where it does not, less than 1 within the soft edge of a
    /// height or slope limit (of both: the one times the other).
    /// </returns>
    internal float Test(int p)
    {
        if (_biomes != null && (p >= _pointBiomes.Length || !_biomes.Contains(_pointBiomes[p])))
        {
            return 0;
        }
        float share = 1;
        if (_heightMin != null || _heightMax != null)
        {
            share = Share(_heights![p], _heightMin, _heightMax, _heightSoft, float.NegativeInfinity, float.PositiveInfinity);
        }
        if (share > 0 && (_slopeMin != null || _slopeMax != null))
        {
            share *= Share(Slope(p), _slopeMin, _slopeMax, _slopeSoft, 0, 90);
        }
        return share > 0 && PaintOk(p) ? share : 0;
    }

    /// <summary>
    /// How far a value passes a range: 0 past a limit, and with a soft edge, from 0 at the limit up to 1 that far inside
    /// it. The edge lies inside the limits, so ground past them never changes. It is narrowed where the range is too small
    /// for it, so the middle of a range always passes in full.
    /// </summary>
    /// <param name="value">The value (a height, a slope).</param>
    /// <param name="min">The lowest value that passes; null for no limit.</param>
    /// <param name="max">The highest value that passes; null for no limit.</param>
    /// <param name="soft">The soft edge's width; 0 for a hard edge.</param>
    /// <param name="least">
    /// The least the value can be: a lower limit there leaves nothing out, so it has no edge (flat ground passes in full
    /// under a largest slope).
    /// </param>
    /// <param name="most">The most it can be, as <paramref name="least"/>.</param>
    /// <returns>The share, 0 to 1.</returns>
    internal static float Share(float value, float? min, float? max, float soft, float least, float most)
    {
        if (value < min || value > max)
        {
            return 0;
        }
        bool low = min > least, high = max < most;
        float from = low ? min!.Value : least, to = high ? max!.Value : most;
        // Two edges share the range between them; one alone may take all of it.
        float width = MathF.Min(soft, low && high ? (to - from) / 2 : to - from);
        if (width <= 0 || !(low || high))
        {
            return 1;
        }
        float inside = MathF.Min(low ? value - from : float.PositiveInfinity, high ? to - value : float.PositiveInfinity);
        float t = MathF.Min(1, inside / width);
        return t * t * (3 - 2 * t);
    }
}
