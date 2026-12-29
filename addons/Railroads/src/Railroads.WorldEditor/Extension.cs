using ValheimWorldEditor.Sdk;

[assembly: WorldEditorExtension(typeof(Railroads.WorldEditor.Extension))]

namespace Railroads.WorldEditor;

/// <summary>The add-on's entry: registers what it adds to the editor for Railroads.</summary>
public sealed class Extension : IWorldEditorExtension
{
    /// <inheritdoc/>
    public void Register(IExtensionRegistry registry)
    {
        var models = new ModelLibrary(registry.Host, registry.Log);
        bool known = Version.TryParse(registry.EditorVersion, out var editor);
        bool materials = known && editor >= RailMesh.FirstWithMaterials;
        foreach (var piece in RailroadsMod.Pieces)
        {
            registry.AddShapes(new PieceShapes(piece, models, materials), piece.Prefab);
        }
        var lines = new TrackLines();
        foreach (string key in new[] { RailroadsMod.Keys.Line, RailroadsMod.Keys.Trail, RailroadsMod.Keys.Lead, RailroadsMod.Keys.Route, RailroadsMod.Keys.After })
        {
            registry.AddDecoder(key, lines);
        }
        var ids = new ObjectIds();
        registry.AddDecoder(RailroadsMod.Keys.Wagons, ids);
        registry.AddDecoder(RailroadsMod.Keys.Front, ids);
        registry.AddDecoder(RailroadsMod.Keys.Self, ids);
        registry.AddDecoder(RailroadsMod.Keys.Flips, ids);
        registry.AddDecoder(RailroadsMod.Keys.Legs, new TripLegs());
        registry.AddCopyRewriter(new PastedCopies(), PastedCopies.Keys);
        // Editors before 1.119.0 cannot turn a copy back (ICopy.SetTurn).
        bool canTurn = known && editor >= new Version(1, 119, 0);
        registry.AddPlacer(new RailPlacer(models, canTurn), RailPlacer.Prefabs);
        registry.Log($"ready (editor {registry.EditorVersion}, API {registry.ApiVersion})");
    }
}
