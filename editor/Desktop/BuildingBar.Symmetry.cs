using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

// The bar's symmetry (Build and Select): what pieces are repeated about, and its axis put and turned.
public sealed partial class BuildingBar
{
    /// <summary>The symmetry: Off, one axis, two axes, or 3, 4, 6 or 8 times round a point (<see cref="SymmetryKind"/>'s order).</summary>
    internal ComboBox SymmetryBox { get; } = new()
    {
        ItemsSource = new[]
        {
            Lang.T("build.grid.off"), Lang.T("build.symmetry.oneAxis"), Lang.T("build.symmetry.twoAxes"),
            Lang.T("build.symmetry.around", 3), Lang.T("build.symmetry.around", 4), Lang.T("build.symmetry.around", 6), Lang.T("build.symmetry.around", 8),
        },
        SelectedIndex = 0,
        FontSize = 12,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>The axis follows the pointer until a click in the view; lit meanwhile.</summary>
    internal Button AxisButton { get; } = new() { Content = Lang.T("build.label.placeAxis"), FontSize = 11.5, Padding = new Thickness(8, 2), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Turns the axis by 45° (nothing to turn round a point).</summary>
    internal Button AxisTurn { get; } = new() { Content = Lang.T("build.label.turnAxis"), FontSize = 11.5, Padding = new Thickness(8, 2), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>The symmetry's part of the bar (Build and Select), with the line before it.</summary>
    private readonly Control _symmetryPart, _symmetrySep;

    /// <summary>A symmetry was chosen.</summary>
    public event Action<SymmetryKind>? SymmetryChosen;

    /// <summary>Place axis was clicked.</summary>
    public event Action? AxisAsked;

    /// <summary>Turn axis was clicked.</summary>
    public event Action? AxisTurnAsked;

    /// <summary>Wires the symmetry's controls.</summary>
    private void WireSymmetry()
    {
        SymmetryBox.SelectionChanged += (_, _) => SymmetryChosen?.Invoke((SymmetryKind)Math.Max(0, SymmetryBox.SelectedIndex));
        AxisButton.Click += (_, _) => AxisAsked?.Invoke();
        AxisTurn.Click += (_, _) => AxisTurnAsked?.Invoke();
        SymmetryBox.Tip("build.symmetry");
        AxisButton.Tip("build.placeAxis");
        AxisTurn.Tip("build.turnAxis");
    }

    /// <summary>Shows the symmetry the view has.</summary>
    /// <param name="kind">What pieces are repeated about.</param>
    /// <param name="placing">Whether its axis follows the pointer.</param>
    public void ShowSymmetry(SymmetryKind kind, bool placing)
    {
        SymmetryBox.SelectedIndex = (int)kind;
        AxisButton.IsVisible = kind != SymmetryKind.Off;
        AxisTurn.IsVisible = kind is SymmetryKind.OneAxis or SymmetryKind.TwoAxes;
        AxisButton.Classes.Set("on", placing);
    }
}
