using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace ValheimRAFT.WorldEditor;

/// <summary>
/// The rope ladders (<see cref="Keys.RopeLadder"/>): the mod hangs their rope and rungs while the game runs, from the
/// ladder down to what is below it, so the game's files have only the top. Drawn as the mod lays them out: two ropes
/// 0.8 m apart down the ladder's frame and a rung every half metre, as deep as the ground below its tie point, or 2 m
/// into the water where the ground is deeper (40 m at most). The mod stops at anything below it, pieces and rocks too:
/// the editor knows only the ground and the water. With the game's materials, the rope is one, down one side, under
/// the last rung and up the other, and the rungs are flat planks, all as the mod makes them.
/// </summary>
/// <param name="looks">What the computer has to draw it with; null: plain colours.</param>
internal sealed class RopeLadders(Looks? looks = null) : IShapeProvider
{
    /// <summary>Where the ladder looks down from, in its frame: its "attachpoint".</summary>
    public static readonly Vector3 Tie = new(0, 0, -0.5f);

    /// <summary>The game's water level, and how far into the water the mod lets a ladder hang.</summary>
    private const float Water = 30, IntoWater = 2;

    /// <summary>The ladder's longest, the space between rungs, its ropes' half spacing, a plain rope's half thickness and the mod's.</summary>
    private const float Longest = 40, Step = 0.5f, Side = 0.4f, Half = 0.03f, Radius = 0.025f;

    /// <summary>A rung of the mod's.</summary>
    private static readonly Vector3 Rung = new(1, 0.04f, 0.15f);

    /// <inheritdoc/>
    public IEnumerable<Shape> ShapesOf(IObjectView obj, IWorldView world)
    {
        float length = Length(obj, world);
        // Rounded as the game rounds (half to even).
        int rungs = (int)Math.Round(length / Step);
        if (rungs == 0)
        {
            yield break;
        }
        float bottom = -Step * rungs;
        if (looks is { Materials: true })
        {
            yield return Rope(bottom).ToShape(Finish.Rope);
            yield return Rungs(rungs).ToShape(Finish.Wood);
            yield break;
        }
        foreach (float x in new[] { Side, -Side })
        {
            yield return Bar(new Vector3(x, 0, 0), new Vector3(x, bottom, 0), Finish.Hemp);
        }
        for (int i = 1; i <= rungs; i++)
        {
            yield return Bar(new Vector3(-Side, -Step * i, 0), new Vector3(Side, -Step * i, 0), Finish.Timber);
        }
    }

    /// <summary>
    /// How far the mod hangs a ladder: from the ladder's height down to the ground below its tie point, or to 2 m into
    /// the water where the ground is deeper; down to 2 m into the water where the editor does not have the ground.
    /// </summary>
    public static float Length(IObjectView ladder, IWorldView world)
    {
        var tie = ladder.Position + Vector3.Transform(Tie * ladder.Scale, ladder.Orientation);
        float top = ladder.Position.Y;
        float water = top - Water + IntoWater;
        float length = world is IGroundView ground && ground.TryGroundHeight(tie.X, tie.Z, out float floor)
            ? floor < Water ? Math.Min(top - floor, water) : top - floor
            : water;
        return Math.Max(0, Math.Min(length, Longest));
    }

    /// <summary>The rope, down one side, under the last rung and up the other.</summary>
    private static Mesh Rope(float bottom)
    {
        var mesh = new Mesh();
        Vector3[] turns = [new(Side, 0, 0), new(Side, bottom, 0), new(-Side, bottom, 0), new(-Side, 0, 0)];
        float before = 0;
        for (int i = 1; i < turns.Length; i++)
        {
            mesh.AddRope(turns[i - 1], turns[i], Radius, before);
            before += Vector3.Distance(turns[i - 1], turns[i]);
        }
        return mesh;
    }

    /// <summary>The rungs below the first, which the prefab has.</summary>
    private static Mesh Rungs(int count)
    {
        var mesh = new Mesh();
        for (int i = 1; i <= count; i++)
        {
            mesh.AddBox(new Vector3(0, -Step * i, 0), Rung);
        }
        return mesh;
    }

    /// <summary>A thin bar from one point to another, in the ladder's frame: two crossed ribbons, seen from both sides.</summary>
    private static Shape Bar(Vector3 from, Vector3 to, Vector4 colour)
    {
        var dir = Vector3.Normalize(to - from);
        var side = Vector3.Cross(dir, Vector3.UnitZ);
        side = side.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(side);
        var up = Vector3.Normalize(Vector3.Cross(side, dir));
        side *= Half;
        up *= Half;
        Vector3[] corners = [from - side, from + side, to + side, to - side, from - up, from + up, to + up, to - up];
        return new Shape(corners, [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7], colour) { BothSides = true };
    }
}
