using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>What the bulk changes ask first: a kind, a value, a number, a text to find and replace.</summary>
internal static class BulkDialogs
{
    /// <summary>A kind to put in the place of the ticked objects.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="kinds">The kinds offered: prefab hash and name.</param>
    /// <returns>The kind; null when cancelled.</returns>
    internal static async Task<(int Prefab, string Name)?> AskKind(Window owner, IReadOnlyList<(int Prefab, string Name)> kinds)
    {
        (int Prefab, string Name)? result = null;
        var box = new AutoCompleteBox
        {
            ItemsSource = kinds.Select(k => k.Name).Distinct().ToList(),
            FilterMode = AutoCompleteFilterMode.ContainsOrdinal,
            PlaceholderText = Lang.T("bulk.hint.kind"),
            MinimumPrefixLength = 1,
        }.Tip("bulk.kind");
        (int Prefab, string Name)? Chosen() => kinds.Where(k => string.Equals(k.Name, box.Text?.Trim(), StringComparison.OrdinalIgnoreCase)).Select(k => ((int, string)?)k).FirstOrDefault();
        await Show(owner, Lang.T("bulk.ask.kind.title"), Lang.T("bulk.ask.kind.text"), [box], box, () => Chosen() != null, () => result = Chosen(),
            check => box.TextChanged += (_, _) => check());
        return result;
    }

    /// <summary>A value to change, of those the objects have, and what to.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="values">The values the objects have.</param>
    /// <returns>The change; null when cancelled.</returns>
    internal static async Task<BulkEdits.ValueChange?> AskValue(Window owner, IReadOnlyList<BulkEdits.SharedValue> values)
    {
        BulkEdits.ValueChange? result = null;
        var which = new ComboBox { ItemsSource = values.Select(Line).ToList(), HorizontalAlignment = HorizontalAlignment.Stretch }.Tip("bulk.which");
        var to = new TextBox().Tip("bulk.to");
        var remove = new CheckBox { Content = Lang.T("bulk.label.remove"), FontSize = 12 }.Tip("bulk.remove");
        var everywhere = new CheckBox { Content = Lang.T("bulk.label.everywhere"), FontSize = 12 }.Tip("bulk.everywhere");
        bool removing() => remove.IsChecked == true;
        which.SelectionChanged += (_, _) => to.Text = which.SelectedIndex >= 0 ? values[which.SelectedIndex].Value ?? "" : "";
        which.SelectedIndex = 0;
        remove.IsCheckedChanged += (_, _) =>
        {
            to.IsEnabled = everywhere.IsEnabled = !removing();
        };
        await Show(owner, Lang.T("bulk.ask.value.title"), Lang.T("bulk.ask.value.text"),
            [
                Ui.Row(Lang.T("bulk.label.which"), which, columns: "115,*,0"),
                Ui.Row(Lang.T("bulk.label.to"), to, columns: "115,*,0"),
                remove,
                everywhere,
            ], which,
            () => which.SelectedIndex >= 0 && (removing() || Save.ZdoData.Valid(values[which.SelectedIndex].Section, to.Text ?? "")),
            () => result = new BulkEdits.ValueChange(values[which.SelectedIndex].Section, values[which.SelectedIndex].Key, removing() ? null : to.Text ?? "", !removing() && everywhere.IsChecked == true),
            check =>
            {
                which.SelectionChanged += (_, _) => check();
                to.TextChanged += (_, _) => check();
                remove.IsCheckedChanged += (_, _) => check();
            });
        return result;
    }

    /// <summary>A value in the list: its name, what it is (or that it differs), and how many objects have it.</summary>
    /// <param name="v">The value.</param>
    internal static string Line(BulkEdits.SharedValue v) =>
        Lang.T("bulk.label.valueLine", InspectorPanel.NameOf(v.Key), v.Value ?? Lang.T("bulk.label.mixed"), v.Count);

    /// <summary>How many a stack is to hold.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <returns>The number, 1 or more; null when cancelled.</returns>
    internal static async Task<int?> AskStack(Window owner)
    {
        int? result = null;
        var box = new TextBox { Text = "1" }.Tip("bulk.stack");
        int? Typed() => int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n is >= 1 and <= InspectorPanel.MaxStack ? n : null;
        await Show(owner, Lang.T("bulk.ask.stack.title"), Lang.T("bulk.ask.stack.text"), [box], box, () => Typed() != null, () => result = Typed(),
            check => box.TextChanged += (_, _) => check());
        return result;
    }

