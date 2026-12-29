using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.DialogsTests;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The questions with answers of their own (Dialogs): work kept against a crash, a script Claude wrote, and a zone of a
/// drawn world.
/// </summary>
public class DialogsAnswersTests
{
    private const int Orange = 0xFB8C00, Green = 0x43A047, OffPalette = 0x123456;

    /// <summary>
    /// A shown window to own the dialogs.
    /// </summary>
    private static Window Owner()
    {
        var w = new Window { Width = 800, Height = 600 };
        w.Show();
        return w;
    }

    /// <summary>The dialog's button with this label, null when it has none.</summary>
    private static Button? Labelled(Window dialog, string label) =>
        dialog.GetLogicalDescendants().OfType<Button>().SingleOrDefault(b => b.Content as string == label);

    /// <summary>The zone dialog's icon and colour lists.</summary>
    private static (ComboBox Icons, ComboBox Colours) Lists(Window dialog)
    {
        var lists = dialog.GetLogicalDescendants().OfType<ComboBox>().ToList();
        return (lists[0], lists[1]);
    }

    [AvaloniaTheory]
    [InlineData("recovery.bringBack", RecoveryAnswer.BringBack)]
    [InlineData("recovery.throwAway", RecoveryAnswer.ThrowAway)]
    [InlineData("recovery.notNow", RecoveryAnswer.NotNow)]
    public async Task KeptWorkIsAnsweredByEachButton(string button, object answer)
    {
        var owner = Owner();
        var asked = Dialogs.AskRecovery(owner, "Work found", "3 changes of yesterday");
        var d = TestWindows.Shown(owner);
        Assert.Equal("Work found", d.Title);
        Assert.Equal("3 changes of yesterday", d.GetLogicalDescendants().OfType<SelectableTextBlock>().Single().Text);
        // Enter brings it back, Esc leaves it: neither throws it away.
        Assert.True(Labelled(d, Lang.T("recovery.bringBack"))!.IsDefault);
        Assert.True(Labelled(d, Lang.T("recovery.notNow"))!.IsCancel);

        Press(d, Lang.T(button));

        Assert.Equal((RecoveryAnswer)answer, await asked);
    }

    [AvaloniaFact]
    public async Task ClosingTheQuestionAboutKeptWorkLeavesItForLater()
    {
        var owner = Owner();
        var asked = Dialogs.AskRecovery(owner, "Work found", "3 changes");
        TestWindows.Shown(owner).Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(RecoveryAnswer.NotNow, await asked);
    }

    [AvaloniaFact]
    public async Task F1InTheQuestionAboutKeptWorkOpensItsHelp()
    {
        HelpWindow.Current?.Close();
        var owner = Owner();
        var asked = Dialogs.AskRecovery(owner, "Work found", "3 changes");
        var d = TestWindows.Shown(owner);

        d.KeyPressQwerty(PhysicalKey.F2, RawInputModifiers.None);
        Assert.Null(HelpWindow.Current);
        d.KeyPressQwerty(PhysicalKey.F1, RawInputModifiers.None);
        var help = HelpWindow.Current;
        Assert.NotNull(help);
        Assert.Equal(HelpTopics.Recovery, help.Shown);
        help.Close();

        // The question still waits for its answer.
        Press(d, Lang.T("recovery.notNow"));
        Assert.Equal(RecoveryAnswer.NotNow, await asked);
    }

