using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>The game's clock: a time in seconds as a day and a minute of it, and back.</summary>
public class WorldClockTests
{
    /// <summary>The length of the game's day, in seconds.</summary>
    private const int DayLength = 1800;

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(270, 0, 360)]
    [InlineData(900, 0, 720)]
    [InlineData(1530, 0, 1080)]
    [InlineData(1800, 1, 0)]
    [InlineData(2070, 1, 360)]
    [InlineData(-5, 0, 0)]
    public void TheSunRisesAtSixAndSetsAtEighteen(double time, int day, int minute) => Assert.Equal((day, minute), WorldClock.At(time, DayLength));

    [Fact]
    public void EveryMinuteComesBackAsItself()
    {
        foreach (int day in (int[])[0, 1, 77, 9999])
        {
            for (int minute = 0; minute < WorldClock.Minutes; minute++)
            {
                Assert.Equal((day, minute), WorldClock.At(WorldClock.Time(day, minute, DayLength), DayLength));
            }
        }
    }
}
