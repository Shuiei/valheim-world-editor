using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>What the prefabs stop a walker with (see <see cref="DungeonSolids"/>): the game's and the mods' own.</summary>
internal sealed partial class BundleModels
{
    /// <summary>A prefab's solid shape, read as its model is (rooms and locations without their saved objects); null: none.</summary>
    public DungeonSolids.Shape? Solids(string name)
    {
        bool room = Editing.Dungeons.RoomOf(name) != null || _game.KindOf(name) is { Location: true };
        var solids = _game.LoadSolids(name, room) ?? _mods.Value?.LoadSolids(name, room: false);
        if (solids == null && ModManifests.PrefabOf(name)?.Model is { } other)
        {
            // Drawn as another prefab (see OtherModel): solid as it.
            solids = _game.LoadSolids(other, room: false) ?? _mods.Value?.LoadSolids(other, room: false);
        }
        return DungeonSolids.Of(solids);
    }
}
