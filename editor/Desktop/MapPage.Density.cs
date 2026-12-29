using System.Globalization;
using Avalonia.Threading;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// The object density: the objects of every zone counted in the background, the zones coloured by how many they hold,
/// and what the picked zone and its neighbours hold.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>How many zones the list of the heaviest ones shows.</summary>
    internal const int HeaviestShown = 25;

    /// <summary>How many kinds of the picked zone are named.</summary>
    private const int KindsShown = 8;

    /// <summary>What every zone holds as last counted; null before a count, and when the switch is off.</summary>
    private ZoneDensity? _density;

    /// <summary>The counts shown (what is chosen of <see cref="_density"/>); null when none are.</summary>
    private DensityCounts? _densityCounts;

    /// <summary>The zones in the list, the heaviest first.</summary>
    private List<((int X, int Z) Zone, int Count)> _heaviest = [];

    /// <summary>Stops the count under way; null when none is.</summary>
    private CancellationTokenSource? _densityStop;

    /// <summary>What the counts shown are from (when they were made, and of which world).</summary>
    private string _densityFrom = "";

    /// <summary>The world as it was last read, and when: a live one's counts say how old they are.</summary>
    private (WorldSave? World, DateTime At) _worldRead;

    /// <summary>Reads what every zone holds, off the window's thread. Tests hold it, or make it fail.</summary>
    internal Func<WorldSave, EditStore, Action<double>, CancellationToken, Task<ZoneDensity>> ReadDensity { get; set; } =
        (world, edits, progress, stop) => Task.Run(() => ZoneDensity.Read(world, edits, progress, stop), stop);

    /// <summary>
    /// Counts the objects of every zone again and shows them; with the switch off, only stops and clears. A count still
    /// running is stopped: this one is newer.
    /// </summary>
    internal async Task CountDensity()
    {
        StopDensity();
        if (DensityBox.IsChecked != true || _session is not { } s)
        {
            _density = null;
            ShowDensity();
            DensityInfo.Text = "";
            return;
        }
        using var stop = new CancellationTokenSource();
        _densityStop = stop;
        DensityStopButton.IsVisible = true;
        void Progress(double done) => Dispatcher.UIThread.Post(() =>
        {
            if (_densityStop == stop)
            {
                DensityInfo.Text = Lang.T("density.msg.counting", (int)(done * 100));
            }
        });
        DensityInfo.Text = Lang.T("density.msg.counting", 0);
        string from = DensityFrom(s, DateTime.Now);
        try
        {
            var read = await ReadDensity(s.World, s.Edits, Progress, stop.Token);
            if (_densityStop == stop)
            {
                (_density, _densityFrom) = (read, from);
                ShowDensity();
            }
        }
        catch (OperationCanceledException ex) when (_densityStop != stop)
        {
            // Asked for: the Stop button, the switch, a newer count or another world, each of which says so itself.
            Log.CaughtBrief(ex, "counting the objects of every zone (stopped)");
        }
        catch (Exception ex)
        {
            // Run without a caller to see it (the switch, a world shown): said here, whatever it is.
            Log.Caught(ex, "counting the objects of every zone");
            if (_densityStop == stop)
            {
                DensityInfo.Text = Lang.T("density.msg.failed", ex.Message);
            }
        }
        finally
        {
            if (_densityStop == stop)
            {
                _densityStop = null;
                DensityStopButton.IsVisible = false;
            }
        }
    }

    /// <summary>Stops the count under way, if one is; what was counted before stays shown.</summary>
    private void StopDensity()
    {
        var running = _densityStop;
        _densityStop = null;
        DensityStopButton.IsVisible = false;
        running?.Cancel();
    }

    /// <summary>The world shown was closed: its count is stopped, and what it held is no longer kept or shown.</summary>
    private void ForgetDensity()
    {
        StopDensity();
        _density = null;
        _worldRead = default;
        ShowDensity();
    }

    /// <summary>
    /// A world shown, or the same one again (saved, changed, read again): counted again when the switch is on. Another
    /// world's counts are not this one's and go at once.
    /// </summary>
    /// <param name="same">The world was shown already.</param>
    private void DensityOfShown(bool same)
    {
        if (_session?.World != _worldRead.World)
        {
            _worldRead = (_session?.World, DateTime.Now);
        }
        if (!same)
        {
            _density = null;
            ShowDensity();
        }
        _ = CountDensity();
    }

    /// <summary>When the counts were made and what they are from: the save, or a running game as last read; and whether changes still waiting are in them.</summary>
    /// <param name="s">The world counted.</param>
    /// <param name="now">When.</param>
    private string DensityFrom(WorldSession s, DateTime now)
    {
        string from = s.IsLive ? Lang.T("density.from.live", Clock(now), Clock(_worldRead.At)) : Lang.T("density.from.save", Clock(now), s.SaveNumber);
        return s.Pending.Any ? $"{from} {Lang.T(s.IsLive ? "density.from.notApplied" : "density.from.notSaved")}" : from;
    }

    /// <summary>A time of day, hours and minutes.</summary>
    private static string Clock(DateTime at) => at.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Shows what is chosen of the last count: the map's colours, the legend, the heaviest zones and the picked one.</summary>
    private void ShowDensity()
    {
        var group = DensityGroupsShown[Math.Max(0, DensityWhat.SelectedIndex)];
        _densityCounts = _density?.Count(group, DensityOwnBox.IsChecked == true);
        var counts = _densityCounts;
        var scale = DensityScale.Of(counts?.Zones.Values ?? []);
        Map.Density = [.. (counts?.Zones ?? new Dictionary<(int X, int Z), int>()).Select(z => (z.Key.X, z.Key.Z, MapView.DensityColor(scale.StepOf(z.Value), scale.Steps)))];
        Map.RequestNextFrameRendering();
        DensityLegend.Children.Clear();
        DensityLegend.Children.AddRange(Enumerable.Range(0, scale.Steps).Select(i => LegendStep(scale, i)));
        _heaviest = counts?.Heaviest(HeaviestShown) ?? [];
        DensityList.ItemsSource = _heaviest.Select(h => Lang.T("density.heaviest.line", h.Zone.X, h.Zone.Z, h.Count, counts!.Around(h.Zone.X, h.Zone.Z))).ToList();
        _densityCounted.IsVisible = scale.Steps > 0;
        if (counts != null)
        {
            string found = scale.Steps == 0 ? Lang.T("density.msg.none") : Lang.T("density.msg.found", counts.Total, counts.Zones.Count);
            DensityInfo.Text = $"{found} {_densityFrom}";
        }
        ShowDensitySpot();
    }

    /// <summary>What the picked zone holds: how many, with its neighbours, and its most common kinds.</summary>
    private void ShowDensitySpot()
    {
        if (_densityCounts is not { } counts || Spot is not var (x, z))
        {
            DensitySpot.Text = Lang.T("density.spot.none");
            return;
        }
        var kinds = counts.Kinds(x, z);
        var named = kinds.Take(KindsShown).Select(k => Lang.T("map.msg.count", k.Count, k.Name));
        string most = string.Join(" · ", kinds.Count > KindsShown ? named.Append(Lang.T("map.msg.more", kinds.Count - KindsShown)) : named);
        const int Side = DensityCounts.Side;
        DensitySpot.Text = string.Join("\n", new[]
        {
            NotGenerated(x, z) ? Lang.T("density.spot.notGenerated", x, z) : Lang.T("density.spot.zone", x, z, counts.At(x, z)),
            most,
            Lang.T("density.spot.around", counts.Around(x, z), Side, Side * Side),
        }.Where(t => t.Length > 0));
    }

    /// <summary>One of the heaviest zones picked in the list: the map goes there.</summary>
    /// <param name="i">Its place in the list.</param>
    internal void GoToHeavy(int i)
    {
        if (i < 0 || i >= _heaviest.Count)
        {
            return;
        }
        var (x, z) = _heaviest[i].Zone;
        Map.LookAt(x * 64, z * 64, MathF.Min(Map.MetersPerPixel, 1f));
        Pick(x, z);
    }

    /// <summary>What the cursor line adds while the density is shown: how many objects the zone under the mouse holds.</summary>
    private string DensityAt(int x, int z) => _densityCounts is { } counts ? Lang.T(NotGenerated(x, z) ? "density.cursor.notGenerated" : "density.cursor", counts.At(x, z)) : "";

    /// <summary>
    /// Whether a zone without colour is one the game has not made yet: the map draws its forest all the same, from the
    /// seed, so it is not to be taken for an empty one.
    /// </summary>
    private bool NotGenerated(int x, int z) => _densityCounts?.At(x, z) == 0 && _session?.World.Zones is { } zones && !zones.Generated.Contains(((short)x, (short)z));
}
