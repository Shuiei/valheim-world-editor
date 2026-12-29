using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Inspector on several objects: what they share and what differs, a value typed going to all that have it, the
/// shortcuts, each as one step; the ones left after an undo.
/// </summary>
[Collection("World files")]
public class InspectorPanelManyTests
{
    private static readonly int Health = StableHash.Of("health"), Text = StableHash.Of("text"), Fuel = StableHash.Of("fuel");

    /// <summary>
    /// Adds an object of this kind with the data given beside the chest; its index.
    /// </summary>
    private static int Add(SharedInspectorRun r, string prefab, Action<ZdoData>? data = null)
    {
        var z = new ZdoData { Prefab = StableHash.Of(prefab), Position = r.Scene.Things[r.ChestIndex].Position + new System.Numerics.Vector3(2, 0, 2) };
        data?.Invoke(z);
        return r.S.Commit("Add", null, [], [(new NewObject(0, z.Prefab, z.Position, default, 0, Fresh: false, Raw: z.Serialize()), true)])[0];
    }

    /// <summary>A value of a thing as text, as the world has it now; null when it has none.</summary>
    private static string? Value(SharedInspectorRun r, int thing, string section, int key) =>
        ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(r.Scene.World!, r.S.Edits, r.Scene.Things[thing].Id)!), section, key);

    /// <summary>Two fences whose health differs and whose text is the same, only the second with fuel, shown together.</summary>
    private static (int A, int B) Fences(SharedInspectorRun r)
    {
        int a = Add(r, "wood_fence", z => { z.SetFloat(Health, 10); z.SetString(Text, "same"); });
        int b = Add(r, "wood_fence", z => { z.SetFloat(Health, 20); z.SetString(Text, "same"); z.SetFloat(Fuel, 1); });
        Assert.True(r.I.OpenMany([a, b]));
        return (a, b);
    }

    private static InspectorPanel.Field Field(SharedInspectorRun r, int key) => r.I.FieldList.Single(f => f.Key == key);

    [AvaloniaFact]
    public void SharedValuesShowAndDifferentOnesAreMixed()
    {
        using var r = new SharedInspectorRun();
        var (a, b) = Fences(r);

        Assert.True(r.I.IsOpen);
        Assert.Null(r.I.Index);
        Assert.True(r.I.Shows([a, b]));
        Assert.False(r.I.Shows([a]));
        Assert.True(r.I.ManyBox.IsVisible);
        Assert.Equal(("same", false), (Field(r, Text).Value, Field(r, Text).Mixed));
        Assert.Equal(("", true), (Field(r, Health).Value, Field(r, Health).Mixed));
        Assert.Equal(Lang.T("inspect.haveIt", 1, 2), Field(r, Fuel).Note);
        Assert.Equal(HelpTopics.InspectorMany, r.W.HelpTopic());
        // One object is the Inspector as ever.
        Assert.True(r.I.OpenMany([a]));
        Assert.Equal(HelpTopics.Inspector, r.W.HelpTopic());
        Assert.Equal(a, r.I.Index);
        Assert.False(r.I.ManyBox.IsVisible);
    }

    [AvaloniaFact]
    public void AValueGoesToAllThatHaveItAsOneStep()
    {
        using var r = new SharedInspectorRun();
        var (a, b) = Fences(r);
        int steps = r.S.UndoList.Count;
        Field(r, Health).Now = "77";
        Field(r, Fuel).Now = "2";

        r.I.ApplyMany();

        Assert.Equal(steps + 1, r.S.UndoList.Count);
        Assert.True(r.Scene.Things[a].Gone && r.Scene.Things[b].Gone);
        var now = r.I.Many!;
        Assert.Equal(2, now.Count);
        Assert.All(now, i => Assert.Equal("77", Value(r, i, "floats", Health)), throwIfEmpty: true);
        // The first had no fuel, and has none still.
        Assert.Equal([null, "2"], now.Select(i => Value(r, i, "floats", Fuel)).Order(StringComparer.Ordinal));
        Assert.Equal(("77", false), (Field(r, Health).Value, Field(r, Health).Mixed));

        // The two copies are gone again: nothing left to show.
        Assert.True(r.S.Undo());
        Dispatcher.UIThread.RunJobs();
        Assert.False(r.I.IsOpen);
        Assert.Equal("10", Value(r, a, "floats", Health));
    }

    [AvaloniaFact]
    public void AMixedValueLeftAloneChangesNothing()
    {
        using var r = new SharedInspectorRun();
        var (a, b) = Fences(r);
        int steps = r.S.UndoList.Count;

        r.I.ApplyMany();

        Assert.Equal(steps, r.S.UndoList.Count);
        Assert.Equal(("10", "20"), (Value(r, a, "floats", Health), Value(r, b, "floats", Health)));
    }

    [AvaloniaFact]
    public void AValueAddedGoesToAllAndABadOneIsRefused()
    {
        using var r = new SharedInspectorRun();
        Fences(r);
        r.I.Added.Add(("floats", "fuel", "much"));
        int steps = r.S.UndoList.Count;
        r.I.ApplyMany();
        Assert.Equal(steps, r.S.UndoList.Count);
        Assert.Contains("much", r.Said);

        r.I.Added.Clear();
        r.I.Added.Add(("floats", "fuel", "3"));
        r.I.ApplyMany();
        Assert.All(r.I.Many!, i => Assert.Equal("3", Value(r, i, "floats", Fuel)), throwIfEmpty: true);
    }

    [AvaloniaFact]
    public void RepairAndFillFuelSayWhatTheyLeft()
    {
        using var r = new SharedInspectorRun();
        int fence = Add(r, "wood_fence", z => z.SetFloat(Health, 10));
        int torch = Add(r, "piece_groundtorch_wood", z => z.SetFloat(Fuel, 0));
        int tree = Add(r, "Beech1");
        Assert.True(r.I.OpenMany([fence, torch, tree]));

        Click(r.I.RepairButton);
        Assert.Contains(BulkSummary.Why(BulkSkip.NoMaximum, 1).Shown, r.Said);
        Assert.Equal(3, r.I.Many!.Count);
        Assert.Contains(r.I.Many, i => Value(r, i, "floats", Health) == "200");

        Click(r.I.FuelButton);
        Assert.Contains(r.I.Many!, i => Value(r, i, "floats", Fuel) == "4");

        // All full now.
        int steps = r.S.UndoList.Count;
        Click(r.I.FuelButton);
        Assert.Equal(steps, r.S.UndoList.Count);
        Assert.StartsWith(Lang.T("inspect.msg.manyNothing"), r.Said);
        // A part of them undone: the others stay shown.
        Assert.True(r.S.Undo());
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, r.I.Many!.Count);
    }

    [AvaloniaFact]
    public async Task TheBuilderIsAskedFor()
    {
        using var r = new SharedInspectorRun();
        Fences(r);
        int steps = r.S.UndoList.Count;
        r.I.AskBuilder = () => Task.FromResult<(long, string?)?>(null);
        await r.I.ChangeBuilder();
        Assert.Equal(steps, r.S.UndoList.Count);

        r.I.AskBuilder = () => Task.FromResult<(long, string?)?>((42, "Ada"));
        await r.I.ChangeBuilder();
        Assert.All(r.I.Many!, i => Assert.Equal("42", Value(r, i, "longs", ObjectField.CreatorKey)), throwIfEmpty: true);
    }

    [AvaloniaFact]
    public void TheSelectionOfSeveralIsInspected()
    {
        using var r = new SharedInspectorRun();
        int a = Add(r, "wood_fence"), b = Add(r, "wood_fence");
        r.W.Tools.ChooseSelect();
        r.W.View.Select([a, b]);
        Dispatcher.UIThread.RunJobs();
        Assert.True(r.W.SelectPanel.InspectButton.IsEnabled);

        r.W.Inspect();
        Assert.Equal([a, b], r.I.Many);

        // Open, it follows the selection.
        r.W.View.Select([a]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(a, r.I.Index);
    }

    [AvaloniaFact]
    public void ARunestoneAmongTheSelectedIsLeftOutWithoutAWord()
    {
        using var r = new SharedInspectorRun();
        int stone = Add(r, "Runestone_Meadows"), a = Add(r, "wood_fence"), b = Add(r, "wood_fence");
        r.W.Tools.ChooseSelect();
        r.W.MessageText.Text = "";

        // One object beside it: that object, as if selected alone.
        r.W.View.Select([stone, a]);
        r.W.Inspect();
        Assert.Equal(a, r.I.Index);

        r.W.View.Select([stone, a, b]);
        r.W.Inspect();
        Assert.Equal([a, b], r.I.Many);
        Assert.Equal("", r.W.MessageText.Text);
    }
}
