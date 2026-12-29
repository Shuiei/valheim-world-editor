using System.Numerics;
using Avalonia;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

// The axis following the pointer: the point of a piece, or of the ground's grid, it goes to.
public sealed partial class SymmetryTool
{
    /// <summary>The grid the axis goes by on the ground when the building bar's grid is off, in metres.</summary>
    internal const float OwnGrid = 1;

    /// <summary>The grid pieces go by, in metres (the building bar's; 0: off).</summary>
    public float GridStep { get; set; }

    /// <summary>The pointer moved: the axis goes to the point it is at, while it follows.</summary>
    /// <param name="at">The pointer on the view, in pixels.</param>
    /// <param name="size">The view's size.</param>
    /// <param name="fine">Alt is held: a quarter metre on the ground.</param>
    public void Moved(Point at, Size size, bool fine)
    {
        if (Placing && PointAt(at, size, fine) is { } p && p != Now.Centre)
        {
            Set(Now with { Centre = p }, _before);
        }
    }

    /// <summary>
    /// The point the axis goes to under the pointer: on a piece, its snap point or its middle, whichever is nearer; on the
    /// ground, the nearest point of the grid, counted from the area's middle as pieces are. Null off both.
    /// </summary>
    /// <param name="at">The pointer on the view, in pixels.</param>
    /// <param name="size">The view's size.</param>
    /// <param name="fine">A quarter metre on the ground, whatever the grid.</param>
    private Vector3? PointAt(Point at, Size size, bool fine)
    {
        if (view.Scene is not { } s || view.WorldRay(at, size) is not { } ray
            || Hammer.Ray(ray.O, ray.D, Standing(s).Pieces, ray.GroundT, view.CutY ?? float.MaxValue) is not { } hit)
        {
            return null;
        }
        if (hit.Piece is int i)
        {
            var piece = Standing(s).Pieces.First(p => p.Index == i);
            var points = (Hammer.Get(piece.Prefab)?.Snaps ?? []).Select(p => piece.Position + Vector3.Transform(p, piece.Rotation));
            var nearest = points.Append(PieceIndex.MiddleOf(piece)).MinBy(p => Vector3.DistanceSquared(p, hit.Point));
            return Inside(s, nearest) ? nearest : null;
        }
        float step = fine ? PlaceTool.FineStep : GridStep > 0 ? GridStep : OwnGrid;
        float x = Rounded(hit.Point.X, s.Cx, step), z = Rounded(hit.Point.Z, s.Cz, step);
        // In a dungeon the ray meets a room's floor, far above the ground.
        var point = new Vector3(x, hit.Point.Y > GlView.InteriorHeight ? hit.Point.Y : view.GroundHeight(x, z), z);
        return Inside(s, point) ? point : null;
    }

    /// <summary>A coordinate rounded to a step counted from a middle.</summary>
    /// <param name="v">The coordinate.</param>
    /// <param name="middle">Where the steps are counted from.</param>
    /// <param name="step">The step.</param>
    private static float Rounded(float v, float middle, float step) => middle + MathF.Round((v - middle) / step) * step;
}
