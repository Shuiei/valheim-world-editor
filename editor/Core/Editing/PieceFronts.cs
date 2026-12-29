using System.Text.Json;
using TerrainEditor.App;

namespace TerrainEditor.Editing;

/// <summary>
/// Which side of a prefab is its front: the one list the arrow under a piece being placed, the generated dungeons and
/// Claude's tools read. A front is a turn in whole degrees, clockwise seen from above, from the prefab's own +z: a
/// piece turned to a yaw has its front at that yaw plus its front (0 faces north, 90 east).
/// It is known in three ways, the first that says something being used: the list looked at by hand
/// (<see cref="ByHand"/>), what an add-on's manifest says of its prefab ("front"), and the game's and the mods' files,
/// where a seat or a machine tells it (GameData's "piece-fronts"). A prefab with no front (a round table, a pot) or
/// whose front cannot be told has none here: null.
/// </summary>
public static class PieceFronts
{
    /// <summary>The fronts read from the files, by prefab name; swapped in whole.</summary>
    private static volatile Dictionary<string, int> _read = [];

    /// <summary>
    /// The prefabs looked at by hand, drawn from their four sides: those whose files do not tell their front, or tell it
    /// wrong. The front of a chest is the side of its lock, of a station the side one stands at, of a stand or a statue
    /// the side it shows, of a bed its foot, of a wagon or a ship the way it goes.
    /// </summary>
    private static readonly (int Yaw, string[] Prefabs)[] ByHand =
    [
        (0, [
            // Crafting stations and what stands beside them.
            "piece_workbench", "piece_workbench_ext2", "prop_piece_workbench_ext2", "piece_workbench_ext4", "prop_piece_workbench_ext4",
            "forge", "forge_ext6", "blackforge", "blackforge_ext2_vise", "blackforge_ext5_apron", "piece_artisanstation",
            "piece_magetable", "piece_magetable_ext3", "piece_magetable_ext4", "cauldron_ext4_pots", "cauldron_ext6_rollingpins",
            "prop_cauldron_ext6_rollingpins", "cauldron_ext7_smoker", "incinerator",
            // Chests with their lock on +z.
            "piece_chest_wood", "piece_chest", "piece_chest_private", "piece_chest_blackmetal", "piece_chest_treasure", "piece_chest_grausten",
            "loot_chest_wood", "shipwreck_karve_chest", "TreasureChest_blackforest", "TreasureChest_deepnorth_village", "TreasureChest_dvergrtower",
            "TreasureChest_heath", "TreasureChest_heath_hildir", "TreasureChest_meadows", "TreasureChest_meadows_01", "TreasureChest_meadows_02",
            "TreasureChest_meadows_buried", "TreasureChest_meadows_combat", "TreasureChest_memorial_buried", "TreasureChest_mountains",
            "TreasureChest_swamp", "dvergrprops_barrel", "dvergrprops_crate_long",
            // Beds (their foot) and the seats no script tells.
            "bed", "piece_bed02", "prop_bed02", "ashwood_bed", "prop_ashwood_bed", "goblin_bed", "dvergrprops_bed", "dvergrprops_chair",
            "mountainkit_chair", "prop_piece_chair03",
            // Stands.
            "ArmorStand", "ArmorStand_Male", "ArmorStand_Female", "itemstand", "prop_itemstand", "prop_itemstand_TrophyDraugrElite",
            "prop_itemstand_TrophyGoblinBrute", "prop_itemstand_TrophyGoblinShaman", "prop_itemstand_TrophyGreydwarf",
            "prop_itemstand_TrophyGreydwarfBrute", "prop_itemstand_TrophySeekerBrute", "piece_TrainingDummy", "piece_ArcheryTarget",
            // Wards, portals (the side one comes out on), weapons and wagons.
            "guard_stone", "dverger_guardstone", "portal_wood", "portal_stone", "piece_turret", "fuling_turret", "piece_Charred_Balista",
            "BatteringRam", "Catapult", "Cart", "VikingShip_Ashlands",
            // Statues, faces and ornaments.
            "StatueCorgi", "StatueDeer", "StatueHare", "StatueFreya", "StatueFreya_broken_left", "StatueFreya_broken_right",
            "StatueThor", "StatueThor_broken_bottom", "StatueThor_broken_top", "goblin_totempole", "Morkhalla_StatuePieceFace",
            "Morkhalla_StatuePieceTorso", "blackmarble_head01", "blackmarble_head02", "blackmarble_head_big01", "blackmarble_head_big02",
            "darkwood_raven", "darkwood_wolf", "wood_dragon1", "piece_jackoturnip", "piece_hoodedlantern", "piece_birdnest", "Placeable_HardRock",
        ]),
        (90, ["piece_walltorch"]),
        (180, [
            // Chests with their lock on -z, and wardrobes.
            "piece_chest_warderobe", "prop_chest_warderobe", "crypt_skeleton_chest", "stonechest", "loot_chest_stone", "TreasureChest_dvergrtown",
            "TreasureChest_fCrypt", "TreasureChest_forestcrypt", "TreasureChest_forestcrypt_hildir", "TreasureChest_mountaincave",
            "TreasureChest_mountaincave_hildir", "TreasureChest_plains_stone", "TreasureChest_plainsfortress_hildir", "TreasureChest_sunkencrypt",
            "TreasureChest_trollcave",
            // The barber's chair; a shelf stands out from its place, which is at the wall behind it.
            "piece_barber", "dvergrprops_shelf",
            // Written stones, and the statue that looks back.
            "StatueEvil", "GraveStone_Broken_World", "GraveStone_Broken_CharredTwitcherNest", "MemorialStone_Small", "MemorialStone_Medium",
            "MemorialStone_Large",
        ]),
        // Wall lanterns (the plate is on the other side) and Hildir's chests, which are longer than wide.
        (270, ["piece_dvergr_lantern", "dvergrprops_lantern", "piece_xmascrown", "chest_hildir1", "chest_hildir2", "chest_hildir3"]),
    ];

    /// <summary><see cref="ByHand"/>, by prefab name.</summary>
    private static readonly Dictionary<string, int> Hand =
        ByHand.SelectMany(g => g.Prefabs.Select(p => (Prefab: p, g.Yaw))).ToDictionary(x => x.Prefab, x => x.Yaw, StringComparer.Ordinal);

    /// <summary>The prefabs of the list looked at by hand.</summary>
    internal static IReadOnlyCollection<string> Looked => Hand.Keys;

    /// <summary>
    /// Takes the fronts read from the game's and the mods' files (GameData): {prefab: degrees}.
    /// </summary>
    /// <exception cref="JsonException">The text is not JSON.</exception>
    public static void Use(string json)
    {
        using var doc = JsonDocument.Parse(json);
        _read = doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32(), StringComparer.Ordinal);
    }

    /// <summary>
    /// A prefab's front: degrees clockwise from its own +z, seen from above (0 to 359); null when it has none or it is
    /// not known.
    /// </summary>
    public static int? Of(string prefab) =>
        Hand.TryGetValue(prefab, out int hand) ? hand
        : ModManifests.PrefabOf(prefab)?.Front is { } told ? told
        : _read.TryGetValue(prefab, out int read) ? read : null;
}
