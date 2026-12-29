using TerrainEditor.App;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.Editing;

public static partial class DungeonEntrances
{
    /// <summary>
    /// What a location is called as an entrance, in the language in use and in English: a burial chamber, a Frost
    /// Cave... (its own name, the same in both, when it has no other).
    /// </summary>
    public static Said Describe(LocationPrefabs.Prefab p) => Array.Find(Locations, l => l.Name == p.Name).Description switch
    {
        Called.BurialChamber => Said.Of("dungeon.entrance.burialChamber"),
        Called.SunkenCrypt => Said.Of("dungeon.entrance.sunkenCrypt"),
        Called.FrostCave => Said.Of("dungeon.kind.frostCave"),
        Called.InfestedMine => Said.Of("dungeon.entrance.infestedMine"),
        Called.MorgenHole => Said.Of("dungeon.entrance.morgenHole"),
        _ => Said.Raw(p.Name),
    };

    /// <summary>
    /// Whether a location leads into a dungeon one can look into: it has an inside of its own high over it, or makes one
    /// of the game's dungeons of rooms (not the villages and camps the game lays out on the ground the same way).
    /// </summary>
    /// <param name="location">The location's name hash.</param>
    public static bool LeadsIn(int location) => LocationPrefabs.Get(location) is { } p
        ? p.Interior || (Dungeon(p) is { } dg && Dungeons.KindOf(StableHash.Of(dg.Prefab)) is { Interior: true })
        : DungeonGen.DungeonLocations.Contains(location);

    /// <summary>What the dungeon behind an entrance is called: its kind of dungeon, else what the entrance is.</summary>
    /// <param name="location">The entrance's location (its name hash).</param>
    public static Said NameBehind(int location)
    {
        if (LocationPrefabs.Get(location) is not { } p)
        {
            return Said.Raw(PrefabCatalog.NameOf(location) ?? "");
        }
        return p.Name switch
        {
            "TrollCave02" => Said.Of("dungeon.kind.trollCave"),
            "BearCave" => Said.Of("dungeon.kind.bearCave"),
            "MorgenHole1" or "MorgenHole2" or "MorgenHole3" => Said.Of("dungeon.kind.morgenHole"),
            _ => Dungeon(p) is { } dg && Dungeons.KindOf(StableHash.Of(dg.Prefab)) is { } kind ? DungeonGen.Describe(kind) : Describe(p),
        };
    }
}
