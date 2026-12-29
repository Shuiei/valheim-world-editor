using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.InspectorControls;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using static TerrainEditor.Desktop.Tests.SharedInspectorRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Inspector's card on one object: what the game changed while it was open, the Apply and Revert buttons, number
/// boxes emptied, a slot out of the chest, and an object of a kind the editor does not know.
/// </summary>
[Collection("World files")]
public class InspectorPanelReopenedTests
{
    private static readonly int Health = StableHash.Of("health");

    /// <summary>A fence's data beside the chest, of this health.</summary>
    private static byte[] Fence(SharedInspectorRun r, float health)
    {
        var z = new ZdoData { Prefab = StableHash.Of("wood_fence"), Position = r.Scene.Things[r.ChestIndex].Position + new Vector3(2, 0, 2) };
        z.SetFloat(Health, health);
        return z.Serialize();
    }

    /// <summary>Adds an object of these saved bytes; its index.</summary>
    private static int Add(SharedInspectorRun r, byte[] raw)
    {
        var z = ZdoData.Parse(raw);
        return r.S.Commit("Add", null, [], [(new NewObject(0, z.Prefab, z.Position, default, 0, Fresh: false, Raw: raw), true)])[0];
    }

    private static InspectorPanel.Field HealthOf(InspectorPanel i) => i.FieldList.Single(f => f.Key == Health);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnObjectTheGameChangedMeanwhileIsShownAsItIsNow(bool listened)
    {
        using var r = new SharedInspectorRun();
        int fence = Add(r, Fence(r, 10));
        var panel = new InspectorPanel(() => r.S);
        string? said = null;
        if (listened)
        {
            panel.Message += t => said = t.Shown;
        }
        Assert.True(panel.Open(fence));
        Assert.True(r.S.Edits.TakeFromGame(r.Scene.Things[fence].Id, Fence(r, 5)));
        int steps = r.S.UndoList.Count;
        HealthOf(panel).Now = "77";

        await panel.Apply();

        Assert.Equal(listened ? Lang.T("inspect.msg.changedInGame") : null, said);
        Assert.Equal(steps, r.S.UndoList.Count);
        Assert.Equal(fence, panel.Index);
        Assert.Equal(("5", "5"), (HealthOf(panel).Value, HealthOf(panel).Now));
    }

    [AvaloniaFact]
    public void ApplyAndRevertButtonsWorkOnTheOneObject()
    {
        using var r = new SharedInspectorRun();
        int fence = Add(r, Fence(r, 10));
        Assert.True(r.I.Open(fence));
        int steps = r.S.UndoList.Count;
        HealthOf(r.I).Now = "77";
        Click(r.I.RevertButton);
        Assert.Equal("10", HealthOf(r.I).Now);

        HealthOf(r.I).Now = "77";
        Click(r.I.ApplyButton);

        Assert.Equal(steps + 1, r.S.UndoList.Count);
        Assert.NotEqual(fence, r.I.Index);
        Assert.Equal("77", HealthOf(r.I).Value);
    }

    [AvaloniaFact]
    public void AValueTakenAwayIsStruckOutAndCanBeKept()
    {
        using var r = new SharedInspectorRun();
        Assert.True(r.I.Open(Add(r, Fence(r, 10))));

        Click(Labelled(r.I.Fields, "✕"));
        Assert.True(HealthOf(r.I).Removed);
        Assert.Equal(TextDecorations.Strikethrough, r.I.Fields.GetLogicalDescendants().OfType<TextBlock>().First(t => t.Text == InspectorPanel.NameOf(Health)).TextDecorations);
        Assert.True(r.I.ApplyButton.IsEnabled);

        Click(Labelled(r.I.Fields, "↺"));
        Assert.False(HealthOf(r.I).Removed);
        Assert.False(r.I.ApplyButton.IsEnabled);
    }

    [AvaloniaFact]
    public void AnEmptiedNumberIsTheLeastItMayBe()
    {
        using var r = new SharedInspectorRun();
        Assert.True(r.I.Open(r.ChestIndex));
        r.I.Items!.Clear();
        Click(Labelled(r.I.ItemsBox, Lang.T("inspect.label.addItem")));
        var item = Assert.Single(r.I.Items);
        (item.Name, item.Stack, item.Quality, item.Durability, item.X) = ("Wood", 4, 3, 50, 2);
        Click(Labelled(r.I.ItemsBox, Lang.T("inspect.label.addItem")));
        var nums = r.I.ItemsBox.GetLogicalDescendants().OfType<NumericUpDown>().Take(4).ToList();
        Assert.Equal([4m, 3m, 50m, 2m], nums.Select(n => n.Value!.Value));

        nums.ForEach(n => n.Value = null);

        Assert.Equal((1, 1, 0f, 0), (item.Stack, item.Quality, item.Durability, item.X));
        // Its name's box emptied: no item's name.
        var name = r.I.ItemsBox.GetLogicalDescendants().OfType<AutoCompleteBox>().First(b => b.Text == "Wood");
        name.Text = null;
        Assert.Equal("", item.Name);
    }

