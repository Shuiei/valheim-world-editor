using System.Numerics;

namespace ValheimRAFT.WorldEditor;

/// <summary>What a part is drawn with: a material by its name, as the mod gives it, or a picture or a texture, in a tint.</summary>
/// <param name="Material">The material's name in the game's files or the mod's (null: the picture or the texture alone).</param>
/// <param name="Tint">The colour it is multiplied by, white for as it is (alpha below 1: see-through).</param>
/// <param name="Plain">The colour drawn when it cannot be read.</param>
/// <param name="Picture">A picture in place of the material's texture: an image file's bytes, the same ones each time.</param>
/// <param name="Texture">Or a texture's name in the mod's files, for an editor that draws them (<see cref="Looks.Textures"/>).</param>
internal sealed record Finish(string? Material, Vector4 Tint, Vector4 Plain, byte[]? Picture = null, string? Texture = null)
{
    /// <summary>Hemp, and a rung's wood, in one colour.</summary>
    public static readonly Vector4 Hemp = new(0.45f, 0.36f, 0.24f, 1), Timber = new(0.42f, 0.3f, 0.18f, 1);

    /// <summary>The ropes: the mod gives them the material of the rope on the game's raft's mast.</summary>
    public static readonly Finish Rope = new("cart_rope", Vector4.One, Hemp);

    /// <summary>A rope ladder's rungs: the mod gives them the material of the game's wood floor.</summary>
    public static readonly Finish Wood = new("woodwall", Vector4.One, Timber);
}
