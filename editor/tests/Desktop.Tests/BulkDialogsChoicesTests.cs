using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.DialogsTests;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The bulk changes' questions (BulkDialogs) with nothing chosen, nothing typed, and their less used answers.
/// </summary>
public class BulkDialogsChoicesTests
{
    private static readonly string Next = Lang.T("bulk.label.next"), Ok = Lang.T("common.ok");

    /// <summary>
    /// A shown window to own the dialogs.
    /// </summary>
    private static Window Owner()
    {
        var w = new Window { Width = 800, Height = 600 };
        w.Show();
        return w;
    }

    /// <summary>The controls of this type in a dialog, in order.</summary>
    private static List<T> All<T>(Window dialog) where T : Control => [.. dialog.GetLogicalDescendants().OfType<T>()];

    /// <summary>Whether the dialog's button with this label can be pressed.</summary>
    private static bool CanPress(Window dialog, string label)
    {
        Dispatcher.UIThread.RunJobs();
        return All<Button>(dialog).Single(b => b.Content as string == label).IsEnabled;
    }

    [AvaloniaFact]
    public async Task AKindEmptiedAgainCannotBeUsed()
    {
        var owner = Owner();
        var asked = BulkDialogs.AskKind(owner, [(1, "wood_fence")]);
        var d = TestWindows.Shown(owner);
        All<AutoCompleteBox>(d)[0].Text = " wood_fence ";
        Assert.True(CanPress(d, Next));
        All<AutoCompleteBox>(d)[0].Text = null;
        Assert.False(CanPress(d, Next));
        Press(d, Lang.T("common.cancel"));
        Assert.Null(await asked);
    }

    [AvaloniaFact]
    public async Task ATextValueCanBeEmptiedOnEveryObject()
    {
        var owner = Owner();
        int text = StableHash.Of("text");
        var asked = BulkDialogs.AskValue(owner, [new("strings", text, "hello", 3)]);
        var d = TestWindows.Shown(owner);
        // No value picked: nothing to change, whatever is typed.
        All<ComboBox>(d)[0].SelectedIndex = -1;
        Assert.False(CanPress(d, Next));
        Assert.Equal("", All<TextBox>(d)[0].Text);
        All<ComboBox>(d)[0].SelectedIndex = 0;
        Assert.Equal("hello", All<TextBox>(d)[0].Text);
        All<TextBox>(d)[0].Text = null;
        // On the objects without it too.
        All<CheckBox>(d)[1].IsChecked = true;
        Assert.True(CanPress(d, Next));
        Press(d, Next);
        Assert.Equal(new BulkEdits.ValueChange("strings", text, "", true), await asked);
    }

    [AvaloniaFact]
    public async Task RemovingAValueTurnsTheOtherFieldsOff()
    {
        var owner = Owner();
        int health = StableHash.Of("health");
        var asked = BulkDialogs.AskValue(owner, [new("floats", health, null, 2)]);
        var d = TestWindows.Shown(owner);
        var boxes = All<CheckBox>(d);
        boxes[1].IsChecked = true;
        boxes[0].IsChecked = true;
        Assert.False(All<TextBox>(d)[0].IsEnabled || boxes[1].IsEnabled);
        Press(d, Next);
        // Ticked before, "everywhere" means nothing for a value taken out.
        Assert.Equal(new BulkEdits.ValueChange("floats", health, null, false), await asked);
    }

    [AvaloniaFact]
    public async Task AKnownPlayerIsChosenByName()
    {
        var owner = Owner();
        List<Builders.Player> players = [new(0, "Nobody", 1, false), new(Builders.Unknown, null, 4, false), new(42, "Astrid", 7, true), new(43, null, 2, false)];
        var asked = BulkDialogs.AskBuilder(owner, players);
        var d = TestWindows.Shown(owner);
        var who = All<ComboBox>(d)[0];
        // The nameless ids 0 and 1 are no players: Astrid, the player 43, and another id.
        Assert.Equal(3, who.ItemCount);
        Assert.False(All<TextBox>(d)[0].IsVisible);
        Assert.True(CanPress(d, Ok));
        who.SelectedIndex = -1;
        Assert.False(CanPress(d, Ok));
        who.SelectedIndex = 2;
        Assert.True(All<TextBox>(d)[0].IsVisible);
        Assert.False(CanPress(d, Ok));
        // Id 0 is no player's.
        All<TextBox>(d)[0].Text = "0";
        Assert.False(CanPress(d, Ok));
        who.SelectedIndex = 0;
        Assert.True(CanPress(d, Ok));
        Press(d, Ok);
        Assert.Equal((42L, "Astrid"), await asked);
    }

    [AvaloniaFact]
    public async Task ATextIsTakenOutWhenNothingIsPutInItsPlace()
    {
        var owner = Owner();
        var asked = BulkDialogs.AskReplaceText(owner, "old");
        var d = TestWindows.Shown(owner);
        All<CheckBox>(d)[0].IsChecked = true;
        Press(d, Next);
        Assert.Equal(("old", "", true), await asked);
    }

    [AvaloniaFact]
    public async Task AStackCannotBeMoreThanTheGameHolds()
    {
        var owner = Owner();
        var asked = BulkDialogs.AskStack(owner);
        var d = TestWindows.Shown(owner);
        All<TextBox>(d)[0].Text = $"{InspectorPanel.MaxStack + 1}";
        Assert.False(CanPress(d, Next));
        All<TextBox>(d)[0].Text = "many";
        Assert.False(CanPress(d, Next));
        Press(d, Lang.T("common.cancel"));
        Assert.Null(await asked);
    }
}
