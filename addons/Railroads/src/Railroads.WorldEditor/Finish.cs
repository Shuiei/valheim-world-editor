using System.Numerics;

namespace Railroads.WorldEditor;

/// <summary>What a part of a piece is drawn with: a material of the game's in a tint, as the mod's code gives it, or a paint alone.</summary>
/// <param name="Material">The game's material, by its name in the game's files (null: none, the colour alone).</param>
/// <param name="Tint">The colour the material is multiplied by, white for as it is; without a material, the colour itself, in linear light.</param>
/// <param name="Plain">The colour drawn when the material cannot be read, or in an editor that draws none (before 1.151.0).</param>
/// <param name="Picture">A picture of the mod's in place of the material's texture: a PNG file's bytes.</param>
public sealed record Finish(string? Material, Vector4 Tint, Vector4 Plain, byte[]? Picture = null)
{
    /// <summary>Wood: the game's wood beams'.</summary>
    public static readonly Finish Wood = new("woodwall", Vector4.One, new Vector4(0.36f, 0.25f, 0.15f, 1));

    /// <summary>Stone: the game's stone walls'.</summary>
    public static readonly Finish Stone = new("stone_mat", Vector4.One, new Vector4(0.45f, 0.44f, 0.41f, 1));

    /// <summary>Iron: the game's iron beams'.</summary>
    public static readonly Finish Iron = new("Ironbeam_mat", Vector4.One, new Vector4(0.17f, 0.17f, 0.19f, 1));

    /// <summary>What a material slot of the mod's models is drawn with (a slot the mod does not have: iron).</summary>
    public static Finish Of(string slot) => slot switch
    {
        "wood" => Wood,
        "stone" => Stone,
        _ => Iron,
    };

    /// <summary>A part the mod paints in one colour, without a texture.</summary>
    /// <param name="colour">The colour as the mod has it: as screens show it (sRGB), which shapes take in linear light.</param>
    public static Finish Painted(Vector4 colour)
    {
        const double Gamma = 2.2;
        var linear = new Vector4((float)Math.Pow(colour.X, Gamma), (float)Math.Pow(colour.Y, Gamma), (float)Math.Pow(colour.Z, Gamma), colour.W);
        return Glowing(linear);
    }

    /// <summary>A part that glows in a colour: drawn in it as it is, brighter than paint.</summary>
    public static Finish Glowing(Vector4 colour) => new(null, colour, colour);
}
