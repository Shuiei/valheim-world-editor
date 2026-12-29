using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The object density's controls: the switch among the map's options, and its panel with what is counted, the legend,
/// the picked zone and the heaviest zones.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>What can be counted, in the list's order.</summary>
    private static readonly DensityGroup[] DensityGroupsShown = [DensityGroup.Everything, DensityGroup.Built, DensityGroup.Creatures, DensityGroup.Items, DensityGroup.Lights];

    /// <summary>Colours each zone by how many objects it holds, and shows the density's panel.</summary>
    internal CheckBox DensityBox { get; } = new() { Content = Lang.T("density.label.show"), FontSize = 12 };
    /// <summary>What is counted (<see cref="DensityGroupsShown"/>).</summary>
    internal ComboBox DensityWhat { get; } = new()
    {
        ItemsSource = new[] { Lang.T("density.what.everything"), Lang.T("density.what.built"), Lang.T("density.what.creatures"), Lang.T("density.what.items"), Lang.T("density.what.lights") },
        SelectedIndex = 0,
        FontSize = 12,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
    /// <summary>Counts the game's bookkeeping objects too.</summary>
    internal CheckBox DensityOwnBox { get; } = new() { Content = new TextBlock { Text = Lang.T("density.label.own"), TextWrapping = TextWrapping.Wrap }, FontSize = 12 };
    /// <summary>How far the count is, what it found and in what, or what went wrong.</summary>
    internal TextBlock DensityInfo { get; } = Small();
    /// <summary>Counts again.</summary>
    internal Button DensityAgainButton { get; } = new() { Content = Icons.With("reload", Lang.T("density.label.again")), FontSize = 12 };
    /// <summary>Stops the count under way; shown while there is one.</summary>
    internal Button DensityStopButton { get; } = new() { Content = Lang.T("density.label.stop"), FontSize = 12, IsVisible = false };
    /// <summary>The colours, with how many objects each stands for.</summary>
    internal WrapPanel DensityLegend { get; } = new() { ItemSpacing = 10, LineSpacing = 2 };
    /// <summary>The picked zone: how many it holds, with its neighbours, and its most common kinds.</summary>
    internal TextBlock DensitySpot { get; } = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    /// <summary>The heaviest zones; picking one goes there.</summary>
    internal ListBox DensityList { get; } = new() { MaxHeight = 190, FontSize = 11 };
    /// <summary>What a count fills: the legend, the picked zone and the heaviest zones; hidden until there is one.</summary>
    private readonly StackPanel _densityCounted = new() { Spacing = 6, IsVisible = false };

    /// <summary>A small muted text that wraps.</summary>
    private static TextBlock Small() => new() { FontSize = 11, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap };

    /// <summary>Builds the density's panel, shown while its switch is on.</summary>
    private StackPanel BuildDensity()
    {
        DensityBox.Tip("map.density");
        DensityWhat.Tip("map.densityWhat");
        DensityOwnBox.Tip("map.densityOwn");
        DensityAgainButton.Tip("map.densityAgain");
        DensityStopButton.Tip("map.densityStop");
        DensityList.Tip("map.densityList");
        var none = Small();
        none.Text = Lang.T("density.legend.none");
        _densityCounted.Children.AddRange([H2(Lang.T("density.head.legend")), DensityLegend, none, H2(Lang.T("density.head.spot")), DensitySpot, H2(Lang.T("density.head.heaviest")), DensityList]);
        var hint = Small();
        hint.Text = Lang.T("density.hint");
        var panel = new StackPanel
        {
            Spacing = 6,
            IsVisible = false,
            Children =
            {
                Ui.Title(Lang.T("density.label.show"), HelpTopics.Density),
                hint,
                DensityWhat,
                DensityOwnBox,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { DensityAgainButton, DensityStopButton } },
                DensityInfo,
                _densityCounted,
            },
        };
        DensityBox.IsCheckedChanged += async (_, _) =>
        {
            panel.IsVisible = DensityBox.IsChecked == true;
            await CountDensity();
        };
        DensityWhat.SelectionChanged += (_, _) => ShowDensity();
        DensityOwnBox.IsCheckedChanged += (_, _) => ShowDensity();
        DensityAgainButton.Click += async (_, _) => await CountDensity();
        DensityStopButton.Click += (_, _) =>
        {
            StopDensity();
            DensityInfo.Text = Lang.T("density.msg.stopped");
        };
        DensityList.SelectionChanged += (_, _) => GoToHeavy(DensityList.SelectedIndex);
        return panel;
    }

    /// <summary>One colour of the legend, with how many objects it stands for.</summary>
    /// <param name="scale">The scale.</param>
    /// <param name="step">The step.</param>
    private static StackPanel LegendStep(DensityScale scale, int step)
    {
        var (from, to) = scale.Range(step);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children =
            {
                new Border { Width = 16, Height = 12, Background = new SolidColorBrush(MapView.DensityColor(step, scale.Steps)), BorderBrush = Ui.Muted, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = from == to ? Lang.T("density.legend.one", from) : Lang.T("density.legend.step", from, to), FontSize = 11, VerticalAlignment = VerticalAlignment.Center },
            },
        };
    }
}
