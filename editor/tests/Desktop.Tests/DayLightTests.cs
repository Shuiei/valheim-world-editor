using System.Numerics;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The light by the hour (DayLight): midday is to the bit the daylight the view always had, the sun crosses the sky and
/// the moon takes over at night without a jump, lamps show from dusk to dawn, and a dungeon is lit as by day or dark.
/// </summary>
public class DayLightTests
{
    [Fact]
    public void MiddayIsTheDaylightTheViewAlwaysHad()
    {
        var day = DayLight.At(DayLight.NoonHour);
        Assert.Equal(DayLight.Day, day);
        Assert.Equal(GameLookGl.SunDir, day.SunDir);
        Assert.Equal(GameLookGl.SunColor, day.SunColor);
        Assert.Equal(GameLookGl.Ambient, day.Ambient);
        Assert.Equal(GameLookGl.FogColor, day.FogColor);
        Assert.Equal(GameLookGl.SunFogColor, day.SunFogColor);
        Assert.Equal(GameLookGl.FogDensity, day.FogDensity);
        Assert.Equal(GameLookGl.SkyTop, day.SkyTop);
        Assert.Equal(GameLookGl.SkyHorizon, day.SkyHorizon);
        // The simpler look's own daylight, and no lamp.
        Assert.Equal(new Vector3(0.35f), day.PlainAmbient);
        Assert.Equal(new Vector3(0.8f), day.PlainSun);
        Assert.Equal(Vector3.One, day.PlainShine);
        Assert.Equal(0, day.Lamps);
        Assert.Equal(day, DayLight.At(DayLight.NoonHour, dungeon: true));
    }

    [Fact]
    public void TheSunCrossesTheSkyAndTheMoonFollowsIt()
    {
        // Up from one side in the morning, down on the other in the evening, never under the horizon: the moon is lit then.
        Vector3 morning = DayLight.At(7).SunDir, evening = DayLight.At(17).SunDir;
        Assert.True(Vector3.Dot(morning with { Y = 0 }, evening with { Y = 0 }) < 0);
        for (float h = 0; h <= 24; h += 0.25f)
        {
            var light = DayLight.At(h);
            Assert.True(light.SunDir.Y >= 0, $"{h} h");
            Assert.Equal(1, light.SunDir.Length(), 4);
            Assert.True(light.SunDir.Y <= GameLookGl.SunDir.Y + 1e-5f, $"{h} h: no higher than at midday");
        }
        // The moon is as high at midnight as the sun at midday, and dimmer.
        var night = DayLight.At(DayLight.NightHour);
        Assert.Equal(GameLookGl.SunDir.Y, night.SunDir.Y, 4);
        Assert.True(night.SunColor.Length() < 0.2f * GameLookGl.SunColor.Length());
    }

    [Fact]
    public void NoHourJumpsToTheNext()
    {
        // A minute at a time: every colour moves a little, and the direction's change from sun to moon has no light in it.
        var last = DayLight.At(0);
        for (int minute = 1; minute <= 24 * 60; minute++)
        {
            var now = DayLight.At(minute / 60f);
            string at = $"{minute / 60}:{minute % 60:00}";
            Assert.True(Vector3.Distance(last.SunDir * last.SunColor.Length(), now.SunDir * now.SunColor.Length()) < 0.08f, at);
            Assert.True(Vector3.Distance(last.Ambient, now.Ambient) < 0.02f, at);
            Assert.True(Vector3.Distance(last.FogColor, now.FogColor) < 0.02f, at);
            Assert.True(Vector3.Distance(last.SkyHorizon, now.SkyHorizon) < 0.02f, at);
            Assert.True(MathF.Abs(last.Lamps - now.Lamps) < 0.02f, at);
            last = now;
        }
        Assert.Equal(DayLight.At(0).Ambient, DayLight.At(24).Ambient);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 1)]
    [InlineData(9, 0)]
    [InlineData(12, 0)]
    [InlineData(15, 0)]
    [InlineData(17.5, 1)]
    [InlineData(22, 1)]
    public void LampsShowFromDuskToDawn(double hour, float lamps) => Assert.Equal(lamps, DayLight.At((float)hour).Lamps);

    [Fact]
    public void NightIsDarkerThanDuskAndDuskThanDay()
    {
        var (day, dusk, night) = (DayLight.At(DayLight.NoonHour), DayLight.At(DayLight.DuskHour), DayLight.At(DayLight.NightHour));
        foreach (Func<DayLight, Vector3> part in new Func<DayLight, Vector3>[] { l => l.Ambient, l => l.SunColor, l => l.SkyTop, l => l.SkyHorizon, l => l.Shine, l => l.PlainAmbient, l => l.PlainSun, l => l.PlainShine })
        {
            Assert.True(part(night).Length() < part(dusk).Length());
            Assert.True(part(dusk).Length() < part(day).Length());
        }
    }

    [Fact]
    public void ADungeonIsLitAsByDayOrDarkWithoutSunNorMoon()
    {
        Assert.Equal(DayLight.Day, DayLight.At(10, dungeon: true));
        var dusk = DayLight.At(DayLight.DuskHour, dungeon: true);
        Assert.Equal(Vector3.Zero, dusk.SunColor);
        Assert.Equal(1, dusk.Lamps);
        // Outside's hour makes no difference once it is dark.
        Assert.Equal(dusk, DayLight.At(DayLight.NightHour, dungeon: true));
    }

    [Fact]
    public void AnHourPastTheDayIsHeldToIt()
    {
        Assert.Equal(DayLight.At(0), DayLight.At(-3));
        Assert.Equal(DayLight.At(24), DayLight.At(30));
        var view = new GlView { Hour = 25 };
        Assert.Equal(24, view.Hour);
        // In view space the sun's z is mirrored.
        var day = DayLight.Day;
        Assert.Equal(new Vector3(day.SunDir.X, day.SunDir.Y, -day.SunDir.Z), day.SunDirView);
    }
}
