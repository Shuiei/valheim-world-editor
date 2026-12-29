using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Blueprints panel with and without somebody listening: what it does and what it refuses are the same, and each
/// is said when somebody listens; its buttons ask only then.
/// </summary>
public sealed class BlueprintsPanelHeardTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vwe-bp-heard-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>Homestead's folder for the panel.</summary>
    private string Folder => Path.Combine(_dir, "homestead");

    public BlueprintsPanelHeardTests() => Directory.CreateDirectory(_dir);

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>A panel on its own (no window), Homestead not installed, its details questions answered as they are asked.</summary>
    private BlueprintsPanel Panel(PasteTool paste, WorldScene? scene = null) => new(paste, () => scene)
    {
        Store = new BlueprintStore(Path.Combine(_dir, "older")),
        FindHomestead = () => new Homestead.Status(false, null, [], Folder),
        AskDetails = (d, _) => Task.FromResult<Homestead.Details?>(d),
    };

    /// <summary>A file of the test's folder with this text; its path.</summary>
    private string Written(string name, string text)
    {
        string path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatCannotBeReadIsSaidWhenSomebodyListens(bool heard)
    {
        var b = Panel(new PasteTool());
        string? said = null;
        if (heard)
        {
            b.Message += t => said = t.Shown;
        }
        void Says(string start)
        {
            if (heard)
            {
                Assert.StartsWith(start, said, StringComparison.Ordinal);
            }
            said = null;
        }

        Assert.Null(b.Import(Path.Combine(_dir, "missing.vbuild")));
        Says("Could not import that file: ");
        Assert.Null(b.Import(Written("empty.vbuild", "nothing useful here")));
        Says(Lang.T("blueprints.msg.noPieces"));
        // Ground marks too far apart for a ground grid: refused from another mod's file and from Homestead's folder.
        const string Wide = "#Terrain\ncircle;0;0;0;1;0;0;dirt\ncircle;2000;0;0;1;0;0;dirt";
        Assert.Null(b.Import(Written("wide.blueprint", Wide)));
        Says("Could not import that file: its ground marks span ");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "wide.blueprint"), Wide);
        b.Paste("hs:wide.blueprint");
        Says("That blueprint could not be read: its ground marks span ");
        Assert.Null(b.Export("hs:wide.blueprint", "vbuild"));
        Says("That blueprint could not be read: its ground marks span ");
        Assert.Null(b.ToHomestead("hs:wide.blueprint"));
        Says("That blueprint could not be read: its ground marks span ");
        // An older one with less ground than its size says.
        var damaged = CopyFormat.ToJson(BlueprintsPanelRun.Clip("Short", "woodwall"));
        damaged["rel"] = new System.Text.Json.Nodes.JsonArray(0);
        b.Paste(b.Store.Save("Short", null, null, damaged));
        Says("That blueprint could not be read: its \"rel\" list holds 1 values");
        // One that is not there.
        b.Paste("none");
        Says(Lang.T("blueprints.msg.unreadable"));
        Assert.Null(b.ToHomestead("none"));
        Says(Lang.T("blueprints.msg.unreadable"));
        Assert.Null(b.Export("none", "vbuild"));
        Says(Lang.T("blueprints.msg.exportUnreadable"));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WhatIsWrittenAndWhatCannotBeAreSaidWhenSomebodyListens(bool heard)
    {
        var paste = new PasteTool();
        // With a world open too, or none.
        var b = Panel(paste, heard ? TestScenes.Flat().Scene : null);
        string? said = null;
        if (heard)
        {
            b.Message += t => said = t.Shown;
        }
        void Says(string start)
        {
            if (heard)
            {
                Assert.StartsWith(start, said, StringComparison.Ordinal);
            }
            said = null;
        }

        string old = b.Store.Save("Old", null, null, CopyFormat.ToJson(BlueprintsPanelRun.Clip("Old", "woodwall")));
        Assert.Equal("Old", b.ToHomestead(old));
        Says(Lang.T("blueprints.msg.movedToHomestead", "Old"));
        var entry = Assert.Single(Homestead.List(Folder));
        string written = b.Export("hs:" + Path.GetFileName(entry.Path), "vbuild")!;
        Assert.True(File.Exists(written));
        Says(Lang.T("blueprints.msg.written", written));
        b.AskDetails = (d, _) => Task.FromResult<Homestead.Details?>(d with { Name = "New" });
        Assert.True(await b.EditDetails(entry));
        Says(Lang.T("blueprints.msg.detailsSaved", "New"));
        Assert.Null(b.SaveBuildingAs(CopyFormat.ToJson(BlueprintsPanelRun.Clip("Hut", "woodwall")), new Homestead.Details("Hut", "", [])));
        Says(Lang.T("blueprints.msg.savedBuilding", "Hut", 1));
        paste.Clip = BlueprintsPanelRun.Clip("Copy", "woodwall");
        b.AskDetails = (d, _) => Task.FromResult<Homestead.Details?>(d);
        Assert.Equal("Copy", await b.Save());
        Says(Lang.T("blueprints.msg.saved", "Copy", 1));
        Assert.Equal(["Copy", "Hut", "New"], Homestead.List(Folder).Select(e => e.Name));

        // Its file gone since it was listed: its details cannot be changed (it was renamed above).
        Assert.False(await b.EditDetails(entry));
        Says("Could not change the blueprint: ");
        // A file where the exports go.
        Directory.Delete(Path.Combine(b.Store.Directory, "export"), recursive: true);
        File.WriteAllText(Path.Combine(b.Store.Directory, "export"), "not a folder");
        Assert.Null(b.Export(old, "vbuild"));
        Says("Could not write " + Path.Combine(b.Store.Directory, "export", "Old.vbuild"));
        // A file where Homestead's folder is: nothing saved, moved or imported.
        Directory.Delete(Folder, recursive: true);
        File.WriteAllText(Folder, "not a folder");
        Assert.NotNull(b.SaveBuildingAs(CopyFormat.ToJson(BlueprintsPanelRun.Clip("Hut", "woodwall")), new Homestead.Details("Hut", "", [])));
        Says("Could not save the blueprint: ");
        Assert.Null(await b.Save());
        Says("Could not save the blueprint: ");
        Assert.Null(b.ToHomestead(old));
        Says("Could not write in the blueprints folder: ");
        Assert.Null(b.Import(BlueprintFiles.Vbuild(_dir, "Wall", "woodwall")));
        Says("Could not write in the blueprints folder: ");
    }

    [AvaloniaFact]
    public void ItsButtonsAskOnlyWhenSomebodyListens()
    {
        Directory.CreateDirectory(Folder);
        string hut = BlueprintFiles.Hut(Folder);
        var b = Panel(new PasteTool());
        Button Close() => b.Card.GetLogicalDescendants().OfType<Button>().Single(x => Tips.KeyOf(x) == "card.close");
        Button Open() => b.List.GetLogicalDescendants().OfType<Button>().Single(x => Tips.KeyOf(x) == "blueprints.open");
        b.Toggle();
        Click(Open());
        Click(b.NewButton);
        Click(Close());
        Assert.False(b.Card.IsVisible);

        var asked = new List<string?>();
        int closed = 0;
        b.EditAsked += asked.Add;
        b.Closed += () => closed++;
        b.Toggle();
        Assert.True(b.Card.IsVisible);
        Click(Open());
        Click(b.NewButton);
        Assert.Equal([hut, null], asked);
        Click(Close());
        Assert.Equal(1, closed);
        Assert.False(b.Card.IsVisible);
    }
}
