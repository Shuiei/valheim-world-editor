using System.Collections.Concurrent;
using System.Numerics;

namespace TerrainEditor.Editing;

/// <summary>
/// The mirror images of building pieces. A piece can only be turned, never flipped, so its reflection in a mirror is made
/// from a side it is alike on: a wall, alike left and right, is turned the way its reflection faces; a roof corner, alike
/// about its diagonal, a quarter turn further; a stair corner, alike on no side, is the game's opposite piece
/// (blackmarble_stair_corner and blackmarble_stair_corner_left). Which it is comes from the piece's own colliders and
/// snap points (<see cref="Hammer.Data"/>), so mods' pieces are judged as the game's. Mirrors stand upright: a piece
/// never ends upside down.
/// </summary>
public static partial class PieceMirror
{
    /// <summary>The sides a piece can be alike on: the upright plane through its middle that swaps them.</summary>
    internal enum Side
    {
        /// <summary>Left and right (its x): its front stays its front.</summary>
        LeftRight,
        /// <summary>About its diagonal (x and z change places): the roofs' corners.</summary>
        Diagonal,
        /// <summary>About its other diagonal.</summary>
        OtherDiagonal,
        /// <summary>Front and back (its z): the slanted beams and half gables.</summary>
        FrontBack,
    }

    /// <summary>What stands for a piece's reflection.</summary>
    /// <param name="Prefab">The piece to use: the piece itself, or the game's opposite one.</param>
    /// <param name="Side">The side it is flipped on.</param>
    /// <param name="From">The middle of the piece it is flipped about, in the piece's own frame.</param>
    /// <param name="To">The middle of the piece used, in that one's own frame.</param>
    /// <param name="True">It looks as the reflection does; false: no turn of a piece does, this is the nearest.</param>
    internal sealed record Image(string Prefab, Side Side, Vector3 From, Vector3 To, bool True);

    /// <summary>What was worked out for the pieces known then, by prefab name.</summary>
    /// <param name="Pieces">The pieces it was worked out from (<see cref="Hammer.Known"/>).</param>
    private sealed record Kept(object Pieces)
    {
        /// <summary>Each piece's image.</summary>
        public ConcurrentDictionary<string, Image> Images { get; } = new();

        /// <summary>Each piece's middle.</summary>
        public ConcurrentDictionary<string, Vector3> Middles { get; } = new();

        /// <summary>The quarter turns each piece looks the same at (<see cref="LooksTheSame"/>).</summary>
        public ConcurrentDictionary<string, bool[]> Quarters { get; } = new();
    }

    /// <summary>What is worked out so far.</summary>
    private static volatile Kept _kept = new(new object());

    /// <summary>What is worked out for the pieces known now: nothing yet once others are (a mod's were added).</summary>
    private static Kept Now
    {
        get
        {
            var kept = _kept;
            if (!ReferenceEquals(kept.Pieces, Hammer.Known))
            {
                _kept = kept = new Kept(Hammer.Known);
            }
            return kept;
        }
    }

    /// <summary>The normal of the plane a side's flip reflects in.</summary>
    /// <param name="side">The side.</param>
    internal static Vector3 NormalOf(Side side) => side switch
    {
        Side.Diagonal => Vector3.Normalize(new Vector3(1, 0, -1)),
        Side.OtherDiagonal => Vector3.Normalize(new Vector3(1, 0, 1)),
        Side.FrontBack => Vector3.UnitZ,
        _ => Vector3.UnitX,
    };

    /// <summary>A point or a direction reflected in the plane through the origin with this normal.</summary>
    /// <param name="v">The point or direction.</param>
    /// <param name="normal">The plane's normal (unit length).</param>
    public static Vector3 Reflect(Vector3 v, Vector3 normal) => v - 2 * Vector3.Dot(v, normal) * normal;

    /// <summary>
    /// The turn of a piece that, flipped on one side of its own, stands as its reflection: a reflection in the world, the
    /// piece's turn, then the flip, which together are a turn again.
    /// </summary>
    /// <param name="turn">The piece's turn.</param>
    /// <param name="normal">The world's mirror plane's normal (unit length).</param>
    /// <param name="flip">The normal of the plane the piece is flipped in, in its own frame (unit length).</param>
    public static Quaternion Turned(Quaternion turn, Vector3 normal, Vector3 flip) =>
        // A reflection in a plane is half a turn about its normal, inside out: the two "inside out" cancel.
        Quaternion.Normalize(new Quaternion(normal, 0) * turn * new Quaternion(flip, 0));

    /// <summary>
    /// Unity Euler angles (degrees) mirrored east to west for a piece alike left and right: the pitch (x) stays, the yaw
    /// and the roll change sign. The same as <see cref="Turned"/> with both normals east.
    /// </summary>
    /// <param name="euler">The angles.</param>
    public static Vector3 EastWest(Vector3 euler) => new(euler.X, -euler.Y, -euler.Z);

    /// <summary>
    /// A piece reflected in an upright plane: the piece itself turned, or the game's opposite piece, where its reflection
    /// stands.
    /// </summary>
    /// <param name="piece">The piece.</param>
    /// <param name="at">A point of the plane.</param>
    /// <param name="normal">The plane's normal (unit length, level).</param>
    /// <returns>The mirrored piece, with the index of the one it mirrors.</returns>
    public static Hammer.Placed Reflected(Hammer.Placed piece, Vector3 at, Vector3 normal)
    {
        var image = Of(piece.Prefab);
        var turn = Turned(piece.Rotation, normal, NormalOf(image.Side));
        var middle = at + Reflect(piece.Position + Vector3.Transform(image.From, piece.Rotation) - at, normal);
        return new Hammer.Placed(piece.Index, image.Prefab, middle - Vector3.Transform(image.To, turn), turn);
    }

    /// <summary>
    /// Whether the mirrored piece looks as the reflection does; false: the game has no piece that does, and the nearest
    /// turn is used.
    /// </summary>
    /// <param name="prefab">The piece's prefab name.</param>
    public static bool IsTrue(string prefab) => Of(prefab).True;

    /// <summary>What stands for a piece's reflection, worked out once.</summary>
    /// <param name="prefab">The piece's prefab name.</param>
    internal static Image Of(string prefab) => Now.Images.GetOrAdd(prefab, Find);

    /// <summary>
    /// Whether a piece looks the same turned from one way to another, to within a few degrees: the same turn, or a half or
    /// quarter turn more about its upright axis when it is alike turned so (a wall seen from behind, a floor).
    /// </summary>
    /// <param name="prefab">The piece's prefab name.</param>
    /// <param name="a">One turn.</param>
    /// <param name="b">The other.</param>
    public static bool LooksTheSame(string prefab, Quaternion a, Quaternion b)
    {
        bool[]? quarters = null;
        for (int k = 0; k < 4; k++)
        {
            if (Hammer.AngleDegrees(a * Quaternion.CreateFromAxisAngle(Vector3.UnitY, k * MathF.PI / 2), b) <= SameTurn
                && (k == 0 || (quarters ??= Now.Quarters.GetOrAdd(prefab, FindQuarters))[k]))
            {
                return true;
            }
        }
        return false;
    }
}
