using Avalonia.OpenGL.Controls;
using Avalonia.Threading;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

/// <summary>
/// The world's player-built pieces, ruins and portals, read in the background and kept for the map's buildings.
/// </summary>
public sealed partial class MapView : OpenGlControlBase, IDisposable
{
    /// <summary>Counts the pieces' reads started: only the latest one's result is shown.</summary>
    private long _piecesTurn;

    /// <summary>
    /// The saved objects the map leaves out: the deleted ones, but for those with a new object of the same kind exactly
    /// where they stood (their data was changed, or such a change undone: the building is still there).
    /// </summary>
    /// <param name="world">The world.</param>
    /// <param name="edits">Its edits.</param>
    internal static HashSet<int> Gone(Save.WorldSave world, EditStore edits)
    {
        var gone = edits.Deleted;
        var there = edits.Added.Select(n => (n.Prefab, n.Position)).ToHashSet();
        gone.RemoveWhere(id => id < world.ObjectRefs.Count && there.Contains((world.ObjectRefs[id].Prefab, world.ObjectRefs[id].Position)));
        return gone;
    }

    /// <summary>
    /// Reads the world's player-built pieces in the background (deleted ones left out); dropped if another world is
    /// shown or another read started meanwhile; a failure is logged.
    /// </summary>
    private void ReadPieces()
    {
        var s = _session;
        if (s == null)
        {
            return;
        }
        var world = s.World;
        var deleted = Gone(s.World, s.Edits);
        // Two reads can run at once (a refresh while one runs): only the latest is shown, else an older one finishing
        // last would bring back pieces deleted since.
        long turn = ++_piecesTurn;
        Task.Run(() =>
        {
            float[] data, ruins;
            bool[] joined;
            (bool Ruin, int Index)[] order;
            try
            {
                data = PieceCatalog.Encode(world, deleted);
                (ruins, joined) = PieceCatalog.EncodeRuins(world, deleted);
                const int S = PieceCatalog.Stride;
                // Lower pieces first so roofs end up on top, like looking down from above.
                order = [.. Enumerable.Range(0, data.Length / S).Select(i => (Ruin: false, Index: i))
                    .Concat(Enumerable.Range(0, ruins.Length / S).Select(i => (Ruin: true, Index: i)))
                    .OrderBy(e => (e.Ruin ? ruins : data)[e.Index * S + 8])];
            }
            catch (Exception ex)
            {
                // Logged: the map shows the buildings it had (none on a first read).
                Log.Caught(ex, "reading the buildings shown on the map");
                return;
            }
            // A portal read that fails (a chunk file missing or locked) keeps the pieces read, and says why.
            PortalMap.Result? portals = null;
            string? portalsError = null;
            try
            {
                portals = PortalMap.Find(world, s.Edits);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Caught(ex, "reading the portals shown on the map");
                portalsError = ex.Message;
            }
            Dispatcher.UIThread.Post(() =>
            {
                if (_session != s || _piecesTurn != turn)
                {
                    return;
                }
                _pieceOrder = order;
                _ruins = ruins;
                _ruinJoined = joined;
                _pieces = data;
                _buildingsKey = default;
                _portals = portals;
                PortalsError = portalsError;
                PiecesRead?.Invoke();
                PortalsRead?.Invoke();
                RequestNextFrameRendering();
            });
        });
    }
}
