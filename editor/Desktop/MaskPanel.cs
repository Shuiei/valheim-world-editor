using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The Mask's panel (brushes, Path, Shape and Area), like the web editor's: on or off, biomes, height and slope ranges
/// with their soft edges, and paint. An empty box means no limit. Under the mask, on the same card, the ground tools' other shared setting:
/// No limit, for every tool it governs.
/// </summary>
public sealed class MaskPanel
{
    /// <summary>
    /// The panel's card.
    /// </summary>
    public Control Card { get; }
    /// <summary>
    /// The mask the panel edits.
    /// </summary>
    private readonly Mask _mask;
    /// <summary>
    /// Everything under the on/off box, hidden while the mask is off.
    /// </summary>
    private readonly Control _body;
    /// <summary>
    /// True while <c>Fill</c> sets the boxes from the mask, so they do not write back.
    /// </summary>
    private bool _filling;
    /// <summary>
    /// Turns the mask on or off.
    /// </summary>
    internal CheckBox OnBox { get; } = new CheckBox { Content = Lang.T("mask.label.on"), FontSize = 13, FontWeight = FontWeight.SemiBold }.Tip("mask.on");
    /// <summary>
    /// One toggle per biome, by its biome flag.
    /// </summary>
    internal Dictionary<int, ToggleButton> BiomeButtons { get; } = [];
    /// <summary>
    /// Lowest height in metres; empty for no limit.
    /// </summary>
    internal NumericUpDown HeightMin { get; } = Num(0.5m);
    /// <summary>
    /// Highest height in metres; empty for no limit.
    /// </summary>
    internal NumericUpDown HeightMax { get; } = Num(0.5m);
    /// <summary>
    /// The height limits' soft edge in metres; 0 (or empty) for none.
    /// </summary>
    internal NumericUpDown HeightSoft { get; } = Num(0.5m, 0, 1000);
    /// <summary>
    /// Smallest slope in degrees (0..90); empty for no limit.
    /// </summary>
    internal NumericUpDown SlopeMin { get; } = Num(1m, 0, 90);
    /// <summary>
    /// Largest slope in degrees (0..90); empty for no limit.
    /// </summary>
    internal NumericUpDown SlopeMax { get; } = Num(1m, 0, 90);
    /// <summary>
    /// The slope limits' soft edge in degrees; 0 (or empty) for none.
    /// </summary>
    internal NumericUpDown SlopeSoft { get; } = Num(1m, 0, 90);
    /// <summary>
    /// The paint rule, in the order of <c>Mask.PaintRule</c>.
    /// </summary>
    internal ComboBox PaintBox { get; } = new()
    {
        ItemsSource = new[] { Lang.T("mask.paint.any"), Lang.T("mask.paint.unpainted"), Lang.T("mask.paint.painted"), Lang.T("mask.paint.dirt"), Lang.T("mask.paint.cultivated"), Lang.T("mask.paint.paved") },
        SelectedIndex = 0,
        FontSize = 12,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
    /// <summary>
    /// The mask's warning about settings that let (almost) nothing through; hidden when there is none.
    /// </summary>
    internal TextBlock WarningText { get; } = new() { FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(240, 150, 90)), TextWrapping = TextWrapping.Wrap };

    /// <summary>
    /// No limit: the ground tools go past the game's ±8 m (Ground.NoLimit); off at every start. The one switch for
    /// every tool it governs (the sculpt brushes and stamps, Shape, Path, Area and its heightmap imports).
    /// </summary>
    internal CheckBox NoLimitBox { get; } = new CheckBox { Content = Lang.T("mask.label.noLimit"), FontSize = 12 }.Tip("mask.noLimit");
    /// <summary>
    /// No limit was switched (on: true).
    /// </summary>
    public event Action<bool>? NoLimitChanged;
    /// <summary>
    /// No limit's row, under the mask: shown for the tools it governs (<see cref="ShowNoLimit"/>).
    /// </summary>
    private readonly Control _noLimitRow;

    /// <summary>
    /// Shows No limit's row, or hides it: the window shows it with the tools No limit governs.
    /// </summary>
    /// <param name="shown">Whether the tool in use keeps to the game's ±8 m unless No limit is on.</param>
    internal void ShowNoLimit(bool shown) => _noLimitRow.IsVisible = shown;

    /// <summary>
    /// Whether No limit's row is shown (for tests).
    /// </summary>
    internal bool NoLimitShown => _noLimitRow.IsVisible;

    /// <summary>
    /// A number box that starts empty (no limit).
    /// </summary>
    private static NumericUpDown Num(decimal step, decimal min = -1000, decimal max = 2000) =>
        new() { Value = null, Increment = step, Minimum = min, Maximum = max, FormatString = "0.#", FontSize = 12, MinWidth = 80, PlaceholderText = Lang.T("mask.hint.noLimit") };

