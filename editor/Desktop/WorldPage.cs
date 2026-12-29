using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// The World page, opened from the map: the world's settings as the game knows them. Which bosses are beaten, the other
/// global keys, the world modifiers of the game's own dialog, and the day and hour. Every change waits like the others,
/// to be saved with them, and is taken back here (<see cref="WorldSession.UndoSettings"/>). A running game's are shown
/// only.
/// </summary>
public sealed partial class WorldPage
{
    /// <summary>The page.</summary>
    public Control View { get; }

    /// <summary>Back to the map.</summary>
    public event Action? BackRequested;

    /// <summary>Save and discard, for the whole world: the window does them, asking first.</summary>
    public event Action? SaveRequested, DiscardRequested;

    /// <summary>The world shown.</summary>
    internal WorldSession Session { get; }

    /// <summary>What the game offers.</summary>
    private readonly WorldOptions _options = WorldOptions.Current;

    /// <summary>Whether the controls are being set to the world's settings: what they report then is no choice of the user's.</summary>
    private bool _filling;

    /// <summary>Makes the page for a world.</summary>
    /// <param name="session">The world.</param>
    public WorldPage(WorldSession session)
    {
        Session = session;
        View = BuildView();
        Wire();
        Refresh();
    }

    /// <summary>Shows the settings as they are now, with the changes waiting (after a save, a discard or an undo too).</summary>
    public void Refresh()
    {
        _filling = true;
        try
        {
            var settings = Session.Settings;
            bool editable = Session.SettingsFixed == null;
            Fixed.Text = Session.SettingsFixed?.Shown ?? "";
            Fixed.IsVisible = !editable;
            _cards.IsVisible = settings != null;
            if (settings != null)
            {
                ShowProgress(settings, editable);
                ShowModifiers(settings, editable);
                ShowTime(settings, editable);
            }
            _changesRow.IsVisible = !Session.IsLive;
            var pending = Session.Pending;
            Pending.Text = MapPage.PendingText(pending, Session.IsLive);
            SaveButton.IsEnabled = DiscardButton.IsEnabled = pending.Any;
            UndoButton.IsEnabled = Session.SettingsUndoLabel != null;
            RedoButton.IsEnabled = Session.SettingsRedoLabel != null;
            ToolTip.SetTip(UndoButton, Session.SettingsUndoLabel is { } u ? Lang.T("top.undoNamed", u.Shown) : Lang.T("top.undoNone"));
            ToolTip.SetTip(RedoButton, Session.SettingsRedoLabel is { } r ? Lang.T("top.redoNamed", r.Shown) : Lang.T("top.redoNone"));
        }
        finally
        {
            _filling = false;
        }
    }

    /// <summary>
    /// The page's keys, as in the 3D editor: Ctrl+Z takes the last change back, Ctrl+Y and Ctrl+Shift+Z make it again,
    /// Ctrl+S saves.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="mods">The modifier keys held.</param>
    /// <returns>Whether it was one of them.</returns>
    internal bool Press(Key key, KeyModifiers mods)
    {
        if (Session.IsLive || !(mods.HasFlag(KeyModifiers.Control) || mods.HasFlag(KeyModifiers.Meta)))
        {
            return false;
        }
        switch (key)
        {
            case Key.Z when !mods.HasFlag(KeyModifiers.Shift):
                Undo();
                return true;
            case Key.Z or Key.Y:
                Redo();
                return true;
            case Key.S when SaveButton.IsEnabled:
                SaveRequested?.Invoke();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Takes the last change of the settings back.</summary>
    internal void Undo() => Done(Session.UndoSettings() is { } label ? Lang.T("worldPage.msg.undone", label.Shown) : "");

    /// <summary>Makes the last change taken back again.</summary>
    internal void Redo() => Done(Session.RedoSettings() is { } label ? Lang.T("worldPage.msg.redone", label.Shown) : "");

    /// <summary>Shows the settings again and what was done.</summary>
    private void Done(string message)
    {
        Refresh();
        Tell(message, problem: false);
    }

    /// <summary>The line under the page's title.</summary>
    /// <param name="message">What to say; empty for nothing.</param>
    /// <param name="problem">Whether it is why something was not done.</param>
    private void Tell(string message, bool problem)
    {
        Message.Text = message;
        Message.Foreground = problem ? Ui.Warn : Ui.Muted;
    }

    /// <summary>Makes a change the user asked for, and shows it; one that is refused leaves the settings as they were and says why.</summary>
    /// <param name="change">The change, from the settings as the save has them and the changes so far.</param>
    /// <param name="label">What it is, for the undo.</param>
    /// <returns>Whether it was made (or there was nothing to change).</returns>
    private bool Change(Func<WorldSettings, SettingsEdit, (SettingsEdit Edit, Said? Refused)> change, Said label)
    {
        if (_filling || Session.SettingsFixed != null || Session.SettingsRead is not { } save)
        {
            return false;
        }
        var (edit, refused) = change(save, Session.Edits.Settings);
        if (refused == null)
        {
            Session.ChangeSettings(edit, label);
        }
        Refresh();
        Tell(refused?.Shown ?? "", problem: true);
        return refused == null;
    }

    /// <summary>As the other, for a change that is never refused.</summary>
    private void Change(Func<WorldSettings, SettingsEdit, SettingsEdit> change, Said label) => Change((save, edit) => (change(save, edit), null), label);

    /// <summary>A line of text that wraps.</summary>
    private static TextBlock Line(double size, IBrush colour) => new() { FontSize = size, Foreground = colour, TextWrapping = TextWrapping.Wrap };
}
