using System.Text.RegularExpressions;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>What the map's object density counts.</summary>
public enum DensityGroup
{
    /// <summary>Every object.</summary>
    Everything,
    /// <summary>Pieces a player built (they have a builder), whatever their kind.</summary>
    Built,
    /// <summary>Creatures, wild and tamed, with the traders, other characters and birds; not the points they spawn from.</summary>
    Creatures,
    /// <summary>Items lying in the world; not those in containers, nor food a player set on a table.</summary>
    Items,
    /// <summary>What gives light or burns fuel: torches, fires, lanterns, candles, smelters...</summary>
    Lights,
}

/// <summary>Which objects are in each <see cref="DensityGroup"/>, by what the game's catalogues say of their kind.</summary>
public static class DensityGroups
{
    /// <summary>
    /// Lights and fires by name, for those that burn no fuel (a dverger lantern, a ruin's brazier); not the unlit ones.
    /// </summary>
    private static readonly Regex Light = new(@"^(?!vfx_|sfx_|fx_).*(torch|lantern|candle|brazier|fire_?pit|bonfire|hearth|fairylight)(?!.*_unlit$)|^(House)?Fire$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    /// <summary>The object that holds a zone's ground edits.</summary>
    private static readonly int Terrain = StableHash.Of("_TerrainCompiler");

    /// <summary>Whether an object is in a group. The groups overlap: a torch a player built is a built piece and a light.</summary>
    /// <param name="group">The group.</param>
    /// <param name="prefab">The object's prefab hash.</param>
    /// <param name="built">It has a builder.</param>
    public static bool Holds(DensityGroup group, int prefab, bool built) => group switch
    {
        DensityGroup.Built => built,
        DensityGroup.Creatures => ObjectKinds.Of(PrefabCatalog.NameOf(prefab), builtPiece: false) == ObjectKind.Creatures,
        DensityGroup.Items => !built && IsItem(prefab),
        DensityGroup.Lights => IsLight(prefab),
        _ => true,
    };

    /// <summary>
    /// Whether a kind is the game's own bookkeeping and no thing in the world: a name starting with _ (the zones' markers
    /// and ground edits), or the mark of a place (LocationProxy). The world search leaves the same ones out.
    /// </summary>
    /// <param name="prefab">The prefab hash.</param>
    public static bool IsBookkeeping(int prefab) =>
        prefab == Terrain || prefab == WorldSave.LocationProxyPrefab || PrefabCatalog.NameOf(prefab)?.StartsWith('_') == true;

    /// <summary>Whether a kind is an item (one that can lie on the ground).</summary>
    private static bool IsItem(int prefab) => PrefabCatalog.ItemKindOf(prefab) != null;

    /// <summary>Whether a kind burns fuel, or is a light by its name; items and creatures that glow are left out.</summary>
    private static bool IsLight(int prefab) => !IsItem(prefab) && !PrefabCatalog.IsCreature(prefab)
        && (PrefabCatalog.Details(prefab) is { MaxFuel: > 0 } || (PrefabCatalog.DisplayName(prefab) is { } name && Light.IsMatch(name)));
}
