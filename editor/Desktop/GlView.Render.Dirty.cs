using Avalonia.Threading;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// What changed since the last frame, built again before it is drawn: the shapes, the groups and the overlays.
public sealed partial class GlView
{
    /// <summary>
    /// Builds again the shapes, the groups that changed (once their models are ready), and the overlays that lie on
    /// the ground. Ground that changed moves the overlays lying on it (zone borders, rings): built again then too, a
    /// few times a second at most while a brush stroke goes on.
    /// </summary>
    /// <param name="s">The area shown.</param>
    /// <param name="now">The view's clock, in milliseconds.</param>
    private void RebuildDirty(WorldScene s, long now)
    {
        // Before the groups: whether a thing of theirs gets a stand-in box, and how large its box is, is told by its shapes.
        UploadShapeTextures();
        _shapeLooks.Use(Models);
        if (_shapesDirty || _shapesGeneration != ModExtensions.Generation || _shapesLooks != _shapeLooks.Version)
        {
            RebuildShapes(s);
        }
        Group[] dirty;
        lock (_dirtyGroups)
        {
            dirty = [.. _dirtyGroups.Where(g => g.Ready)];
            _dirtyGroups.ExceptWith(dirty);
        }
        foreach (var g in dirty)
        {
            Rebuild(s, g);
        }
        if (_overlaysDirty && _terrainVao != 0 && (!_overlaysGroundOnly || now - _overlaysBuiltAt >= 200))
        {
            _overlaysDirty = _overlaysGroundOnly = false;
            _overlaysBuiltAt = now;
            Overlays.Built o;
            lock (s.Things)
            {
                o = Overlays.Build(s, s.Modifiers, i => NameOf(s.Things[i].Prefab));
            }
            UploadOverlays(o);
            Dispatcher.UIThread.Post(() => OverlaysBuilt?.Invoke(o));
        }
        else if (_overlaysDirty)
        {
            // Waiting for the 200 ms: another frame then.
            RequestNextFrameRendering();
        }
    }
}
