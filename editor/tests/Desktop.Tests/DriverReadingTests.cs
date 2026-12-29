using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// --driver's commands that read the window (where a control is, which texts are cut off), its drawing and docs commands,
/// and how it finds a control by its words, in the language shown or in English. In the DataDir collection, as one test
/// changes the language in use.
/// </summary>
[Collection("DataDir")]
public class DriverReadingTests
{
    /// <summary>Runs with a shown main window that asks and tells nothing, closed after.</summary>
    private static async Task With(Func<MainWindow, Task> test)
    {
        var w = new MainWindow(load: false) { Width = 1200, Height = 800 };
        w.Show();
        w.Tell = _ => Task.CompletedTask;
        w.Ask = (_, _, _, _) => Task.FromResult(true);
        try
        {
            await test(w);
        }
        finally
        {
            HelpWindow.Current?.Close();
            w.DrawWorld?.Dispose();
            w.CloseWithoutAsking();
        }
    }

    /// <summary>A dialog of the window holding these controls, shown and laid out.</summary>
    private static Window Dialog(MainWindow owner, params Control[] controls)
    {
        var panel = new StackPanel { Spacing = 6 };
        panel.Children.AddRange(controls);
        var d = new Window { Width = 500, Height = 400, Content = panel };
        d.Show(owner);
        Dispatcher.UIThread.RunJobs();
        d.UpdateLayout();
        return d;
    }

    /// <summary>The command's answer, as JSON.</summary>
    private static async Task<JsonElement> Send(MainWindow w, string cmd)
    {
        string answer = await Driver.Run(w, cmd);
        Dispatcher.UIThread.RunJobs();
        return JsonDocument.Parse(answer).RootElement.Clone();
    }

    /// <summary>What the command fails with.</summary>
    private static async Task<string> Fails(MainWindow w, string cmd) =>
        (await Assert.ThrowsAsync<InvalidOperationException>(() => Send(w, cmd))).Message;

