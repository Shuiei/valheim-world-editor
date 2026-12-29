using System.Numerics;
using Silk.NET.OpenGL;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

// The symmetry's marks: its axes on the ground, the upright mirrors through them, or the spokes round its point.
public sealed partial class GlView
{
    /// <summary>The symmetry's lines and its mirrors' planes on the graphics card.</summary>
    private uint _symmetryVao, _symmetryVbo, _mirrorVao, _mirrorVbo;

    /// <summary>How far a mirror's plane is drawn each way along its axis, and above the ground or the point (metres).</summary>
    private const float MirrorReach = 12, MirrorHeight = 6;

    /// <summary>
    /// The symmetry's axis: a line on the ground right across the area under each mirror, with its upright plane near the
    /// point; round a point, a ring and one spoke per repeat. Yellow while it follows the pointer.
    /// </summary>
    /// <param name="s">The area shown.</param>
    /// <param name="vp">The camera's view × projection of the frame.</param>
    private void DrawSymmetry(WorldScene s, Matrix4x4 vp)
    {
        var symmetry = Symmetry.Now;
        if (!UsesSymmetry || !symmetry.On)
        {
            return;
        }
        bool placing = Symmetry.Placing;
        var (lines, planes) = SymmetryMarks(s, symmetry, placing);
        var colour = placing ? new Vector4(1, 0.88f, 0.29f, 1) : new Vector4(1, 0.55f, 0.85f, 1);
        DrawLines(ref _mirrorVao, ref _mirrorVbo, planes, vp, colour with { W = placing ? 0.14f : 0.08f }, PrimitiveType.Triangles, blend: true);
        var at = ToView(s, symmetry.Centre);
        var data = new List<float>(lines);
        Marker(data, at);
        DrawLines(ref _symmetryVao, ref _symmetryVbo, [.. data], vp, colour, width: placing ? 1.4f : 1);
    }

    /// <summary>The symmetry's marks in view space: line pairs, and the triangles of the mirrors' planes.</summary>
    /// <param name="s">The area shown.</param>
    /// <param name="symmetry">The symmetry.</param>
    /// <param name="outlined">Whether the mirrors' planes are outlined: while the axis is being put, not over the building after.</param>
    internal static (float[] Lines, float[] Planes) SymmetryMarks(WorldScene s, Symmetry symmetry, bool outlined)
    {
        var lines = new List<float>();
        var planes = new List<float>();
        var c = symmetry.Centre;
        bool indoors = c.Y > InteriorHeight;
        // A point on the ground outside, at the point's own height in a dungeon.
        Vector3 Foot(Vector3 world) => indoors ? ToView(s, world with { Y = c.Y }) : OnGround(s, world.X - s.OriginX, world.Z - s.OriginZ, 0.1f);
        void Line(Vector3 a, Vector3 b) => lines.AddRange([a.X, a.Y, a.Z, b.X, b.Y, b.Z]);
        void Along(Vector3 from, Vector3 to)
        {
            int steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(from, to)));
            for (int k = 0; k < steps; k++)
            {
                Line(Foot(Vector3.Lerp(from, to, k / (float)steps)), Foot(Vector3.Lerp(from, to, (k + 1) / (float)steps)));
            }
        }
        var foot = Foot(c);
        float top = MathF.Max(c.Y, foot.Y) + MirrorHeight;
        Line(foot, foot with { Y = top });
        if (symmetry.Times > 0)
        {
            Vector3 Out(int k, int of) => c + Vector3.Transform(symmetry.Along, Quaternion.CreateFromAxisAngle(Vector3.UnitY, k * MathF.Tau / of)) * MirrorReach;
            for (int k = 0; k < symmetry.Times; k++)
            {
                Along(c, Out(k, symmetry.Times));
            }
            for (int k = 0; k < 64; k++)
            {
                Along(Out(k, 64), Out(k + 1, 64));
            }
            return ([.. lines], [.. planes]);
        }
        foreach (var way in symmetry.Kind == SymmetryKind.TwoAxes ? new[] { symmetry.Along, symmetry.Across } : [symmetry.Along])
        {
            float reach = indoors ? MirrorReach : MathF.Max(s.W, s.H);
            var (from, to) = Clipped(s, c, way, reach);
            Along(from, to);
            Vector3 a = Foot(c - way * MirrorReach), b = Foot(c + way * MirrorReach);
            Vector3 a2 = a with { Y = top }, b2 = b with { Y = top };
            if (outlined)
            {
                Line(a, a2);
                Line(a2, b2);
                Line(b2, b);
            }
            foreach (var p in new[] { a, b, b2, a, b2, a2 })
            {
                planes.AddRange([p.X, p.Y, p.Z]);
            }
        }
        return ([.. lines], [.. planes]);
    }

    /// <summary>The part of a line through a point that is in the area, at most so far each way.</summary>
    /// <param name="s">The area.</param>
    /// <param name="at">The point, in the world.</param>
    /// <param name="way">Which way the line runs (level, of length 1).</param>
    /// <param name="reach">The most it goes each way, in metres.</param>
    private static (Vector3 From, Vector3 To) Clipped(WorldScene s, Vector3 at, Vector3 way, float reach)
    {
        float from = -reach, to = reach;
        void Clip(float p, float d, float lo, float hi)
        {
            if (MathF.Abs(d) > 1e-5f)
            {
                float a = (lo - p) / d, b = (hi - p) / d;
                (from, to) = (MathF.Max(from, MathF.Min(a, b)), MathF.Min(to, MathF.Max(a, b)));
            }
        }
        Clip(at.X, way.X, s.OriginX, s.OriginX + s.W - 1);
        Clip(at.Z, way.Z, s.OriginZ, s.OriginZ + s.H - 1);
        return (at + way * from, at + way * to);
    }
}
