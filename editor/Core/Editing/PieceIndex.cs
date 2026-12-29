using System.Numerics;

namespace TerrainEditor.Editing;

/// <summary>Pieces by where their middles are, to find the one standing at a place among many.</summary>
public sealed class PieceIndex
{
    /// <summary>The pieces by the cell their middle is in.</summary>
    private readonly Dictionary<(int X, int Y, int Z), List<(Vector3 Middle, Hammer.Placed Piece)>> _cells = [];

    /// <summary>An index of some pieces.</summary>
    /// <param name="pieces">The pieces.</param>
    public PieceIndex(IEnumerable<Hammer.Placed> pieces)
    {
        foreach (var piece in pieces)
        {
            Add(piece);
        }
    }

    /// <summary>Adds a piece.</summary>
    /// <param name="piece">The piece.</param>
    public void Add(Hammer.Placed piece)
    {
        var middle = MiddleOf(piece);
        var cell = CellOf(middle);
        (_cells.TryGetValue(cell, out var there) ? there : _cells[cell] = []).Add((middle, piece));
    }

    /// <summary>
    /// The nearest piece whose middle is within <see cref="Symmetry.SamePlace"/> of a piece's own; null when none is.
    /// </summary>
    /// <param name="piece">The piece whose place is looked at.</param>
    /// <param name="counts">Whether a piece found (second) counts for it (first).</param>
    public Hammer.Placed? At(Hammer.Placed piece, Func<Hammer.Placed, Hammer.Placed, bool> counts)
    {
        var middle = MiddleOf(piece);
        // The place may lie by a cell's side: the cells its corners are in.
        var (x0, y0, z0) = CellOf(middle - new Vector3(Symmetry.SamePlace));
        var (x1, y1, z1) = CellOf(middle + new Vector3(Symmetry.SamePlace));
        (float Off, Hammer.Placed? Piece) best = (Symmetry.SamePlace, null);
        for (int x = x0; x <= x1; x++)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    foreach (var (at, other) in _cells.GetValueOrDefault((x, y, z)) ?? [])
                    {
                        float off = Vector3.Distance(at, middle);
                        if (off <= best.Off && counts(piece, other))
                        {
                            best = (off, other);
                        }
                    }
                }
            }
        }
        return best.Piece;
    }

    /// <summary>A piece's middle in the world (its origin, for most: see <see cref="PieceMirror.Middle"/>).</summary>
    /// <param name="piece">The piece.</param>
    public static Vector3 MiddleOf(Hammer.Placed piece) => piece.Position + Vector3.Transform(PieceMirror.MiddleOf(piece.Prefab), piece.Rotation);

    /// <summary>The cell (1 m) a point is in.</summary>
    private static (int X, int Y, int Z) CellOf(Vector3 p) => ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));
}
