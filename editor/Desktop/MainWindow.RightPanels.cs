using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public sealed partial class MainWindow
{
    /// <summary>
    /// The driver: the right-hand panel by name (view, history, bookmarks, help or none).
    /// </summary>
    internal void ShowRightPanel(string name) => ShowRight(name switch { "view" => ViewPanelCard, "history" => History.Card, "bookmarks" => BookmarksCard, "help" => HelpCard, _ => null });

    /// <summary>
    /// The right-hand panel chosen last (remembered between runs; null: none): what comes back when the Inspector, which
    /// takes its place for a while, closes. A dungeon being inspected comes back first. In the Workshop, its Materials panel when it was left open.
    /// </summary>
    internal Control? ChosenRight() => DungeonInfo.Site != null ? DungeonInfo.Card : _kept != null ? (Prefs.Get("workshop.materials", true) ? Materials.Card : null)
        : Prefs.Get("panel.right", "view") switch { "help" => HelpCard, "history" => History.Card, "bookmarks" => BookmarksCard, "none" => null, _ => ViewPanelCard };

    /// <summary>
    /// The right-hand panels share the place under the top bar: one at a time (null: none). The choice is remembered.
    /// </summary>
    internal void ShowRight(Control? panel)
    {
        // Remembered for the worlds only: the Workshop's own choice (Materials or none) is kept apart (ShowMaterials).
        if (_kept == null && (panel == ViewPanelCard || panel == HelpCard || panel == History.Card || panel == BookmarksCard || panel == null))
        {
            Prefs.Set("panel.right", panel == ViewPanelCard ? "view" : panel == HelpCard ? "help" : panel == History.Card ? "history" : panel == BookmarksCard ? "bookmarks" : "none");
        }
        ViewPanelCard.IsVisible = panel == ViewPanelCard;
        HelpCard.IsVisible = panel == HelpCard;
        ShowBookmarksCard(panel == BookmarksCard);
        DungeonInfo.Card.IsVisible = panel == DungeonInfo.Card;
        Materials.Card.IsVisible = panel == Materials.Card;
        // Shown again (its button, the Inspector closing, the Workshop opening): what was built meanwhile is counted.
        if (Materials.Card.IsVisible)
        {
            ShowWorkshopCost();
        }
        MaterialsButton.Classes.Set("on", Materials.Card.IsVisible);
        if (History.Card.IsVisible != (panel == History.Card))
        {
            History.Toggle();
        }
        ViewButton.Classes.Set("on", ViewPanelCard.IsVisible);
        HistoryButton.Classes.Set("on", History.Card.IsVisible);
        HelpButton.Classes.Set("on", HelpCard.IsVisible);
    }

    /// <summary>
    /// A thin upright line between groups of the top bar.
    /// </summary>
    private static Border Sep() => new() { Width = 1, Height = 26, Background = Ui.Line, Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>
    /// The top bar (the web editor's): back to the map, the names, undo and redo, what is waiting to be saved and Save,
    /// and the right-hand panels.
    /// </summary>
    private Border TopBar()
    {
        UndoButton.Click += async (_, _) => await Undo();
        MapButton.Click += async (_, _) =>
        {
            if (InWorkshop)
            {
                await LeaveWorkshop();
            }
            else
            {
                ShowMap();
            }
        };
        MapButton.Tip("top.map");
        ToolTip.SetTip(UndoButton, Lang.T("top.undo"));
        ToolTip.SetTip(RedoButton, Lang.T("top.redo"));
        HistoryButton.Click += (_, _) => ShowRight(History.Card.IsVisible ? null : History.Card);
        History.Closed += () => HistoryButton.Classes.Set("on", false);
        HistoryButton.Tip("top.history");
        ViewButton.Click += (_, _) => ShowRight(ViewPanelCard.IsVisible ? null : ViewPanelCard);
        ViewButton.Tip("top.view");
        HelpButton.Click += (_, _) => ShowRight(HelpCard.IsVisible ? null : HelpCard);
        HelpButton.Tip("top.help");
        MaterialsButton.Click += (_, _) => ShowMaterials(!Materials.Card.IsVisible);
        MaterialsButton.Tip("top.materials");
        Materials.Closed += () => ShowMaterials(false);
        RedoButton.Click += async (_, _) => await Redo();
        SaveButton.Click += async (_, _) => await Save();
        SaveButton.Tip("top.save");
        ToolTip.SetTip(_liveBadge, Lang.T("top.liveBadge"));
        _pendingPill.Child = PendingText;
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { TitleText, SubtitleText } };
        // The names take what the buttons leave and end in "…" when that is too little: the buttons on the right always
        // fit. Kept to the left, the names' column is only as wide as they are when there is room.
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        var left = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10, HorizontalAlignment = HorizontalAlignment.Left, Children = { MapButton, Ui.Col(names, 1), Ui.Col(AreaNav, 2) } };
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { UndoButton, RedoButton, Sep(), _liveBadge, PlayersControl(), ReloadButton, AutoApplyBox, SupportBox, _pendingPill, DiscardButton, SaveButton, Sep(), ExportButton, MaterialsButton, HistoryButton, ViewButton, HelpButton },
        };
        Grid.SetColumn(right, 1);
        bar.Children.Add(left);
        bar.Children.Add(right);
        // Too narrow even with the names ended in "…": the buttons drop their words (FitTopBar).
        bar.LayoutUpdated += (_, _) => FitTopBar(bar.Bounds.Width,
            right.DesiredSize.Width + MapButton.DesiredSize.Width + AreaNav.DesiredSize.Width + bar.ColumnSpacing + 2 * left.ColumnSpacing);
        var card = Ui.Card(bar);
        card.Height = 50;
        card.Padding = new Thickness(Ui.Pad.Left, 0);
        card.Margin = new Thickness(10, 10, 10, 0);
        card.VerticalAlignment = VerticalAlignment.Top;
        return card;
    }

    /// <summary>
    /// The status bar's cursor readout: where the pointer is on the ground (see CursorReadout).
    /// </summary>
    internal TextBlock CursorText { get; } = new() { FontSize = 12, Foreground = Ui.Muted, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };

    /// <summary>
    /// Where the pointer last was on the 3D view (null: off it), so the readout can follow a stroke's changes.
    /// </summary>
    private Point? _cursorAt;

    /// <summary>
    /// Shows the Workshop's Materials panel (true) or closes it; the choice is kept for the next time the Workshop opens.
    /// </summary>
    internal void ShowMaterials(bool on)
    {
        Prefs.Set("workshop.materials", on);
        ShowRight(on ? Materials.Card : null);
    }

    /// <summary>
    /// Keeps the right-hand panels and the tool column (the rail scrolls when it is too short) above the Build dock while
    /// it is shown (it spans the bottom of the view), and back down to the status bar when it goes.
    /// </summary>
    private void KeepRightPanelsAboveDock()
    {
        void Fit()
        {
            double bottom = BuildPanel.Card.IsVisible ? BuildPanel.Card.Margin.Bottom + BuildPanel.Card.Bounds.Height + Ui.Gap : 58;
            foreach (var right in new[] { ViewPanelCard, History.Card, Inspector.Card, HelpCard, Materials.Card, BookmarksCard, DungeonInfo.Card, Tools.Rail.Parent as Control }.OfType<Control>())
            {
                right.Margin = new Thickness(right.Margin.Left, right.Margin.Top, right.Margin.Right, bottom);
            }
        }
        BuildPanel.Card.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty || e.Property == BoundsProperty)
            {
                Fit();
            }
        };
    }
}
