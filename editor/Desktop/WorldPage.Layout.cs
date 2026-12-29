using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>The page's layout: the bar with what waits, then the cards in two columns.</summary>
public sealed partial class WorldPage
{
    /// <summary>Back to the map.</summary>
    internal Button BackButton { get; } = new Button { Content = Icons.With("back", Lang.T("worldPage.label.back")), FontSize = 12.5 }.Classed("ghost").Tip("worldPage.back");
    /// <summary>What is waiting to be saved, of the whole world.</summary>
    internal TextBlock Pending { get; } = Line(12, Ui.Text);
    /// <summary>Saves the whole world.</summary>
    internal Button SaveButton { get; } = new Button { Content = Lang.T("map.label.save"), FontSize = 12.5 }.Classed("primary").Tip("map.save");
    /// <summary>Drops everything that waits.</summary>
    internal Button DiscardButton { get; } = new Button { Content = Lang.T("common.discard"), FontSize = 12 }.Tip("map.discard");
    /// <summary>Takes the last change of the settings back.</summary>
    internal Button UndoButton { get; } = new Button { Content = Icons.Make("undo", 16), Padding = new Thickness(6) }.Classed("ghost");
    /// <summary>Makes the last change taken back again.</summary>
    internal Button RedoButton { get; } = new Button { Content = Icons.Make("redo", 16), Padding = new Thickness(6) }.Classed("ghost");
    /// <summary>Why the settings can only be looked at.</summary>
    internal TextBlock Fixed { get; } = Line(12.5, Ui.Accent);
    /// <summary>What the last change did, or why it was not made.</summary>
    internal TextBlock Message { get; } = Line(12.5, Ui.Muted);

    /// <summary>What waits, with its buttons (not live).</summary>
    private readonly StackPanel _changesRow = new() { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
    /// <summary>The cards.</summary>
    private readonly Grid _cards = new() { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = Ui.Gap };

    /// <summary>Builds the page.</summary>
    private Grid BuildView()
    {
        // Its room is always there: the cards don't move under the mouse as it comes and goes.
        Message.MinHeight = 18;
        Message.IsVisible = !Session.IsLive;
        Pending.VerticalAlignment = VerticalAlignment.Center;
        Pending.MaxWidth = 420;
        _changesRow.Children.AddRange([UndoButton, RedoButton, Pending, SaveButton, DiscardButton]);
        var title = new TextBlock { Text = Lang.T("worldPage.head.title", Session.World.Name), TextTrimming = TextTrimming.CharacterEllipsis };
        var bar = new Border
        {
            Background = Ui.Panel,
            BorderBrush = Ui.Line,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = Ui.Pad,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 10,
                Children = { BackButton, Ui.Col(Ui.Titled(title, () => HelpTopics.WorldSettings), 1), Ui.Col(_changesRow, 2) },
            },
        };
        _cards.Children.Add(BuildProgress());
        _cards.Children.Add(Ui.Col(new StackPanel { Spacing = Ui.Gap, Children = { BuildTime(), BuildModifiers() } }, 1));
        var page = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Spacing = Ui.Gap, MaxWidth = 1160, Margin = new Thickness(14), Children = { Fixed, Message, _cards } },
        };
        Grid.SetRow(page, 1);
        return new Grid { Background = Ui.Bg, RowDefinitions = new RowDefinitions("Auto,*"), Children = { bar, page } };
    }

    /// <summary>Wires the buttons.</summary>
    private void Wire()
    {
        BackButton.Click += (_, _) => BackRequested?.Invoke();
        SaveButton.Click += (_, _) => SaveRequested?.Invoke();
        DiscardButton.Click += (_, _) => DiscardRequested?.Invoke();
        UndoButton.Click += (_, _) => Undo();
        RedoButton.Click += (_, _) => Redo();
        WireProgress();
        WireTime();
    }

    /// <summary>A card's heading.</summary>
    private static TextBlock Head(string text) => new() { Text = text, FontSize = 15, FontWeight = FontWeight.SemiBold };

    /// <summary>A card at the top of its column.</summary>
    private static Border Card(StackPanel content)
    {
        var card = Ui.Card(content);
        card.VerticalAlignment = VerticalAlignment.Top;
        return card;
    }
}
