using Avalonia.Controls;
using TerrainEditor.App;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

public sealed partial class InspectorPanel
{
    /// <summary>Builds the whole card again from what is shown and changed.</summary>
    private void Render()
    {
        ManyBox.IsVisible = Many != null;
        if (Many != null)
        {
            RenderMany();
            RenderFields();
            return;
        }
        var z = _z!;
        var s = _session();
        string? name = PrefabCatalog.DisplayName(z.Prefab);
        _title.Text = TitleOf(z.Prefab);
        int id = Index is int ix && s != null && ix < s.Scene.Things.Count ? s.Scene.Things[ix].Id : 0;
        _where.Text = Where(z, id, name);
        RenderItems();
        RenderStand();
        RenderFields();
    }

    /// <summary>What an object is called at the head of the card: its prefab's name, after a mod's piece's own; its number when nothing names it.</summary>
    /// <param name="prefab">The prefab's hash.</param>
    private static string TitleOf(int prefab) => PrefabCatalog.DisplayName(prefab) is { } name ? ModPrefabs.TitleOf(name) : Lang.T("inspect.prefab", prefab);

    /// <summary>Builds the values' rows again, those added under them.</summary>
    private void RenderFields()
    {
        Fields.Children.Clear();
        if (FieldList.Count == 0 && Added.Count == 0)
        {
            Fields.Children.Add(new TextBlock { Text = Lang.T("inspect.noData"), FontSize = 11, Foreground = Ui.Muted });
        }
        foreach (var f in FieldList)
        {
            Fields.Children.Add(FieldRow(f));
        }
        foreach (var a in Added.ToList())
        {
            Fields.Children.Add(AddedRow(a));
        }
        Dirty();
    }
}
