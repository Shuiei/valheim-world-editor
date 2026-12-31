using System.Globalization;
using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace ValheimRAFT.WorldEditor;

/// <summary>
/// The custom sails (<see cref="Keys.Sail"/>): the mod weaves their cloth while the game runs, between the three or
/// four corners the sail keeps in its own frame, so the game's files have no model of it. Drawn here as that cloth,
/// flat, seen from both sides: with the picture the mod gives it, tinted by the sail's colour, and the pattern and the
/// logo painted on it; or in the sail's colour alone. Their colours are shown in words in the inspector.
/// </summary>
/// <param name="looks">What the computer has to draw it with; null: plain colours.</param>
internal sealed class SailCloth(Looks? looks = null) : IShapeProvider, IDataDecoder
{
    /// <summary>The cloth's own colour, which the sail's colour tints: undyed sailcloth.</summary>
    private static readonly Vector4 Cloth = new(0.86f, 0.82f, 0.72f, 1);

    /// <summary>
    /// How far above the cloth its pattern and its logo are drawn, in metres: the mod paints them into it, the editor
    /// lays them on it, far enough not to flicker from afar.
    /// </summary>
    private const float PatternAbove = 0.004f, LogoAbove = 0.008f;

    /// <summary>
    /// The cloth of a sail that keeps nothing: a plain one, 2 m by 2 and a bit more, since the mod has none before a player
    /// ties its corners. The Place and Paste previews show it. Editors before 1.156.0 also ask for it to know how big the
    /// kind is, and a click on any sail goes by its box there: so it stands upright but slantwise about the sail's middle,
    /// where the mod puts a sail's place, for a box with depth whichever way the sail in the world faces.
    /// </summary>
    private static readonly Vector3[] Plain = [new(1, 1, 1), new(1, -1, 1), new(-1, -1, -1), new(-1, 1, -1)];

    /// <summary>The largest scale or offset of a picture taken for one.</summary>
    private const float Largest = 10000;

    /// <summary>The mod's skull, the logo of a sail whose own is unknown.</summary>
    private static readonly int Skull = GameHash.Of("pirate_skull");

    /// <inheritdoc/>
    public IEnumerable<Shape> ShapesOf(IObjectView obj, IWorldView world)
    {
        bool bare = IsBare(obj);
        if ((bare ? Plain : Corners(obj)) is not { } corners)
        {
            yield break;
        }
        if (looks is { Materials: true })
        {
            foreach (var layer in Dressed(obj, corners, looks, bare))
            {
                yield return layer;
            }
            yield break;
        }
        int[] triangles = corners.Length == 3 ? [0, 1, 2] : [0, 1, 2, 0, 2, 3];
        yield return new Shape(corners, triangles, ColourOf(obj)) { BothSides = true };
    }

    /// <summary>
    /// The sail in its pictures: its cloth, then the pattern and the logo painted on a cloth of its own. The mod mixes the
    /// three into one colour a pixel, by how white the pattern is and how solid the logo; so do these, one over the other.
    /// </summary>
    private static IEnumerable<Shape> Dressed(IObjectView obj, Vector3[] corners, Looks looks, bool bare)
    {
        var weave = new SailWeave(corners);
        var ship = SailPictures.Of(Int(obj, Keys.SailMaterial));
        int name = Int(obj, Keys.SailPicture);
        byte[]? file = ship == null ? looks.Picture(Looks.Sails, name) : null;
        var picture = ship ?? SailPictures.Named(name);
        // The colour tints a cloth of the sail's own only, and is never see-through; the game's sails stay as they are.
        var tint = ship == null && ColourAt(obj, Keys.SailColour) is { } colour ? colour with { W = 1 } : Vector4.One;
        // One that keeps nothing has its picture once over it; one that keeps no scale, a scale of 0, as in the mod.
        Vector2 scale = bare ? Vector2.One : Pair(obj, Keys.SailScale), offset = Pair(obj, Keys.SailOffset);

        var cloth = file == null
            ? weave.Layer(uv => picture.Undo((uv * scale) + offset), picture.Edge).ToShape(new Finish(picture.Material, tint, ColourOf(obj)))
            : weave.Layer(uv => (uv * scale) + offset, Edge.Stretches).ToShape(new Finish(null, tint, ColourOf(obj), file));
        cloth.BothSides = true;
        yield return cloth;

        if (ship != null)
        {
            yield break;
        }
        if (ColourAt(obj, Keys.PatternColour) is { W: > 0 } paint)
        {
            var place = Place(obj, Keys.PatternScale, Keys.PatternOffset, Keys.PatternTurn, Vector2.Zero);
            yield return weave.Layer(place, Edge.Repeats, PatternAbove).ToShape(Painted(SailPictures.Pattern(Int(obj, Keys.Pattern)), paint));
        }
        if (ColourAt(obj, Keys.LogoColour) is { W: > 0 } ink && (Logo(looks, Int(obj, Keys.Logo), ink) ?? Logo(looks, Skull, ink)) is { } logo)
        {
            var place = Place(obj, Keys.LogoScale, Keys.LogoOffset, Keys.LogoTurn, new Vector2(0.5f));
            yield return weave.Layer(place, Edge.Ends, LogoAbove).ToShape(logo);
        }
    }

    /// <summary>
    /// A logo by the hash of its name, painted in a colour: a file beside the plugin, else one of the mod's own, which
    /// its version 6 packs in its files; null when it is neither, or the editor cannot draw it.
    /// </summary>
    private static Finish? Logo(Looks looks, int name, Vector4 ink) => looks.Picture(Looks.Logos, name) is { } file ? Painted(file, ink)
        : looks.Textures && SailPictures.Logo(name) is { } texture ? new Finish(null, ink, ink with { W = 0 }, Texture: texture) : null;

