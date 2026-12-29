using System.Numerics;

namespace TerrainEditor.Editing;

/// <summary>
/// Walking inside a dungeon as a player does: on the floors, up steps and stairs, stopped by walls, falling to the
/// floor below at an edge. Where there is no floor below, the walker stays: nobody falls out of the world.
/// </summary>
public static class Walker
{
    /// <summary>Half a walker's width, in metres.</summary>
    public const float Radius = 0.35f;
    /// <summary>A walker's height, in metres.</summary>
    public const float Height = 1.8f;
    /// <summary>The highest step taken without jumping, in metres.</summary>
    public const float StepUp = 0.5f;
    /// <summary>How fast a jump starts up, in metres a second: a metre high.</summary>
    public const float Jump = 6.3f;
    /// <summary>What a fall gains each second, in metres a second, and the fastest it gets.</summary>
    private const float Gravity = 20f, FastestFall = 30f;
    /// <summary>How deep the walker may stay in a wall before the step is refused, in metres.</summary>
    private const float Slack = 0.02f;
    /// <summary>The heights over the feet the body is tried at: balls of <see cref="Radius"/>, above what is stepped on.</summary>
    private static readonly float[] Body = [StepUp + Radius, (StepUp + Height) / 2f, Height - Radius];
    /// <summary>Where the feet stand, round the middle: a gap narrower than a foot is walked over.</summary>
    private static readonly Vector2[] Feet = [Vector2.Zero, new(0.2f, 0), new(-0.2f, 0), new(0, 0.2f), new(0, -0.2f)];

    /// <summary>A walker.</summary>
    /// <param name="Feet">Where the feet are, in world metres.</param>
    /// <param name="Up">How fast it goes up, in metres a second (falling: less than 0).</param>
    /// <param name="Grounded">It stands on something.</param>
    public readonly record struct State(Vector3 Feet, float Up = 0f, bool Grounded = true);

    /// <summary>How many spots half a metre apart make a place one can walk from.</summary>
    private const int Roomy = 60;
    /// <summary>How far around a place a floor to stand on is looked for, in metres.</summary>
    private const float Around = 8f;

    /// <summary>
    /// A walker put down at a place: on the floor under it, or under the nearest place around it with a floor, room to
    /// stand, and somewhere to go from there (not shut in between rocks).
    /// </summary>
    /// <param name="solids">What stops it.</param>
    /// <param name="at">Where, in world metres: at about the feet's height or above.</param>
    /// <returns>The walker, or null when there is no floor around.</returns>
    public static State? Place(WalkSolids solids, Vector3 at)
    {
        State? best = null;
        int most = 0;
        var been = new HashSet<(int, int, int)>();
        for (float r = 0; r <= Around; r += 0.5f)
        {
            int around = r > 0 ? 12 : 1;
            for (int k = 0; k < around; k++)
            {
                float a = k * MathF.Tau / around;
                var p = at + new Vector3(r * MathF.Cos(a), 0, r * MathF.Sin(a));
                if (Floor(solids, p with { Y = p.Y + StepUp }) is not float y || Depth(solids, p with { Y = y }) > Slack)
                {
                    continue;
                }
                var here = new State(p with { Y = y });
                if (been.Contains(Spot(here.Feet)))
                {
                    continue;
                }
                int room = Reach(solids, here, been);
                if (room > most)
                {
                    (best, most) = (here, room);
                }
                if (room >= Roomy)
                {
                    return best;
                }
            }
        }
        return best;
    }

    /// <summary>The half metre square a walker stands in, and its height to the metre.</summary>
    private static (int X, int Y, int Z) Spot(Vector3 feet) => ((int)MathF.Floor(feet.X * 2), (int)MathF.Floor(feet.Y), (int)MathF.Floor(feet.Z * 2));

