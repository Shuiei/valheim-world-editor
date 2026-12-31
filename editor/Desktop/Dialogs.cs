using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>Small modal questions and messages (Avalonia has no message box of its own).</summary>
public static class Dialogs
{
    /// <summary>A question with one or two buttons. True when the first button is chosen.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="title">The dialog's title.</param>
    /// <param name="text">The question (selectable, to copy).</param>
    /// <param name="yes">The first button (Enter).</param>
    /// <param name="no">The second button (Esc); null: Cancel.</param>
    /// <param name="alone">No second button: Esc presses the first.</param>
    public static async Task<bool> Ask(Window owner, string title, string text, string yes, string? no = null, bool alone = false)
    {
        bool result = false;
        var dialog = Modal(title, 560);
        // A lone button answers Esc too, so a message closes with it.
        var ok = new Button { Content = yes, IsDefault = true, IsCancel = alone };
        ToolTip.SetTip(ok, Lang.T("dialog.okEnter", yes));
        ok.Click += (_, _) => { result = true; dialog.Close(); };
        var buttons = ButtonRow(ok);
        if (!alone)
        {
            var cancel = new Button { Content = no ?? Lang.T("common.cancel"), IsCancel = true }.Tip("dialog.cancel");
            cancel.Click += (_, _) => dialog.Close();
            buttons.Children.Add(cancel);
        }
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 16,
            Children = { new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13 }, buttons },
        };
        await dialog.ShowDialog(owner);
        return result;
    }

    /// <summary>
    /// Work kept against a crash: brought back (Enter), thrown away, or left for another time (Esc, or the dialog
    /// closed).
    /// </summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="title">The dialog's title.</param>
    /// <param name="text">What was kept.</param>
    internal static async Task<RecoveryAnswer> AskRecovery(Window owner, string title, string text)
    {
        var result = RecoveryAnswer.NotNow;
        var dialog = Modal(title, 560);
        var back = new Button { Content = Lang.T("recovery.bringBack"), IsDefault = true }.Tip("recovery.bringBack");
        back.Click += (_, _) => { result = RecoveryAnswer.BringBack; dialog.Close(); };
        var away = new Button { Content = Lang.T("recovery.throwAway") }.Tip("recovery.throwAway");
        away.Click += (_, _) => { result = RecoveryAnswer.ThrowAway; dialog.Close(); };
        var later = new Button { Content = Lang.T("recovery.notNow"), IsCancel = true }.Tip("recovery.notNow");
        later.Click += (_, _) => dialog.Close();
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.F1)
            {
                HelpWindow.Open(HelpTopics.Recovery);
                e.Handled = true;
            }
        };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 16,
            Children = { new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13 }, ButtonRow(Ui.HelpButton(() => HelpTopics.Recovery), back, away, later) },
        };
        await dialog.ShowDialog(owner);
        return result;
    }

    /// <summary>
    /// A script Claude wrote, shown before it runs: what it is, its code (read-only, scrolled when long), Run it or
    /// Refuse. Refuse takes Enter and Esc, so a key pressed by habit runs nothing. True when Run it is chosen.
    /// </summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="code">The script's C# source.</param>
    public static async Task<bool> AskScript(Window owner, string code)
    {
        bool result = false;
        var dialog = Modal(Lang.T("claude.script.title"), 720);
        var run = new Button { Content = Lang.T("claude.script.run") }.Tip("claude.scriptRun");
        run.Click += (_, _) => { result = true; dialog.Close(); };
        var refuse = new Button { Content = Lang.T("claude.script.refuse"), IsDefault = true, IsCancel = true }.Tip("dialog.cancel");
        refuse.Click += (_, _) => dialog.Close();
        var source = new TextBox
        {
            Name = "ClaudeScript",
            Text = code,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("monospace"),
            FontSize = 12,
            MaxHeight = 380,
        }.Tip("claude.scriptCode");
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 12,
            Children =
            {
                new SelectableTextBlock { Text = Lang.T("claude.script.text"), TextWrapping = TextWrapping.Wrap, FontSize = 13 },
                source,
                ButtonRow(run, refuse),
            },
        };
        dialog.Opened += (_, _) => refuse.Focus();
        await dialog.ShowDialog(owner);
        return result;
    }

    /// <summary>A message with an OK button.</summary>
    public static Task Tell(Window owner, string title, string text) => Ask(owner, title, text, Lang.T("common.ok"), alone: true);

    /// <summary>A line of text (null: cancelled).</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="title">The dialog's title.</param>
    /// <param name="text">The question.</param>
    /// <param name="initial">The text to start from.</param>
    public static async Task<string?> AskText(Window owner, string title, string text, string initial = "")
    {
        string? result = null;
        var dialog = Modal(title, 420);
        var box = new TextBox { Text = initial }.Tip("dialog.text");
        var ok = new Button { Content = Lang.T("common.ok"), IsDefault = true };
        ToolTip.SetTip(ok, Lang.T("dialog.useAnswer"));
        ok.Click += (_, _) => { result = box.Text; dialog.Close(); };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 12,
            Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13 }, box,
                OkCancel(dialog, ok) },
        };
        dialog.Opened += (_, _) => box.Focus();
        await dialog.ShowDialog(owner);
        return result;
    }

    /// <summary>
    /// A zone of a drawn world: its name, the icon beside it on the game's map and its outline's colour. Null when
    /// cancelled; a name of null when Remove is chosen (offered only for a zone already there).
    /// </summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="start">The zone to start from, or null for a new one.</param>
    /// <param name="colour">The colour to start from (0xRRGGBB).</param>
    public static async Task<(string? Text, MasterMap.NameIcon Icon, int Colour)?> AskZone(Window owner, MasterMap.Zone? start, int colour)
    {
        (string? Text, MasterMap.NameIcon Icon, int Colour)? result = null;
        var dialog = Modal(Lang.T(start == null ? "drawWorld.zone.titleNew" : "drawWorld.zone.titleEdit"), 420);
        var box = new TextBox { Text = start?.Text ?? "", MaxLength = DrawnWorlds.DrawnLand.MaxNameLength }.Tip("drawWorld.zone.name");
        var icons = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch }.Tip("drawWorld.zone.icon");
        // In MasterMap.NameIcon's order.
        foreach (string key in (string[])["drawWorld.zone.icon.none", "drawWorld.zone.icon.fire", "drawWorld.zone.icon.house", "drawWorld.zone.icon.hammer", "drawWorld.zone.icon.dot", "drawWorld.zone.icon.portal"])
        {
            icons.Items.Add(Lang.T(key));
        }
        icons.SelectedIndex = (int)(start?.Icon ?? MasterMap.NameIcon.None);
        var colours = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch }.Tip("drawWorld.zone.colour");
        foreach (var (key, rgb) in MasterMap.ZoneColours)
        {
            colours.Items.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new Border { Width = 12, Height = 12, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Background = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)) },
                    new TextBlock { Text = Lang.T(key), VerticalAlignment = VerticalAlignment.Center },
                },
            });
        }
        int chosen = MasterMap.ZoneColours.Select(c => c.Colour).ToList().IndexOf(colour);
        colours.SelectedIndex = chosen < 0 ? 0 : chosen;
        // A colour off the palette (from a picture made elsewhere) is kept unless another is chosen.
        bool recoloured = false;
        colours.SelectionChanged += (_, _) => recoloured = true;
        var ok = new Button { Content = Lang.T("common.ok"), IsDefault = true };
        ToolTip.SetTip(ok, Lang.T("dialog.useAnswer"));
        ok.Click += (_, _) =>
        {
            if (MasterMap.AsName(box.Text) is not { } text)
            {
                box.Focus();
                return;
            }
            result = (text, (MasterMap.NameIcon)Math.Max(0, icons.SelectedIndex), recoloured ? MasterMap.ZoneColours[Math.Max(0, colours.SelectedIndex)].Colour : colour);
            dialog.Close();
        };
        var buttons = OkCancel(dialog, ok);
        if (start != null)
        {
            var remove = new Button { Content = Lang.T("drawWorld.zone.remove") }.Tip("drawWorld.zone.remove");
            remove.Click += (_, _) => { result = (null, start.Icon, start.Colour); dialog.Close(); };
            buttons.Children.Insert(0, remove);
        }
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = Lang.T("drawWorld.zone.name"), TextWrapping = TextWrapping.Wrap, FontSize = 13 },
                box,
                new TextBlock { Text = Lang.T("drawWorld.zone.icon"), TextWrapping = TextWrapping.Wrap, FontSize = 13 },
                icons,
                new TextBlock { Text = Lang.T("drawWorld.zone.colour"), TextWrapping = TextWrapping.Wrap, FontSize = 13 },
                colours,
                buttons,
            },
        };
        dialog.Opened += (_, _) => box.Focus();
        await dialog.ShowDialog(owner);
        return result;
    }

    /// <summary>
    /// A blueprint's name, description and tags (comma separated), whether its ground goes with it (when there is
    /// some), with what it costs to build; null when cancelled. Line breaks in the description become spaces.
    /// </summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="start">The details to start from.</param>
    /// <param name="cost">What it costs, in words.</param>
    public static async Task<Homestead.Details?> AskBlueprint(Window owner, Homestead.Details start, string cost)
    {
        Homestead.Details? result = null;
        var dialog = Modal(Lang.T("dialog.blueprint"), 460);
        var name = new TextBox { Text = start.Name }.Tip("dialog.blueprintName");
        var description = new TextBox { Text = start.Description, AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, MinHeight = 54, PlaceholderText = Lang.T("dialog.hint.description") }.Tip("dialog.blueprintDescription");
        var tags = new TextBox { Text = string.Join(", ", start.Tags), PlaceholderText = Lang.T("dialog.hint.tags") }.Tip("dialog.blueprintTags");
        var dungeon = new CheckBox { Content = Lang.T("dialog.label.dungeon"), IsChecked = start.Dungeon, FontSize = 12 }.Tip("dialog.blueprintDungeon");
        var ground = new CheckBox { Content = Lang.T("dialog.label.ground"), IsChecked = start.Ground?.Keep, IsVisible = start.Ground != null, FontSize = 12 }.Tip("dialog.blueprintGround");
        var moved = new TextBlock { Text = Lang.T("dialog.groundMoved"), IsVisible = start.Ground is { Moved: true }, FontSize = 12, Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap };
        var ok = new Button { Content = Lang.T("common.save"), IsDefault = true };
        ToolTip.SetTip(ok, Lang.T("dialog.keepDetails"));
        ok.Click += (_, _) =>
        {
            var written = new Homestead.Details(name.Text ?? "", (description.Text ?? "").Replace('\n', ' ').Replace('\r', ' '), Homestead.Details.ParseTags(tags.Text));
            result = written.WithDungeon(dungeon.IsChecked == true) with { Ground = start.Ground == null ? null : start.Ground with { Keep = ground.IsChecked == true } };
            dialog.Close();
        };
        var row = OkCancel(dialog, ok);
        row.Margin = new Thickness(0, 8, 0, 0);
        static TextBlock Label(string t) => new() { Text = t, FontSize = 12, Foreground = Brushes.Gray };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 6,
            Children =
            {
                Label(Lang.T("dialog.label.name")), name,
                Label(Lang.T("dialog.label.description")), description,
                Label(Lang.T("dialog.label.tags")), tags,
                dungeon, ground, moved,
                new TextBlock { Text = Lang.T("dialog.label.cost", cost), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) },
                row,
            },
        };
        dialog.Opened += (_, _) => name.Focus();
        await dialog.ShowDialog(owner);
        return result;
    }

    /// <summary>A dark modal window as tall as its content.</summary>
    /// <param name="title">Its title.</param>
    /// <param name="width">Its width.</param>
    internal static Window Modal(string title, double width) => new()
    {
        Title = title,
        Width = width,
        SizeToContent = SizeToContent.Height,
        CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Background = Ui.Side,
    };

    /// <summary>A dialog's OK button and a Cancel button that closes it, in a row on the right.</summary>
    /// <param name="dialog">The dialog Cancel closes.</param>
    /// <param name="ok">Its OK button.</param>
    internal static StackPanel OkCancel(Window dialog, Button ok)
    {
        var cancel = new Button { Content = Lang.T("common.cancel"), IsCancel = true }.Tip("dialog.cancel");
        cancel.Click += (_, _) => dialog.Close();
        return ButtonRow(ok, cancel);
    }

    /// <summary>A dialog's buttons in a row on the right.</summary>
    /// <param name="buttons">The buttons, in order.</param>
    internal static StackPanel ButtonRow(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.AddRange(buttons);
        return row;
    }
}
