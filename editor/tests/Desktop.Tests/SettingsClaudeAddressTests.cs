using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SettingsDialogRun;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Settings window's connection for Claude: an address typed before that this computer has no more, a port that is
/// not a number, the two texts copied to the clipboard, and what the running server says. Runs alone (the settings
/// file and the server are shared).
/// </summary>
[Collection("DataDir")]
public sealed class SettingsClaudeAddressTests
{
    [AvaloniaFact]
    public async Task AnAddressThisComputerDoesNotHaveIsShownAsItWasTyped()
    {
        using var t = new Temp();
        // An address kept for examples: no computer has it.
        var settings = new AppSettings { ClaudeConnect = true, ClaudeAddress = "192.0.2.7", ClaudePort = 6001 };
        var owner = Owner();
        var shown = SettingsDialog.Show(owner, settings);
        var d = TestWindows.Shown(owner);
        var address = d.GetLogicalDescendants().OfType<ComboBox>().Single(b => b.Name == "ClaudeAddress");
        var unencrypted = d.GetLogicalDescendants().OfType<TextBlock>().Single(b => b.Name == "ClaudeUnencrypted");
        Assert.Equal("192.0.2.7", address.Text);
#pragma warning disable S5332 // The editor's own server is plain HTTP, and the dialog warns of it.
        Assert.Contains("http://192.0.2.7:6001/mcp", Named(d, "ClaudeCommand").Text);
#pragma warning restore S5332
        Assert.True(unencrypted.IsVisible);
        // A port that is not a number yet: the command keeps the saved one.
        Named(d, "ClaudePort").Text = "60x";
        Dispatcher.UIThread.RunJobs();
#pragma warning disable S5332 // As above.
        Assert.Contains("http://192.0.2.7:6001/mcp", Named(d, "ClaudeCommand").Text);
#pragma warning restore S5332
        // This computer only, picked from the list: nothing goes over a network.
        address.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Lang.T("settings.addressLoopback", "127.0.0.1"), address.Text);
        Assert.Contains("http://127.0.0.1:6001/mcp", Named(d, "ClaudeCommand").Text);
        Assert.False(unencrypted.IsVisible);
        Click(Buttons(d, "Cancel").Single());
        Assert.False(await shown);
        Assert.Equal("192.0.2.7", settings.ClaudeAddress);
    }

    [AvaloniaFact]
    public async Task TheCommandAndTheDesktopConfigurationAreCopied()
    {
        using var t = new Temp();
        var owner = Owner();
        var shown = SettingsDialog.Show(owner, new AppSettings { ClaudeConnect = true });
        var d = TestWindows.Shown(owner);
        var copy = d.GetLogicalDescendants().OfType<Button>().Where(b => Tips.KeyOf(b) == "settings.claudeCopy").ToList();
        Assert.Equal(2, copy.Count);
        Click(copy[0]);
        Assert.Equal(Named(d, "ClaudeCommand").Text, await d.Clipboard!.TryGetTextAsync());
        Click(copy[1]);
        string? desktop = await d.Clipboard!.TryGetTextAsync();
        Assert.Equal(Named(d, "ClaudeDesktop").Text, desktop);
        Assert.Contains("--mcp-stdio", desktop);
        Click(Buttons(d, "Cancel").Single());
        Assert.False(await shown);
    }

    [AvaloniaFact]
    public async Task AServerThatCouldNotStartIsSaid()
    {
        using var t = new Temp();
        var w = new MainWindow(load: false);
        var settings = new AppSettings { ClaudeConnect = true, ClaudeToken = "tok", ClaudeAddress = "my-pc.local" };
        try
        {
            string? problem = await ClaudeServer.Apply(settings, w);
            Assert.NotNull(problem);
            var owner = Owner();
            var shown = SettingsDialog.Show(owner, settings);
            var d = TestWindows.Shown(owner);
            Assert.Contains(problem, Texts(d));
            Click(Buttons(d, "Cancel").Single());
            Assert.False(await shown);
        }
        finally
        {
            settings.ClaudeConnect = false;
            Assert.Null(await ClaudeServer.Apply(settings, w));
        }
    }
}
