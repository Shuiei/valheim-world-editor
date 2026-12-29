using Avalonia.Headless.XUnit;
using Avalonia.Input;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What the Script tool's panel asks and says, with nobody listening and then with someone: running (its button and
/// Ctrl + Enter), stopping, and saving, which may have no name or nowhere to write. Its scripts folder is in a data
/// folder of its own here, so this runs alone.
/// </summary>
[Collection("DataDir")]
public sealed class ScriptPanelAskedTests : IDisposable
{
    private readonly string _data = Path.Combine(Path.GetTempPath(), "vwe-scripts-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string? _old = AppSettings.DataDirOverride;

    public ScriptPanelAskedTests()
    {
        Directory.CreateDirectory(_data);
        AppSettings.DataDirOverride = _data;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        AppSettings.DataDirOverride = _old;
        Directory.Delete(_data, true);
    }

    [AvaloniaFact]
    public void RunAndStopAreAskedOfWhoeverListens()
    {
        var p = new ScriptPanel();
        KeyEventArgs CtrlEnter() => new() { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, KeyModifiers = KeyModifiers.Control };
        void All()
        {
            Click(p.RunButton);
            Click(p.StopButton);
            var e = CtrlEnter();
            p.CodeBox.RaiseEvent(e);
            // Not a new line in the script.
            Assert.True(e.Handled);
        }
        All();
        var asked = new List<string>();
        p.RunAsked += () => asked.Add("run");
        p.StopAsked += () => asked.Add("stop");
        All();
        Assert.Equal(["run", "stop", "run"], asked);
        Assert.Equal(ScriptExamples.All[0].Code, p.CodeBox.Text);
    }

    [AvaloniaFact]
    public async Task SavingSaysWhatItDidToWhoeverListens()
    {
        var p = new ScriptPanel();
        var said = new List<string>();
        // Nobody listens: a name is still needed, and the script (empty here) still written.
        p.NameBox.Text = null;
        await p.Save();
        Assert.False(Directory.Exists(ScriptPanel.Folder));
        p.NameBox.Text = "empty";
        p.CodeBox.Text = null;
        await p.Save();
        Assert.Equal("", File.ReadAllText(Path.Combine(ScriptPanel.Folder, "empty.csx")));
        Assert.Equal("empty", p.ChosenName);
        p.Message += m => said.Add(m.English);
        p.CodeBox.Text = "Print(2);";
        await p.Save();
        Assert.Equal("Print(2);", File.ReadAllText(Path.Combine(ScriptPanel.Folder, "empty.csx")));
        p.NameBox.Text = " ";
        await p.Save();
        Assert.Equal([Said.Of("script.msg.saved", "empty", ScriptPanel.Folder).English, Said.Of("script.msg.noName").English], said);
        p.Fill();
        Assert.Null(p.ChosenName);
    }

    [AvaloniaFact]
    public async Task AScriptThatCannotBeWrittenIsSaidNotSaved()
    {
        // A file where the scripts folder goes.
        File.WriteAllText(ScriptPanel.Folder, "in the way");
        var p = new ScriptPanel();
        p.NameBox.Text = "mine";
        await p.Save();
        var said = new List<string>();
        p.Message += m => said.Add(m.English);
        await p.Save();
        string before = Said.Of("script.msg.notSaved", "").English;
        Assert.StartsWith(before[..before.IndexOf(':', StringComparison.Ordinal)], Assert.Single(said));
        Assert.Equal("in the way", File.ReadAllText(ScriptPanel.Folder));
        Assert.Equal(ScriptExamples.All.Length, p.ScriptBox.ItemCount);
    }
}