    /// <summary>A picture painted on the cloth in a colour; nothing at all when it cannot be drawn, so that the cloth shows.</summary>
    private static Finish Painted(byte[] picture, Vector4 colour) => new(null, colour, colour with { W = 0 }, picture);

    /// <summary>Where a place on the sail is on a pattern or a logo: scaled, moved, then turned about a point of the picture.</summary>
    private static Func<Vector2, Vector2> Place(IObjectView obj, string scaleKey, string offsetKey, string turnKey, Vector2 about)
    {
        Vector2 scale = Pair(obj, scaleKey), offset = Pair(obj, offsetKey);
        double angle = (obj.TryGetFloat(turnKey, out float turn) ? Sane(turn) : 0) * 2 * Math.PI;
        float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle);
        return uv =>
        {
            var at = (uv * scale) + offset - about;
            return new Vector2((at.X * cos) + (at.Y * sin), (at.Y * cos) - (at.X * sin)) + about;
        };
    }

    /// <summary>A whole number a sail keeps; 0, as the mod takes it, when it keeps none.</summary>
    private static int Int(IObjectView obj, string key) => obj.TryGetInt(key, out int value) ? value : 0;

    /// <summary>A scale or an offset a sail keeps; 0, as the mod takes it, when it keeps none.</summary>
    private static Vector2 Pair(IObjectView obj, string key) => obj.TryGetVector3(key, out var v) ? new Vector2(Sane(v.X), Sane(v.Y)) : Vector2.Zero;

    /// <summary>A number a picture can be laid by; 0 for one that is not, or far past any.</summary>
    private static float Sane(float value) => Math.Abs(value) <= Largest ? value : 0;

    /// <summary>A colour a sail keeps; null when it keeps none that can be read.</summary>
    private static Vector4? ColourAt(IObjectView obj, string key) => obj.TryGetBytes(key, out byte[] bytes) ? Colour(bytes) : null;

    /// <summary>Whether a sail keeps nothing of what makes one: no corners nor their count, no picture, cloth nor colour.</summary>
    private static bool IsBare(IObjectView obj) =>
        !obj.TryGetInt(Keys.SailCorners, out _) && !Enumerable.Range(1, 4).Any(i => obj.TryGetVector3(Keys.SailCornerKey(i), out _))
        && !obj.TryGetInt(Keys.SailPicture, out _) && !obj.TryGetInt(Keys.SailMaterial, out _) && !obj.TryGetBytes(Keys.SailColour, out _);

    /// <summary>
    /// The sail's corners, in its frame; null when it has none to weave (not made yet, or a corner missing or not a
    /// number). A sail of an older version kept four corners without their count: the mod takes it as four, so does
    /// this.
    /// </summary>
    public static Vector3[]? Corners(IObjectView obj)
    {
        int count = obj.TryGetInt(Keys.SailCorners, out int c) ? c : 0;
        if (count == 0 && Enumerable.Range(1, 4).All(i => obj.TryGetVector3(Keys.SailCornerKey(i), out _)))
        {
            count = 4;
        }
        if (count is not (3 or 4))
        {
            return null;
        }
        var corners = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            if (!obj.TryGetVector3(Keys.SailCornerKey(i + 1), out corners[i]) || !IsNumber(corners[i]))
            {
                return null;
            }
        }
        return corners;
    }

    /// <summary>Whether every coordinate is a number (not NaN nor infinite).</summary>
    private static bool IsNumber(Vector3 v) => !float.IsNaN(v.X + v.Y + v.Z) && !float.IsInfinity(v.X + v.Y + v.Z);

    /// <summary>The cloth tinted by the sail's colour, opaque; undyed cloth when it keeps none.</summary>
    private static Vector4 ColourOf(IObjectView obj) =>
        ColourAt(obj, Keys.SailColour) is { } tint ? new Vector4(Cloth.X * tint.X, Cloth.Y * tint.Y, Cloth.Z * tint.Z, 1) : Cloth;

    /// <summary>
    /// A colour as the mod keeps it, red, green, blue and alpha: four numbers of four bytes each (ValheimRAFT 6), or four
    /// bytes (up to 5); null for other bytes, or numbers that are none.
    /// </summary>
    public static Vector4? Colour(byte[] bytes)
    {
        if (bytes.Length == 4)
        {
            return new Vector4(bytes[0], bytes[1], bytes[2], bytes[3]) / 255;
        }
        if (bytes.Length != 16)
        {
            return null;
        }
        var colour = new Vector4(BitConverter.ToSingle(bytes, 0), BitConverter.ToSingle(bytes, 4), BitConverter.ToSingle(bytes, 8), BitConverter.ToSingle(bytes, 12));
        float sum = colour.X + colour.Y + colour.Z + colour.W;
        return float.IsNaN(sum) || float.IsInfinity(sum) ? null : Vector4.Clamp(colour, Vector4.Zero, Vector4.One);
    }

    /// <inheritdoc/>
    public string? Describe(IObjectView obj, byte[] value) => Colour(value) is { } c
        ? string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}, {3}% opaque", Byte(c.X), Byte(c.Y), Byte(c.Z), (int)Math.Round(c.W * 100.0))
        : null;

    /// <summary>A channel of a colour, from 0 to 255.</summary>
    private static int Byte(float channel) => (int)Math.Round(channel * 255.0);
}
