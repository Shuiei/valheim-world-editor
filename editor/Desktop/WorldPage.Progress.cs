using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>The Progress card: the bosses, and the keys that nothing else on the page shows.</summary>
public sealed partial class WorldPage
{
    /// <summary>The bosses' boxes, in the game's order.</summary>
    internal IReadOnlyList<(WorldOptions.Boss Boss, CheckBox Box)> Bosses { get; private set; } = [];
    /// <summary>The keys' rows: each key's name and its Remove button (null for one that stays as it is).</summary>
    internal List<(string Name, Button? Remove)> Keys { get; } = [];
    /// <summary>The key to add.</summary>
    internal AutoCompleteBox KeyBox { get; } = new AutoCompleteBox { PlaceholderText = Lang.T("worldPage.hint.keyBox"), FilterMode = AutoCompleteFilterMode.ContainsOrdinal, MinimumPrefixLength = 1, FontSize = 12.5 }.Tip("worldPage.key");
    /// <summary>Adds it.</summary>
    internal Button AddKey { get; } = new Button { Content = Lang.T("worldPage.label.addKey"), FontSize = 12.5 }.Tip("worldPage.addKey");

    /// <summary>The keys' rows.</summary>
    private readonly StackPanel _keys = new() { Spacing = 2 };
    /// <summary>The box and button that add one.</summary>
    private readonly Grid _add = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto") };

    /// <summary>Builds the card.</summary>
    private Border BuildProgress()
    {
        Bosses = [.. _options.Bosses.Select(b => (b, BossBox(b)))];
        var bosses = new StackPanel();
        bosses.Children.AddRange(Bosses.Select(b => b.Box));
        KeyBox.ItemsSource = _options.ProgressKeys.Concat(_options.SettingKeys).Where(k => k != WorldChoices.PresetKey).Order(StringComparer.Ordinal).ToList();
        AddKey.Margin = new Thickness(6, 0, 0, 0);
        _add.Children.AddRange([KeyBox, Ui.Col(AddKey, 1)]);
        return Card(new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Head(Lang.T("worldPage.head.progress")),
                Ui.Hint(Lang.T("worldPage.hint.bosses")),
                bosses,
                Ui.Heading(Lang.T("worldPage.head.keys")),
                Ui.Hint(Lang.T("worldPage.hint.keys")),
                _keys,
                _add,
            },
        });
    }

    /// <summary>A boss's box: checked once beaten, half checked when only some of its phases are.</summary>
    private CheckBox BossBox(WorldOptions.Boss boss)
    {
        string name = boss.Name.Said(boss.Id).Shown;
        var box = new CheckBox { Content = name, FontSize = 13 }.Tip("worldPage.boss");
        box.IsCheckedChanged += (_, _) =>
        {
            if (!_filling)
            {
                bool beaten = box.IsChecked == true;
                Change((save, edit) => WorldChoices.Beat(save, edit, boss, beaten), beaten ? Said.Of("worldPage.undo.beaten", boss.Name.Said(boss.Id)) : Said.Of("worldPage.undo.notBeaten", boss.Name.Said(boss.Id)));
            }
        };
        return box;
    }

    /// <summary>Wires adding a key.</summary>
    private void WireProgress()
    {
        AddKey.Click += (_, _) => Add();
        KeyBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && !KeyBox.IsDropDownOpen)
            {
                e.Handled = true;
                Add();
            }
        };
    }

    /// <summary>Adds the key typed; the box is emptied once it is in.</summary>
    private void Add()
    {
        string line = KeyBox.Text ?? "";
        if (Change((save, edit) => WorldChoices.Add(save, edit, _options, line), Said.Of("worldPage.undo.addKey", line.Trim())))
        {
            KeyBox.Text = "";
        }
    }

    /// <summary>Shows the bosses beaten and the other keys.</summary>
    private void ShowProgress(WorldSettings settings, bool editable)
    {
        foreach (var (boss, box) in Bosses)
        {
            box.IsChecked = WorldChoices.Beaten(settings, boss);
            box.IsEnabled = editable;
        }
        _keys.Children.Clear();
        Keys.Clear();
        foreach (var (line, setting) in WorldChoices.OtherKeys(settings, _options))
        {
            _keys.Children.Add(KeyRow(line, setting, editable));
        }
        if (Keys.Count == 0)
        {
            _keys.Children.Add(Ui.Hint(Lang.T("worldPage.hint.noKeys")));
        }
        _add.IsVisible = editable;
    }

    /// <summary>A key's row: the key as the world has it, what it is, and its Remove button.</summary>
    /// <param name="line">The key.</param>
    /// <param name="setting">Whether it is one of the world's settings.</param>
    /// <param name="editable">Whether the settings can be changed.</param>
    private Grid KeyRow(string line, bool setting, bool editable)
    {
        string name = WorldSettings.NameOf(line);
        bool locked = Session.SettingsRead is { } save && WorldChoices.Locked(save, _options, name);
        string what = _options.Creatures.TryGetValue(name, out var creature) && creature.Shown.Length > 0 ? Lang.T("worldPage.key.creature", creature.Shown)
            : setting ? Lang.T("worldPage.key.setting")
            : _options.ProgressKeys.Contains(name) ? Lang.T("worldPage.key.progress")
            : locked ? Lang.T("worldPage.key.locked")
            : Lang.T("worldPage.key.unknown");
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6, MinHeight = 28 };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = line, FontSize = 12.5, TextWrapping = TextWrapping.Wrap }, Line(11, Ui.Muted) } };
        ((TextBlock)text.Children[1]).Text = what;
        row.Children.Add(text);
        Button? remove = null;
        if (editable && !locked)
        {
            remove = new Button { Content = Icons.Make("close", 12), Padding = new Thickness(5), VerticalAlignment = VerticalAlignment.Center }.Classed("ghost").Tip("worldPage.removeKey");
            remove.Click += (_, _) => Change((s, edit) => WorldChoices.Remove(s, edit, _options, name), Said.Of("worldPage.undo.removeKey", line));
            row.Children.Add(Ui.Col(remove, 1));
        }
        Keys.Add((name, remove));
        return row;
    }
}
