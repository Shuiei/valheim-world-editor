using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>Finding a mod's material for a game's one (BundleModels.Materials.cs).</summary>
internal sealed partial class BundleModels
{
    /// <summary>
    /// What mods name the game's assets they stand in for until the game runs: Jötunn's placeholders ("JVLmock_"), and
    /// the materials a mod swaps for the game's of the same name ("_REPLACE_").
    /// </summary>
    private static readonly string[] Placeholders = ["JVLmock_", "_REPLACE_"];

    /// <summary>
    /// A material by name (see <see cref="Find"/>), but never a mod's placeholder where the game has the real one: a
    /// placeholder's name (a <see cref="Placeholders"/> prefix) is looked up without its prefix, and a mod's material of
    /// the game's name whose shader is a Jötunn placeholder counts only when the game has none so named.
    /// </summary>
    private string? FindMaterial(GameBundles? mods, string name, string near)
    {
        if (Placeholders.FirstOrDefault(p => name.StartsWith(p, StringComparison.Ordinal)) is { } prefix)
        {
            var real = _game.Named(AssetsTools.NET.Extra.AssetClassID.Material, name[prefix.Length..]);
            return real.Count > 0 ? real[0].Key : Find(mods, AssetsTools.NET.Extra.AssetClassID.Material, name, -1, near)?.Id;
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
