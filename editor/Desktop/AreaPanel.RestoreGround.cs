using TerrainEditor.Editing;
using ValheimGen;

namespace TerrainEditor.Desktop;

public sealed partial class AreaPanel
{
    /// <summary>
    /// Puts the backup's ground back over the selection's points (inside the soft edge exactly, outside it faded by the
    /// weight). Locked points and those already the same as in the backup are left alone.
    /// </summary>
    /// <param name="session">The session whose Mask and selection apply.</param>
    /// <param name="g">The current ground.</param>
    /// <param name="be">The backup's edits, applied over the block to get its ground.</param>
    /// <param name="bt">The backup's terrain: its generated ground with its own modifiers (its ground discs, not today's).</param>
    /// <returns>The points changed, and the box around the selection's points (one point wider all round).</returns>
    internal (List<int> Touched, (int, int, int, int) Box) RestoreGround(EditSession session, Ground g, EditStore be, TerrainService bt)
    {
        // The backup's ground: its edits over its own base. Its saved edits were made on the ground its own discs gave,
        // which the world's discs today may have moved; the difference comes back as a lift.
        var bk = new Ground(g.W, g.H, g.X0, g.Z0, g.ZonesX, g.ZonesZ);
        bk.ReadBase(bt);
        bk.TakeEdits(be);
        var touched = new List<int>();
        if (Area.WeightsIn(g.W, g.H, session.MaskNow()) is not { } a)
        {
            return (touched, (0, 0, 0, 0));
        }
        foreach (var (p, w) in a.Cells)
        {
            if (g.Locked(p % g.W, p / g.W) || SameGroundPoint(g, bk, p))
            {
                continue;
            }
            if (w > 0.999f)
            {
                // Inside the soft edge: exactly as in the backup.
                CopyGroundPoint(g, bk, p);
            }
            else
            {
                BlendGroundPoint(g, bk, p, w);
            }
            touched.Add(p);
        }
        return (touched, (a.X0 - 1, a.Z0 - 1, a.X1 + 1, a.Z1 + 1));
    }

    /// <summary>Whether a ground point is the same now as in the backup (height, original, edits and paint).</summary>
    /// <param name="g">The current ground.</param>
    /// <param name="bk">The backup's ground.</param>
    /// <param name="p">The point's index.</param>
    internal static bool SameGroundPoint(Ground g, Ground bk, int p) => g.Mod[p] == bk.Mod[p] && g.PMod[p] == bk.PMod[p] && MathF.Abs(g.HeightOf(p) - bk.HeightOf(p)) < 1e-4f && MathF.Abs(g.Original(p) - bk.Original(p)) < 1e-4f
        && (g.PMod[p] == 0 || Enumerable.Range(0, 4).All(c => MathF.Abs(g.Paint[p * 4 + c] - bk.Paint[p * 4 + c]) < 1e-4f));

    /// <summary>Takes the backup's edits of a point outright (inside the soft edge).</summary>
    /// <param name="g">The current ground, changed.</param>
    /// <param name="bk">The backup's ground.</param>
    /// <param name="p">The point's index.</param>
    internal static void CopyGroundPoint(Ground g, Ground bk, int p)
    {
        g.Mod[p] = bk.Mod[p];
        g.Level[p] = bk.Level[p];
        g.Smooth[p] = bk.Smooth[p];
        g.PMod[p] = bk.PMod[p];
        Array.Copy(bk.Paint, p * 4, g.Paint, p * 4, 4);
        // The backup's height (its own ground discs, its change held to its own window) as a lift on this ground,
        // less the same change as held to this ground's window: the point shows at the backup's height.
        g.Lift[p] = EditStore.KeepLift(bk.HeightOf(p) - g.Base[p] - (g.Mod[p] != 0 ? EditStore.Held(g.Level[p] + g.Smooth[p], g.HoldOf(p)) : 0f));
    }

    /// <summary>Moves a point part of the way to the backup's height and paint, by its weight (the soft edge).</summary>
    /// <param name="g">The current ground, changed.</param>
    /// <param name="bk">The backup's ground.</param>
    /// <param name="p">The point's index.</param>
    /// <param name="w">The weight: how far towards the backup.</param>
    internal static void BlendGroundPoint(Ground g, Ground bk, int p, float w)
    {
        float h = g.HeightOf(p), height = h + (bk.HeightOf(p) - h) * w;
        // The original ground goes the same share of the way to the backup's (its own ground discs, which No limit
        // ground saved since may have raised far above), so the edit's ±8 m can reach the height.
        g.Lift[p] = EditStore.KeepLift(g.Lift[p] + (bk.Original(p) - g.Base[p] - g.Lift[p]) * w);
        g.SetHeight(p, height);
        if (bk.PMod[p] != 0 || g.PMod[p] != 0)
        {
            // From the ground's own paint where unpainted, towards the backup's paint or, unpainted there, the ground's
            // own (its vegetation weight included).
            g.StartPaint(p);
            for (int c = 0; c < 4; c++)
            {
                float target = bk.PMod[p] != 0 ? bk.Paint[p * 4 + c] : g.BaseMask[p * 4 + c];
                g.Paint[p * 4 + c] += (target - g.Paint[p * 4 + c]) * w;
            }
        }
    }
}
