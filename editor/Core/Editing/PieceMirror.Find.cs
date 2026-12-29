using System.Numerics;

namespace TerrainEditor.Editing;

// Finding what stands for a piece's reflection: itself flipped on a side it is alike on, or its opposite.
public static partial class PieceMirror
{
    /// <summary>A flip this near (<see cref="Differ"/>) is taken at once: the piece is alike on that side.</summary>
    private const float Alike = 0.3f;

    /// <summary>
    /// A flip up to here is still the reflection when more speaks for it, colliders being rougher than the piece looks: the
    /// other piece has the name of its opposite, or every snap point meets one.
    /// </summary>
    private const float NearlyAlike = 0.55f;

    /// <summary>Front and back, and any side when none is the reflection, must be this much nearer than left and right to be taken.</summary>
    private const float BarelyNearer = 0.2f;

    /// <summary>Two turns this close, in degrees, are the same.</summary>
    private const float SameTurn = 4f;

    /// <summary>A middle this near the piece's origin along an axis is at it: colliders are a few centimetres off.</summary>
    private const float AtOrigin = 0.15f;

    /// <summary>Words that tell a piece from its opposite in their names.</summary>
    private static readonly HashSet<string> SideWords = new(StringComparer.OrdinalIgnoreCase) { "left", "right", "l", "r", "flipped", "flip", "mirrored", "mirror" };

    /// <summary>
    /// Finds a piece's image: flipped on a side that keeps its front in front (left and right, then the diagonals), else
    /// the game's opposite piece, else front and back; failing all, the nearest of these. A door is flipped front and
    /// back when it can be: its hinges then stand on the reflection's side.
    /// </summary>
    /// <param name="prefab">The piece's prefab name.</param>
    private static Image Find(string prefab)
    {
        if (Hammer.Get(prefab) is not { } data || data.Colliders.Length == 0 && data.Snaps.Length == 0)
        {
            return new Image(prefab, Side.LeftRight, Vector3.Zero, Vector3.Zero, true);
        }
        var tried = new List<(float Off, Image Image)>();
        bool Fits(string other, Hammer.Data to, Side side)
        {
            var best = Nearest(data, other, to, side);
            tried.Add(best);
            return best.Off <= (other == prefab ? Alike : NearlyAlike);
        }
        if (IsDoor(prefab) && Fits(prefab, data, Side.FrontBack))
        {
            return tried[^1].Image;
        }
        Side[] upFront = [Side.LeftRight, Side.Diagonal, Side.OtherDiagonal];
        foreach (var side in upFront)
        {
            if (Fits(prefab, data, side))
            {
                return tried[^1].Image;
            }
        }
        foreach (string other in Opposites(prefab))
        {
            foreach (var side in upFront)
            {
                if (Fits(other, Hammer.Get(other)!, side))
                {
                    return tried[^1].Image;
                }
            }
        }
        var leftRight = tried.Where(t => t.Image.Prefab == prefab && t.Image.Side == Side.LeftRight).MinBy(t => t.Off);
        if (Fits(prefab, data, Side.FrontBack))
        {
            // Barely nearer than left and right (a smelter): the piece's front stays in front.
            return leftRight.Off - tried[^1].Off < BarelyNearer ? leftRight.Image : tried[^1].Image;
        }
        var (off, nearest) = tried.MinBy(t => t.Off);
        var normal = NormalOf(nearest.Side);
        if (off <= NearlyAlike && data.Snaps.Length > 2 && SnapsOff(data, Hammer.Get(nearest.Prefab)!, v => Reflect(v, normal), nearest.From, nearest.To) == 0)
        {
            return nearest;
        }
        // No turn is the reflection. A side barely nearer is no reason to turn the piece's front away.
        return (leftRight.Off - off < BarelyNearer ? leftRight.Image : nearest) with { True = false };
    }