    [AvaloniaFact]
    public void AnItemBelowTheChestIsMarkedAndADurabilityThatIsNoNumberShowsAsNone()
    {
        using var r = new SharedInspectorRun();
        Assert.True(r.I.Open(r.ChestIndex));
        r.I.Items!.Clear();
        r.I.Items.Add(new InspectorPanel.ItemRow { Name = "Wood", Stack = 1, X = 0, Y = 200, Durability = float.PositiveInfinity });

        // Drawn again.
        AddValue(r.I, "zz_note", "1");

        var nums = r.I.ItemsBox.GetLogicalDescendants().OfType<NumericUpDown>().Take(5).ToList();
        Assert.Equal(0m, nums[2].Value);
        Assert.Equal((0m, 200m), (nums[3].Value, nums[4].Value));
        Assert.Equal((Brushes.Orange, Brushes.Orange), (nums[3].BorderBrush, nums[4].BorderBrush));
    }

    [AvaloniaFact]
    public void AStandsEmptiedNumbersAndNameAreNothing()
    {
        using var r = new SharedInspectorRun();
        Assert.True(r.I.Open(r.Add("itemstand")));
        var row = Assert.Single(r.I.Stand!);
        var name = r.I.ItemsBox.GetLogicalDescendants().OfType<AutoCompleteBox>().Single();
        name.Text = "SwordIron";
        var nums = r.I.ItemsBox.GetLogicalDescendants().OfType<NumericUpDown>().ToList();
        nums[0].Value = 3;
        nums[2].Value = 2;
        Assert.Equal(("SwordIron", 3, 2), (row.Name, row.Quality, r.I.StandWay));

        nums[0].Value = null;
        nums[2].Value = null;
        name.Text = null;

        Assert.Equal(("", 1, 0), (row.Name, row.Quality, r.I.StandWay));
        Assert.Empty(r.I.Changes().Set);
    }

    [AvaloniaFact]
    public async Task AnObjectOfAnUnknownKindIsChangedToo()
    {
        using var r = new SharedInspectorRun();
        const string Unknown = "zz_nobodys_prefab";
        var z = new ZdoData { Prefab = StableHash.Of(Unknown), Position = r.Scene.Things[r.ChestIndex].Position + new Vector3(2, 0, 2), Connection = [1, 2, 3, 4, 5] };
        z.SetInt(Health, 3);
        z.SetBytes(StableHash.Of("zz_bytes"), [1, 2]);
        Assert.True(r.I.Open(Add(r, z.Serialize())));
        Assert.Contains(Lang.T("inspect.prefab", z.Prefab), Texts(r.I.Card));
        // Its link to another object is told: it is kept.
        Assert.Contains("has a connection (kept)", Texts(r.I.Card));
        Assert.Null(r.I.Decoded(r.I.FieldList.Single(f => f.Section == "bytes")));
        HealthOf(r.I).Now = "4";

        await r.I.Apply();

        Assert.StartsWith(Lang.T("inspect.msg.changed", Lang.T("inspect.object")), r.Said);
        Assert.Equal("4", HealthOf(r.I).Value);
    }

    [AvaloniaFact]
    public async Task APanelNobodyListensToLeavesAnObjectItCannotReach()
    {
        using var r = new SharedInspectorRun();
        EditSession session = r.S;
        var lone = new InspectorPanel(() => session);
        // Another area is open: the card closes.
        Assert.True(lone.Open(r.ChestIndex));
        session = TestScenes.Flat(1);
        lone.Added.Add(("strings", "text", "Elsewhere"));
        await lone.Apply();
        Assert.False(lone.IsOpen);
        Assert.Empty(session.UndoList);
        // The object replaced meanwhile: closed as well.
        session = r.S;
        int fence = Add(r, Fence(r, 10));
        Assert.True(lone.Open(fence));
        r.S.Commit("Delete", null, [fence], []);
        int steps = r.S.UndoList.Count;
        await lone.Apply();
        Assert.False(lone.IsOpen);
        // Its file gone: nothing changes.
        Assert.True(lone.Open(r.ChestIndex));
        r.DeleteWorldFiles();
        lone.Added.Add(("strings", "text", "Gone"));
        await lone.Apply();
        Assert.True(lone.IsOpen);
        Assert.Equal(steps, r.S.UndoList.Count);
    }
}
