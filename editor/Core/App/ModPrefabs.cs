using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>
/// The mods' prefabs, from any source: what a live game reported (ModCatalogue), the installed mods read without it
/// (ModScan), and what the add-ons' manifests name (ModManifests), the live game's word first.
/// </summary>
public static class ModPrefabs
{
    /// <summary>Whether a prefab is a mod's (a live game reported it, an installed mod has it or an add-on names it), not the game's own.</summary>
    public static bool IsModded(string prefab) => ModCatalogue.IsModded(prefab) || ModScan.IsModded(prefab) || Noted(prefab) != null;

    /// <summary>The mod that adds a prefab; null for the game's own and when no source knows it.</summary>
    public static string? ModOf(string prefab) => ModCatalogue.ModOf(prefab) ?? ModScan.ModOf(prefab) ?? Noted(prefab)?.Mod;

    /// <summary>
    /// The name players know a mod's piece by, as its add-on gives it, with the prefab's ("Locomotive (bf_locomotive)");
    /// the prefab's alone when it gives none.
    /// </summary>
    /// <param name="prefab">The prefab name.</param>
    public static string TitleOf(string prefab) => ModManifests.PrefabOf(prefab)?.Piece is { } piece ? $"{piece.Name} ({prefab})" : prefab;

    /// <summary>What a manifest says of a prefab that is not the game's own (a manifest may note those too); null when none does.</summary>
    /// <param name="prefab">The prefab name.</param>
    private static ModManifests.PrefabNote? Noted(string prefab) => PrefabCatalog.NameOf(StableHash.Of(prefab)) == null ? ModManifests.PrefabOf(prefab) : null;
}
