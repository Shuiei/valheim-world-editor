using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A burial chamber as the game makes one: its entrance on the ground, and 5000 m over it an entrance room, a passage
/// behind it and a second passage a storey up, with chests, mud piles, a spawner, a mushroom and a door. And stand-in
/// models for it, whose floors are all as high as a player arrives.
/// </summary>
internal static class MadeCrypt
{
    /// <summary>The entrance's location.</summary>
    internal static readonly int Entrance = StableHash.Of("Crypt2");

    /// <summary>Where a player arrives, from the entrance's place; and the floor they stand on.</summary>
    internal static readonly Vector3 Arrival = new(0, 4999.1f, 1);
    /// <summary>The height of the stand-in floors, from the entrance's place.</summary>
    internal const float Floor = 4999;
    /// <summary>The filled chest's place, from the entrance's.</summary>
    internal static readonly Vector3 Chest = new(1.5f, Floor, 23);
    /// <summary>The mushroom's place on the upper level, from the entrance's.</summary>
    internal static readonly Vector3 Mushroom = new(20, 5008, 9);

    /// <summary>The rooms of the one whose entrance is here.</summary>
    internal static Dungeons.Placed[] Rooms(Vector3 at) =>
    [
        new(StableHash.Of("forestcrypt_entrance_large"), at + new Vector3(0, 4999.5f, 9), Quaternion.Identity),
        new(StableHash.Of("forestcrypt_Corridor1"), at + new Vector3(0, 4997, 23), Quaternion.Identity),
        new(StableHash.Of("forestcrypt_Corridor1"), at + new Vector3(20, 5009, 9), Quaternion.Identity),
    ];

    /// <summary>An object to add, with these saved bytes (null: nothing but what it is and where).</summary>
    internal static (NewObject Object, bool Piece) Object(string prefab, Vector3 at, byte[]? bytes = null, Vector3 turn = default, bool piece = false) =>
        (new NewObject(0, StableHash.Of(prefab), at, turn, 0, null, false, bytes ?? MadeObjects.Zdo(prefab, at)), piece);

    /// <summary>A location's entrance to add.</summary>
    internal static (NewObject Object, bool Piece) Location(string location, Vector3 at) => Object("LocationProxy", at, MadeObjects.Location(at, StableHash.Of(location)));

    /// <summary>Adds the whole dungeon, its entrance here, in one step of the history.</summary>
    internal static void Add(EditSession s, Vector3 at)
    {
        InventoryData chest = new();
        chest.Items.Add(new InventoryData.Item { Prefab = StableHash.Of("IronScrap"), Stack = 3 });
        var dungeon = at + new Vector3(0, 5000, -1);
        s.Commit("A crypt", null, [],
        [
            Location("Crypt2", at),
            Object("DG_ForestCrypt", dungeon, MadeObjects.Dungeon("DG_ForestCrypt", dungeon, Rooms(at))),
            Object("TreasureChest_forestcrypt", at + Chest, MadeObjects.Zdo("TreasureChest_forestcrypt", at + Chest, z => z.ByteList.Add((ObjectData.ItemsKey, chest.Write())))),
            Object("TreasureChest_forestcrypt", at + new Vector3(-1.5f, Floor, 25)),
            Object("mudpile2", at + new Vector3(0, Floor, 21)),
            Object("mudpile2", at + new Vector3(-4, Floor, 14)),
            Object("dungeon_forestcrypt_door", at + new Vector3(0, Floor, 19)),
            Object("Spawner_Blob", at + new Vector3(-3, Floor, 12)),
            Object("Pickable_Mushroom_yellow", at + Mushroom),
        ]);
    }

    /// <summary>A flat area of 2 × 2 zones at 30 m with the dungeon, its entrance in the first zone's middle.</summary>
    internal static (EditSession Session, Vector3 At) Flat()
    {
        var s = TestScenes.Flat();
        var at = new Vector3(0, 30, 0);
        Add(s, at);
        return (s, at);
    }

    /// <summary>The dungeon's stand-in models.</summary>
    internal static ModelStore Models() => new(new Source());

    /// <summary>
    /// The rooms' floors and the objects as solid boxes; the entrance drawn as a wall 4 m wide and high, 2 m before its
    /// place and 3 m beside its doorway.
    /// </summary>
    private sealed class Source : ModelStore.ISource
    {
        public string? ObjectName(int prefab) => prefab == Entrance ? "Crypt2" : Terrain.PrefabCatalog.NameOf(prefab);

        public ModelStore.Model? Model(string name) => name == "Crypt2" ? new ModelStore.Model(name, [new ModelStore.Part("wall", 0, "x", Matrix4x4.Identity)], Vector3.One) : null;

        public ModelStore.MeshData? Mesh(string id)
        {
            // Stored with z mirrored, as the models are.
            static float[] Vertex(float x, float y) => [x, y, 2, 0, 0, 1, 0, 0];
            return id == "wall" ? new ModelStore.MeshData([.. Vertex(-7, 0), .. Vertex(-3, 0), .. Vertex(-3, 4), .. Vertex(-7, 4)], [[0, 1, 2, 0, 2, 3]]) : null;
        }

        public ModelStore.MaterialData Material(string id) => new(Vector4.One, null, 0, false, new Vector4(1, 1, 0, 0));

        public ModelStore.ImageData? Texture(string id) => null;

        public DungeonSolids.Shape? Solids(string name) => name switch
        {
            "forestcrypt_entrance_large" => new(SolidBoxes.Floor(-6, -10, 6, 10, top: -0.5f), Vector3.One, false),
            "forestcrypt_Corridor1" => new(SolidBoxes.Floor(-2, -4, 2, 4, top: 2), Vector3.One, false),
            "Crypt2" => new(SolidBoxes.Box(new(-7, 0, -2), new(-3, 4, -1)), Vector3.One, false),
            "mudpile2" => new(SolidBoxes.Box(new(-2, 0, -0.5f), new(2, 3, 0.5f)), Vector3.One, true),
            "dungeon_forestcrypt_door" => new(SolidBoxes.Box(new(-2, 0, -0.1f), new(2, 3, 0.1f)), Vector3.One, false),
            "TreasureChest_forestcrypt" => new(SolidBoxes.Box(new(-0.5f, 0, -0.5f), new(0.5f, 1, 0.5f)), Vector3.One, false),
            _ => null,
        };
    }
}
