using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

/// <summary>
/// Walking inside a dungeon (F, high over the ground): the walker, and the walls, floors and objects near it, gathered
/// on a worker and gathered again as it moves on or the area is edited. Until the first are there, the walker waits.
/// </summary>
/// <param name="ready">Called on the worker when what was gathered is there: the view draws again.</param>
internal sealed class DungeonWalk(Action ready)
{
    /// <summary>How far around the walker the solids are gathered, and how far it goes before they are gathered again, in metres.</summary>
    internal const float Reach = 80, Again = 30;
    /// <summary>The eyes over the feet, in metres: under the top of the head, so a low ceiling is not looked through.</summary>
    internal const float Eyes = 1.6f;
    /// <summary>How fast a player walks and runs, in metres a second.</summary>
    private const float Walking = 4, Running = 7;

    /// <summary>What was gathered: for which area, as it was then, around which place.</summary>
    /// <param name="Scene">The area.</param>
    /// <param name="At">Its state (see <see cref="SceneReads{T}.Now"/>).</param>
    /// <param name="Middle">The place, in world metres.</param>
    /// <param name="Solids">The solids; null: they could not be gathered (logged).</param>
    private sealed record Gathered(WorldScene Scene, (int Version, int Generation, int Count) At, Vector3 Middle, WalkSolids? Solids);

    /// <summary>What was gathered last.</summary>
    private volatile Gathered? _near;
    /// <summary>The gathering under way; null: none.</summary>
    private Task? _gathering;
    /// <summary>The places to put the walker down at, the first that has a floor; empty once it stands.</summary>
    private IReadOnlyList<Vector3> _starts = [];
    /// <summary>The walker; null until it is put down.</summary>
    private Walker.State? _walker;

    /// <summary>For tests: the gathering under way (done when none is).</summary>
    internal Task Pending => _gathering ?? Task.CompletedTask;

    /// <summary>The walker's feet, in world metres; null while it waits to be put down.</summary>
    internal Vector3? Feet => _walker?.Feet;

    /// <summary>There is no floor at any of the places it was to start from: it is not walking.</summary>
    internal bool NoFloor { get; private set; }

    /// <summary>Starts walking.</summary>
    /// <param name="starts">Where to put the walker down, in world metres: the first of these with a floor.</param>
    internal void Start(IReadOnlyList<Vector3> starts)
    {
        _starts = starts;
        _walker = null;
        NoFloor = starts.Count == 0;
    }

    /// <summary>Moves the walker for a moment (each frame, with or without a key held).</summary>
    /// <param name="s">The area.</param>
    /// <param name="models">The game's models, whose solid shapes stop it.</param>
    /// <param name="way">The way it goes, flat, in the world; zero: it stands.</param>
    /// <param name="fast">It runs.</param>
    /// <param name="jump">It jumps.</param>
    /// <param name="dt">For how long, in seconds.</param>
    /// <returns>Whether it moved.</returns>
    internal bool Step(WorldScene s, ModelStore models, Vector3 way, bool fast, bool jump, float dt)
    {
        var at = _walker?.Feet ?? _starts[0];
        if (Near(s, models, at) is not { } solids)
        {
            return false;
        }
        if (_walker is not { } w)
        {
            _walker = _starts.Select(p => Walker.Place(solids, p)).FirstOrDefault(p => p != null);
            NoFloor = _walker == null;
            return true;
        }
        float speed = fast ? Running : Walking;
        var next = Walker.Step(solids, w, way == Vector3.Zero ? way : Vector3.Normalize(way) * speed * dt, dt, jump);
        _walker = next;
        return next != w;
    }

    /// <summary>
    /// The solids around a place: those gathered last, while they still reach around it. New ones are asked for when the
    /// area changed or the place is far from where they were gathered.
    /// </summary>
    private WalkSolids? Near(WorldScene s, ModelStore models, Vector3 at)
    {
        var now = SceneReads<object>.Now(s);
        var had = _near;
        float far = had?.Scene == s ? Farthest(at - had.Middle) : float.MaxValue;
        if ((had?.At != now || far > Again) && _gathering is not { IsCompleted: false })
        {
            _gathering = Task.Run(() => Gather(s, models, now, at));
        }
        return far < Reach - 10 ? had!.Solids ?? new WalkSolids([]) : null;
    }

    /// <summary>The longest of a vector's three sides.</summary>
    private static float Farthest(Vector3 v) => MathF.Max(MathF.Abs(v.X), MathF.Max(MathF.Abs(v.Y), MathF.Abs(v.Z)));

    /// <summary>Gathers the solids around a place, on a worker.</summary>
    private void Gather(WorldScene s, ModelStore models, (int Version, int Generation, int Count) now, Vector3 at)
    {
        try
        {
            _near = new Gathered(s, now, at, DungeonSolids.Build(Shapes(s, models), at, Reach));
        }
        catch (Exception e)
        {
            // Kept as nothing for this state: a read failing the same way is not started again on every frame.
            Log.Caught(e, "gathering what stops a walker in a dungeon (the view slides through it instead)");
            _near = new Gathered(s, now, at, _near is { } had && had.Scene == s ? had.Solids : null);
        }
        ready();
    }

    /// <summary>
    /// The solid shapes of an area's dungeons: their rooms, the parts of their locations up there (a troll cave is all
    /// of that) and the objects that do not let a player through.
    /// </summary>
    internal static IEnumerable<DungeonSolids.Placed> Shapes(WorldScene s, ModelStore models)
    {
        foreach (var room in DungeonRooms.Of(s).SelectMany(d => d.Rooms))
        {
            if (Dungeons.RoomOf(room.Hash) is not { } r)
            {
                continue;
            }
            // No colliders known (another add-on's room): as it is drawn.
            var shape = models.LoadSolids(r.Name) is { Corners.Length: > 0 } known ? known : new DungeonSolids.Shape(RoomSurfaces.Drawn(models, room.Hash), Vector3.One, false);
            yield return new(shape, room.Position, room.Rotation, Vector3.One);
        }
        foreach (var l in LocationParts.Of(s))
        {
            if (models.NameOf(l.Location) is { } name && models.LoadSolids(name) is { Corners.Length: > 0 } shape)
            {
                yield return new(shape, l.Position, BlueprintFormats.FromEuler(l.Rotation), shape.RootScale);
            }
        }
        WorldScene.Thing[] things;
        lock (s.Things)
        {
            things = [.. s.Things.Where(t => !t.Gone && t.Position.Y > GlView.InteriorHeight)];
        }
        foreach (var t in things)
        {
            if (models.NameOf(t.Prefab) is { } name && models.LoadSolids(name) is { Corners.Length: > 0 } shape && !DungeonSolids.LetsThrough(name, shape))
            {
                yield return new(shape, t.Position, BlueprintFormats.FromEuler(t.Rotation), t.Scale > 0 ? new Vector3(t.Scale) : shape.RootScale);
            }
        }
    }
}
