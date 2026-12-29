using System.Numerics;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The lamps the view is lit by (Lamps): the game's lights made ready for the shaders, placed with their objects, and the
/// nearest chosen without one ever appearing or going at once.
/// </summary>
public class LampsTests
{
    /// <summary>A row of white lamps, 1 m apart.</summary>
    private static List<Lamps.Lamp> Row(int count) => [.. Enumerable.Range(0, count).Select(i => new Lamps.Lamp(new Vector3(i, 0, 0), Vector3.One, 5))];

    [Fact]
    public void AGameLightIsMirroredAndMadeLinear()
    {
        var lamp = Lamps.Of(new GameBundles.Light([1, 2, 3], [1, 0.5f, 0], 1, 10));
        Assert.Equal(new Vector3(1, 2, -3), lamp.Position);
        Assert.Equal(GameLookGl.Srgb(1, 0.5f, 0), lamp.Color);
        Assert.Equal(10, lamp.Range);
        // Twice the intensity: more than four times the light.
        Assert.InRange(Lamps.Of(new GameBundles.Light([0, 0, 0], [1, 1, 1], 2, 10)).Color.X, 4.5f, 4.7f);
    }

    [Fact]
    public void AModelsLampsStandWhereItsObjectsAre()
    {
        var lamp = new Lamps.Lamp(new Vector3(0, 2, 0), Vector3.One, 5);
        var placed = Lamps.Placed([lamp], [Matrix4x4.CreateTranslation(10, 0, 0), Matrix4x4.CreateTranslation(0, 0, 20)]);
        Assert.Equal([new Vector3(10, 2, 0), new Vector3(0, 2, 20)], placed.Select(l => l.Position));
        Assert.Empty(Lamps.Placed([], [Matrix4x4.Identity]));
    }

    [Fact]
    public void NoneByDayAndAllOfAFewAtTheHoursStrength()
    {
        Assert.Empty(Lamps.Nearest(Row(3), Vector3.Zero, 0));
        var dusk = Lamps.Nearest(Row(3), Vector3.Zero, 0.5f);
        Assert.Equal(3, dusk.Length);
        Assert.All(dusk, l => Assert.Equal(new Vector3(0.5f), l.Color));
    }

    [Fact]
    public void TheNearestAreChosenAndTheFarthestOfThemFade()
    {
        var lit = Lamps.Nearest(Row(200), Vector3.Zero, 1);
        Assert.Equal(Lamps.Most, lit.Length);
        Assert.Equal(Vector3.One, lit[0].Color);
        Assert.Equal(Vector3.One, lit[(int)(Lamps.Most * Lamps.FadeFrom) - 1].Color);
        Assert.InRange(lit[^1].Color.X, 0.01f, 0.1f);
    }

    [Fact]
    public void MovingTheViewMakesNoneAppearOrGoAtOnce()
    {
        var row = Row(300);
        Dictionary<float, float> Light(float at) => Lamps.Nearest(row, new Vector3(at, 0, 0), 1).ToDictionary(l => l.Position.X, l => l.Color.X);
        var last = Light(100);
        for (float at = 100.1f; at < 110; at += 0.1f)
        {
            var now = Light(at);
            foreach (float x in last.Keys.Union(now.Keys))
            {
                float change = MathF.Abs(now.GetValueOrDefault(x) - last.GetValueOrDefault(x));
                Assert.True(change < 0.05f, $"the lamp at {x} m changed by {change} at {at} m");
            }
            last = now;
        }
    }

    [Fact]
    public void LampsAllAtOnePlaceShineFully()
    {
        // More than fit, none farther than another from the point: no distance to fade over.
        var lit = Lamps.Nearest([.. Enumerable.Repeat(new Lamps.Lamp(Vector3.Zero, Vector3.One, 5), Lamps.Most + 5)], Vector3.Zero, 1);
        Assert.Equal(Lamps.Most, lit.Length);
        Assert.All(lit, l => Assert.Equal(Vector3.One, l.Color));
    }

    [Fact]
    public void TheShadersTakeAsManyAsAreChosen() => Assert.Contains($"uniform vec4 uLampAt[{Lamps.Most}];", GameLookGl.LampLight);
}
