using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>What the prefabs stop a walker with (see <see cref="DungeonSolids"/>): the game's and the mods' own.</summary>
internal sealed partial class BundleModels
{
    /// <summary>A prefab's solid shape, read as its model is (rooms and locations without their saved objects); null: none.</summary>
    public DungeonSolids.Shape? Solids(string name)
    {
        bool room = Editing.Dungeons.RoomOf(name) != null || _game.KindOf(name) is { Location: true };
        return DungeonSolids.Of(_game.LoadSolids(name, room) ?? _mods.Value?.LoadSolids(name, room: false));
    }
}
