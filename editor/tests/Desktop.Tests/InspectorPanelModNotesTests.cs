using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.InspectorControls;
using static TerrainEditor.Desktop.Tests.SharedInspectorRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What a mod tells the Inspector: a value its manifest names, explains or shows only, the mod a prefab is from, and
/// bytes its extension reads. Runs alone (the manifests, the mods' prefabs and the extensions are shared), in a data
/// folder of its own.
/// </summary>
[Collection("DataDir")]
public sealed class InspectorPanelModNotesTests : IDisposable
{
    private readonly string? _dataDir = AppSettings.DataDirOverride;
    private readonly bool _defaults = LocalGame.SearchDefaultPlaces;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vwe-inspectnotes-" + Guid.NewGuid().ToString("N")[..8]);

    public InspectorPanelModNotesTests()
    {
        AppSettings.DataDirOverride = _dir;
        LocalGame.SearchDefaultPlaces = false;
        ModCatalogue.Forget();
        GameData.UseCopies(Fixtures.Root);
    }

    /// <summary>Forgets the mods, puts the shared settings and the tests' copies back, and deletes the folder.</summary>
    public void Dispose()
    {
        ModExtensions.Forget();
        ModManifests.Forget();
        ModCatalogue.Forget();
        GameData.UseCopies(Fixtures.Root);
        LocalGame.SearchDefaultPlaces = _defaults;
        AppSettings.DataDirOverride = _dataDir;
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    /// <summary>A mod's manifest in use: a value shown only, with a name and what it is, and one with only the latter.</summary>
    private void UseManifest()
    {
        string folder = Path.Combine(_dir, "BepInEx", "plugins", "Mod");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ModManifests.FileName),
            """
            { "version": 1, "data": {
              "zz_shown": { "label": "Shown only", "readOnly": true, "help": "Kept by the mod." },
              "zz_free": { "help": "Yours to change." } } }
            """);
        ModManifests.Refresh(new AppSettings { BepInExFolders = [Path.Combine(_dir, "BepInEx")] });
    }

    /// <summary>Adds an object of this kind with the data given beside the chest; its index.</summary>
    private static int Add(SharedInspectorRun r, string prefab, Action<ZdoData>? data = null)
    {
        var z = new ZdoData { Prefab = StableHash.Of(prefab), Position = r.Scene.Things[r.ChestIndex].Position + new Vector3(2, 0, 2) };
        data?.Invoke(z);
        return r.S.Commit("Add", null, [], [(new NewObject(0, z.Prefab, z.Position, default, 0, Fresh: false, Raw: z.Serialize()), true)])[0];
    }

    /// <summary>A fence with both of the mod's values and one nobody names.</summary>
    private static int Noted(SharedInspectorRun r) => Add(r, "wood_fence", z =>
    {
        z.SetString(StableHash.Of("zz_shown"), "one");
        z.SetString(StableHash.Of("zz_free"), "two");
        z.SetString(StableHash.Of("zz_nobodys"), "three");
    });

    /// <summary>The value's box and its ✕ in the list.</summary>
    private static (TextBox Box, Button Remove) Row(InspectorPanel i, string value)
    {
        var box = i.Fields.GetLogicalDescendants().OfType<TextBox>().Single(b => b.Text == value);
        return (box, ((Grid)box.Parent!).Children.OfType<Button>().Single());
    }

    [AvaloniaFact]
    public void AValueTheManifestShowsOnlyIsNamedExplainedAndLeftAlone()
    {
        using var r = new SharedInspectorRun();
        UseManifest();
        Assert.True(r.I.Open(Noted(r)));

        var (shown, removeShown) = Row(r.I, "one");
        Assert.True(shown.IsReadOnly);
        Assert.False(removeShown.IsEnabled);
        Assert.Equal("Kept by the mod.", ToolTip.GetTip(shown));
        var (free, removeFree) = Row(r.I, "two");
        Assert.False(free.IsReadOnly);
        Assert.True(removeFree.IsEnabled);
        Assert.Equal("Yours to change.", ToolTip.GetTip(free));
        // Named by the manifest, by its key's name when it gives none, by its number when nobody names it.
        Assert.Equal("Shown only", InspectorPanel.NameOf(StableHash.Of("zz_shown")));
        Assert.Equal("zz_free", InspectorPanel.NameOf(StableHash.Of("zz_free")));
        Assert.Equal($"#{StableHash.Of("zz_nobodys")}", InspectorPanel.NameOf(StableHash.Of("zz_nobodys")));
        Assert.Contains("Shown only", Texts(r.I.Fields));
    }

    [AvaloniaFact]
    public async Task AValueTheManifestShowsOnlyIsNotAdded()
    {
        using var r = new SharedInspectorRun();
        UseManifest();
        Assert.True(r.I.Open(Add(r, "wood_fence")));

        AddValue(r.I, "zz_shown", "1");
        Assert.Equal(Lang.T("inspect.msg.readOnly", "zz_shown"), r.Said);
        // By its number as well.
        string number = StableHash.Of("zz_shown").ToString(System.Globalization.CultureInfo.InvariantCulture);
        AddValue(r.I, number, "1");
        Assert.Equal(Lang.T("inspect.msg.readOnly", number), r.Said);
        Assert.Empty(r.I.Added);

        // A panel nobody listens to refuses it without a word, and Apply leaves it out.
        var lone = new InspectorPanel(() => r.S);
        Assert.True(lone.Open(r.I.Index!.Value));
        AddValue(lone, "zz_shown", "1");
        Assert.Empty(lone.Added);
        lone.Added.Add(("strings", "zz_shown", "1"));
        lone.Added.Add(("strings", "zz_free", "2"));
        await lone.Apply();
        Assert.Equal([StableHash.Of("zz_free")], lone.FieldList.Select(f => f.Key));
    }

    [AvaloniaFact]
    public void SeveralObjectsKeepWhatTheManifestShowsOnly()
    {
        using var r = new SharedInspectorRun();
        UseManifest();
        Assert.True(r.I.OpenMany([Noted(r), Noted(r)]));
        r.I.FieldList.Single(f => f.Name == "zz_shown").Now = "changed";
        r.I.FieldList.Single(f => f.Name == "zz_free").Now = "changed";

        r.I.ApplyMany();

        Assert.Equal(2, r.I.Many!.Count);
        Assert.Equal(("one", "changed"), (r.I.FieldList.Single(f => f.Name == "zz_shown").Value, r.I.FieldList.Single(f => f.Name == "zz_free").Value));
    }

    [AvaloniaFact]
    public void AModsPrefabSaysWhichModItIsFrom()
    {
        using var r = new SharedInspectorRun();
        GameData.AddMods("""
            {
              "prefabs": { "bfp_finewall": {"p":1,"d":0,"t":2}, "odin_wall": {"p":1,"d":0,"t":2} },
              "pieces": {}, "cost": {"pieces": {}, "items": {}},
              "mods": { "bfp_finewall": "FineWoodPieces" }
            }
            """);

        Assert.True(r.I.Open(Add(r, "bfp_finewall")));
        Assert.Contains(Lang.T("inspect.fromMod", "FineWoodPieces"), Texts(r.I.Card));
        Assert.True(r.I.Open(Add(r, "odin_wall")));
        Assert.Contains(Lang.T("inspect.fromAMod"), Texts(r.I.Card));
        Assert.True(r.I.Open(Add(r, "wood_fence")));
        Assert.DoesNotContain(Lang.T("inspect.fromAMod"), Texts(r.I.Card));
    }

    /// <summary>An extension saying the size and the place of the object "ropes" are on.</summary>
    private sealed class Placing : IWorldEditorExtension, IDataDecoder
    {
        public void Register(IExtensionRegistry registry) => registry.AddDecoder("ropes", this);

        public string? Describe(IObjectView obj, byte[] value) => FormattableString.Invariant($"{value.Length} at {obj.Position.X:0}");
    }

    [AvaloniaFact]
    public void BytesAreReadFromTheObjectsOwnDataWhenTheAreaIsClosed()
    {
        using var r = new SharedInspectorRun();
        int ropes = StableHash.Of("ropes");
        int fence = Add(r, "wood_fence", z => z.SetBytes(ropes, [1, 2, 3]));
        EditSession? session = r.S;
        var panel = new InspectorPanel(() => session);
        ModExtensions.UseForTests(("Test", new Placing()));
        Assert.True(panel.Open(fence));
        var field = panel.FieldList.Single(f => f.Key == ropes);
        string expected = FormattableString.Invariant($"3 at {r.Scene.Things[fence].Position.X:0}");
        Assert.Equal(expected, panel.Decoded(field));

        session = null;
        Assert.Equal(expected, panel.Decoded(field));

        // Only bytes the object has are read, and of one object at a time.
        Assert.Null(panel.Decoded(new InspectorPanel.Field { Section = "strings", Key = ropes, Name = "ropes", Value = "" }));
        Assert.Null(panel.Decoded(new InspectorPanel.Field { Section = "bytes", Key = StableHash.Of("zz_other"), Name = null, Value = "" }));
        session = r.S;
        Assert.True(panel.OpenMany([fence, Add(r, "wood_fence", z => z.SetBytes(ropes, [1, 2, 3]))]));
        Assert.Null(panel.Decoded(field));
    }
}
