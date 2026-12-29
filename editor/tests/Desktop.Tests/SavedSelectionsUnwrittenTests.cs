using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SavedSelectionsData;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The saved selections when their file cannot be written, and what the Select tool's panel says of keeping, using and
/// forgetting one, with nobody listening and then with someone; also two alike things on either side of a metre's edge.
/// </summary>
[Collection("Saved selections")]
public sealed class SavedSelectionsUnwrittenTests : SavedSelectionsFolder
{
    /// <summary>The Select panel over these things, of which the first <paramref name="selected"/> are selected.</summary>
    private static SelectPanel Panel(List<WorldScene.Thing> things, int selected) => new(new GlView().SelectTool)
    {
        WorldName = () => "World",
        Things = () => things,
        SelectedIds = () => [.. Enumerable.Range(0, selected)],
        AskName = _ => Task.FromResult<string?>("trees"),
    };

    [Fact]
    public void AFileThatCannotBeWrittenKeepsNothing()
    {
        // A file where its folder goes.
        string file = SavedSelections.PathOverride!;
        File.WriteAllText(file, "");
        SavedSelections.PathOverride = Path.Combine(file, "selections.json");
        Assert.False(PrivateInvoke.Call<bool>(typeof(SavedSelections), "SaveAll", null, new Dictionary<string, List<SavedSelections.Saved>> { ["World"] = [S(I(Beech, 1, 2, 3))] }));
        Assert.Equal("", File.ReadAllText(file));
    }

    [AvaloniaFact]
    public async Task KeepingAndUsingOneSaysSoToWhoeverListens()
    {
        List<WorldScene.Thing> things = [T(1, Beech, 1, 30, 1), T(2, Wall, 5, 30, 5)];
        var none = Panel(things, 0);
        await none.Keep();
        Assert.Empty(SavedSelections.For("World"));
        var p = Panel(things, 2);
        await p.Keep();
        Assert.Equal("trees", Assert.Single(SavedSelections.For("World")).Name);
        p.UseSaved(add: false);

        var said = new List<string>();
        none.Message += m => said.Add(m.English);
        p.Message += m => said.Add(m.English);
        await none.Keep();
        await p.Keep();
        p.UseSaved(add: false);
        things.RemoveAt(1);
        p.UseSaved(add: false);
        Assert.Equal(
        [
            Said.Of("select.msg.keepFirst").English,
            Said.Of("select.msg.kept", "trees", 2).English,
            Said.Of("select.msg.saved", 2, "trees").English,
            Said.Of("select.msg.savedMissing", 1, "trees", 1).English,
        ], said);
        await p.Forget();
        Assert.Empty(SavedSelections.For("World"));
        Assert.Equal(-1, p.SavedBox.SelectedIndex);
    }

    [AvaloniaFact]
    public async Task OneThatCannotBeForgottenIsKeptAndSaid()
    {
        var p = Panel([T(1, Beech, 1, 30, 1)], 1);
        await p.Keep();
        // The file replaced by a folder: it cannot be read, so nothing in it can be forgotten.
        string file = SavedSelections.PathOverride!;
        File.Delete(file);
        Directory.CreateDirectory(file);
        await p.Forget();
        var said = new List<string>();
        p.Message += m => said.Add(m.English);
        await p.Forget();
        Assert.Equal([Said.Of("select.msg.forgetFailed").English], said);
        Assert.Equal(0, p.SavedBox.SelectedIndex);
    }

    [Fact]
    public void OfTwoAlikeAcrossAMetresEdgeTheFirstIsFound()
    {
        // Saved at 0.99: the thing at 1.02 is in the next metre's cell and comes first among the things.
        List<WorldScene.Thing> things = [T(1, Beech, 1.02f, 30, 0.5f), T(2, Beech, 0.98f, 30, 0.5f)];
        Assert.Equal([0], SavedSelections.Find(S(I(Beech, 0.99f, 30, 0.5f)), things).Ids);
        things.Reverse();
        Assert.Equal([0], SavedSelections.Find(S(I(Beech, 0.99f, 30, 0.5f)), things).Ids);
        var (ids, missing) = SavedSelections.Find(S(I(Beech, 0.99f, 30, 0.5f), I(Beech, 0.99f, 30, 0.5f), I(Beech, 0.99f, 30, 0.5f)), things);
        Assert.Equal([0, 1], ids);
        Assert.Equal(1, missing);
    }
}
