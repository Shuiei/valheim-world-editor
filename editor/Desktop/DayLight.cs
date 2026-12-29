using System.Numerics;

namespace TerrainEditor.Desktop;

/// <summary>
/// The light the 3D view is drawn in at an hour of the day (View, Look, Time of day): the sun or the moon, the ambient
/// light, the fog and the sky, in clear weather. The view's alone: the world's own time never changes. Noon is the light
/// the view always had (GameLookGl's palette); the other hours are set by eye close to the game's clear weather. Colours
/// are linear, as the shaders take them.
/// </summary>
/// <param name="SunDir">Towards the sun, or at night the moon, in Unity's world space.</param>
/// <param name="SunColor">The sun's or the moon's light.</param>
/// <param name="Ambient">The ambient light.</param>
/// <param name="FogColor">The fog's colour.</param>
/// <param name="SunFogColor">The fog's colour looking towards the sun or the moon.</param>
/// <param name="FogDensity">The exponential-squared fog's density, per metre.</param>
/// <param name="SkyTop">The sky's colour straight up.</param>
/// <param name="SkyHorizon">The sky's colour at the horizon.</param>
/// <param name="Shine">How bright what has no lighting of its own is (the clouds, the water's own colour, its foam), against
/// noon's 1.</param>
/// <param name="Lamps">How much of the fires' and lamps' light shows: none by day, all of it from dusk to dawn.</param>
internal readonly record struct DayLight(Vector3 SunDir, Vector3 SunColor, Vector3 Ambient, Vector3 FogColor, Vector3 SunFogColor,
    float FogDensity, Vector3 SkyTop, Vector3 SkyHorizon, Vector3 Shine, float Lamps)
{
    /// <summary>The hours of the quick choices.</summary>
    internal const float NoonHour = 12, DuskHour = 17.5f, NightHour = 0;

    /// <summary>The light at noon: the one the view always had.</summary>
    internal static readonly DayLight Day = new(GameLookGl.SunDir, GameLookGl.SunColor, GameLookGl.Ambient, GameLookGl.FogColor, GameLookGl.SunFogColor,
        GameLookGl.FogDensity, GameLookGl.SkyTop, GameLookGl.SkyHorizon, Vector3.One, 0);

    /// <summary>Early morning, the sun low.</summary>
    private static readonly DayLight Morning = Day with
    {
        SunColor = GameLookGl.Srgb(1f, 0.67f, 0.42f) * 1.4f,
        Ambient = GameLookGl.Srgb(0.41f, 0.46f, 0.57f),
        FogColor = GameLookGl.Srgb(0.36f, 0.4f, 0.47f),
        SunFogColor = GameLookGl.Srgb(0.66f, 0.47f, 0.33f),
        FogDensity = 0.006f,
        SkyTop = GameLookGl.Srgb(0.22f, 0.33f, 0.52f),
        SkyHorizon = GameLookGl.Srgb(0.68f, 0.56f, 0.5f),
        Shine = new(0.5f, 0.44f, 0.42f),
        Lamps = 1,
    };

    /// <summary>Dusk, the sun low and red.</summary>
    private static readonly DayLight Evening = Day with
    {
        SunColor = GameLookGl.Srgb(1f, 0.48f, 0.24f) * 1.4f,
        Ambient = GameLookGl.Srgb(0.4f, 0.41f, 0.54f),
        FogColor = GameLookGl.Srgb(0.33f, 0.32f, 0.4f),
        SunFogColor = GameLookGl.Srgb(0.68f, 0.37f, 0.27f),
        FogDensity = 0.006f,
        SkyTop = GameLookGl.Srgb(0.18f, 0.23f, 0.42f),
        SkyHorizon = GameLookGl.Srgb(0.68f, 0.44f, 0.36f),
        Shine = new(0.42f, 0.32f, 0.32f),
        Lamps = 1,
    };

    /// <summary>Night, under the moon.</summary>
    private static readonly DayLight Night = Day with
    {
        SunColor = GameLookGl.Srgb(0.36f, 0.4f, 0.5f),
        Ambient = GameLookGl.Srgb(0.29f, 0.31f, 0.42f),
        FogColor = GameLookGl.Srgb(0.13f, 0.14f, 0.18f),
        SunFogColor = GameLookGl.Srgb(0.19f, 0.2f, 0.28f),
        FogDensity = 0.008f,
        SkyTop = GameLookGl.Srgb(0.04f, 0.055f, 0.12f),
        SkyHorizon = GameLookGl.Srgb(0.13f, 0.15f, 0.21f),
        Shine = new(0.05f, 0.06f, 0.09f),
        Lamps = 1,
    };

    /// <summary>
    /// A dungeon at any hour but the day's: no sun nor moon reaches it, only its own lamps and a little grey light.
    /// </summary>
    private static readonly DayLight Dungeon = Night with
    {
        SunColor = Vector3.Zero,
        Ambient = GameLookGl.Srgb(0.3f, 0.3f, 0.31f),
        FogColor = GameLookGl.Srgb(0.1f, 0.1f, 0.12f),
        SunFogColor = GameLookGl.Srgb(0.1f, 0.1f, 0.12f),
        SkyTop = GameLookGl.Srgb(0.05f, 0.05f, 0.06f),
        SkyHorizon = GameLookGl.Srgb(0.1f, 0.1f, 0.12f),
    };

    /// <summary>The light at some hours, in order; between two of them it goes from one to the other.</summary>
    private static readonly (float Hour, DayLight Light)[] Hours =
    [
        (0, Night), (4.75f, Night), (6.5f, Morning), (8.5f, Day), (15.5f, Day), (DuskHour, Evening), (19.25f, Night), (24, Night),
    ];

    /// <summary>
    /// Where the sun rises (a horizontal direction square to noon's): it goes from there over noon's place, and the moon
    /// the same way half a day later.
    /// </summary>
    private static readonly Vector3 Sunrise = Vector3.Normalize(new Vector3(Day.SunDir.Z, 0, -Day.SunDir.X));

    /// <summary>The sun or the moon this high (its direction's y) gives all its light; lower it fades, to none at the horizon.</summary>
    private const float FullHeight = 0.12f;

    /// <summary>The light at an hour of the day.</summary>
    /// <param name="hour">The hour, 0 to 24 (12: noon).</param>
    /// <param name="dungeon">Whether the view is in a dungeon, which daylight's changes do not reach: lit as by day, or dark.</param>
    internal static DayLight At(float hour, bool dungeon = false)
    {
        hour = Math.Clamp(hour, 0, 24);
        int k = 1;
        while (hour > Hours[k].Hour)
        {
            k++;
        }
        var (from, to) = (Hours[k - 1], Hours[k]);
        var light = Mix(from.Light, to.Light, (hour - from.Hour) / (to.Hour - from.Hour));
        if (dungeon)
        {
            return Mix(Day, Dungeon, light.Lamps);
        }
        // Noon, give or take less than a second: the day's own direction, not worked out again.
        if (MathF.Abs(hour - NoonHour) < 1e-4f)
        {
            return Day;
        }
        float turn = (hour - NoonHour) / 12 * MathF.PI;
        var sun = Vector3.Normalize(MathF.Cos(turn) * Day.SunDir - MathF.Sin(turn) * Sunrise);
        // The moon, opposite the sun, takes over when it sets; both are without light at the horizon, so the change does not show.
        bool up = sun.Y >= 0;
        float height = Math.Clamp(MathF.Abs(sun.Y) / FullHeight, 0, 1);
        return light with { SunDir = up ? sun : -sun, SunColor = (up ? light.SunColor : Night.SunColor) * (height * height * (3 - 2 * height)) };
    }

    /// <summary>The light part way from one to another (the sun stays where <paramref name="a"/> has it).</summary>
    private static DayLight Mix(DayLight a, DayLight b, float t)
    {
        // Exactly the one or the other at the ends: the day's light is the day's to the last bit.
        if (t <= 0 || a == b)
        {
            return a;
        }
        if (t >= 1)
        {
            return b;
        }
        return new DayLight(a.SunDir, Vector3.Lerp(a.SunColor, b.SunColor, t), Vector3.Lerp(a.Ambient, b.Ambient, t), Vector3.Lerp(a.FogColor, b.FogColor, t),
            Vector3.Lerp(a.SunFogColor, b.SunFogColor, t), float.Lerp(a.FogDensity, b.FogDensity, t), Vector3.Lerp(a.SkyTop, b.SkyTop, t),
            Vector3.Lerp(a.SkyHorizon, b.SkyHorizon, t), Vector3.Lerp(a.Shine, b.Shine, t), float.Lerp(a.Lamps, b.Lamps, t));
    }

    // ---- The simpler look (Game look off, or no Valheim): its own daylight, brighter or darker with the hour.
    /// <summary>The ambient light on the plain ground.</summary>
    internal Vector3 PlainAmbient => new Vector3(0.35f) * (Ambient / Day.Ambient);
    /// <summary>The sun's light on the plain ground.</summary>
    internal Vector3 PlainSun => new Vector3(0.8f) * (SunColor / Day.SunColor);
    /// <summary>How bright the plain sky and water are, on colours as shown (not linear).</summary>
    internal Vector3 PlainShine => Shine == Vector3.One ? Vector3.One : new(MathF.Pow(Shine.X, 1 / 2.2f), MathF.Pow(Shine.Y, 1 / 2.2f), MathF.Pow(Shine.Z, 1 / 2.2f));
    /// <summary>The sun or the moon in view space (z mirrored).</summary>
    internal Vector3 SunDirView => new(SunDir.X, SunDir.Y, -SunDir.Z);
}
