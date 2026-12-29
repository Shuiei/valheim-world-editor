using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace WorldEditor.Tests;

/// <summary>
/// The test world with an edit store, objects added to it with the data a test needs, and the bulk edits made as the
/// editor makes them (without a history); deleted when disposed.
/// </summary>
public sealed class BulkWorld : IDisposable
{
    private readonly TempWorld _files = new();
    private int _next = -1;

    public WorldSave World { get; }
    public EditStore Edits { get; }

    /// <summary>A place inside the world, where its first birch stands.</summary>
    public Vector3 Here { get; }

    public BulkWorld()
    {
        World = _files.Load();
        Edits = new EditStore(World);
        Here = World.Objects.First(o => o.Prefab == Fixtures.Hash("Beech1")).Position;
    }

    /// <summary>
    /// Adds an object of this kind with the data given, some metres from <see cref="Here"/> or at a place given; its id.
    /// </summary>
    public int Add(string prefab, Action<ZdoData>? data = null, Vector3? at = null)
    {
        int id = _next--;
        var z = new ZdoData { Prefab = Fixtures.Hash(prefab), Position = at ?? Here + new Vector3(-id, 0, 0) };
        data?.Invoke(z);
        Edits.AddObjects([new NewObject(id, z.Prefab, z.Position, z.Rotation, 0, Fresh: false, Raw: z.Serialize())]);
        return id;
    }

    /// <summary>
    /// Adds a wooden chest holding these stacks; its id.
    /// </summary>
    public int AddChest(params (string Item, int Stack)[] items) => Add("piece_chest_wood", z =>
    {
        var inv = new InventoryData();
        for (int i = 0; i < items.Length; i++)
        {
            inv.Items.Add(new InventoryData.Item { Prefab = Fixtures.Hash(items[i].Item), Stack = items[i].Stack, X = i });
        }
        z.SetBytes(ObjectData.ItemsKey, inv.Write());
    });

    /// <summary>
    /// The changed copy a plan puts in the place of an object, read.
    /// </summary>
    public ZdoData Copy(BulkPlan plan, int id) => ZdoData.Parse(World.NewObjectBytes(plan.Add.Single(n => n.Remakes == id), World.SourceReader())!);

    /// <summary>
    /// The items a plan leaves in a chest, by name with how many.
    /// </summary>
    public List<(string Item, int Stack)> Items(BulkPlan plan, int id) =>
        [.. InventoryData.Read(Copy(plan, id).GetBytes(ObjectData.ItemsKey)!).Items.Select(i => (TerrainEditor.Terrain.PrefabCatalog.NameOf(i.Prefab)!, i.Stack))];

    /// <summary>
    /// The change worked out for these objects of the saved world.
    /// </summary>
    public BulkPlan Edit(BulkEdits.Change change, params int[] ids) => BulkEdits.Edit(World, Edits, null, ids, change);

    public void Dispose() => _files.Dispose();
}
