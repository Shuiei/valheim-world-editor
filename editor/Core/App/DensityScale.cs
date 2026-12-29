namespace TerrainEditor.App;

/// <summary>
/// The steps the map's object density is coloured by: each starts at a round number, and each is as many times the one
/// before, from what an ordinary zone holds up to the heaviest one. So one zone far heavier than the rest does not leave
/// the others in one colour, as equal steps would.
/// </summary>
public sealed class DensityScale
{
    /// <summary>The most steps a scale has.</summary>
    public const int MaxSteps = 7;

    /// <summary>The round numbers a step may start at, times a power of ten.</summary>
    private static readonly double[] Round = [1, 1.5, 2, 3, 5, 7, 10];

    /// <summary>Steps closer than this many times one another are not put on <see cref="Round"/>, whose numbers are further apart.</summary>
    private const double CloseTimes = 1.4;

    /// <summary>The fewest objects of each step, rising.</summary>
    private readonly List<int> _from;

    /// <summary>The heaviest zone's count, where the last step ends.</summary>
    private readonly int _most;

    /// <summary>A scale of these steps.</summary>
    private DensityScale(List<int> from, int most) => (_from, _most) = (from, most);

    /// <summary>How many steps there are; none when no zone holds anything.</summary>
    public int Steps => _from.Count;

    /// <summary>The scale for these zones' counts.</summary>
    /// <param name="counts">How many each zone holds; zones holding nothing are left out.</param>
    public static DensityScale Of(IEnumerable<int> counts)
    {
        var sorted = counts.Where(n => n > 0).Order().ToList();
        if (sorted.Count == 0)
        {
            return new DensityScale([], 0);
        }
        // The first step holds the quarter of the zones with the least, the others share the way up to the heaviest.
        double low = sorted[sorted.Count / 4];
        int most = sorted[^1];
        double times = Math.Pow(most / low, 1.0 / (MaxSteps - 1));
        List<int> from = [1];
        for (int i = 0; i < MaxSteps - 1; i++)
        {
            double at = low * Math.Pow(times, i);
            // Zones much alike: the round numbers are too far apart to tell them, two digits are kept instead.
            int start = times < CloseTimes ? TwoDigits(at) : Nice(at);
            if (start > from[^1] && start <= most)
            {
                from.Add(start);
            }
        }
        return new DensityScale(from, most);
    }

    /// <summary>The step a count is in, from 0; -1 for none.</summary>
    /// <param name="count">How many objects.</param>
    public int StepOf(int count) => _from.FindLastIndex(f => count >= f);

    /// <summary>The fewest and the most objects of a step.</summary>
    /// <param name="step">The step, from 0.</param>
    public (int From, int To) Range(int step) => (_from[step], step + 1 < _from.Count ? _from[step + 1] - 1 : _most);

    /// <summary>The round number nearest to a count (by how many times larger or smaller).</summary>
    private static int Nice(double count)
    {
        double ten = Math.Pow(10, Math.Floor(Math.Log10(count)));
        return (int)Math.Round(Round.Select(r => r * ten).MinBy(r => Math.Abs(Math.Log(r / count))));
    }

    /// <summary>A count rounded to its first two digits.</summary>
    private static int TwoDigits(double count)
    {
        double unit = Math.Max(1, Math.Pow(10, Math.Floor(Math.Log10(count)) - 1));
        return (int)(Math.Round(count / unit) * unit);
    }
}
