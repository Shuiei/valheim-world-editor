namespace TerrainEditor.App;

/// <summary>
/// The game's clock: a world's time in seconds as the day and the hour players see. A day starts at midnight, and the
/// night goes by faster than the day: the sun rises at 6:00, 15% into the day, and sets at 18:00, 85% into it.
/// </summary>
public static class WorldClock
{
    /// <summary>The part of a day the sun rises at.</summary>
    private const double Sunrise = 0.15;
    /// <summary>The part of a day the sun sets at.</summary>
    private const double Sunset = 0.85;
    /// <summary>The minutes of a day on the clock.</summary>
    public const int Minutes = 24 * 60;
    /// <summary>The minute the sun rises at.</summary>
    public const int Morning = 6 * 60;

    /// <summary>The day and the minute of the day at a time.</summary>
    /// <param name="time">The world's time, in seconds.</param>
    /// <param name="dayLength">The length of a day, in seconds.</param>
    public static (int Day, int Minute) At(double time, int dayLength)
    {
        double days = Math.Max(0, time) / dayLength;
        double day = Math.Floor(days), part = days - day;
        double clock = part < Sunrise ? part / Sunrise * 0.25
            : part < Sunset ? 0.25 + ((part - Sunrise) / (Sunset - Sunrise) * 0.5)
            : 0.75 + ((part - Sunset) / (1 - Sunset) * 0.25);
        // A minute given by Time comes back as itself, whatever the last digit of the division.
        return ((int)Math.Min(day, int.MaxValue), Math.Min(Minutes - 1, (int)Math.Floor((clock * Minutes) + 1e-6)));
    }

    /// <summary>The time a day's minute starts at.</summary>
    /// <param name="day">The day.</param>
    /// <param name="minute">The minute of the day (0 to 1439).</param>
    /// <param name="dayLength">The length of a day, in seconds.</param>
    public static double Time(int day, int minute, int dayLength)
    {
        double clock = minute / (double)Minutes;
        double part = clock < 0.25 ? clock / 0.25 * Sunrise
            : clock < 0.75 ? Sunrise + ((clock - 0.25) / 0.5 * (Sunset - Sunrise))
            : Sunset + ((clock - 0.75) / 0.25 * (1 - Sunset));
        return (day + part) * dayLength;
    }
}
