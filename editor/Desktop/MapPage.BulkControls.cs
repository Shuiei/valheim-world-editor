using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Changing the search's results at once: which are ticked (all of them, those past the list included, or some), and
/// the buttons that change them.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>How many results the list shows at most.</summary>
    internal const int MaxRows = 300;

    /// <summary>A result in the list, with its tick.</summary>
    /// <param name="hit">The result.</param>
    internal sealed class HitRow(WorldSearch.Hit hit)
    {
        /// <summary>The result.</summary>
        public WorldSearch.Hit Hit => hit;

        /// <summary>Whether the bulk changes take it.</summary>
        public bool Ticked { get; private set; }

        /// <summary>The tick was changed other than by its own box.</summary>
        public event Action? Changed;

        /// <summary>Ticks or unticks it.</summary>
        /// <param name="on">Ticked.</param>
        public void Tick(bool on)
        {
            Ticked = on;
            Changed?.Invoke();
        }

        /// <summary>The line the list shows: the object, where it is, and what matched.</summary>
        public override string ToString() => $"{hit.Name}   {hit.X:0}, {hit.Z:0}{(hit.Match != null ? "\n   " + hit.Match : "")}";
    }

    /// <summary>Ticks every result, those the list has no room for too.</summary>
    internal CheckBox AllHitsBox { get; } = new() { FontSize = 12 };
    /// <summary>Deletes the ticked objects.</summary>
    internal Button BulkDeleteButton { get; } = new() { Content = Lang.T("bulk.label.delete"), FontSize = 12 };
    /// <summary>Replaces the ticked objects by another kind.</summary>
    internal Button BulkReplaceButton { get; } = new() { Content = Lang.T("bulk.label.replace"), FontSize = 12 };
    /// <summary>Changes a value of the ticked objects.</summary>
    internal Button BulkValueButton { get; } = new() { Content = Lang.T("bulk.label.value"), FontSize = 12 };
    /// <summary>Takes the ticked items out of their containers.</summary>
    internal Button BulkTakeButton { get; } = new() { Content = Lang.T("bulk.label.take"), FontSize = 12 };
    /// <summary>Changes how many the ticked items' stacks hold.</summary>
    internal Button BulkStackButton { get; } = new() { Content = Lang.T("bulk.label.stack"), FontSize = 12 };
    /// <summary>Finds and replaces a text in the ticked signs and portals.</summary>
    internal Button BulkTextButton { get; } = new() { Content = Lang.T("bulk.label.text"), FontSize = 12 };
    /// <summary>What the last bulk change did, or why it did nothing.</summary>
    internal TextBlock BulkInfo { get; } = new() { FontSize = 11, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap };
    /// <summary>The ticks and the buttons, shown while there are results.</summary>
    private readonly StackPanel _bulk = new() { Spacing = 6, IsVisible = false };

    /// <summary>The list's rows.</summary>
    private List<HitRow> _rows = [];
    /// <summary>How many results the search has in all.</summary>
    private int _total;
    /// <summary>All results are ticked but the <see cref="_except"/> ones; else only those are.</summary>
    private bool _all;
    /// <summary>The results ticked otherwise than <see cref="_all"/> says, by object and item.</summary>
    private readonly HashSet<(int Id, string? Match)> _except = [];
    /// <summary>The boxes are being set from the ticks, not by the player.</summary>
    private bool _settingTicks;

    /// <summary>What tells a result from the others: its object and, for items, which one it holds (a chest is found once for each).</summary>
    private static (int Id, string? Match) KeyOf(WorldSearch.Hit h) => (h.Id, h.Item);

    /// <summary>How many results are ticked.</summary>
    internal int TickedCount => _all ? _total - _except.Count : _except.Count;

    /// <summary>Builds the ticks' and the buttons' part of the search section.</summary>
    private StackPanel BuildBulk()
    {
        Hits.ItemTemplate = new FuncDataTemplate<HitRow>((row, _) => row == null ? null : RowLine(row));
        AllHitsBox.Tip("map.bulkAll");
        AllHitsBox.IsCheckedChanged += (_, _) =>
        {
            if (!_settingTicks)
            {
                TickAll(AllHitsBox.IsChecked == true);
            }
        };
        BulkDeleteButton.Tip("map.bulkDelete").Click += async (_, _) => await BulkDelete();
        BulkReplaceButton.Tip("map.bulkReplace").Click += async (_, _) => await BulkReplace();
        BulkValueButton.Tip("map.bulkValue").Click += async (_, _) => await BulkValue();
        BulkTakeButton.Tip("map.bulkTake").Click += async (_, _) => await BulkTake();
        BulkStackButton.Tip("map.bulkStack").Click += async (_, _) => await BulkStack();
        BulkTextButton.Tip("map.bulkText").Click += async (_, _) => await BulkText();
        _bulk.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { AllHitsBox, Ui.Col(Ui.HelpButton(() => HelpTopics.BulkEdits), 1) } });
        _bulk.Children.Add(new WrapPanel
        {
            ItemSpacing = 4,
            LineSpacing = 4,
            Children = { BulkTakeButton, BulkStackButton, BulkTextButton, BulkDeleteButton, BulkReplaceButton, BulkValueButton },
        });
        BulkInfo.IsVisible = false;
        BulkInfo.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty)
            {
                BulkInfo.IsVisible = !string.IsNullOrEmpty(BulkInfo.Text);
                // Under the list: out of sight in a low window, once laid out it is scrolled to.
                Dispatcher.UIThread.Post(BulkInfo.BringIntoView, DispatcherPriority.Background);
            }
        };
        return new StackPanel { Spacing = 6, Children = { _bulk, BulkInfo } };
    }

    /// <summary>A result's line in the list: its tick and what was found.</summary>
    private Grid RowLine(HitRow row)
    {
        var box = new CheckBox { IsChecked = row.Ticked, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }.Tip("map.bulkTick");
        row.Changed += () => box.IsChecked = row.Ticked;
        box.IsCheckedChanged += (_, _) =>
        {
            if (box.IsChecked is { } on && on != row.Ticked)
            {
                Tick(row, on);
            }
        };
        var text = new TextBlock { Text = row.ToString(), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        return new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6, Children = { box, Ui.Col(text, 1) } };
    }

    /// <summary>Shows a search's results, none ticked.</summary>
    /// <param name="hits">The results kept; null for none.</param>
    /// <param name="total">How many there are in all.</param>
    private void ShowRows(List<WorldSearch.Hit>? hits, int total)
    {
        _all = false;
        _except.Clear();
        _total = total;
        _rows = hits?.Take(MaxRows).Select(h => new HitRow(h)).ToList() ?? [];
        Hits.ItemsSource = hits == null ? null : _rows;
        ShowTicks();
    }

    /// <summary>Ticks or unticks one of the list's results.</summary>
    /// <param name="row">The result.</param>
    /// <param name="on">Ticked.</param>
    internal void Tick(HitRow row, bool on)
    {
        if (on != _all)
        {
            _except.Add(KeyOf(row.Hit));
        }
        else
        {
            _except.Remove(KeyOf(row.Hit));
        }
        row.Tick(on);
        ShowTicks();
    }

    /// <summary>Ticks every result (those past the list too), or none.</summary>
    /// <param name="on">Ticked.</param>
    internal void TickAll(bool on)
    {
        _all = on;
        _except.Clear();
        foreach (var row in _rows)
        {
            row.Tick(on);
        }
        ShowTicks();
    }

    /// <summary>The All box and the buttons as the ticks are, and the buttons for what was searched.</summary>
    private void ShowTicks()
    {
        int ticked = TickedCount;
        _bulk.IsVisible = _total > 0;
        _settingTicks = true;
        AllHitsBox.IsChecked = ticked == 0 ? false : ticked == _total ? true : null;
        _settingTicks = false;
        string all = _total > _rows.Count ? Lang.T("bulk.label.allPast", _total, _rows.Count) : Lang.T("bulk.label.all", _total);
        AllHitsBox.Content = new TextBlock { Text = ticked > 0 && ticked < _total ? Lang.T("bulk.label.some", ticked, _total) : all, TextWrapping = TextWrapping.Wrap };
        bool items = _searchWhat == "items";
        BulkTakeButton.IsVisible = BulkStackButton.IsVisible = items;
        BulkTextButton.IsVisible = _searchWhat == "texts";
        BulkDeleteButton.IsVisible = BulkReplaceButton.IsVisible = BulkValueButton.IsVisible = !items;
        foreach (var b in (Button[])[BulkTakeButton, BulkStackButton, BulkTextButton, BulkDeleteButton, BulkReplaceButton, BulkValueButton])
        {
            b.IsEnabled = ticked > 0 && !_changing;
        }
    }
}
