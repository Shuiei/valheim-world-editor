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
/// The questions the bulk changes ask (BulkDialogs): their first button works only with an answer that can be used, and
/// Cancel answers nothing.
/// </summary>
public class BulkDialogsTests
{
    private static readonly string Next = Lang.T("bulk.label.next"), Cancel = Lang.T("common.cancel");

    /// <summary>
    /// A shown window to own the dialogs.
    /// </summary>
    private static Window Owner()
    {
        var w = new Window { Width = 800, Height = 600 };
        w.Show();
        return w;
    }

    /// <summary>The first control of this type in a dialog.</summary>
    private static T The<T>(Window dialog) where T : Control => dialog.GetLogicalDescendants().OfType<T>().First();

    /// <summary>Whether the dialog's button with this label can be pressed.</summary>
    private static bool CanPress(Window dialog, string label)
    {
        Dispatcher.UIThread.RunJobs();
        return dialog.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == label).IsEnabled;
    }

    [AvaloniaFact]
    public async Task AKindIsOneOfThoseOffered()
    {
        var owner = Owner();
        var asked = BulkDialogs.AskKind(owner, [(1, "wood_fence"), (2, "wood_floor")]);
        var d = TestWindows.Shown(owner);
        Assert.False(CanPress(d, Next));
        The<AutoCompleteBox>(d).Text = "wood";
        Assert.False(CanPress(d, Next));
        The<AutoCompleteBox>(d).Text = "Wood_Floor";
        Assert.True(CanPress(d, Next));
        Press(d, Next);
        Assert.Equal((2, "wood_floor"), await asked);

        asked = BulkDialogs.AskKind(owner, []);
        Press(TestWindows.Shown(owner), Cancel);
        Assert.Null(await asked);
    }

    [AvaloniaFact]
    public async Task AValueFitsItsKindOrIsRemoved()
    {
        var owner = Owner();
        int health = StableHash.Of("health");
        List<BulkEdits.SharedValue> values = [new("strings", StableHash.Of("text"), "hello", 3), new("floats", health, null, 2)];
        var asked = BulkDialogs.AskValue(owner, values);
        var d = TestWindows.Shown(owner);
        Assert.Equal("hello", The<TextBox>(d).Text);
        The<ComboBox>(d).SelectedIndex = 1;
        // Different values: none is offered, and none is no number.
        Assert.False(CanPress(d, Next));
        The<TextBox>(d).Text = "12.5";
        Assert.True(CanPress(d, Next));
        Press(d, Next);
        Assert.Equal(new BulkEdits.ValueChange("floats", health, "12.5"), await asked);

        asked = BulkDialogs.AskValue(owner, values);
        d = TestWindows.Shown(owner);
        The<CheckBox>(d).IsChecked = true;
        Press(d, Next);
        Assert.Null((await asked)!.Value);
    }

    [AvaloniaFact]
    public async Task AStackHoldsAtLeastOne()
    {
        var owner = Owner();
        var asked = BulkDialogs.AskStack(owner);
        var d = TestWindows.Shown(owner);
        The<TextBox>(d).Text = "0";
        Assert.False(CanPress(d, Next));
        The<TextBox>(d).Text = "20";
        Assert.True(CanPress(d, Next));
        Press(d, Next);
        Assert.Equal(20, await asked);
    }

    [AvaloniaFact]
    public async Task ABuilderIsAKnownPlayerOrAnId()
    {
        var owner = Owner();
        var asked = BulkDialogs.AskBuilder(owner, []);
        var d = TestWindows.Shown(owner);
        Assert.False(CanPress(d, Lang.T("common.ok")));
        The<TextBox>(d).Text = "1234";
        Assert.True(CanPress(d, Lang.T("common.ok")));
        Press(d, Lang.T("common.ok"));
        Assert.Equal((1234L, null), await asked);
    }

    [AvaloniaFact]
    public async Task ATextToFindIsNeeded()
    {
        var owner = Owner();
        var asked = BulkDialogs.AskReplaceText(owner, "old");
        var d = TestWindows.Shown(owner);
        var boxes = d.GetLogicalDescendants().OfType<TextBox>().ToList();
        boxes[0].Text = "";
        Assert.False(CanPress(d, Next));
        boxes[0].Text = "old";
        boxes[1].Text = "new";
        Assert.True(CanPress(d, Next));
        Press(d, Next);
        Assert.Equal(("old", "new", false), await asked);
    }
}