    [AvaloniaFact]
    public Task WhereGivesTheMiddleOfTheControlBesideTheLabel() => With(async w =>
    {
        TextBox name = new() { Width = 80, Height = 40 }, other = new() { Width = 200, Height = 60 };
        static StackPanel Row(string label, Control beside) =>
            new() { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = label, Width = 100 }, beside } };
        // A list's own choice worded as the label is not the label.
        var d = Dialog(w, new ComboBox { ItemsSource = new List<string> { "Beta" }, SelectedIndex = 0 }, Row("Alpha", name), Row("Beta", other));
        foreach (var (label, box) in new[] { ("Alpha", name), ("beta", other) })
        {
            var at = await Send(w, "where " + label);
            var middle = box.TranslatePoint(new Point(box.Bounds.Width / 2, box.Bounds.Height / 2), d)!.Value;
            Assert.Equal((Math.Round(middle.X), Math.Round(middle.Y)), (at.GetProperty("x").GetDouble(), at.GetProperty("y").GetDouble()));
        }
        Assert.Equal("no label \"No such label\"", await Fails(w, "where No such label"));
        d.Close();
        d = Dialog(w, Row("Delta", new Button { Content = "Go" }));
        Assert.Equal("nothing beside \"Delta\"", await Fails(w, "where Delta"));
        d.Close();
    });

    [AvaloniaFact]
    public Task ClippedListsTheOneLineTextsWiderThanTheirRoom() => With(async w =>
    {
        const string Cut = "vwe a text much too long for the little room it is given";
        var d = Dialog(w,
            new TextBlock { Text = Cut, Width = 40, HorizontalAlignment = HorizontalAlignment.Left },
            new TextBlock { Text = "vwe fits", Width = 400, HorizontalAlignment = HorizontalAlignment.Left },
            new TextBlock { Text = "vwe wrapped " + Cut, Width = 40, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Left },
            new TextBlock { Text = "vwe hidden " + Cut, Width = 40, IsVisible = false },
            new TextBlock { Text = " ", Width = 40 });
        var clipped = (await Send(w, "clipped")).GetProperty("clipped").EnumerateArray()
            .Where(c => c.GetProperty("text").GetString()!.StartsWith("vwe", StringComparison.Ordinal)).ToList();
        var one = Assert.Single(clipped);
        Assert.Equal((Cut, Cut, 40), (one.GetProperty("text").GetString(), one.GetProperty("english").GetString(), one.GetProperty("room").GetDouble()));
        Assert.True(one.GetProperty("width").GetDouble() > 41);
        d.Close();
    });

    [AvaloniaFact]
    public Task DrawingOpensAPictureOnTheDrawAWorldPage() => With(async w =>
    {
        Assert.Equal("usage: drawing <file.png>", await Fails(w, "drawing"));
        string folder = Path.Combine(Path.GetTempPath(), "vwe-drawing-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            string picture = Path.Combine(folder, "My map.png");
            Assert.Equal("no file " + picture, await Fails(w, "drawing " + picture));
            Assert.Null(w.DrawWorld);
            await File.WriteAllTextAsync(picture, "not a picture", TestContext.Current.CancellationToken);
            string failed = await Fails(w, "drawing " + picture);
            var page = w.DrawWorld;
            Assert.NotNull(page);
            Assert.Equal("the picture did not open: " + page.NoteText.Text, failed);
            await File.WriteAllBytesAsync(picture, new MasterMap(MasterMap.Kind.Plains).ToPng(), TestContext.Current.CancellationToken);
            await Send(w, "drawing " + picture);
            // On the page already open, all of it plains now.
            Assert.Same(page, w.DrawWorld);
            Assert.Equal(-1, Array.FindIndex(page.Canvas.Map.Cells, c => c != (byte)MasterMap.Kind.Plains));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    });

    [AvaloniaFact]
    public Task DocsSearchesFromAnywhere() => With(async w =>
    {
        HelpWindow.Current?.Close();
        Assert.Equal("{}", (await Send(w, "docs close")).GetRawText());
        // The search opens the window on its first page, or keeps the page it is on.
        Assert.True((await Send(w, "docs search select box")).GetProperty("hits").GetInt32() > 0);
        Assert.Equal("map.md", (await Send(w, "docs map.md")).GetProperty("page").GetString());
        Assert.Equal("map.md", (await Send(w, "docs search select box")).GetProperty("page").GetString());
        await Send(w, "docs close");
        Assert.Null(HelpWindow.Current);
    });

    [AvaloniaFact]
    public Task AControlIsFoundByItsWordsInAnyLanguage() => With(w =>
    {
        // A button of a picture and words: its words alone, an empty one left out.
        static Button Worded(params string?[] words)
        {
            var panel = new StackPanel();
            panel.Children.AddRange(words.Select(t => new TextBlock { Text = t }));
            return new Button { Content = panel };
        }
        Button plain = Worded(" Save ", null, "", "all"), named = new() { Content = " Add " };
        var d = Dialog(w, plain, named);
        Assert.Equal(("Save all", "Save all"), (Driver.TextOf(plain), Driver.EnglishTextOf(plain)));
        Assert.Equal(("Add", "Add"), (Driver.TextOf(named), Driver.EnglishTextOf(named)));
        Assert.True(Driver.BeginsAs("Add 3 things", "add"));
        Assert.True(Driver.BeginsAs("Add 3 things", "Add 3"));
        Assert.False(Driver.BeginsAs("Add 3 things", "Take"));
        Assert.False(Driver.BeginsAs("Add", "Add"));
        d.Close();

        using var pseudo = new PseudoLang();
        string add = Lang.T("common.add"), monsters = Lang.T("dungeon.label.monsters", 7);
        Assert.NotEqual("Add", add);
        var translated = Worded(add, monsters, "Untold");
        d = Dialog(w, translated);
        Assert.Equal($"Add {Lang.En("dungeon.label.monsters", 7)} Untold", Driver.EnglishTextOf(translated));
        Assert.True(Driver.Says(add, "add"));
        Assert.True(Driver.BeginsAs(add + " 3 things", "add"));
        d.Close();
        return Task.CompletedTask;
    });

    [AvaloniaFact]
    public void AListsEntryIsFoundByItsWords()
    {
        var list = new ListBox { Items = { null, new ListBoxItem(), new ListBoxItem { Content = "Hall" }, "Stairs" } };
        Assert.Equal(2, Driver.IndexOf(list, "hall"));
        Assert.Equal(3, Driver.IndexOf(list, "Stairs"));
        Assert.Equal(-1, Driver.IndexOf(list, "Cellar"));
    }
}