    /// <summary>Which quarter turns about its middle (0 to 3) a piece looks the same at.</summary>
    /// <param name="prefab">The piece's prefab name.</param>
    private static bool[] FindQuarters(string prefab)
    {
        if (Hammer.Get(prefab) is not { } data)
        {
            return [true, false, false, false];
        }
        var middle = Middle(data);
        return [.. Enumerable.Range(0, 4).Select(k =>
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, k * MathF.PI / 2);
            return k == 0 || Differ(data, data, v => Vector3.Transform(v, turn), middle, middle) <= Alike;
        })];
    }

    /// <summary>
    /// How far a piece flipped on a side is from another (or itself), flipped about the pieces' origins, or about their
    /// middles when that is nearer.
    /// </summary>
    /// <param name="data">The piece.</param>
    /// <param name="other">The other piece's prefab name.</param>
    /// <param name="to">The other piece.</param>
    /// <param name="side">The side.</param>
    private static (float Off, Image Image) Nearest(Hammer.Data data, string other, Hammer.Data to, Side side)
    {
        var normal = NormalOf(side);
        Vector3 Flip(Vector3 v) => Reflect(v, normal);
        float atOrigin = Differ(data, to, Flip, Vector3.Zero, Vector3.Zero);
        var best = (atOrigin, new Image(other, side, Vector3.Zero, Vector3.Zero, true));
        Vector3 from = Middle(data), into = Middle(to);
        if (atOrigin > Alike / 2 && (from != Vector3.Zero || into != Vector3.Zero))
        {
            float atMiddle = Differ(data, to, Flip, from, into);
            if (atMiddle < atOrigin)
            {
                best = (atMiddle, new Image(other, side, from, into, true));
            }
        }
        return best;
    }

    /// <summary>
    /// A piece's middle across the ground, in its own frame (height 0): between its outermost snap points, or its
    /// colliders for one without; on an axis where it is close to the origin, the origin.
    /// </summary>
    /// <param name="data">The piece.</param>
    internal static Vector3 Middle(Hammer.Data data)
    {
        var points = data.Snaps.Length > 1 ? data.Snaps : [.. data.Colliders.SelectMany(Corners)];
        if (points.Length == 0)
        {
            return Vector3.Zero;
        }
        var middle = (points.Aggregate(Vector3.Min) + points.Aggregate(Vector3.Max)) / 2;
        static float Settled(float v) => MathF.Abs(v) < AtOrigin ? 0 : v;
        return new Vector3(Settled(middle.X), 0, Settled(middle.Z));
    }

    /// <summary>The middle of a piece known by name (see the other <see cref="Middle"/>), worked out once; the origin for one not known.</summary>
    /// <param name="prefab">The piece's prefab name.</param>
    internal static Vector3 MiddleOf(string prefab) => Now.Middles.GetOrAdd(prefab, n => Hammer.Get(n) is { } data ? Middle(data) : Vector3.Zero);

    /// <summary>Whether a piece opens on hinges, by its name.</summary>
    private static bool IsDoor(string prefab) => prefab.Contains("door", StringComparison.OrdinalIgnoreCase) || prefab.Contains("gate", StringComparison.OrdinalIgnoreCase);

    /// <summary>The pieces named as this one but for a word that tells the side ("_left", "_flipped", a 2 at the end).</summary>
    /// <param name="prefab">The piece's prefab name.</param>
    internal static IEnumerable<string> Opposites(string prefab)
    {
        string stem = Stem(prefab);
        return Hammer.Known.Keys.Where(n => n != prefab && Stem(n) == stem).Order(StringComparer.Ordinal);
    }

    /// <summary>A piece's name without the words that tell its side, nor a digit at the end of a word ("corner2").</summary>
    /// <param name="prefab">The prefab name.</param>
    internal static string Stem(string prefab) =>
        string.Join('_', prefab.Split('_').Where(w => !SideWords.Contains(w)).Select(w => w.Length > 1 && char.IsDigit(w[^1]) && char.IsLetter(w[^2]) ? w[..^1] : w)).ToUpperInvariant();
}
