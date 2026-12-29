using System.Numerics;

namespace TerrainEditor.Editing;

/// <summary>
/// Symmetry while building: where the mirror pieces of a piece go, and which pieces standing there are already its
/// mirrors. The mirrors are upright planes through a point; round a point, the piece is turned about the upright line
/// through it. A setting of the view, never saved in a world.
/// </summary>
/// <param name="Kind">What pieces are repeated about.</param>
/// <param name="Centre">The point the axis goes through, in the world.</param>
/// <param name="Turn">Which way the axis runs, in degrees clockwise from north (the first of two axes).</param>
public sealed partial record Symmetry(SymmetryKind Kind, Vector3 Centre, float Turn)
{
    /// <summary>No symmetry.</summary>
    public static Symmetry None { get; } = new(SymmetryKind.Off, Vector3.Zero, 0);

    /// <summary>Whether pieces are repeated at all.</summary>
    public bool On => Kind != SymmetryKind.Off;

    /// <summary>Pieces whose middles are this close (metres) stand at the same place.</summary>
    public const float SamePlace = 0.06f;

    /// <summary>How many times round the point; 0 for the axes.</summary>
    public int Times => Kind switch
    {
        SymmetryKind.Around3 => 3,
        SymmetryKind.Around4 => 4,
        SymmetryKind.Around6 => 6,
        SymmetryKind.Around8 => 8,
        _ => 0,
    };

    /// <summary>The way the axis runs (the first of two), level, of length 1.</summary>
    public Vector3 Along => Vector3.Transform(Vector3.UnitZ, About(Turn));

    /// <summary>The way across the axis: the mirror's normal, and the way the second of two axes runs.</summary>
    public Vector3 Across => Vector3.Transform(Vector3.UnitX, About(Turn));

    /// <summary>How many places a piece is repeated at, besides its own.</summary>
    public int Repeats => Kind switch
    {
        SymmetryKind.Off => 0,
        SymmetryKind.OneAxis => 1,
        SymmetryKind.TwoAxes => 3,
        _ => Times - 1,
    };

    /// <summary>A turn about the upright axis, clockwise from above as Unity's yaw.</summary>
    private static Quaternion About(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180);

    /// <summary>Where one of a piece's repeats goes, whatever stands there and wherever the axis is.</summary>
    /// <param name="piece">The piece.</param>
    /// <param name="repeat">Which one, 0 to <see cref="Repeats"/> - 1.</param>
    public Hammer.Placed Repeated(Hammer.Placed piece, int repeat)
    {
        if (Kind is SymmetryKind.OneAxis or SymmetryKind.TwoAxes && repeat < 2)
        {
            return PieceMirror.Reflected(piece, Centre, repeat == 0 ? Across : Along);
        }
        // Both mirrors one after the other are half a turn.
        var turn = About(Kind == SymmetryKind.TwoAxes ? 180 : 360f / Times * (repeat + 1));
        return piece with { Position = Centre + Vector3.Transform(piece.Position - Centre, turn), Rotation = Quaternion.Normalize(turn * piece.Rotation) };
    }

    /// <summary>Whether every repeat of this piece looks as it should; false when a mirror has no true image of it.</summary>
    /// <param name="prefab">The piece's prefab name.</param>
    public bool IsTrue(string prefab) => Kind is not (SymmetryKind.OneAxis or SymmetryKind.TwoAxes) || PieceMirror.IsTrue(prefab);

    /// <summary>
    /// Where the mirror pieces of some pieces go: each piece's repeats, but those that would stand where one of the
    /// pieces, another repeat or a piece already there does (a piece on the axis is placed once).
    /// </summary>
    /// <param name="pieces">The pieces put down.</param>
    /// <param name="there">The pieces standing already, if any.</param>
    /// <returns>The mirror pieces, each with the index of the piece it repeats.</returns>
    public List<Hammer.Placed> Mirrors(IReadOnlyList<Hammer.Placed> pieces, PieceIndex? there = null)
    {
        var mirrors = new List<Hammer.Placed>();
        var taken = new PieceIndex(pieces);
        for (int k = 0; k < Repeats; k++)
        {
            foreach (var piece in pieces)
            {
                var mirror = Repeated(piece, k);
                if (taken.At(mirror, Covers) == null && there?.At(mirror, Covers) == null)
                {
                    mirrors.Add(mirror);
                    taken.Add(mirror);
                }
            }
        }
        return mirrors;
    }

    /// <summary>
    /// Whether a piece takes the place of another whose middle is where its own is: the same kind (or its opposite), unless
    /// the game lets that kind stand twice at one place turned differently (Piece.m_allowRotatedOverlap: arches crossing).
    /// </summary>
    internal static bool Covers(Hammer.Placed a, Hammer.Placed b) =>
        a.Prefab == b.Prefab ? Hammer.Get(a.Prefab)?.RotatedOverlap != true || PieceMirror.LooksTheSame(a.Prefab, a.Rotation, b.Rotation)
            : PieceMirror.Of(a.Prefab).Prefab == b.Prefab;
}
