using System.Numerics;

namespace TerrainEditor.Editing;

// Which pieces standing in the world are the mirrors of others, and how they follow when those move.
public sealed partial record Symmetry
{
    /// <summary>A piece found standing as another's mirror.</summary>
    /// <param name="Of">The index of the piece it mirrors.</param>
    /// <param name="Repeat">Which of that piece's repeats it is.</param>
    /// <param name="Piece">The piece found, with its own index.</param>
    public sealed record Mirror(int Of, int Repeat, Hammer.Placed Piece);

    /// <summary>
    /// The pieces standing as mirrors of the given ones: at a repeat's place, of the same kind (or its opposite) and turned
    /// alike. Those among the pieces themselves are left out, each is found once, and none standing there is no error.
    /// </summary>
    /// <param name="pieces">The pieces, with their indices.</param>
    /// <param name="there">The pieces standing.</param>
    public List<Mirror> Find(IReadOnlyList<Hammer.Placed> pieces, PieceIndex there)
    {
        var found = new List<Mirror>();
        var seen = pieces.Select(p => p.Index).ToHashSet();
        foreach (var piece in pieces)
        {
            for (int k = 0; k < Repeats; k++)
            {
                if (there.At(Repeated(piece, k), (mirror, other) => !seen.Contains(other.Index) && Stands(piece, mirror, other)) is { } match)
                {
                    seen.Add(match.Index);
                    found.Add(new Mirror(piece.Index, k, match));
                }
            }
        }
        return found;
    }

    /// <summary>
    /// Whether a piece found at a repeat's place stands as that repeat: the same piece turned alike, or, where the game's
    /// opposite piece belongs, the piece itself put there by hand.
    /// </summary>
    /// <param name="piece">The piece mirrored.</param>
    /// <param name="mirror">Its repeat, as it would be placed.</param>
    /// <param name="found">The piece found there.</param>
    private static bool Stands(Hammer.Placed piece, Hammer.Placed mirror, Hammer.Placed found) =>
        found.Prefab == mirror.Prefab ? PieceMirror.LooksTheSame(found.Prefab, found.Rotation, mirror.Rotation)
            : found.Prefab == piece.Prefab && Upright(found.Rotation, mirror.Rotation);

    /// <summary>Whether two pieces lean the same way, however they are turned.</summary>
    private static bool Upright(Quaternion a, Quaternion b) =>
        Vector3.Dot(Vector3.Transform(Vector3.UnitY, a), Vector3.Transform(Vector3.UnitY, b)) > 0.99f;

    /// <summary>
    /// Where a mirror piece goes when the piece it mirrors is moved or turned: moved as that one's repeat is, so it keeps
    /// what set it apart (a wall seen from behind stays so).
    /// </summary>
    /// <param name="mirror">The mirror piece.</param>
    /// <param name="before">The piece it mirrors, as it stood.</param>
    /// <param name="after">The same, moved.</param>
    public Hammer.Placed Follow(Mirror mirror, Hammer.Placed before, Hammer.Placed after)
    {
        Hammer.Placed from = Repeated(before, mirror.Repeat), to = Repeated(after, mirror.Repeat);
        var by = to.Rotation * Quaternion.Inverse(from.Rotation);
        return mirror.Piece with
        {
            Position = to.Position + Vector3.Transform(mirror.Piece.Position - from.Position, by),
            Rotation = Quaternion.Normalize(by * mirror.Piece.Rotation),
        };
    }
}
