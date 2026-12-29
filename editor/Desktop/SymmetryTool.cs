using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

/// <summary>
/// Symmetry while building (the building bar's Symmetry): what is repeated and about which axis, for Build and Select.
/// Pieces put down, taken away, moved or turned do the same to their mirror pieces, in the same undo step. The axis is
/// put with a click (on a piece's snap point or middle, or on a grid point of the ground) and turned. A setting of the
/// view: never saved in the world, and gone with the area it was put in.
/// </summary>
/// <param name="view">The 3D view the axis is put in.</param>
public sealed partial class SymmetryTool(GlView view)
{
    /// <summary>How far one press of the bar's button turns the axis, in degrees.</summary>
    internal const float ButtonTurn = 45;

    /// <summary>The symmetry pieces are built with now.</summary>
    public Symmetry Now { get; private set; } = Symmetry.None;

    /// <summary>The symmetry, its axis or whether the axis is being put changed.</summary>
    public event Action? Changed;

    /// <summary>What to tell the user.</summary>
    public event Action<Said>? Message;

    /// <summary>The symmetry as it was before its axis began to follow the pointer; null when it does not.</summary>
    private Symmetry? _before;

    /// <summary>The axis follows the pointer until a click puts it down.</summary>
    public bool Placing => _before != null;

    /// <summary>The kinds of piece already said to have no true mirror image: said once each.</summary>
    private readonly HashSet<string> _told = [];

    /// <summary>
    /// Repeats pieces this way from now on. From no symmetry, the axis starts in the middle of the area and follows the
    /// pointer until a click; from another symmetry it stays where it is.
    /// </summary>
    /// <param name="kind">Off, one or two axes, or round a point.</param>
    public void Choose(SymmetryKind kind)
    {
        if (kind == Now.Kind || view.Scene is not { } s)
        {
            return;
        }
        if (kind == SymmetryKind.Off)
        {
            Set(Symmetry.None, before: null);
            Message?.Invoke(Said.Of("build.msg.symmetryOff"));
            return;
        }
        if (Now.On)
        {
            Set(Now with { Kind = kind }, _before);
            return;
        }
        _told.Clear();
        Set(new Symmetry(kind, new Vector3(s.Cx, view.GroundHeight(s.Cx, s.Cz), s.Cz), 0), Now);
        SayHow();
    }

    /// <summary>The axis follows the pointer until a click puts it down, or, when it does already, stays where it is.</summary>
    public void Place()
    {
        if (!Now.On)
        {
            return;
        }
        if (Placing)
        {
            Put();
            return;
        }
        Set(Now, Now);
        SayHow();
    }

    /// <summary>Turns the axis.</summary>
    /// <param name="degrees">How far, clockwise from above.</param>
    public void Turn(float degrees)
    {
        if (Now.On)
        {
            Set(Now with { Turn = ((Now.Turn + degrees) % 360 + 360) % 360 }, _before);
        }
    }

    /// <summary>Puts the axis down where it is.</summary>
    public void Put()
    {
        if (Placing)
        {
            Set(Now, before: null);
            Message?.Invoke(Said.Of("build.msg.axisPut"));
        }
    }

    /// <summary>Esc while the axis follows the pointer: back where it was, or no symmetry when it was only just chosen.</summary>
    public void Cancel()
    {
        if (_before is { } before)
        {
            Set(before, before: null);
            Message?.Invoke(Said.Of(before.On ? "build.msg.axisBack" : "build.msg.symmetryOff"));
        }
    }

    /// <summary>
    /// Another area is shown: the symmetry goes on when it is of the same world and has the axis in it, else it ends.
    /// </summary>
    /// <param name="from">The area shown before, if any.</param>
    /// <param name="to">The area shown now.</param>
    internal void Follow(WorldScene? from, WorldScene to)
    {
        if (Now.On && !(from?.Owner is { } owner && ReferenceEquals(owner, to.Owner) && Inside(to, Now.Centre)))
        {
            Set(Symmetry.None, before: null);
        }
    }

    /// <summary>Whether a point is in an area, not on its outermost points (pieces are not put there).</summary>
    /// <param name="s">The area.</param>
    /// <param name="at">The point, in the world.</param>
    private static bool Inside(WorldScene s, Vector3 at)
    {
        float x = at.X - s.OriginX, z = at.Z - s.OriginZ;
        return x >= 1 && z >= 1 && x <= s.W - 2 && z <= s.H - 2;
    }

    /// <summary>Takes a symmetry, and whether its axis follows the pointer.</summary>
    /// <param name="now">The symmetry.</param>
    /// <param name="before">What Esc goes back to while the axis follows the pointer; null: it does not follow.</param>
    private void Set(Symmetry now, Symmetry? before)
    {
        Now = now;
        _before = before;
        Changed?.Invoke();
        view.LassoChanged();
    }

    /// <summary>Says how the axis is put.</summary>
    private void SayHow() => Message?.Invoke(Said.Of("build.msg.putAxis"));
}
