using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// The View panel's Time of day (Look): the hour the 3D view is lit at, by a slider or one of three quick choices.
public sealed partial class MainWindow
{
    /// <summary>
    /// The hour the view is lit at, midday at first (a quarter of an hour a step).
    /// </summary>
    internal Slider HourSlider { get; private set; } = null!;

    /// <summary>
    /// The hour shown beside the label.
    /// </summary>
    internal TextBlock HourText { get; } = new() { MinWidth = 40, TextAlignment = Avalonia.Media.TextAlignment.Right };

    /// <summary>
    /// The quick choices: midday, the sun about to set, and the middle of the night.
    /// </summary>
    internal Button DayButton { get; } = new() { Content = Lang.T("view.time.day"), FontSize = 12 };
    /// <summary>See <see cref="DayButton"/>.</summary>
    internal Button DuskButton { get; } = new() { Content = Lang.T("view.time.dusk"), FontSize = 12 };
    /// <summary>See <see cref="DayButton"/>.</summary>
    internal Button NightButton { get; } = new() { Content = Lang.T("view.time.night"), FontSize = 12 };

    /// <summary>
    /// An hour as a clock shows it (17.5: 17:30).
    /// </summary>
    internal static string Clock(double hour)
    {
        int minutes = (int)Math.Round(hour * 60);
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    /// <summary>
    /// The Time of day's rows: its label with the hour, the slider, and the quick choices.
    /// </summary>
    private StackPanel HourRows()
    {
        HourSlider = Ui.Slide(0, 24, 0.25, View.Hour, HourText, Clock, h => View.Hour = (float)h).Tip("view.time");
        // The theme's slider is 52 pixels tall around its thin track: some of that room taken back.
        HourSlider.Margin = new Thickness(0, -12);
        var label = new TextBlock { Text = Lang.T("view.label.time"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        Tips.Label(label, HourSlider);
        var choices = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var (button, tip, hour) in new[] { (DayButton, "view.timeDay", DayLight.NoonHour), (DuskButton, "view.timeDusk", DayLight.DuskHour), (NightButton, "view.timeNight", DayLight.NightHour) })
        {
            button.Tip(tip);
            button.Click += (_, _) => HourSlider.Value = hour;
            choices.Children.Add(button);
        }
        return new StackPanel
        {
            Spacing = 2,
            // At the right, clear of the panel's scroll bar.
            Margin = new Thickness(0, 4, 14, 0),
            Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { label, Ui.Col(HourText, 1) } }, HourSlider, choices },
        };
    }
}
