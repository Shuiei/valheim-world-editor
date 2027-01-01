using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SettingsDialogRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Export as a 3D model window: what is written for Blender and for a printer, the size boxes kept in step, what it says
/// then, and the choices kept for the next time.
/// </summary>
[Collection("DataDir")]
public sealed class ExportDialogTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("vwe-export-").FullName;
    private readonly Func<Window, string, ModelFormat, Task<string?>> _ask = ExportDialog.AskPath;
    private readonly Prefs _prefs = Prefs.InMemory();

    /// <inheritdoc/>
    public void Dispose()
    {
        ExportDialog.AskPath = _ask;
        Directory.Delete(_dir, true);
    }

    private static T Of<T>(Window d, string words) where T : ContentControl =>
        d.GetLogicalDescendants().OfType<T>().Single(c => c.Content as string == words || c.Content is StackPanel s && s.Children[0] is TextBlock t && t.Text == words);

    private static void Click(Window d, string words) => Of<Button>(d, words).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    /// <summary>The window over a building, once it is read; closed after the test.</summary>
    private async Task Open(GlView.ShownObjects shown, Func<Window, Task> test)
    {
        var owner = new Window();
        owner.Show();
        try
        {
            var open = ExportDialog.Show(owner, "Hut", cancel => BuildingReader.Read(shown, "Hut", cancel), _prefs);
            var d = TestWindows.Shown(owner);
            await Until(() => !d.GetLogicalDescendants().OfType<ProgressBar>().Single().IsVisible);
            await test(d);
            Click(d, Lang.T("export.label.close"));
            await open;
        }
        finally
        {
            owner.Close();
        }
    }

    /// <summary>Waits for something, letting the window go on.</summary>
    private static async Task Until(Func<bool> done)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), "it never came");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>What the window says was written, once it does.</summary>
    private static async Task<string> Result(Window d)
    {
        var said = d.GetLogicalDescendants().OfType<SelectableTextBlock>().Single();
        await Until(() => said.IsVisible);
        return said.Text!;
    }

    [AvaloniaFact]
    public async Task ABlenderFileIsWrittenWhereAsked()
    {
        string path = Path.Combine(_dir, "hut.glb");
        ExportDialog.AskPath = (_, name, format) => Task.FromResult((name, format) == ("Hut", ModelFormat.Glb) ? path : null);
        await Open(BoxModels.Shown(("box", Vector3.Zero), ("ghost", Vector3.Zero)) with { Hidden = 2 }, async d =>
        {
            Assert.Contains(Lang.T("export.msg.hidden", 2), Texts(d));
            Assert.Contains(Lang.T("export.msg.missing", "A ghost"), Texts(d));
            Click(d, Lang.T("export.label.export"));
            string said = await Result(d);
            Assert.Contains(path, said, StringComparison.Ordinal);
            Assert.Contains(Lang.T("export.msg.objects", 1), said, StringComparison.Ordinal);
            Assert.True(File.Exists(path));
        });
    }

    [AvaloniaFact]
    public async Task ThePrintsScaleAndLongestSideFollowEachOther()
    {
        await Open(BoxModels.Shown(("box", Vector3.Zero), ("box", new(8, 0, 0))), d =>
        {
            Of<RadioButton>(d, Lang.T("export.label.printer")).IsChecked = true;
            var boxes = d.GetLogicalDescendants().OfType<NumericUpDown>().ToList();
            Assert.Equal(15, boxes[1].Value!.Value, 1);
            // 10 m at 1:100, and the base 3 mm past it on each side.
            boxes[0].Value = 100;
            Assert.Equal(10.6m, boxes[1].Value!.Value, 1);
            Assert.Contains(Lang.T("export.msg.size", "10.6", "2.6", "2.2"), Texts(d));
            boxes[1].Value = 20.6m;
            Assert.Equal(50, boxes[0].Value!.Value, 1);
            Of<CheckBox>(d, Lang.T("export.label.base")).IsChecked = false;
            Assert.Equal(20, boxes[1].Value!.Value, 1);
            return Task.CompletedTask;
        });
    }

    [AvaloniaFact]
    public async Task APrintSaysWhatItLeftOutAndTheChoicesAreKept()
    {
        string path = Path.Combine(_dir, "hut.stl");
        ExportDialog.AskPath = (_, _, format) => Task.FromResult(format == ModelFormat.Stl ? path : null);
        await Open(BoxModels.Shown(("box", Vector3.Zero), ("box", new(0, 6, 0))), async d =>
        {
            Of<RadioButton>(d, Lang.T("export.label.printer")).IsChecked = true;
            d.GetLogicalDescendants().OfType<ComboBox>().Single().SelectedIndex = 1;
            Assert.DoesNotContain(Lang.T("export.msg.rooms"), d.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text));
            Of<CheckBox>(d, Lang.T("export.label.rooms")).IsChecked = true;
            Assert.Contains(Lang.T("export.msg.rooms"), d.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text));
            d.GetLogicalDescendants().OfType<NumericUpDown>().First().Value = 200;
            Click(d, Lang.T("export.label.export"));
            string said = await Result(d);
            Assert.Contains(Lang.T("export.msg.looseLeft", 1, "10.0")[..20], said, StringComparison.Ordinal);
            Assert.True(new FileInfo(path).Length > 84);
        });
        Assert.True(_prefs.Get("export.printer", false));
        Assert.True(_prefs.Get("export.stl", false));
        Assert.True(_prefs.Get("export.rooms", false));
        await Open(BoxModels.Shown(("box", Vector3.Zero)), d =>
        {
            Assert.True(Of<RadioButton>(d, Lang.T("export.label.printer")).IsChecked);
            return Task.CompletedTask;
        });
    }

    [AvaloniaFact]
    public async Task AFileThatCannotBeWrittenIsSaid()
    {
        ExportDialog.AskPath = (_, _, _) => Task.FromResult<string?>(Path.Combine(_dir, "none", "hut.glb"));
        await Open(BoxModels.Shown(("box", Vector3.Zero)), async d =>
        {
            Click(d, Lang.T("export.label.export"));
            Assert.StartsWith(Lang.T("export.error.failed", ""), await Result(d), StringComparison.Ordinal);
            Assert.True(Of<Button>(d, Lang.T("export.label.export")).IsVisible);
        });
    }

    [AvaloniaFact]
    public async Task ABuildingWithoutAnyModelHasNothingToExport()
    {
        await Open(BoxModels.Shown(("ghost", Vector3.Zero)), d =>
        {
            Assert.Contains(Lang.T("export.error.nothing"), Texts(d));
            Assert.False(Of<Button>(d, Lang.T("export.label.export")).IsEnabled);
            return Task.CompletedTask;
        });
    }
}
