using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The fires, torches and lamps the 3D view is lit by from dusk to dawn: which of the area's are drawn (the shaders take
/// only so many), and how strong each is.
/// </summary>
internal static class Lamps
{
    /// <summary>The most lamps drawn at once (the shaders' array, <see cref="GameLookGl.LampLight"/>).</summary>
    internal const int Most = 64;
    /// <summary>When there are more than that, a lamp fades out over this last part of the way to the nearest one left out.</summary>
    internal const float FadeFrom = 0.75f;

    /// <summary>A lamp where it stands.</summary>
    /// <param name="Position">Where, in view space (of a model's own: relative to its root).</param>
    /// <param name="Color">Its light, linear, its intensity in it.</param>
    /// <param name="Range">How far it reaches, in metres.</param>
    internal readonly record struct Lamp(Vector3 Position, Vector3 Color, float Range);

    /// <summary>
    /// A light of the game's as the shaders take it. The game keeps Unity's older lighting: the intensity counts before the
    /// colour is made linear, so a light of 2 shines more than four times as much as one of 1.
    /// </summary>
    internal static Lamp Of(GameBundles.Light l) =>
        new(new Vector3(l.Position[0], l.Position[1], -l.Position[2]), GameLookGl.Srgb(l.Color[0], l.Color[1], l.Color[2]) * MathF.Pow(l.Intensity, 2.2f), l.Range);

    /// <summary>A model's lamps at each of its placements.</summary>
    internal static List<Lamp> Placed(IReadOnlyList<Lamp> lamps, IEnumerable<Matrix4x4> placements) =>
        lamps.Count == 0 ? [] : [.. placements.SelectMany(m => lamps.Select(l => l with { Position = Vector3.Transform(l.Position, m) }))];

    /// <summary>
    /// The lamps nearest a point, at most <see cref="Most"/>. With more than that, the farthest chosen are fainter, down to
    /// nothing where the next one would take their place: moving the view never makes one appear or go at once.
    /// </summary>
    /// <param name="all">The area's lamps.</param>
    /// <param name="from">The point the view looks at (or the eye, walking and flying).</param>
    /// <param name="strength">How much of their light shows (<see cref="DayLight.Lamps"/>).</param>
    internal static Lamp[] Nearest(IReadOnlyList<Lamp> all, Vector3 from, float strength)
    {
        if (strength <= 0)
        {
            return [];
        }
        if (all.Count <= Most)
        {
            return [.. all.Select(l => l with { Color = l.Color * strength })];
        }
        var byDistance = all.Select(l => (Lamp: l, Distance: Vector3.Distance(l.Position, from))).OrderBy(l => l.Distance).Take(Most + 1).ToArray();
        float end = byDistance[Most].Distance, start = end * FadeFrom;
        return [.. byDistance.Take(Most).Select(l => l.Lamp with { Color = l.Lamp.Color * (strength * (l.Distance <= start ? 1 : (end - l.Distance) / (end - start))) })];
    }
}
