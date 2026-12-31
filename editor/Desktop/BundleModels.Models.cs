using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>The models of the prefabs (BundleModels.Models.cs): the game's and the mods' own.</summary>
internal sealed partial class BundleModels
{
    /// <summary>
    /// A prefab's model, its parts placed in the view's space; dungeon rooms and locations are read as rooms (without
    /// their saved objects, drawn as objects of their own); a held model's name (StandLook: "item/stand"...) gives
    /// what a stand draws of the item. Null: none.
    /// </summary>
    public ModelStore.Model? Model(string name)
    {
        if (StandLook.Parse(name) is var (item, use) && item != null)
        {
            return _game.LoadHeld(item, use) is { } held ? ViewModel(name, held.Model) : null;
        }
        bool room = Editing.Dungeons.RoomOf(name) != null || _game.KindOf(name) is { Location: true };
        if (_game.LoadModel(name, room) is { } m)
        {
            return ViewModel(name, m);
        }
        // As the live game reported it, unless it has parts and none of their meshes is in the files.
        if (ModCatalogue.ModelOf(name) is { } reported && ModModel(name, reported) is var told && (told.Parts.Count > 0 || reported.Parts.Count == 0))
        {
            return told;
        }
        // An installed mod's prefab no live game reported: its own model, as its bundle holds it.
        return OwnModel(name, name) ?? OtherModel(name);
    }

    /// <summary>
    /// The model of the prefab a manifest says this one is drawn as ("model"), for one nothing is found of under its own
    /// name: the game's, else a mod's. Null when no manifest says, or there is none so named.
    /// </summary>
    private ModelStore.Model? OtherModel(string name) => ModManifests.PrefabOf(name)?.Model is not { } other ? null
        : _game.LoadModel(other, room: false) is { } m ? ViewModel(name, m) : OwnModel(name, other);

    /// <summary>The model the mods' bundles hold under a prefab's name; null when they have none.</summary>
    /// <param name="name">The prefab it is the model of.</param>
    /// <param name="prefab">The name it is looked up by.</param>
    private ModelStore.Model? OwnModel(string name, string prefab) =>
        _mods.Value is { } mods && mods.LoadModel(prefab, room: false) is { } own ? ViewModel(name, own, mods) : null;

    /// <summary>A model's parts placed in the view's space.</summary>
    /// <param name="name">The prefab name.</param>
    /// <param name="m">Its model, as a bundles' reader read it.</param>
    /// <param name="mods">The mods' bundles when it is of one of them (their placeholders are then the game's own meshes
    /// and materials); null: of the game's.</param>
    private ModelStore.Model ViewModel(string name, GameBundles.Model m, GameBundles? mods = null)
    {
        string Id(AssetsTools.NET.Extra.AssetClassID kind, GameBundles.Where at) =>
            GameBundles.BuiltInName(at) is { } own ? Primitive + own : mods == null ? at.Key : Real(mods, kind, at) ?? Mod + at.Key;
        // A plain shape with an effect or a decal on it is left out.
        bool Seen(GameBundles.Part p) => GameBundles.BuiltInName(p.Mesh) == null || p.Material is not { } at || (mods ?? _game).LoadMaterial(at) is not { } mat
            || !Effect(mat.Shader) && !Decal(mat);
        var parts = m.Parts.Where(Seen).Select(p => new ModelStore.Part(Id(AssetsTools.NET.Extra.AssetClassID.Mesh, p.Mesh), p.Sub,
            p.Material is { } mat ? Id(AssetsTools.NET.Extra.AssetClassID.Material, mat) : "", ViewMatrix(p.Matrix))).ToList();
        return new ModelStore.Model(name, parts, new Vector3(m.RootScale[0], m.RootScale[1], m.RootScale[2])) { Lamps = [.. m.Lights.Select(Lamps.Of)] };
    }

    /// <summary>
    /// A mod prefab's model as the game reported it: each part's mesh found by name (of those so named, the one with
    /// the vertex count the game had, else the first), in the mods' bundles first, and its material by name, in the
    /// mesh's bundle first; parts whose mesh is nowhere (made while the game runs) are left out.
    /// </summary>
    private ModelStore.Model ModModel(string name, ModCatalogue.Model reported)
    {
        var mods = _mods.Value;
        var parts = new List<ModelStore.Part>();
        foreach (var p in reported.Parts)
        {
            if (FindMesh(mods, p) is not { } mesh)
            {
                continue;
            }
            string near = mesh.Id.Contains(':', StringComparison.Ordinal) ? mesh.Id[..mesh.Id.LastIndexOf(':')] : "";
            string material = p.Material is { } mat && FindMaterial(mods, mat, near) is { } found ? found : "";
            parts.Add(new ModelStore.Part(mesh.Id, p.Sub, material, ViewMatrix(p.Matrix)));
        }
        return new ModelStore.Model(name, parts, new Vector3(reported.RootScale[0], reported.RootScale[1], reported.RootScale[2]));
    }
}
