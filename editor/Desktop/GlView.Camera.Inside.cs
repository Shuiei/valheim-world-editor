using System.Numerics;

namespace TerrainEditor.Desktop;

// Walking inside a dungeon: the walker's eyes are the camera. Everywhere else, Walk goes over the ground
// (GlView.Camera.cs).
public sealed partial class GlView
{
    /// <summary>Walking inside a dungeon.</summary>
    internal DungeonWalk DungeonWalk { get; }

    /// <summary>
    /// Where walking starts in the dungeon the view was taken into (where a player arrives in it, and the way they
    /// face), and where the view was put then: while it is still there, F starts at the entrance.
    /// </summary>
    private (Vector3 Arrival, Vector3 Facing, Vector3 Target)? _wayIn;

    /// <summary>The camera walks inside a dungeon now. Under the camera lock.</summary>
    private bool WalksInside => _eye == EyeMode.Walk && _eyePos.Y > InteriorHeight && !DungeonWalk.NoFloor && Models != null;

    /// <summary>
    /// How near things are drawn, and how far, in metres: half a metre and all there is; walking in a dungeon a tenth,
    /// or the walls would open up before the walker is stopped by them, and only as far as a dungeon goes.
    /// </summary>
    private (float Near, float Far) Depths()
    {
        lock (_camLock)
        {
            return WalksInside ? (0.1f, 1500f) : (0.5f, 6000f);
        }
    }

    /// <summary>The view was taken into a dungeon: walking in it starts where a player arrives.</summary>
    /// <param name="arrival">Where a player arrives in it, in world metres.</param>
    /// <param name="facing">The way they face.</param>
    internal void ArriveAt(Vector3 arrival, Vector3 facing)
    {
        lock (_camLock)
        {
            _wayIn = (arrival, facing, _target);
        }
    }

    /// <summary>
    /// Whether F walks inside a dungeon now, and where the eyes are, in world metres (the point looked at in the usual
    /// view).
    /// </summary>
    internal (bool Inside, Vector3 At) InDungeon
    {
        get
        {
            if (Scene is not { } s)
            {
                return (false, Vector3.Zero);
            }
            lock (_camLock)
            {
                var at = _eye == EyeMode.Orbit ? _target : _eyePos;
                return (at.Y > InteriorHeight, ToWorld(s, at));
            }
        }
    }

    /// <summary>Back to the usual view, the way F comes back to it, when walking or flying: something else moves the view.</summary>
    internal void StopWalking()
    {
        while (Eye != EyeMode.Orbit)
        {
            CycleEye();
        }
    }

    /// <summary>
    /// Walking starts from the usual view high over the ground: at the dungeon's entrance while the view is where it was
    /// put in it, else on the floor under the middle of the view; the entrance when there is none there. Under the
    /// camera lock.
    /// </summary>
    /// <param name="s">The area.</param>
    private void StartInside(WorldScene s)
    {
        var middle = ToWorld(s, _target);
        List<Vector3> starts = [middle];
        if (_wayIn is var (arrival, facing, target) && SameDungeon(arrival, middle))
        {
            if (target == _target)
            {
                starts.Insert(0, arrival);
                _yaw = MathF.Atan2(-facing.X, facing.Z);
            }
            else
            {
                starts.Add(arrival);
            }
        }
        DungeonWalk.Start(starts);
        _eyePos = ToView(s, starts[0] + new Vector3(0, DungeonWalk.Eyes, 0));
    }

    /// <summary>Two places near enough to be in the same dungeon.</summary>
    private static bool SameDungeon(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z)) < 64;

    /// <summary>
    /// The walker's moment: the way the keys say, turned with the view; the eyes follow its feet, smoothly up and down
    /// steps. Under the camera lock.
    /// </summary>
    /// <param name="d">The keys' direction: X right, Z back.</param>
    /// <param name="jump">Space held.</param>
    /// <param name="fast">Shift held.</param>
    /// <param name="dt">The seconds passed (at most 0.1).</param>
    /// <returns>Whether the camera moved.</returns>
    private bool WalkInside(Vector3 d, bool jump, bool fast, float dt)
    {
        if (Scene is not { } s || Models is not { } models)
        {
            return false;
        }
        float c = MathF.Cos(_yaw), sn = MathF.Sin(_yaw);
        // The view's z is the world's mirrored.
        var way = new Vector3(d.X * c + d.Z * sn, 0, d.X * sn - d.Z * c);
        bool stood = DungeonWalk.Feet != null;
        bool moved = DungeonWalk.Step(s, models, way, fast, jump, dt);
        if (DungeonWalk.Feet is not { } feet)
        {
            return moved;
        }
        var eyes = ToView(s, feet + new Vector3(0, DungeonWalk.Eyes, 0));
        float off = eyes.Y - _eyePos.Y;
        if (stood && MathF.Abs(off) is > 0.005f and < 2)
        {
            eyes.Y = _eyePos.Y + off * MathF.Min(1, dt * 15);
            moved = true;
        }
        _eyePos = eyes;
        return moved;
    }

    /// <summary>A place in view space, in world metres.</summary>
    private static Vector3 ToWorld(WorldScene s, Vector3 v) => new(v.X + s.Cx, v.Y, s.Cz - v.Z);
}
