using System.Text.Json;
using TerrainEditor.Editing;

namespace TerrainEditor.App;

/// <summary>
/// The solid colliders of the game's prefabs, for its check that nothing stands in the way (ZoneSystem.IsBlocked): the
/// vegetation's own, read with its rules (GameCatalogues.VegetationJson, "solid"), and the building pieces', the hammer's.
/// A prefab the game's files say nothing of here blocks nothing.
/// </summary>
public static class Solids
{
    /// <summary>The vegetation's colliders, by prefab; none until <see cref="Use"/>.</summary>
    private static volatile Dictionary<string, Hammer.Shape[]> _all = new(StringComparer.Ordinal);

    /// <summary>Takes the colliders out of the vegetation rules' JSON (a rule without any has none).</summary>
    public static void Use(string vegetation) => _all = Read(vegetation);

    /// <summary>The colliders of each prefab in the vegetation rules' JSON.</summary>
    internal static Dictionary<string, Hammer.Shape[]> Read(string vegetation)
    {
        using var doc = JsonDocument.Parse(vegetation);
        var solids = new Dictionary<string, Hammer.Shape[]>(StringComparer.Ordinal);
        foreach (var rule in doc.RootElement.EnumerateArray())
        {
            if (rule.TryGetProperty("solid", out var solid) && rule.GetProperty("prefab").GetString() is { } prefab)
            {
                solids.TryAdd(prefab, Hammer.ShapesOf(solid));
            }
        }
        return solids;
    }

    /// <summary>A prefab's solid colliders, in its own frame; none when the game's files say nothing of them.</summary>
    /// <param name="prefab">The prefab's name.</param>
    public static IReadOnlyList<Hammer.Shape> Of(string prefab) =>
        _all.TryGetValue(prefab, out var shapes) ? shapes : Hammer.Get(prefab)?.Colliders ?? [];
}
