using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>The World modifiers card: the presets, modifiers and switches of the game's own dialog, by its own names.</summary>
public sealed partial class WorldPage
{
    /// <summary>The presets' buttons, without the one that sets nothing (<see cref="ResetButton"/>).</summary>
    internal IReadOnlyList<(WorldOptions.Choice Preset, Button Button)> Presets { get; private set; } = [];
    /// <summary>Puts every modifier and switch back to normal: the game's preset that sets nothing. Hidden when it has none.</summary>
    internal Button ResetButton { get; } = new Button { Content = Lang.T("worldPage.label.reset"), FontSize = 12 }.Tip("worldPage.reset");
    /// <summary>What the world is on: a preset, the normal settings, or a mix of its own.</summary>
    internal TextBlock PresetLine { get; } = Line(12.5, Ui.Text);

    /// <summary>The game's preset that sets nothing; null when it has none.</summary>
    private WorldOptions.Choice? Normal => _options.Presets.FirstOrDefault(p => p.Keys.Count == 0);
    /// <summary>The modifiers' lists, with the line under each.</summary>
    internal IReadOnlyList<(WorldOptions.Modifier Modifier, ComboBox Box, TextBlock Tip)> Modifiers { get; private set; } = [];
    /// <summary>The switches.</summary>
    internal IReadOnlyList<(WorldOptions.Switch Switch, CheckBox Box)> Switches { get; private set; } = [];

    /// <summary>Builds the card.</summary>
    private Border BuildModifiers()
    {
        Presets = [.. _options.Presets.Where(p => p != Normal).Select(p => (p, PresetButton(p)))];
        Modifiers = [.. _options.Modifiers.Select(ModifierRow)];
        Switches = [.. _options.Switches.Select(s => (s, SwitchBox(s)))];
        var presets = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        presets.Children.AddRange(Presets.Select(p => p.Button));
        var rows = new StackPanel { Spacing = 4 };
        foreach (var (modifier, box, tip) in Modifiers)
        {
            var label = new TextBlock { Text = modifier.Name.Said(modifier.Id).Shown, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            GameTip(label, modifier.Tip);
            rows.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("150,*"), Children = { label, Ui.Col(box, 1) } });
            rows.Children.Add(tip);
        }
        var switches = new StackPanel();
        switches.Children.AddRange(Switches.Select(s => s.Box));
        ResetButton.IsVisible = Normal != null;
        ResetButton.Click += (_, _) =>
        {
            if (Normal is { } normal)
            {
                Choose(normal);
            }
        };
        var title = Head(Lang.T("worldPage.head.modifiers"));
        title.VerticalAlignment = VerticalAlignment.Center;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { title, Ui.Col(ResetButton, 1) } };
        return Card(new StackPanel { Spacing = 8, Children = { head, Ui.Hint(Lang.T("worldPage.hint.modifiers")), PresetLine, presets, rows, switches } });
    }

    /// <summary>Puts every modifier and switch as a preset has them.</summary>
    private void Choose(WorldOptions.Choice preset) =>
        Change((save, edit) => WorldChoices.ChoosePreset(save, edit, _options, preset), Said.Of("worldPage.undo.preset", preset.Name.Said(preset.Id)));

    /// <summary>What the game says of one of its own texts, on hover.</summary>
    private static void GameTip(Control c, WorldOptions.GameText tip)
    {
        if (tip.Shown is { Length: > 0 } text)
        {
            ToolTip.SetTip(c, text);
        }
    }

    /// <summary>A preset's button.</summary>
    private Button PresetButton(WorldOptions.Choice preset)
    {
        var button = new Button { Content = preset.Name.Said(preset.Id).Shown, FontSize = 12 }.Tip("worldPage.preset");
        GameTip(button, preset.Tip);
        button.Click += (_, _) => Choose(preset);
        return button;
    }

    /// <summary>A modifier's list of settings.</summary>
    private (WorldOptions.Modifier Modifier, ComboBox Box, TextBlock Tip) ModifierRow(WorldOptions.Modifier modifier)
    {
        var box = new ComboBox { ItemsSource = modifier.Choices.Select(c => c.Name.Said(c.Id).Shown).ToList(), FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Stretch }.Tip("worldPage.modifier");
        GameTip(box, modifier.Tip);
        box.SelectionChanged += (_, _) =>
        {
            if (!_filling && box.SelectedIndex >= 0)
            {
                var choice = modifier.Choices[box.SelectedIndex];
                Change((save, edit) => WorldChoices.Choose(save, edit, _options, modifier, choice), Said.Of("worldPage.undo.modifier", modifier.Name.Said(modifier.Id), choice.Name.Said(choice.Id)));
            }
        };
        var tip = Line(11.5, Ui.Muted);
        tip.Margin = new Thickness(150, 0, 0, 4);
        return (modifier, box, tip);
    }

    /// <summary>A switch's box.</summary>
    private CheckBox SwitchBox(WorldOptions.Switch s)
    {
        var box = new CheckBox { Content = s.Name.Said(s.Key).Shown, FontSize = 12.5 }.Tip("worldPage.switch");
        GameTip(box, s.Tip);
        box.IsCheckedChanged += (_, _) =>
        {
            if (!_filling)
            {
                bool on = box.IsChecked == true;
                Change((save, edit) => WorldChoices.Turn(save, edit, _options, s.Key, on), on ? Said.Of("worldPage.undo.on", s.Name.Said(s.Key)) : Said.Of("worldPage.undo.off", s.Name.Said(s.Key)));
            }
        };
        return box;
    }

    /// <summary>Shows what the world has chosen; a modifier whose keys are none of its settings' shows the keys.</summary>
    private void ShowModifiers(WorldSettings settings, bool editable)
    {
        var keys = WorldChoices.Settings(settings, _options);
        var preset = WorldChoices.Preset(keys, _options);
        foreach (var (p, button) in Presets)
        {
            button.Classes.Set("on", p == preset);
            button.IsEnabled = editable;
        }
        // Nothing to put back when all is normal.
        ResetButton.IsEnabled = editable && (preset == null || preset != Normal);
        PresetLine.Text = preset == null ? Lang.T("worldPage.preset.mixed") : preset == Normal ? Lang.T("worldPage.preset.normal") : Lang.T("worldPage.preset.is", preset.Name.Said(preset.Id).Shown);
        foreach (var (modifier, box, tip) in Modifiers)
        {
            var chosen = WorldChoices.Chosen(modifier, keys);
            box.SelectedIndex = chosen == null ? -1 : modifier.Choices.ToList().IndexOf(chosen);
            box.PlaceholderText = Lang.T("worldPage.label.custom");
            box.IsEnabled = editable;
            tip.Text = chosen == null ? string.Join(", ", modifier.Names.Where(keys.ContainsKey).Select(n => keys[n])) : chosen.Tip.Shown;
            tip.IsVisible = tip.Text.Length > 0;
        }
        foreach (var (s, box) in Switches)
        {
            box.IsChecked = keys.ContainsKey(s.Key);
            box.IsEnabled = editable;
        }
    }
}
