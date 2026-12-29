using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// What a click on a dungeon's entrance in the 3D view offers, beside the pointer: go to the dungeon, or inspect it.
/// It says that a dungeon is there and no more, until one is chosen. The next click beside it puts it away.
/// </summary>
internal sealed class EntranceCard
{
    /// <summary>The card, hidden until an entrance is clicked; the window lays it over the view.</summary>
    public Control Card { get; }
    /// <summary>The dungeon's name.</summary>
    internal TextBlock Title { get; } = new() { FontWeight = FontWeight.SemiBold, FontSize = 13 };
    /// <summary>Takes the view up into the dungeon.</summary>
    internal Button Go { get; } = new Button { Content = Lang.T("dungeon.label.toDungeon"), FontSize = 12 }.Tip("inside.go");
    /// <summary>Opens the panel about the dungeon.</summary>
    internal Button Inspect { get; } = new Button { Content = Lang.T("inside.label.inspect"), FontSize = 12 }.Tip("inside.inspect");

    /// <summary>A dungeon was asked for: its entrance's place, and whether to inspect it (else go to it).</summary>
    public event Action<Vector3, bool>? Asked;

    /// <summary>The entrance clicked.</summary>
    private Vector3 _entrance;

    /// <summary>The card, hidden.</summary>
    public EntranceCard()
    {
        Go.Click += (_, _) => Ask(false);
        Inspect.Click += (_, _) => Ask(true);
        Card = Ui.AsCard(new Border
        {
            IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new StackPanel { Spacing = 6, Children = { Title, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { Go, Inspect } } } },
        });
    }

    /// <summary>Shows the card for an entrance.</summary>
    /// <param name="name">What the dungeon is called.</param>
    /// <param name="entrance">Where the entrance is, in world metres.</param>
    /// <param name="at">Where it was clicked, on the view.</param>
    /// <param name="view">The view's size: the card is kept inside it.</param>
    public void Show(Said name, Vector3 entrance, Point at, Size view)
    {
        Title.Text = name.Shown;
        _entrance = entrance;
        Card.Margin = default;
        Card.IsVisible = true;
        Card.Measure(Size.Infinity);
        var size = Card.DesiredSize;
        Card.Margin = new Thickness(Math.Clamp(at.X + 12, 0, Math.Max(0, view.Width - size.Width)), Math.Clamp(at.Y + 12, 0, Math.Max(0, view.Height - size.Height)), 0, 0);
    }

    /// <summary>Puts the card away.</summary>
    public void Hide() => Card.IsVisible = false;

    /// <summary>One of its two buttons was clicked.</summary>
    private void Ask(bool inspect)
    {
        Hide();
        Asked?.Invoke(_entrance, inspect);
    }
}
