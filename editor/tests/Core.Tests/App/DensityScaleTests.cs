using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>The steps the object density is coloured by.</summary>
public class DensityScaleTests
{
    /// <summary>A scale's steps, each with its fewest and most objects.</summary>
    private static List<(int From, int To)> Steps(DensityScale scale) => [.. Enumerable.Range(0, scale.Steps).Select(scale.Range)];

    [Fact]
    public void NothingCountedHasNoSteps()
    {
        var scale = DensityScale.Of([0, 0]);
        Assert.Equal(0, scale.Steps);
        Assert.Equal(-1, scale.StepOf(5));
    }

    [Fact]
    public void OneObjectAZoneIsOneStep() => Assert.Equal([(1, 1)], Steps(DensityScale.Of([1, 1, 1])));

    [Fact]
    public void TheStepsFollowEachOtherUpToTheHeaviestZone()
    {
        var steps = Steps(DensityScale.Of([.. Enumerable.Range(1, 400), 1641]));
        Assert.Equal(DensityScale.MaxSteps, steps.Count);
        Assert.Equal(1, steps[0].From);
        Assert.Equal(1641, steps[^1].To);
        Assert.All(steps.Zip(steps.Skip(1)), s => Assert.Equal(s.First.To + 1, s.Second.From), throwIfEmpty: true);
        Assert.All(steps, s => Assert.True(s.From <= s.To), throwIfEmpty: true);
    }

    [Fact]
    public void OneZoneFarHeavierThanTheRestLeavesTheOthersTheirDifferences()
    {
        var scale = DensityScale.Of([10, 20, 40, 80, 160, 100000]);
        Assert.Equal(scale.Steps - 1, scale.StepOf(100000));
        Assert.True(scale.StepOf(10) < scale.StepOf(80));
        Assert.True(scale.StepOf(160) < scale.StepOf(100000));
    }

    [Fact]
    public void ZonesMuchAlikeStillDiffer()
    {
        var scale = DensityScale.Of(Enumerable.Range(180, 118));
        Assert.True(scale.Steps >= 5, $"{scale.Steps} steps");
        Assert.True(scale.StepOf(230) < scale.StepOf(290));
        // Small counts too, one object apart.
        Assert.Equal([(1, 3), (4, 4), (5, 5), (6, 6)], Steps(DensityScale.Of([4, 4, 5, 6])));
    }

    [Fact]
    public void AStepStartsAtItsFewestAndNothingHasNone()
    {
        var scale = DensityScale.Of([1, 2, 5, 9, 30, 77]);
        Assert.Equal(-1, scale.StepOf(0));
        for (int i = 0; i < scale.Steps; i++)
        {
            Assert.Equal((i, i), (scale.StepOf(scale.Range(i).From), scale.StepOf(scale.Range(i).To)));
        }
    }
}
