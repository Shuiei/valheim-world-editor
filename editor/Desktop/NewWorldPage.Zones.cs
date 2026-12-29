using Avalonia.Controls;
using Avalonia.Layout;
using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// Generating the zones round the start with the new world, so that it can be edited at once: off at first, and only for
/// a world of the game's own rules (a world generation mod lays its places out itself).
/// </summary>
public sealed partial class NewWorldPage : IDisposable
{
    /// <summary>The largest radius offered, in zones.</summary>
    internal const int MaxZonesRadius = WorldCreator.MaxRadius;

    /// <summary>Generate the zones round the start with the world.</summary>
    internal CheckBox ZonesBox { get; } = new CheckBox { Content = Lang.T("newWorld.label.zones"), FontSize = 12 }.Tip("newWorld.zones");
    /// <summary>How many zones from the middle, each way.</summary>
    internal NumericUpDown ZonesRadius { get; } = new NumericUpDown { Value = 5, Minimum = 1, Maximum = MaxZonesRadius, Increment = 1, FormatString = "0", FontSize = 12, MinWidth = 70, IsEnabled = false, VerticalAlignment = VerticalAlignment.Center }.Tip("newWorld.zones");

    /// <summary>How many zones from the middle to generate; 0 for none.</summary>
    internal int Radius => ZonesBox.IsChecked == true && Rules.IsVanilla ? (int)(ZonesRadius.Value ?? 0) : 0;

    /// <summary>The choice's row, shown for the game's own rules only; null until the page is built.</summary>
    private Control? _zonesRow;

    /// <summary>The choice's row, for the world card.</summary>
    private Control ZonesRow()
    {
        ZonesBox.IsCheckedChanged += (_, _) => ZonesRadius.IsEnabled = ZonesBox.IsChecked == true;
        _zonesRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            IsVisible = Rules.IsVanilla,
            Children = { ZonesBox, ZonesRadius, new TextBlock { Text = Lang.T("newWorld.label.zonesEachWay"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center } },
        };
        return _zonesRow;
    }
}
