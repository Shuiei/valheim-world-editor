using System.Numerics;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.ClipboardSetup;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Blueprints that keep the ground they stood on, in the Blueprints panel and the Workshop: saved from a copy (or not, when
/// the choice is taken off), listed, pasted as the copy itself is, imported, renamed; and a damaged ground said, the building pasted
/// without it.
/// </summary>
public class BlueprintsWithGroundTests
{
    /// <summary>The panel of a run with a copy of a wall and a tree on a mound on the clipboard, saved with the choice given.</summary>
    private static async Task<CopyData> SaveMound(BlueprintsPanelRun r, bool keep)
    {
        var copy = WalledCopy(Walled());
        r.W.View.Paste.Clip = copy;
        r.B.AskDetails = (d, _) =>
        {
            // On, for someone who does not look at it.
            Assert.Equal(new Homestead.GroundChoice(true), d.Ground);
            return Task.FromResult<Homestead.Details?>(d with { Name = "Mound", Ground = new(keep) });
        };
        Assert.Equal("Mound", await r.B.Save());
        return copy;
    }

    /// <summary>The ground a paste leaves on a flat area, turned and mirrored.</summary>
    private static (float[] Heights, List<Vector3> Places) Pasted(CopyData clip, float turn, bool mirror)
    {
        var s = TestScenes.Flat(2);
        var paste = new PasteTool { Clip = clip, Turn = turn, Mirror = mirror };
        var add = new List<(Editing.NewObject, bool)>();
        s.Commit("Paste", g => { var (t, r, a) = paste.Apply(g, new Vector2(70, 60)); add.AddRange(a); return (t, r); }, [], add);
        return ([.. s.Scene.Heights], [.. add.Select(a => a.Item1.Position).OrderBy(p => p.Y)]);
    }

    [AvaloniaTheory]
    [InlineData(0, false)]
    [InlineData(90, false)]
    [InlineData(35, true)]
    public async Task PastingItIsPastingTheCopyItWasSavedFrom(float turn, bool mirror)
    {
        using var r = new BlueprintsPanelRun();
        var copy = await SaveMound(r, keep: true);
        Assert.Contains("The ground it stands on is kept with it", r.Said);
        r.B.Toggle(true);
        Assert.True(Assert.Single(r.Listed).Ground);
        Assert.Contains(r.B.List.GetLogicalDescendants().OfType<Avalonia.Controls.TextBlock>(), t => t.Text?.Contains(" · ground", StringComparison.Ordinal) == true);

        r.B.Paste("hs:Mound.blueprint");

        Assert.Contains("untick Ground shape and paint", r.Said);
        var back = r.W.View.Paste.Clip!;
        Assert.NotSame(copy, back);
        var (was, stood) = Pasted(copy, turn, mirror);
        var (now, stands) = Pasted(back, turn, mirror);
        Assert.NotEqual(30, was.Max(), 1f);
        // Kept to the centimetre.
        Assert.All(was.Zip(now), h => Assert.Equal(h.First, h.Second, 0.02f));
        Assert.Equal(stood.Count, stands.Count);
        Assert.All(stood.Zip(stands), p => Assert.InRange(Vector3.Distance(p.First, p.Second), 0, 0.03f));
    }

    [AvaloniaFact]
    public async Task TheChoiceTakenOffLeavesTheGroundOut()
    {
        using var r = new BlueprintsPanelRun();
        await SaveMound(r, keep: false);
        Assert.Contains("Its ground was left out", r.Said);
        Assert.False(Assert.Single(r.Listed).Ground);
        r.B.Paste("hs:Mound.blueprint");
        Assert.DoesNotContain("Ground shape and paint", r.Said);
        Assert.True(r.W.View.Paste.Clip!.Rel.All(float.IsNaN));
    }

    [AvaloniaFact]
    public async Task ACopyWithoutGroundIsNotAskedAbout()
    {
        using var r = new BlueprintsPanelRun();
        r.W.View.Paste.Clip = SingleObjectClip(new CopyData.Obj(Beech, "Beech1", 0, 0, 0, Vector3.Zero, 0, null), [new(-1, -1), new(1, 1)]);
        r.B.AskDetails = (d, _) =>
        {
            Assert.Null(d.Ground);
            return Task.FromResult<Homestead.Details?>(d with { Name = "Tree" });
        };
        Assert.Equal("Tree", await r.B.Save());
        Assert.DoesNotContain("ground", r.Said);
        Assert.False(Assert.Single(r.Listed).Ground);
    }

    [AvaloniaFact]
    public void ADamagedGroundIsSaidAndTheBuildingPastes()
    {
        using var r = new BlueprintsPanelRun();
        GroundedFiles.Cellar(r.Homestead, damaged: true);
        r.B.Paste("hs:Cellar.blueprint");
        Assert.Contains("Its ground could not be read and is left out: its data is damaged", r.Said);
        var clip = r.W.View.Paste.Clip!;
        Assert.Equal(5, clip.Objects.Count);
        Assert.True(clip.Rel.All(float.IsNaN));
    }

    [AvaloniaFact]
    public void AnImportKeepsItOrSaysItCannotBeRead()
    {
        using var r = new BlueprintsPanelRun();
        Assert.Equal("Cellar", r.B.Import(GroundedFiles.Cellar(Path.Combine(r.Dir, "shared"))));
        Assert.Contains("The ground it stands on is kept with it", r.Said);
        Assert.Equal(GroundedFiles.Ground().Line(), GroundedFiles.LineOf(Assert.Single(r.Listed).Path));

        Assert.Equal("Cellar (2)", r.B.Import(GroundedFiles.Cellar(Path.Combine(r.Dir, "shared"), damaged: true)));
        Assert.Contains("Its ground could not be read and is left out", r.Said);
        Assert.False(r.Listed.Single(e => e.Name == "Cellar (2)").Ground);
    }

    [AvaloniaFact]
    public void AnImportOfGroundAloneIsKept()
    {
        using var r = new BlueprintsPanelRun();
        Directory.CreateDirectory(r.Dir);
        string path = Path.Combine(r.Dir, "terrace.blueprint");
        File.WriteAllText(path, "#Name:Terrace\n" + GroundedFiles.Ground().Line() + "\n#Pieces\n");
        Assert.Equal("Terrace", r.B.Import(path));
        Assert.True(Assert.Single(r.Listed).Ground);
    }

    [AvaloniaFact]
    public async Task NewDetailsAndANewNameKeepIt()
    {
        using var r = new BlueprintsPanelRun();
        GroundedFiles.Cellar(r.Homestead);
        r.B.AskDetails = (d, _) =>
        {
            // Its details only: the ground is not asked about.
            Assert.Null(d.Ground);
            return Task.FromResult<Homestead.Details?>(d with { Name = "Wine cellar" });
        };
        Assert.True(await r.B.EditDetails(Assert.Single(r.Listed)));
        var renamed = Assert.Single(r.Listed);
        Assert.Equal("Wine cellar", renamed.Name);
        Assert.Equal(GroundedFiles.Ground().Line(), GroundedFiles.LineOf(renamed.Path));
    }

    [AvaloniaFact]
    public async Task TheWorkshopKeepsItWhenTheBuildingIsSavedAgain()
    {
        using var r = new BlueprintsPanelRun();
        string path = GroundedFiles.Cellar(r.Homestead);
        var w = await r.OpenWorkshop(path);
        Assert.Contains("It keeps the ground it stood on", w.StatusMessage);
        Homestead.GroundChoice? asked = null;
        r.B.AskDetails = (d, _) => { asked = d.Ground; return Task.FromResult<Homestead.Details?>(d); };
        await w.SaveWorkshop();
        Assert.Equal(new Homestead.GroundChoice(true), asked);
        Assert.Equal(GroundedFiles.Ground().Line(), GroundedFiles.LineOf(path));
        // The tree still follows it.
        Assert.Contains(BlueprintFormats.Parse(path, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).Pieces, p => p is { Name: "Beech1", Follow: true });

        // Most of it taken away: said, kept unless the user says otherwise.
        GroundedFiles.TakeMostAway(w.Session!);
        await w.SaveWorkshop();
        Assert.Equal(new Homestead.GroundChoice(true, Moved: true), asked);
        Assert.NotNull(GroundedFiles.LineOf(path));

        r.B.AskDetails = (d, _) => { asked = d.Ground; return Task.FromResult<Homestead.Details?>(d with { Ground = new(false, true) }); };
        await w.SaveWorkshop();
        Assert.Contains("Its ground was left out", r.Said);
        Assert.Null(GroundedFiles.LineOf(path));
        // The choice made is the one offered next, and the ground is still there to keep.
        r.B.AskDetails = (d, _) => { asked = d.Ground; return Task.FromResult<Homestead.Details?>(d with { Ground = new(true, true) }); };
        await w.SaveWorkshop();
        Assert.Equal(new Homestead.GroundChoice(false, true), asked);
        Assert.NotNull(GroundedFiles.LineOf(path));
        await w.LeaveWorkshop();
        w.StartPage?.Stop();
    }

    [AvaloniaFact]
    public async Task TheWorkshopSaysADamagedGroundAndOneNotAdded()
    {
        using var r = new BlueprintsPanelRun();
        var w = await r.OpenWorkshop(GroundedFiles.Cellar(r.Homestead, damaged: true));
        Assert.Contains("Its ground could not be read and is left out", w.StatusMessage);
        w.AddToWorkshop(GroundedFiles.Cellar(r.Homestead, name: "Second"), null);
        Assert.Contains("The ground it keeps is not added", w.StatusMessage);
        Homestead.GroundChoice? asked = new(true);
        r.B.AskDetails = (d, _) => { asked = d.Ground; return Task.FromResult<Homestead.Details?>(null); };
        await w.SaveWorkshop();
        Assert.Null(asked);
        await w.LeaveWorkshop();
        w.StartPage?.Stop();
    }
}
