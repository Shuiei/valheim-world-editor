using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>Finding a mod's material for a game's one, and materials and textures by name (BundleModels.Materials.cs).</summary>
internal sealed partial class BundleModels
{
    /// <summary>
    /// What mods name the game's assets they stand in for until the game runs: Jötunn's placeholders ("JVLmock_"), and
    /// the materials a mod swaps for the game's of the same name ("_REPLACE_").
    /// </summary>
    private static readonly string[] Placeholders = ["JVLmock_", "_REPLACE_"];

    /// <summary>The name of the game's asset that one so named stands in for; null when it is no placeholder.</summary>
    private static string? Stands(string? name) =>
        name != null && Placeholders.FirstOrDefault(p => name.StartsWith(p, StringComparison.Ordinal)) is { } prefix ? name[prefix.Length..] : null;

    /// <summary>
    /// The game's asset a mod's placeholder stands in for, found by its name as the mod does when the game runs: its id.
    /// Null when the mod's is no placeholder, or the game has none so named (the mod's own is then drawn).
    /// </summary>
    /// <param name="mods">The mods' bundles.</param>
    /// <param name="kind">Mesh, Material or Texture2D.</param>
    /// <param name="at">The mod's.</param>
    private string? Real(GameBundles mods, AssetsTools.NET.Extra.AssetClassID kind, GameBundles.Where at)
    {
        if (Stands(mods.NameAt(at)) is not { } name)
        {
            return null;
        }
        return kind == AssetsTools.NET.Extra.AssetClassID.Material ? MaterialNamed(_game, name)
            : _game.Named(kind, name).OrderBy(w => w.Bundle, StringComparer.Ordinal).ThenBy(w => w.PathId).FirstOrDefault()?.Key;
    }

    /// <summary>
    /// A colour texture's id for a mod's material: in the mods' bundles, or the game's texture a placeholder stands in for.
    /// </summary>
    /// <param name="mods">The mods' bundles.</param>
    /// <param name="map">The texture's id in them (see <see cref="MainTexture"/>).</param>
    private string ModTexture(GameBundles mods, string map)
    {
        bool cut = map.EndsWith(Bled, StringComparison.Ordinal);
        return GameBundles.Where.FromKey(cut ? map[..^Bled.Length] : map) is { } at && Real(mods, AssetsTools.NET.Extra.AssetClassID.Texture2D, at) is { } real
            ? real + (cut ? Bled : "") : Mod + map;
    }

    /// <summary>
    /// A material by name (see <see cref="Find"/>), but never a mod's placeholder where the game has the real one: a
    /// placeholder's name (a <see cref="Placeholders"/> prefix) is looked up without its prefix, and a mod's material of
    /// the game's name whose shader is a Jötunn placeholder counts only when the game has none so named.
    /// </summary>
    private string? FindMaterial(GameBundles? mods, string name, string near)
    {
        if (Stands(name) is { } real)
        {
            return MaterialNamed(_game, real) ?? Find(mods, AssetsTools.NET.Extra.AssetClassID.Material, name, -1, near)?.Id;
        }
        var named = _game.Named(AssetsTools.NET.Extra.AssetClassID.Material, name);
        var game = named.Count > 0 ? named[0] : null;
        bool Real(GameBundles.Where w) => !(mods!.LoadMaterial(w)?.Shader.StartsWith(Placeholders[0], StringComparison.Ordinal) ?? false);
        var own = game == null ? null : (mods?.Named(AssetsTools.NET.Extra.AssetClassID.Material, name) ?? []).Where(Real).ToList();
        return game != null && own!.Count == 0 ? game.Key : Find(mods, AssetsTools.NET.Extra.AssetClassID.Material, name, -1, near)?.Id;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The game's materials first, then the mods'. Several can have one name (the game has a hundred such names): the
    /// first with a texture, in the order of their bundles' names and their places there, so it is always the same one.
    /// </remarks>
    public string? MaterialNamed(string name) =>
        MaterialNamed(_game, name) ?? (_mods.Value is { } mods && MaterialNamed(mods, name) is { } own ? Mod + own : null);

    /// <inheritdoc/>
    /// <remarks>The game's textures first, then the mods'; of several of one name, always the same one.</remarks>
    public string? TextureNamed(string name, bool cut)
    {
        static string? In(GameBundles game, string name) => game.Named(AssetsTools.NET.Extra.AssetClassID.Texture2D, name)
            .OrderBy(w => w.Bundle, StringComparer.Ordinal).ThenBy(w => w.PathId).FirstOrDefault()?.Key;
        string? id = In(_game, name) ?? (_mods.Value is { } mods && In(mods, name) is { } own ? Mod + own : null);
        return id == null || !cut ? id : id + Bled;
    }

    /// <summary>The key of the material so named in these bundles; null when they have none.</summary>
    private static string? MaterialNamed(GameBundles game, string name)
    {
        var named = game.Named(AssetsTools.NET.Extra.AssetClassID.Material, name)
            .OrderBy(w => w.Bundle, StringComparer.Ordinal).ThenBy(w => w.PathId).ToList();
        var textured = named.Count < 2 ? null
            : named.Find(w => game.LoadMaterial(w) is { } m && MainTexture(m, false).Map != null);
        return (textured ?? named.FirstOrDefault())?.Key;
    }
}
