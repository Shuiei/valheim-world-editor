using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>How a material is drawn (BundleModels.Modes.cs): the cut-out, see-through and half-cut modes, and what is foliage.</summary>
internal sealed partial class BundleModels
{
    /// <summary>
    /// Whether a material is cut out, see-through or cut at half (see <see cref="ViewMaterial"/>), from its shader and its
    /// _Mode.
    /// </summary>
    /// <param name="shader">The shader's name.</param>
    /// <param name="mode">The material's _Mode.</param>
    /// <param name="vegetation">Whether the shader is a vegetation one.</param>
    /// <returns>Cut out, see-through, and cut at half (only when neither of the others).</returns>
    internal static (bool Cut, bool SeeThrough, bool HalfCut) Modes(string shader, float mode, bool vegetation)
    {
        bool cut = mode == 1 || vegetation || shader.Contains("Grass", StringComparison.Ordinal) || shader.Contains("Cutout", StringComparison.OrdinalIgnoreCase);
        bool standard = shader.StartsWith("Standard", StringComparison.Ordinal) || shader.StartsWith("Autodesk Interactive", StringComparison.Ordinal);
        bool glass = shader.Contains("Glass", StringComparison.OrdinalIgnoreCase);
        bool seeThrough = !cut && (standard && mode is 2 or 3 || glass
            || shader.Contains("transparent", StringComparison.OrdinalIgnoreCase) || shader.Contains("Particles", StringComparison.Ordinal));
        bool halfCut = !cut && !seeThrough && mode is 2 or 3;
        return (cut, seeThrough, halfCut);
    }

    /// <summary>
    /// Whether a material is foliage: drawn with the game's vegetation or grass shaders (leaves, bushes, grass; hanging
    /// cloth too), which a click counts only where nothing solid is behind it. A cut-out piece (a bed's fur, a hide rug)
    /// is not.
    /// </summary>
    /// <param name="shader">The shader's name.</param>
    internal static bool Foliage(string shader) =>
        shader.Contains("Vegetation", StringComparison.Ordinal) || shader.Contains("Grass", StringComparison.Ordinal);

    /// <summary>
    /// Whether a material is laid over what it is on and lets it show through where its texture does (dirt, straw or blood
    /// on a floor). The game fades it where nothing is close behind it, which the editor cannot: on a plain shape of Unity's,
    /// which stands out over the edges of what it is on (the blood on the mountain caves' gates), it is left out. Unity's old Decal shader is not one: it is a whole surface with a second picture on it.
    /// </summary>
    internal static bool Decal(GameBundles.Material m) => m.Blends && m.Shader.EndsWith("Decal", StringComparison.Ordinal);

    /// <summary>
    /// Whether a shader draws an effect that is nothing without what is behind it: a particle's (mist and light, faded where
    /// they meet other surfaces) or a distortion (the air bent). One on a plain shape of Unity's (the light of a dungeon's
    /// door, the dome over a trader's camp) would be a solid ball or box. Refracting glass is no such effect.
    /// </summary>
    /// <param name="shader">The shader's name.</param>
    internal static bool Effect(string shader) =>
        (shader.Contains("Particle", StringComparison.Ordinal) || shader.Contains("Distort", StringComparison.Ordinal)) && !shader.Contains("Glass", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a material is never seen, and only hides the water behind it: the game's Custom/WaterMask, on a surface
    /// across the hull of its ships.
    /// </summary>
    /// <param name="shader">The shader's name.</param>
    internal static bool HidesWater(string shader) => shader.EndsWith("/WaterMask", StringComparison.Ordinal);
}