    /// <summary>The player the pieces are to be built by: one known to the world or this computer, or another id.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="players">The players offered (Unknown ones cannot be chosen).</param>
    /// <returns>The player's id and name (null when not known); null when cancelled.</returns>
    internal static async Task<(long Id, string? Name)?> AskBuilder(Window owner, IReadOnlyList<Builders.Player> players)
    {
        (long, string?)? result = null;
        var known = players.Where(p => p.Id is not 0 and not Builders.Unknown).ToList();
        var who = new ComboBox { ItemsSource = known.Select(p => p.Label).Append(Lang.T("select.builder.other")).ToList(), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch }.Tip("bulk.builder");
        var id = new TextBox { IsVisible = known.Count == 0, PlaceholderText = Lang.T("bulk.hint.playerId") }.Tip("bulk.playerId");
        who.SelectionChanged += (_, _) => id.IsVisible = who.SelectedIndex == known.Count;
        (long, string?)? Chosen() => who.SelectedIndex >= 0 && who.SelectedIndex < known.Count ? (known[who.SelectedIndex].Id, known[who.SelectedIndex].Name)
            : long.TryParse(id.Text?.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long typed) && typed != 0 ? (typed, null) : null;
        await Show(owner, Lang.T("bulk.ask.builder.title"), Lang.T("bulk.ask.builder.text"), [who, id], who, () => Chosen() != null, () => result = Chosen(),
            check =>
            {
                who.SelectionChanged += (_, _) => check();
                id.TextChanged += (_, _) => check();
            }, Lang.T("common.ok"));
        return result;
    }

    /// <summary>A text to find in signs and portal tags, and what to put in its place.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="find">The text to start from: the search's.</param>
    /// <returns>The texts, and whether capitals must match; null when cancelled.</returns>
    internal static async Task<(string Find, string With, bool MatchCase)?> AskReplaceText(Window owner, string find)
    {
        (string, string, bool)? result = null;
        var from = new TextBox { Text = find }.Tip("bulk.find");
        var with = new TextBox().Tip("bulk.with");
        var matchCase = new CheckBox { Content = Lang.T("bulk.label.matchCase"), FontSize = 12 }.Tip("bulk.matchCase");
        await Show(owner, Lang.T("bulk.ask.text.title"), Lang.T("bulk.ask.text.text"),
            [Ui.Row(Lang.T("bulk.label.findText"), from, columns: "115,*,0"), Ui.Row(Lang.T("bulk.label.withText"), with, columns: "115,*,0"), matchCase], with,
            () => !string.IsNullOrEmpty(from.Text), () => result = (from.Text!, with.Text ?? "", matchCase.IsChecked == true),
            check => from.TextChanged += (_, _) => check());
        return result;
    }

    /// <summary>A small question with fields, OK enabled only while they can be used.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="title">Its title.</param>
    /// <param name="text">What it asks.</param>
    /// <param name="fields">The fields.</param>
    /// <param name="first">The one that takes the keys.</param>
    /// <param name="usable">Whether the fields can be used as they are.</param>
    /// <param name="take">Takes the answer, on OK.</param>
    /// <param name="watch">Calls back when a field changes.</param>
    /// <param name="yes">The first button (null: Show what changes, a summary being next).</param>
    private static async Task Show(Window owner, string title, string text, Control[] fields, Control first, Func<bool> usable, Action take, Action<Action> watch, string? yes = null)
    {
        var dialog = Dialogs.Modal(title, 460);
        var ok = new Button { Content = yes ?? Lang.T("bulk.label.next"), IsDefault = true, IsEnabled = usable() }.Tip("bulk.next");
        ok.Click += (_, _) => { take(); dialog.Close(); };
        watch(() => ok.IsEnabled = usable());
        var panel = new StackPanel { Margin = new Thickness(18), Spacing = 12, Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13 } } };
        panel.Children.AddRange(fields);
        panel.Children.Add(Dialogs.OkCancel(dialog, ok));
        dialog.Content = panel;
        dialog.Opened += (_, _) => first.Focus();
        await dialog.ShowDialog(owner);
    }
}
