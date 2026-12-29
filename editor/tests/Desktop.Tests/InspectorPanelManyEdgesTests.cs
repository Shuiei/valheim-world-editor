using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.InspectorControls;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using static TerrainEditor.Desktop.Tests.SharedInspectorRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Inspector on several objects at its edges: the area closed or changed for another, the world's files gone, many
/// kinds at once, a value naming a prefab, a value taken away with the buttons, and a panel nobody listens to.
/// </summary>
[Collection("World files")]
public class InspectorPanelManyEdgesTests
{
    private static readonly int Health = StableHash.Of("health"), Kind = StableHash.Of("zz_kind");

    /// <summary>Adds an object of this kind with the data given beside the chest; its index.</summary>
    private static int Add(SharedInspectorRun r, string prefab, Action<ZdoData>? data = null)
    {
        var z = new ZdoData { Prefab = StableHash.Of(prefab), Position = r.Scene.Things[r.ChestIndex].Position + new System.Numerics.Vector3(2, 0, 2) };
        data?.Invoke(z);
        return r.S.Commit("Add", null, [], [(new NewObject(0, z.Prefab, z.Position, default, 0, Fresh: false, Raw: z.Serialize()), true)])[0];
    }

    /// <summary>Adds two fences of these healths.</summary>
    private static int[] Fences(SharedInspectorRun r, float first = 10, float second = 20) =>
        [Add(r, "wood_fence", z => z.SetFloat(Health, first)), Add(r, "wood_fence", z => z.SetFloat(Health, second))];

