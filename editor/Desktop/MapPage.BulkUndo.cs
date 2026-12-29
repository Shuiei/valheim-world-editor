using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>Undo and Redo on the map, for the changes made across the world (<see cref="WorldSession.NextUndo"/>).</summary>
public sealed partial class MapPage
{
    /// <summary>Takes back the last change that can be undone without its area open; shown while there is one.</summary>
    internal Button UndoButton { get; } = new() { FontSize = 12, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
    /// <summary>Does it again.</summary>
    internal Button RedoButton { get; } = new() { FontSize = 12, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };

    /// <summary>
    /// Asks before undoing or redoing a step of an earlier session when the world may have changed since; the window
    /// sets it (tests answer yes).
    /// </summary>
    internal Func<EditSession.Change, Task<bool>> AllowEarlier { get; set; } = _ => Task.FromResult(true);

    /// <summary>Wires the two buttons.</summary>
    private void WireSteps()
    {
        UndoButton.Tip("map.undo").Click += async (_, _) => await Step(redo: false);
        RedoButton.Tip("map.redo").Click += async (_, _) => await Step(redo: true);
    }

    /// <summary>The buttons name the step each would take; hidden without one.</summary>
    private void ShowSteps()
    {
        Name(UndoButton, "undo", _session?.NextUndo is { } u ? Lang.T("bulk.label.undo", u.Label) : null);
        Name(RedoButton, "redo", _session?.NextRedo is { } r ? Lang.T("bulk.label.redo", r.Label) : null);
        static void Name(Button b, string icon, string? text)
        {
            b.IsVisible = text != null;
            b.Content = text == null ? null : new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 6,
                Children = { Icons.Make(icon, 16), Ui.Col(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }, 1) },
            };
        }
    }

    /// <summary>Undoes or redoes the step its button names, and searches again.</summary>
    /// <param name="redo">Redo; else undo.</param>
    internal async Task Step(bool redo)
    {
        if (_session is not { } s || _changing || (redo ? s.NextRedo : s.NextUndo) is not { } step || !await AllowEarlier(step)
            || _session != s || (redo ? s.NextRedo : s.NextUndo) != step)
        {
            return;
        }
        if (redo)
        {
            s.RedoWorld();
        }
        else
        {
            s.UndoWorld();
        }
        await ShowChanged(s, Lang.T(redo ? "bulk.msg.redone" : "bulk.msg.undone", step.Label));
    }

    /// <summary>The page after a change of the world made here: the map, what waits, the results as they are now.</summary>
    /// <param name="s">The world.</param>
    /// <param name="said">What to say of it.</param>
    private async Task ShowChanged(WorldSession s, string said)
    {
        Show(s);
        // Nothing found before can be something now (a deletion undone).
        if (_found != null)
        {
            await Search();
        }
        BulkInfo.Text = said;
    }
}
