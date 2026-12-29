using System.Numerics;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;

namespace TerrainEditor.Desktop;

// The camera as a bookmark keeps it, and put back on one.
public sealed partial class GlView
{
    /// <summary>Walk and Fly: how far ahead of the eyes the place kept is, in metres.</summary>
    private const float KeptAhead = 20;

    /// <summary>The view of a place kept without a camera: closer than the start's, to see what stands there.</summary>
    private const float PlaceDistance = 60;

    /// <summary>
    /// What the camera looks at, as a bookmark without a name yet: its target, or, walking or flying, the point ahead of
    /// the eyes, so the view kept is the one seen. Null when no area is open.
    /// </summary>
    internal Bookmark? KeptView()
    {
        if (Scene is not { } s)
        {
            return null;
        }
        lock (_camLock)
        {
            var (at, distance) = _eye == EyeMode.Orbit ? (_target, _distance) : (_eyePos + Forward * KeptAhead, KeptAhead);
            return new Bookmark("", at.X + s.Cx, at.Y, -at.Z + s.Cz, new(_yaw, _pitch, distance));
        }
    }

    /// <summary>
    /// The camera on a bookmark, turning around it: as it was kept, or from the start's angle, on the ground, when it was
    /// kept from the map (at its height when that is a dungeon's, up over the world).
    /// </summary>
    internal void LookAt(Bookmark b)
    {
        if (b.View is { } view)
        {
            WorldCamera = (view.Yaw, Math.Clamp(view.Pitch, -1.55f, 1.55f), Math.Clamp(view.Distance, 3, 3000), new Vector3(b.X, b.Y ?? 0, b.Z));
        }
        else
        {
            Orbit(b.X, b.Z, StartYaw * 180 / MathF.PI, StartPitch * 180 / MathF.PI, PlaceDistance, b.Y > InteriorHeight ? b.Y : null);
        }
        TurnAroundTarget();
    }
}