    /// <summary>How many spots a walker comes to from a place without falling, counted up to <see cref="Roomy"/>.</summary>
    private static int Reach(WalkSolids solids, State from, HashSet<(int, int, int)> been)
    {
        // A little longer than a spot is wide: rounded down, a step of just that could end in the spot it left.
        const float Stride = 0.6f;
        var next = new Queue<State>([from]);
        been.Add(Spot(from.Feet));
        int n = 0;
        while (n < Roomy && next.TryDequeue(out var s))
        {
            n++;
            foreach (var way in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ })
            {
                var to = Step(solids, s, way * Stride, 0);
                if (to.Grounded && been.Add(Spot(to.Feet)))
                {
                    next.Enqueue(to);
                }
            }
        }
        return n;
    }

    /// <summary>Moves a walker for a moment.</summary>
    /// <param name="solids">What stops it.</param>
    /// <param name="walker">The walker.</param>
    /// <param name="move">How far it means to go, flat, in metres.</param>
    /// <param name="dt">For how long, in seconds.</param>
    /// <param name="jump">It jumps, when it stands on something.</param>
    public static State Step(WalkSolids solids, State walker, Vector3 move, float dt, bool jump = false)
    {
        var s = jump && walker.Grounded ? walker with { Up = Jump, Grounded = false } : walker;
        move.Y = 0;
        // In steps shorter than the walker is wide: no wall is stepped through.
        int parts = Math.Max(1, (int)MathF.Ceiling(move.Length() / (Radius * 0.5f)));
        for (int i = 0; i < parts && move != Vector3.Zero; i++)
        {
            s = Ahead(solids, s, move / parts);
        }
        return s.Grounded ? s : Fall(solids, s, dt);
    }

    /// <summary>One short step: along the walls it meets, up and down small steps; none when it does not fit or has no floor below.</summary>
    private static State Ahead(WalkSolids solids, State s, Vector3 move)
    {
        var to = s.Feet + move;
        for (int i = 0; i < 4 && PushedOut(solids, to) is { } pushed; i++)
        {
            to = pushed;
        }
        if (Floor(solids, to with { Y = to.Y + StepUp }) is not float floor)
        {
            return s;
        }
        // Up a step, or down one without falling.
        bool stands = floor >= to.Y || (s.Grounded && floor >= to.Y - StepUp);
        if (stands)
        {
            to.Y = floor;
        }
        float depth = Depth(solids, to);
        // Already in something (put down there, or it was moved onto the walker): any step not deeper is a way out.
        if (depth > Slack && depth >= Depth(solids, s.Feet))
        {
            return s;
        }
        return stands ? new State(to) : s with { Feet = to, Grounded = false };
    }

    /// <summary>Falling, or going up in a jump: down to the floor, up to the ceiling.</summary>
    private static State Fall(WalkSolids solids, State s, float dt)
    {
        float up = MathF.Max(s.Up - Gravity * dt, -FastestFall);
        var to = s.Feet with { Y = s.Feet.Y + up * dt };
        if (up > 0)
        {
            return Depth(solids, to) > Slack ? s with { Up = 0 } : new State(to, up, Grounded: false);
        }
        // From where it was: a fast fall does not pass a thin floor.
        if (Floor(solids, s.Feet with { Y = s.Feet.Y + 0.05f }) is not float floor)
        {
            return new State(s.Feet);
        }
        return to.Y <= floor ? new State(s.Feet with { Y = floor }) : new State(to, up, Grounded: false);
    }

    /// <summary>The highest floor under a point, under any of the feet.</summary>
    private static float? Floor(WalkSolids solids, Vector3 p)
    {
        float? best = null;
        foreach (var f in Feet)
        {
            if (solids.Under(new Vector3(p.X + f.X, p.Y, p.Z + f.Y)) is float y && !(y <= best))
            {
                best = y;
            }
        }
        return best;
    }

    /// <summary>The triangles the body of a walker at a place may touch.</summary>
    private static IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> Near(WalkSolids solids, Vector3 feet) =>
        solids.In(feet + new Vector3(-Radius, StepUp, -Radius), feet + new Vector3(Radius, Height, Radius));

    /// <summary>How deep the walker's body is in what is solid at a place, in metres (0: it fits).</summary>
    private static float Depth(WalkSolids solids, Vector3 feet)
    {
        float deepest = 0;
        foreach (var (a, b, c) in Near(solids, feet))
        {
            foreach (float up in Body)
            {
                var middle = feet with { Y = feet.Y + up };
                deepest = MathF.Max(deepest, Radius - Vector3.Distance(middle, Hammer.ClosestTriangle(middle, a, b, c)));
            }
        }
        return deepest;
    }

    /// <summary>
    /// A place pushed flat out of the wall it is deepest in; null when it touches none, or one straight over or under it
    /// (nowhere to push to).
    /// </summary>
    private static Vector3? PushedOut(WalkSolids solids, Vector3 feet)
    {
        float most = 0.001f;
        Vector3? to = null;
        foreach (var (a, b, c) in Near(solids, feet))
        {
            foreach (float up in Body)
            {
                var middle = feet with { Y = feet.Y + up };
                var away = middle - Hammer.ClosestTriangle(middle, a, b, c);
                float flat = MathF.Sqrt(away.X * away.X + away.Z * away.Z), needed = Radius * Radius - away.Y * away.Y;
                float push = needed > 0 ? MathF.Sqrt(needed) - flat : 0;
                if (push > most && flat > 1e-4f)
                {
                    most = push;
                    to = feet + new Vector3(away.X, 0, away.Z) * (push / flat);
                }
            }
        }
        return to;
    }
}
