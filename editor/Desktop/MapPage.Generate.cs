using Avalonia.Controls;
using Avalonia.Layout;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Zones to generate, picked on the map: the ones in the zone filter's biomes and distances, or those round the picked
/// spot. The window asks and writes them (GenerateRequested). Not for a live world: the running game makes its own.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>The largest radius round a spot, in zones: as many as can be made in one go.</summary>
    internal const int MaxGenerateRadius = 28;

    /// <summary>Zones to generate, asked for.</summary>
    public event Action<IReadOnlyList<(int X, int Z)>>? GenerateRequested;

    /// <summary>Generates the zones of the filter's biomes and distances (after asking).</summary>
    internal Button GenerateButton { get; } = new() { Content = Lang.T("map.label.generate"), FontSize = 12 };
    /// <summary>Generates the zones round the picked spot (after asking).</summary>
    internal Button GenerateSpotButton { get; } = new() { Content = Lang.T("map.label.generateSpot"), FontSize = 12 };
    /// <summary>How many zones round the picked one, 0 for that one alone.</summary>
    internal NumericUpDown GenerateRadius { get; } = new() { Value = 3, Minimum = 0, Maximum = MaxGenerateRadius, Increment = 1, FormatString = "0", FontSize = 12, MinWidth = 70, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>The picked spot's row to generate the zones round it.</summary>
    private Control BuildGenerateSpot()
    {
        GenerateButton.Tip("map.generate");
        GenerateSpotButton.Tip("map.generateSpot");
        GenerateRadius.Tip("map.generateSpot");
        GenerateButton.Click += async (_, _) => await GenerateMatching();
        GenerateSpotButton.Click += (_, _) => GenerateSpot();
        GenerateRadius.ValueChanged += (_, _) => ShadeRound();
        _generateRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { GenerateSpotButton, GenerateRadius, new TextBlock { Text = Lang.T("map.label.zonesRound"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, Ui.HelpButton(() => HelpTopics.Generate) },
        };
        return _generateRow;
    }

    /// <summary>The row <see cref="BuildGenerateSpot"/> makes: hidden for a live world.</summary>
    private Control? _generateRow;

    /// <summary>Generating is offered for a world's files only.</summary>
    /// <param name="live">Whether the world shown is a running game's.</param>
    private void ShowGenerate(bool live)
    {
        GenerateButton.IsVisible = !live;
        _generateRow!.IsVisible = !live;
    }

    /// <summary>
    /// Asks for the zones not generated yet in the filter's biomes and at its distances from the middle
    /// (<see cref="ZoneFilter.Missing"/>).
    /// </summary>
    internal async Task GenerateMatching()
    {
        if (_session is not { } s)
        {
            return;
        }
        if (RadiusProblem() is string problem)
        {
            await Tell(problem);
            return;
        }
        var filter = Filter();
        var zones = await Task.Run(() => filter.Missing(s.World, (x, z) => (int)s.Terrain.BiomeAt(x * 64f, z * 64f)));
        // Another world shown meanwhile: the zones were the first one's.
        if (_session != s)
        {
            return;
        }
        if (zones.Count == 0)
        {
            await Tell(Lang.T("map.msg.noneToGenerate"));
            return;
        }
        GenerateRequested?.Invoke(zones);
    }

    /// <summary>Asks for the picked zone and those whose middle is within the radius of its own.</summary>
    internal void GenerateSpot()
    {
        if (Spot is var (x, z))
        {
            GenerateRequested?.Invoke(Round(x, z, (int)(GenerateRadius.Value ?? 0)));
        }
    }

    /// <summary>Shades the zones that the radius takes in round the picked one, but those generated already.</summary>
    private void ShadeRound()
    {
        if (Spot is var (x, z) && _session is { } s)
        {
            var generated = s.World.Zones?.Generated ?? [];
            ShadeToGenerate([.. Round(x, z, (int)(GenerateRadius.Value ?? 0)).Where(t => !generated.Contains(((short)t.X, (short)t.Z)))]);
        }
    }

    /// <summary>Shades zones on the map as chosen to generate; none clears it.</summary>
    /// <param name="zones">The zones.</param>
    internal void ShadeToGenerate(IReadOnlyList<(int X, int Z)> zones)
    {
        Map.ToGenerate = zones;
        Map.RequestNextFrameRendering();
    }

    /// <summary>The zones within a radius, in zones, of one.</summary>
    /// <param name="x">Its column.</param>
    /// <param name="z">Its row.</param>
    /// <param name="radius">The radius.</param>
    internal static List<(int X, int Z)> Round(int x, int z, int radius) =>
        [.. from dz in Enumerable.Range(-radius, 2 * radius + 1) from dx in Enumerable.Range(-radius, 2 * radius + 1) where dx * dx + dz * dz <= radius * radius select (x + dx, z + dz)];
}
