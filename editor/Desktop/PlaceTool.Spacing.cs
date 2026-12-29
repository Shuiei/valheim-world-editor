using System.Numerics;

namespace TerrainEditor.Desktop;

// Where an object may stand: on the block and not masked out, and how far it must keep from others.
public sealed partial class PlaceTool
{
    /// <summary>
    /// How many of the objects at a grid point go in there, 0 to 1: none off the block (a metre in from the edges) or
    /// where the mask lets nothing through, all without a mask, a share within the mask's soft edge.
    /// </summary>
    internal static float ShareAt(WorldScene s, Vector2 g, Func<int, float>? mask) =>
        g.X < 1 || g.Y < 1 || g.X > s.W - 2 || g.Y > s.H - 2 ? 0 : mask?.Invoke((int)MathF.Round(g.Y) * s.W + (int)MathF.Round(g.X)) ?? 1;

    /// <summary>
    /// The mask for a brush held down (painting and erasing), its soft edge thinned out by the spot: each grid point
    /// inside it passes or does not, always the same way. A fresh draw at every try would fill the edge up (or empty it)
    /// the longer the brush is held.
    /// </summary>
    /// <param name="mask">The mask, or null.</param>
    /// <returns>1 or 0 per grid point, or null without a mask.</returns>
    internal static Func<int, float>? ThinnedBySpot(Func<int, float>? mask) => mask == null ? null : p =>
        mask(p) is var share && share > 0 && SpotDraw(p) < share ? 1 : 0;

    /// <summary>A grid point's own draw, from 0 to just under 1: scattered from point to point, the same every time.</summary>
    /// <param name="p">The grid point index.</param>
    internal static float SpotDraw(int p)
    {
        // The usual integer scramble (murmur3's last step), its top 24 bits as a fraction.
        uint h = unchecked((uint)p * 2654435761u);
        h = unchecked((h ^ (h >> 16)) * 0x85ebca6bu);
        h = unchecked((h ^ (h >> 13)) * 0xc2b2ae35u);
        return ((h ^ (h >> 16)) >> 8) / 16777216f;
    }

    /// <summary>
    /// The distance to keep from other objects for a kind: with one at a time you pick the spot, so only an object right on
    /// top (0.3 m) blocks it, and a piece that snaps to the pieces there goes where the snapping puts it (On top: right over
    /// the one below). Otherwise the spacing.
    /// </summary>
    internal float SpacingFor(string name) => OneAtATime ? (SnapTo && IsPiece(name) && Mode == Modes.Brush ? 0 : 0.3f) : Spacing;
}