    [AvaloniaFact]
    public async Task AScriptIsShownAndRunsOnlyWhenAllowed()
    {
        var owner = Owner();
        var asked = Dialogs.AskScript(owner, "Log(\"hello\");");
        var d = TestWindows.Shown(owner);
        Assert.Equal("Claude wants to run a script", d.Title);
        var code = d.GetLogicalDescendants().OfType<TextBox>().Single(t => t.Name == "ClaudeScript");
        Assert.Equal("Log(\"hello\");", code.Text);
        Assert.True(code.IsReadOnly);
        // A key pressed by habit runs nothing: Enter and Esc both refuse.
        var refuse = Labelled(d, Lang.T("claude.script.refuse"))!;
        Assert.True(refuse.IsDefault && refuse.IsCancel);
        Assert.False(Labelled(d, Lang.T("claude.script.run"))!.IsDefault);
        Press(d, Lang.T("claude.script.run"));
        Assert.True(await asked);

        asked = Dialogs.AskScript(owner, "Log(1);");
        Press(TestWindows.Shown(owner), Lang.T("claude.script.refuse"));
        Assert.False(await asked);
    }

    [AvaloniaFact]
    public async Task ANewZoneNeedsANameAndStartsFromTheColourGiven()
    {
        var owner = Owner();
        var asked = Dialogs.AskZone(owner, null, Orange);
        var d = TestWindows.Shown(owner);
        Assert.Equal(Lang.T("drawWorld.zone.titleNew"), d.Title);
        // Nothing to remove yet.
        Assert.Null(Labelled(d, Lang.T("drawWorld.zone.remove")));
        var (icons, colours) = Lists(d);
        Assert.Equal((0, 1), (icons.SelectedIndex, colours.SelectedIndex));
        var name = d.GetLogicalDescendants().OfType<TextBox>().Single();
        name.Text = "   ";
        Press(d, Lang.T("common.ok"));
        Assert.False(asked.IsCompleted);

        name.Text = "  Ravensholm ";
        Press(d, Lang.T("common.ok"));
        Assert.Equal(("Ravensholm", MasterMap.NameIcon.None, Orange), await asked);
    }

    [AvaloniaFact]
    public async Task AZonesIconAndColourAreThoseChosen()
    {
        var owner = Owner();
        var asked = Dialogs.AskZone(owner, null, Orange);
        var d = TestWindows.Shown(owner);
        d.GetLogicalDescendants().OfType<TextBox>().Single().Text = "Harbour";
        var (icons, colours) = Lists(d);
        icons.SelectedIndex = (int)MasterMap.NameIcon.House;
        colours.SelectedIndex = MasterMap.ZoneColours.ToList().FindIndex(c => c.Colour == Green);
        Press(d, Lang.T("common.ok"));
        Assert.Equal(("Harbour", MasterMap.NameIcon.House, Green), await asked);
    }

    [AvaloniaFact]
    public async Task AZoneEditedKeepsAColourOffThePaletteUnlessAnotherIsChosen()
    {
        var owner = Owner();
        var zone = new MasterMap.Zone("Old", MasterMap.NameIcon.Fire, OffPalette);
        var asked = Dialogs.AskZone(owner, zone, OffPalette);
        var d = TestWindows.Shown(owner);
        Assert.Equal(Lang.T("drawWorld.zone.titleEdit"), d.Title);
        Assert.Equal((int)MasterMap.NameIcon.Fire, Lists(d).Icons.SelectedIndex);
        var name = d.GetLogicalDescendants().OfType<TextBox>().Single();
        Assert.Equal("Old", name.Text);
        name.Text = "New";
        Press(d, Lang.T("common.ok"));
        Assert.Equal(("New", MasterMap.NameIcon.Fire, OffPalette), await asked);
    }

    [AvaloniaFact]
    public async Task AZoneIsRemovedOrLeftAsItIs()
    {
        var owner = Owner();
        var zone = new MasterMap.Zone("Old", MasterMap.NameIcon.Fire, Green);
        var asked = Dialogs.AskZone(owner, zone, Green);
        Press(TestWindows.Shown(owner), Lang.T("drawWorld.zone.remove"));
        // No name: removed.
        Assert.Equal((null, MasterMap.NameIcon.Fire, Green), await asked);

        asked = Dialogs.AskZone(owner, zone, Green);
        Press(TestWindows.Shown(owner), Lang.T("common.cancel"));
        Assert.Null(await asked);
    }
}
