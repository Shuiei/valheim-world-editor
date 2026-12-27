using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace Railroads.WorldEditor;

/// <summary>
/// How the train workshop made a vehicle look (since Railroads 0.5.7): what covers its wood (<see cref="RailroadsMod.Keys.WoodLook"/>)
/// and the paint over that, one of the mod's (<see cref="RailroadsMod.Keys.Paint"/>) or a mixed colour
/// (<see cref="RailroadsMod.Keys.MixedPaint"/>, 0.6.0). The mod multiplies the wood's own look by the paint's tint; so does this.
/// </summary>
public static class VehicleLook
{
    /// <summary>The highest mixed colour the mod packs.</summary>
    public const int MostMixed = 360 * 101 * 101;

    /// <summary>How much brighter than itself the mod lays on a mixed colour.</summary>
    private const float MixedGain = 1.35f;

    /// <summary>Dark wood, as the game's dark wood beams look.</summary>
    public static readonly Vector4 DarkWood = new(0.2f, 0.14f, 0.1f, 1);

    /// <summary>The iron plates of a vehicle covered with iron, as the mod's texture of them looks.</summary>
    public static readonly Vector4 IronPlates = new(0.26f, 0.26f, 0.27f, 1);

    /// <summary>The paints' tints, by their number less 1: red, blue, yellow, green, black, white.</summary>
    private static readonly Vector4[] Tints =
    [
        new(0.95f, 0.4f, 0.32f, 1), new(0.45f, 0.6f, 1, 1), new(1.15f, 1, 0.45f, 1), new(0.55f, 0.9f, 0.45f, 1), new(0.35f, 0.35f, 0.38f, 1),
        new(1.35f, 1.35f, 1.3f, 1),
    ];

    /// <summary>The colour a vehicle's wood is drawn in.</summary>
    /// <param name="vehicle">The vehicle.</param>
    public static Vector4 WoodOf(IObjectView vehicle)
    {
        var wood = Number(vehicle, RailroadsMod.Keys.WoodLook) switch
        {
            <= 0 => PieceShapes.Wood,
            1 => DarkWood,
            _ => IronPlates,
        };
        int mixed = Number(vehicle, RailroadsMod.Keys.MixedPaint), paint = Number(vehicle, RailroadsMod.Keys.Paint);
        var tint = mixed > 0 ? Mixed(mixed) * MixedGain
            : paint > 0 ? Tints[Math.Min(paint, Tints.Length) - 1]
            : Vector4.One;
        var painted = Vector4.Min(wood * tint, Vector4.One);
        return painted with { W = 1 };
    }

    /// <summary>
    /// A mixed colour as the workshop shows it: 1 + its hue in degrees + 360 × (its strength in percent + 101 × its
    /// brightness in percent).
    /// </summary>
    /// <param name="packed">The colour as kept (1 to <see cref="MostMixed"/>; past either, the nearest).</param>
    public static Vector4 Mixed(int packed)
    {
        int value = Math.Min(Math.Max(packed, 1), MostMixed) - 1;
        float hue = value % 360 / 60f, strength = value / 360 % 101 / 100f, brightness = value / 360 / 101 / 100f;
        // Each of red, green and blue by how far round the wheel its own hue is.
        float Channel(float from)
        {
            float k = (from + hue) % 6;
            return brightness * (1 - (strength * Math.Min(Math.Max(Math.Min(k, 4 - k), 0), 1)));
        }
        return new Vector4(Channel(5), Channel(3), Channel(1), 1);
    }

    /// <summary>A whole number a vehicle keeps, 0 when it keeps none.</summary>
    private static int Number(IObjectView vehicle, string key) => vehicle.TryGetInt(key, out int value) ? value : 0;
}
