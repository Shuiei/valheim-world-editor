using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

public sealed partial class PlaceInput
{
    /// <summary>Commits the placements a brush stroke made (the click's, or the drag's), as one undo step, and says so.</summary>
    /// <param name="session">The edit session the placements are committed to.</param>
    /// <param name="s">The finished stroke.</param>
    private void EndPlace(EditSession session, Stroke s)
    {
        // Building: a drag lays the row it showed (a drag back to the start, the one piece).
        var list = !s.Dragging ? s.Stamp : !Tool.Building ? s.Added : s.Added.Count > 0 ? s.Added : s.Stamp;
        var mirrored = MirrorsOf(list);
        if (list.Count > 0)
        {
            var names = list.Select(o => o.Name).Distinct().ToList();
            Commit(session, [.. list, .. mirrored.Placed], Lang.T("place.undo.placed", list.Count + mirrored.Placed.Count, string.Join(", ", names.Take(3))));
            Placed?.Invoke(names);
        }
        // Nothing fitted (a forest already full, the mask): no step, so nothing for Ctrl+Z to take back either.
        Message?.Invoke((list.Count == 0 ? Said.Of("place.msg.nothingPlaced")
            : Tool.Building && list.Count > 1 ? Said.Of("place.msg.builtRow", list.Count, PieceCost.PieceName(list[0].Name))
            : Tool.Building ? Built(string.Join(", ", list.Select(o => PieceCost.PieceName(o.Name)).Distinct()), Tool.Snapped)
            : Said.Of("place.msg.placedSave", list.Count)) + Told(list, mirrored));
    }

    /// <summary>What the status bar adds about the mirror pieces put down (nothing but while building with symmetry).</summary>
    /// <param name="list">The pieces put down.</param>
    /// <param name="mirrored">Their mirror pieces.</param>
    private Said Told(List<PlaceTool.Placement> list, SymmetryTool.Mirrored mirrored) =>
        Tool.Building ? _view.Symmetry.Told(list.Select(o => o.Name), mirrored) : Said.Empty;

    /// <summary>What the status bar says when pieces were built: what, and what they snapped to.</summary>
    /// <param name="pieces">The pieces' names, joined.</param>
    /// <param name="snapped">What the last piece snapped to, if anything.</param>
    internal static Said Built(string pieces, (PlaceTool.SnapWays Way, string Name)? snapped)
    {
        return snapped switch
        {
            null => Said.Of("place.msg.built", pieces),
            { Way: PlaceTool.SnapWays.OnTop } s => Said.Of("place.msg.builtOnTop", pieces, s.Name),
            { Way: PlaceTool.SnapWays.Beside } s => Said.Of("place.msg.builtBeside", pieces, s.Name),
            { } s => Said.Of("place.msg.builtSnapped", pieces, s.Name),
        };
    }

    /// <summary>
    /// Commits placements as new objects in one undo step; kinds built with a tool go in as player-built pieces.
    /// </summary>
    internal static void Commit(EditSession session, List<PlaceTool.Placement> list, string label)
    {
        var adds = list.Select(o =>
        {
            int prefab = StableHash.Of(o.Name);
            return (new NewObject(0, prefab, o.Position, o.Rotation, o.Scale), PieceCatalog.Get(prefab)?.Tool != null);
        }).ToList();
        session.Commit(label, null, [], adds);
    }
}
