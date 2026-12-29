using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Inspect on a dungeon's entrance: its layout from above, level by level, and what is inside with counts. A click on a
/// line, or on a dot of the plan, takes the view to that object and selects it. It shows; it changes nothing.
/// </summary>
internal sealed partial class DungeonInfoPanel
{
    /// <summary>The floating card, hidden until shown; the window places it over the view.</summary>
    public Control Card { get; }
    /// <summary>The dungeon's name.</summary>
    internal TextBlock Title { get; } = new();
    /// <summary>How many rooms and levels it has, or why there is nothing to show.</summary>
    internal TextBlock Summary { get; } = new() { FontSize = 12, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap };
    /// <summary>Takes the view up into the dungeon.</summary>
    internal Button Go { get; } = new Button { Content = Lang.T("dungeon.label.toDungeon"), FontSize = 12 }.Tip("inside.go");
    /// <summary>Takes the view back down to its entrance.</summary>
    internal Button Back { get; } = new Button { Content = Lang.T("dungeon.label.toEntrance"), FontSize = 12 }.Tip("inside.back");
    /// <summary>The levels, one button each; hidden for a dungeon of one level.</summary>
    internal WrapPanel Levels { get; } = new() { ItemSpacing = 4, LineSpacing = 4 };
    /// <summary>The level shown, seen from above.</summary>
    internal DungeonPlanView Plan { get; } = new(318, 230);
    /// <summary>What is inside: a heading for each group, and its lines.</summary>
    internal StackPanel Lists { get; } = new() { Spacing = 2 };
    /// <summary>What the plan's colours mean, and the plan and lists under it.</summary>
    private readonly StackPanel _body;

    /// <summary>The dungeon shown; null: none.</summary>
    internal DungeonSite? Site { get; private set; }
    /// <summary>The level of the plan.</summary>
    internal int Level { get; private set; }

    /// <summary>Go to the dungeon was clicked.</summary>
    public event Action<DungeonSite>? GoAsked;
    /// <summary>Go to the entrance was clicked.</summary>
    public event Action<DungeonSite>? BackAsked;
    /// <summary>A level was chosen.</summary>
    public event Action<DungeonSite, int>? LevelChosen;
    /// <summary>A thing found was clicked: the view goes to it.</summary>
    public event Action<DungeonSite, DungeonContents.Found>? ThingAsked;
    /// <summary>Its close button was clicked.</summary>
    public event Action? Closed;

    /// <summary>The card, empty until a dungeon is shown.</summary>
    public DungeonInfoPanel()
    {
        var close = new Button { Content = Icons.Make("close", 14), Padding = new Thickness(5), HorizontalAlignment = HorizontalAlignment.Right }.Classed("ghost").Tip("card.close");
        close.Click += (_, _) => { Clear(); Closed?.Invoke(); };
        Go.Click += (_, _) => { if (Site is { } s) { GoAsked?.Invoke(s); } };
        Back.Click += (_, _) => { if (Site is { } s) { BackAsked?.Invoke(s); } };
        _body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Levels,
                new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = Plan, HorizontalAlignment = HorizontalAlignment.Left },
                Legend(),
                Lists,
            },
        };
        Card = Ui.AsCard(new Border
        {
            IsVisible = false,
            Child = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = new StackPanel
                {
                    Width = 320,
                    // Beside the scroll bar, not under it.
                    Margin = new Thickness(0, 0, 14, 0),
                    Spacing = 6,
                    Children =
                    {
                        new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Ui.Titled(Title, () => HelpTopics.LookInside), Ui.Col(close, 1) } },
                        Summary,
                        new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { Go, Back } },
                        _body,
                    },
                },
            },
        });
    }

    /// <summary>Shows a dungeon; the one shown already (read again after a change) keeps its level.</summary>
    /// <param name="site">The dungeon.</param>
    /// <param name="level">The level to show; null: the one a player arrives on, or the one shown.</param>
    public void Show(DungeonSite site, int? level = null)
    {
        bool again = Site is { } had && had.Arrival == site.Arrival;
        Site = site;
        int levels = Math.Max(1, site.Layout.Floors.Count);
        Level = Math.Clamp(level ?? (again ? Level : site.ArrivalLevel), 0, levels - 1);
        Title.Text = site.Name.Shown;
        Summary.Text = SummaryOf(site);
        Go.IsEnabled = _body.IsVisible = site.Problem == null;
        Back.IsVisible = site.Entrance != null;
        FillLevels(levels);
        FillLists(site);
        DrawPlan();
    }

    /// <summary>Forgets the dungeon shown and hides the card.</summary>
    public void Clear()
    {
        Site = null;
        Card.IsVisible = false;
    }

    /// <summary>The line under the name: how many rooms and levels, or why there is nothing to show.</summary>
    private static string SummaryOf(DungeonSite site)
    {
        if (site.Problem is { } why)
        {
            return why.Shown;
        }
        int levels = Math.Max(1, site.Layout.Floors.Count);
        string on = levels == 1 ? Lang.T("dungeon.levels.one") : Lang.T("dungeon.levels.many", levels);
        return site.Rooms is int rooms ? Lang.T("inside.summary.rooms", rooms, on)
            : site.Layout.Areas.Count > 0 ? Lang.T("inside.summary.pieces", on) : Lang.T("inside.summary.cave");
    }

    /// <summary>A button for each level, the lowest first; a click shows it in the plan and in the view.</summary>
    private void FillLevels(int levels)
    {
        Levels.Children.Clear();
        Levels.IsVisible = levels > 1;
        for (int l = 0; l < levels; l++)
        {
            int at = l;
            var b = new ToggleButton { Content = Lang.T("dungeon.label.level", l + 1), FontSize = 11, IsChecked = l == Level, Padding = new Thickness(6, 2) }.Tip("inside.level");
            b.Click += (_, _) =>
            {
                ShowLevel(at);
                if (Site is { } s)
                {
                    LevelChosen?.Invoke(s, at);
                }
            };
            Levels.Children.Add(b);
        }
    }

    /// <summary>Shows a level in the plan.</summary>
    internal void ShowLevel(int level)
    {
        Level = level;
        for (int i = 0; i < Levels.Children.Count; i++)
        {
            ((ToggleButton)Levels.Children[i]).IsChecked = i == level;
        }
        DrawPlan();
    }

    /// <summary>A thing was clicked, in the lists or on the plan: its level is shown, and the view asked to it.</summary>
    private void Ask(DungeonContents.Found f)
    {
        if (Site is { } site)
        {
            ShowLevel(site.Layout.LevelOf(f.Position));
            ThingAsked?.Invoke(site, f);
        }
    }
}
