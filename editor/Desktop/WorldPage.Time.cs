using Avalonia.Controls;
using Avalonia.Layout;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>The Time card: the world's day and hour, which can be put later.</summary>
public sealed partial class WorldPage
{
    /// <summary>The day and hour the world is at.</summary>
    internal TextBlock Now { get; } = Line(13, Ui.Text);
    /// <summary>The day to put the world at.</summary>
    internal NumericUpDown DayBox { get; } = new NumericUpDown { Minimum = 0, Increment = 1, FormatString = "0", Width = 90, FontSize = 12.5 }.Tip("worldPage.day");
    /// <summary>The hour to put the world at.</summary>
    internal NumericUpDown HourBox { get; } = new NumericUpDown { Minimum = 0, Maximum = 23, Increment = 1, FormatString = "00", Width = 64, FontSize = 12.5 }.Tip("worldPage.hour");
    /// <summary>The minute to put the world at.</summary>
    internal NumericUpDown MinuteBox { get; } = new NumericUpDown { Minimum = 0, Maximum = 59, Increment = 5, FormatString = "00", Width = 64, FontSize = 12.5 }.Tip("worldPage.hour");
    /// <summary>Puts the world at the day and hour of the boxes.</summary>
    internal Button SetTime { get; } = new Button { Content = Lang.T("worldPage.label.setTime"), FontSize = 12.5 }.Tip("worldPage.setTime");
    /// <summary>Puts the world at the next morning.</summary>
    internal Button NextMorning { get; } = new Button { Content = Lang.T("worldPage.label.nextMorning"), FontSize = 12.5 }.Tip("worldPage.nextMorning");

    /// <summary>The boxes and the buttons.</summary>
    private readonly StackPanel _setTime = new() { Spacing = 8 };

    /// <summary>Builds the card.</summary>
    private Border BuildTime()
    {
        static TextBlock Word(string text) => new() { Text = text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
        static StackPanel Row(params Control[] row)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            line.Children.AddRange(row);
            return line;
        }
        _setTime.Children.AddRange(
        [
            Row(Row(Word(Lang.T("worldPage.label.day")), DayBox), Row(Word(Lang.T("worldPage.label.hour")), HourBox), Row(Word(":"), MinuteBox), SetTime),
            NextMorning,
            Ui.Hint(Lang.T("worldPage.hint.time")),
        ]);
        return Card(new StackPanel { Spacing = 8, Children = { Head(Lang.T("worldPage.head.time")), Now, _setTime } });
    }

    /// <summary>Wires the buttons.</summary>
    private void WireTime()
    {
        SetTime.Click += (_, _) => PutAt((int)(DayBox.Value ?? 0), ((int)(HourBox.Value ?? 0) * 60) + (int)(MinuteBox.Value ?? 0));
        NextMorning.Click += (_, _) =>
        {
            if (Session.Settings is { } s && _options.DayLength > 0)
            {
                var (day, minute) = WorldClock.At(s.Time, _options.DayLength);
                PutAt(minute < WorldClock.Morning ? day : day + 1, WorldClock.Morning);
            }
        };
    }

    /// <summary>Puts the world at a day and minute.</summary>
    private void PutAt(int day, int minute) =>
        Change((save, edit) => WorldChoices.SetTime(save, edit, _options, day, minute), Said.Of("worldPage.undo.time", day, WorldChoices.Clock(minute)));

    /// <summary>Shows the day and hour.</summary>
    private void ShowTime(WorldSettings settings, bool editable)
    {
        if (_options.DayLength <= 0)
        {
            Now.Text = Lang.T("worldPage.error.noClock");
            _setTime.IsVisible = false;
            return;
        }
        var (day, minute) = WorldClock.At(settings.Time, _options.DayLength);
        Now.Text = Lang.T("worldPage.time.now", day, WorldChoices.Clock(minute));
        _setTime.IsVisible = editable;
        DayBox.Maximum = Math.Max(WorldChoices.LastDay, day);
        DayBox.Value = day;
        HourBox.Value = minute / 60;
        MinuteBox.Value = minute % 60;
    }
}
