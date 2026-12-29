using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

// A ground of a stroke's own, and the way part of the way to it (a Mask with a soft edge).
public sealed partial class Ground
{
    /// <summary>A ground sharing another's generated arrays, with its own copy of the edited ones.</summary>
    /// <param name="of">The ground to copy.</param>
    private Ground(Ground of)
    {
        (W, H, X0, Z0, ZonesX, ZonesZ) = (of.W, of.H, of.X0, of.Z0, of.ZonesX, of.ZonesZ);
        (Base, BaseMask, _hold, _bare, NoLimit) = (of.Base, of.BaseMask, of._hold, of._bare, of.NoLimit);
        (Level, Smooth, Mod, Paint, PMod, Lift) = of.Snapshot();
    }

    /// <summary>
    /// The same ground to edit apart: the edits are copied, the generated ground under them is shared. It is not for
    /// giving zones back (<see cref="ZoneEdit"/>): it does not know what was saved.
    /// </summary>
    internal Ground Copy() => new(this);

    /// <summary>
    /// Sets a point a share of the way from a state of this ground to another ground made from it: its height and its
    /// paint. At a share of 1 it is exactly the other ground's.
    /// </summary>
    /// <param name="from">The state it starts from.</param>
    /// <param name="to">The ground it goes towards (a <see cref="Copy"/> of this one, edited).</param>
    /// <param name="p">The ground point index.</param>
    /// <param name="share">The share of the way, 0 to 1.</param>
    internal void Blend(State from, Ground to, int p, float share)
    {
        if (share >= 1)
        {
            (Mod[p], Level[p], Smooth[p], Lift[p], PMod[p]) = (to.Mod[p], to.Level[p], to.Smooth[p], to.Lift[p], to.PMod[p]);
            Array.Copy(to.Paint, p * 4, Paint, p * 4, 4);
            return;
        }
        // Neither changed: the point's height change stays unset. The values of an unset one do not count.
        if (from.Mod[p] != 0 || to.Mod[p] != 0)
        {
            Mod[p] = 1;
            Level[p] = Between(from.Mod[p] != 0 ? from.Level[p] : 0, to.Mod[p] != 0 ? to.Level[p] : 0, share);
            Smooth[p] = Between(from.Mod[p] != 0 ? from.Smooth[p] : 0, to.Mod[p] != 0 ? to.Smooth[p] : 0, share);
        }
        Lift[p] = EditStore.KeepLift(Between(from.Lift[p], to.Lift[p], share));
        if (from.PMod[p] != 0 || to.PMod[p] != 0)
        {
            // Unpainted ground shows its generated paint: that is where it starts from, or goes back to.
            PMod[p] = 1;
            for (int c = p * 4; c < p * 4 + 4; c++)
            {
                Paint[c] = Between(from.PMod[p] != 0 ? from.Paint[c] : BaseMask[c], to.PMod[p] != 0 ? to.Paint[c] : BaseMask[c], share);
            }
        }
    }

    /// <summary>A share of the way from one value to another.</summary>
    private static float Between(float a, float b, float share) => a + (b - a) * share;
}