    /// <summary>
    /// Builds the card for <paramref name="mask"/> and keeps the two in step both ways.
    /// </summary>
    public MaskPanel(Mask mask)
    {
        _mask = mask;
        var biomes = new WrapPanel { ItemSpacing = 4, LineSpacing = 4 };
        foreach (var (b, name) in ZoneFilter.BiomeChoices())
        {
            var t = new ToggleButton { Content = name, FontSize = 11, Padding = new Thickness(6, 2) }.Tip("mask.biome");
            t.IsCheckedChanged += (_, _) =>
            {
                if (t.IsChecked == true)
                {
                    mask.Biomes.Add(b);
                }
                else
                {
                    mask.Biomes.Remove(b);
                }

                Changed();
            };
            BiomeButtons[b] = t;
            biomes.Children.Add(t);
        }
        OnBox.IsCheckedChanged += (_, _) => Changed();
        HeightMin.Tip("mask.hmin");
        HeightMax.Tip("mask.hmax");
        HeightSoft.Tip("mask.hsoft");
        SlopeMin.Tip("mask.smin");
        SlopeMax.Tip("mask.smax");
        SlopeSoft.Tip("mask.ssoft");
        PaintBox.Tip("mask.paint");
        foreach (var n in new[] { HeightMin, HeightMax, HeightSoft, SlopeMin, SlopeMax, SlopeSoft })
        {
            n.ValueChanged += (_, _) => Changed();
        }
        PaintBox.SelectionChanged += (_, _) => Changed();
        static Control Pair(string label, Control? a, Control b, string unit)
        {
            // The same columns on every row (the unit too), so the boxes line up. With one box, it is under the second
            // of the row above and the label has the room of the first.
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("50,*,*,14"), ColumnSpacing = 4 };
            var l = new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(l);
            if (a == null)
            {
                Grid.SetColumnSpan(l, 2);
            }
            else
            {
                g.Children.Add(Ui.Col(a, 1));
            }
            g.Children.Add(Ui.Col(b, 2));
            g.Children.Add(Ui.Col(new TextBlock { Text = unit, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, 3));
            return g;
        }
        _body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = Lang.T("mask.hint.matches"), FontSize = 11, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap },
                biomes,
                Pair(Lang.T("common.height"), HeightMin, HeightMax, Lang.T("common.metres")),
                Pair(Lang.T("mask.label.heightSoft"), null, HeightSoft, Lang.T("common.metres")),
                Pair(Lang.T("common.slope"), SlopeMin, SlopeMax, "°"),
                Pair(Lang.T("mask.label.slopeSoft"), null, SlopeSoft, "°"),
                new Grid { ColumnDefinitions = new ColumnDefinitions("50,*,14"), ColumnSpacing = 4, Children = { new TextBlock { Text = Lang.T("common.paint"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, Ui.Col(PaintBox, 1) } },
                WarningText,
                new TextBlock { Text = Lang.T("mask.hint.limits"), FontSize = 11, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap },
            },
        };
        NoLimitBox.IsCheckedChanged += (_, _) => NoLimitChanged?.Invoke(NoLimitBox.IsChecked == true);
        // A line apart from the mask: it is another setting, kept here because it too holds for every ground tool.
        _noLimitRow = new Border
        {
            BorderBrush = Ui.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 6, 0, 0),
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { NoLimitBox, Ui.Col(Ui.HelpButton(() => HelpTopics.NoLimit), 1) } },
        };
        Card = Ui.AsCard(new Border
        {
            VerticalAlignment = VerticalAlignment.Top,
            Child = new StackPanel { Width = 280, Spacing = 6, Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { OnBox, Ui.Col(Ui.HelpButton(() => HelpTopics.Mask), 1) } }, _body, _noLimitRow } },
        });
        mask.Changed += Fill;
        Fill();
    }

    /// <summary>
    /// A box's value, or null when it is empty.
    /// </summary>
    private static float? F(NumericUpDown n) => n.Value is decimal d ? (float)d : null;

    /// <summary>
    /// A box's value for a mask limit: null (empty) for no limit.
    /// </summary>
    private static decimal? Box(float? v) => v is float f ? (decimal)f : null;

    /// <summary>
    /// A box changed: the mask takes the panel's settings and the warning is updated.
    /// </summary>
    private void Changed()
    {
        if (_filling)
        {
            return;
        }
        _mask.On = OnBox.IsChecked == true;
        _mask.HeightMin = F(HeightMin);
        _mask.HeightMax = F(HeightMax);
        _mask.HeightSoft = F(HeightSoft) ?? 0;
        _mask.SlopeMin = F(SlopeMin);
        _mask.SlopeMax = F(SlopeMax);
        _mask.SlopeSoft = F(SlopeSoft) ?? 0;
        _mask.Paint = (Mask.PaintRule)Math.Max(0, PaintBox.SelectedIndex);
        _body.IsVisible = _mask.On;
        WarningText.Text = _mask.Warning();
        WarningText.IsVisible = WarningText.Text != "";
    }

    /// <summary>
    /// The mask changed elsewhere (Alt + Shift + click): every box follows, so <c>Changed</c> writes back what the
    /// mask already holds.
    /// </summary>
    private void Fill()
    {
        _filling = true;
        OnBox.IsChecked = _mask.On;
        foreach (var (b, t) in BiomeButtons)
        {
            t.IsChecked = _mask.Biomes.Contains(b);
        }
        HeightMin.Value = Box(_mask.HeightMin);
        HeightMax.Value = Box(_mask.HeightMax);
        HeightSoft.Value = Box(_mask.HeightSoft);
        SlopeMin.Value = Box(_mask.SlopeMin);
        SlopeMax.Value = Box(_mask.SlopeMax);
        SlopeSoft.Value = Box(_mask.SlopeSoft);
        PaintBox.SelectedIndex = (int)_mask.Paint;
        _filling = false;
        Changed();
    }
}