    /// <summary>The healths of these things, as the world has them now.</summary>
    private static List<string?> Healths(SharedInspectorRun r, IEnumerable<int> things) =>
        [.. things.Select(i => ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(r.Scene.World!, r.S.Edits, r.Scene.Things[i].Id)!), "floats", Health))];

    /// <summary>A panel of its own on the session given, with what it says.</summary>
    private static (InspectorPanel Panel, List<string> Said) Panel(Func<EditSession?> session)
    {
        var panel = new InspectorPanel(session);
        var said = new List<string>();
        panel.Message += t => said.Add(t.Shown);
        return (panel, said);
    }

    [AvaloniaFact]
    public void OnlyObjectsThatAreThereOpen()
    {
        using var r = new SharedInspectorRun();
        int[] fences = Fences(r);
        int gone = Add(r, "wood_fence"), other = Add(r, "wood_fence");
        r.S.Commit("Delete", null, [gone], []);

        Assert.True(r.I.OpenMany([-1, r.Scene.Things.Count, gone, .. fences]));

        Assert.Equal(fences, r.I.Many);
        Assert.True(r.I.Shows(fences));
        Assert.False(r.I.Shows([fences[0], other]));
        // One left of them: that one, as if picked alone.
        Assert.True(r.I.OpenMany([gone, fences[0]]));
        Assert.True(r.I.Shows([fences[0]]));
        Assert.False(r.I.Shows([fences[1]]));
        Assert.False(r.I.Shows(fences));
        // None: nothing opens.
        Assert.False(r.I.OpenMany([gone]));
        // Nor without an open area.
        Assert.False(new InspectorPanel(() => null).OpenMany(fences));
    }

    [AvaloniaFact]
    public void TheAreaClosedLeavesTheObjectsAsTheyAre()
    {
        using var r = new SharedInspectorRun();
        int[] fences = Fences(r);
        EditSession? session = r.S;
        var (panel, said) = Panel(() => session);
        Assert.True(panel.OpenMany(fences));
        int steps = r.S.UndoList.Count;
        session = null;

        // What was typed stays typed: there is nothing to read the values from again.
        AddValue(panel, "zz_note", "1");
        Click(panel.RevertButton);
        Assert.Equal(("strings", "zz_note", "1"), Assert.Single(panel.Added));
        panel.DropGone();
        Assert.True(panel.IsOpen);
        Click(panel.ApplyButton);

        Assert.Equal([Lang.T("inspect.msg.manyNotInArea")], said);
        Assert.False(panel.IsOpen);
        Assert.Equal(steps, r.S.UndoList.Count);
        // Closed, a change has nothing to go to.
        panel.ApplyMany();
        panel.DropGone();
        Assert.Single(said);
    }

    [AvaloniaFact]
    public void AnotherAreaIsNotTheOneTheyWereOpenedIn()
    {
        using var r = new SharedInspectorRun();
        int[] fences = Fences(r);
        EditSession session = r.S;
        var (panel, said) = Panel(() => session);
        Assert.True(panel.OpenMany(fences));
        session = TestScenes.Flat(1);

        Click(panel.RepairButton);

        Assert.Equal([Lang.T("inspect.msg.manyNotInArea")], said);
        Assert.False(panel.IsOpen);
        Assert.Empty(session.UndoList);
        // Told that things went, a panel whose things are not in the area closes as well.
        session = r.S;
        Assert.True(panel.OpenMany(fences));
        session = TestScenes.Flat(1);
        panel.DropGone();
        Assert.False(panel.IsOpen);
        session = r.S;
        Assert.True(panel.Open(fences[0]));
        session = TestScenes.Flat(1);
        panel.DropGone();
        Assert.False(panel.IsOpen);
    }

    [AvaloniaFact]
    public void ObjectsWhoseFilesAreGoneAreNotChanged()
    {
        using var r = new SharedInspectorRun();
        int saved = r.Scene.Things.FindIndex(t => t.Id >= 0 && t is { Gone: false, Runestone: false } && t.Prefab != Chest);
        Assert.True(saved >= 0);
        Assert.True(r.I.OpenMany([r.ChestIndex, saved]));
        r.DeleteWorldFiles();
        int steps = r.S.UndoList.Count;
        r.I.Added.Add(("strings", "zz_note", "1"));

        r.I.ApplyMany();

        Assert.StartsWith(Lang.T("inspect.msg.cannotReadNow", ""), r.Said);
        Assert.Equal(steps, r.S.UndoList.Count);
        Assert.True(r.I.IsOpen);
    }

    [AvaloniaFact]
    public void MoreThanSixKindsAreCounted()
    {
        using var r = new SharedInspectorRun();
        string[] kinds = ["wood_fence", "wood_floor", "piece_groundtorch_wood", "piece_chest_wood", "itemstand", "Beech1", "sign"];

        Assert.True(r.I.OpenMany([.. kinds.Select(k => Add(r, k))]));
        Assert.Contains(Lang.T("inspect.head.many", 7), Texts(r.I.Card));
        Assert.Contains(Lang.T("map.msg.more", 1), Texts(r.I.Card));

        Assert.True(r.I.OpenMany([.. r.I.Many!.Take(6)]));
        Assert.DoesNotContain(Lang.T("map.msg.more", 1), Texts(r.I.Card));
    }

    [AvaloniaFact]
    public void ANumberThatNamesAPrefabIsNamed()
    {
        using var r = new SharedInspectorRun();
        int beech = StableHash.Of("Beech1");
        int a = Add(r, "wood_fence", z => z.SetInt(Kind, beech)), b = Add(r, "wood_fence", z => z.SetInt(Kind, beech)), none = Add(r, "wood_fence");

        Assert.True(r.I.OpenMany([a, b]));
        Assert.Equal("Beech1", r.I.FieldList.Single(f => f.Key == Kind).Note);
        Assert.True(r.I.OpenMany([a, none]));
        Assert.Equal("Beech1 · " + Lang.T("inspect.haveIt", 1, 2), r.I.FieldList.Single(f => f.Key == Kind).Note);
    }

    [AvaloniaFact]
    public void AValueTakenAwayGoesFromAll()
    {
        using var r = new SharedInspectorRun();
        Assert.True(r.I.OpenMany(Fences(r)));
        int steps = r.S.UndoList.Count;
        // Taken away, then put back as they were with Revert.
        r.I.FieldList.Single(f => f.Key == Health).Removed = true;
        Click(r.I.RevertButton);
        Assert.False(r.I.FieldList.Single(f => f.Key == Health).Removed);

        r.I.FieldList.Single(f => f.Key == Health).Removed = true;
        Click(r.I.ApplyButton);

        Assert.Equal(steps + 1, r.S.UndoList.Count);
        Assert.DoesNotContain(r.I.FieldList, f => f.Key == Health);
        Assert.Equal([null, null], Healths(r, r.I.Many!));
    }

    [AvaloniaFact]
    public void ASeveralObjectsPanelNobodyListensToWorksTheSame()
    {
        using var r = new SharedInspectorRun();
        int[] fences = Fences(r);
        EditSession? session = r.S;
        var lone = new InspectorPanel(() => session);
        Assert.True(lone.OpenMany(fences));
        int steps = r.S.UndoList.Count;
        // A value that does not fit, then no change at all.
        lone.Added.Add(("floats", "health", "much"));
        lone.ApplyMany();
        lone.Added.Clear();
        lone.ApplyMany();
        Assert.Equal(steps, r.S.UndoList.Count);

        lone.FieldList.Single(f => f.Key == Health).Now = "50";
        lone.ApplyMany();
        Assert.Equal(steps + 1, r.S.UndoList.Count);
        Assert.Equal(["50", "50"], Healths(r, lone.Many!));

        session = null;
        lone.ApplyMany();
        Assert.False(lone.IsOpen);
        Assert.Equal(steps + 1, r.S.UndoList.Count);
    }

    [AvaloniaFact]
    public void ASeveralObjectsPanelNobodyListensToLeavesWhatItCannotRead()
    {
        using var r = new SharedInspectorRun();
        int saved = r.Scene.Things.FindIndex(t => t.Id >= 0 && t is { Gone: false, Runestone: false } && t.Prefab != Chest);
        var lone = new InspectorPanel(() => r.S);
        Assert.True(lone.OpenMany([r.ChestIndex, saved]));
        r.DeleteWorldFiles();
        lone.Added.Add(("strings", "zz_note", "1"));

        lone.ApplyMany();

        Assert.Empty(r.S.UndoList);
        Assert.True(lone.IsOpen);
    }
}
