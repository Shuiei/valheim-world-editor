using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The inspector while the installed mods' pieces are being read: the object's name comes to the head of the card when they
/// are, and what was being changed in it stays.
/// </summary>
[Collection("World files")]
public class InspectorPanelNamesTests
{
    [AvaloniaFact]
    public void ANameReadSinceIsShownAndTheChangesStay()
    {
        using var r = new SharedInspectorRun();
        // Closed: nothing to say.
        r.I.NamesChanged();
        Assert.False(r.I.IsOpen);
        Assert.True(r.I.Open(r.ChestIndex));
        r.I.Added.Add(("strings", "text", "Hello"));
        var title = r.I.Card.GetLogicalDescendants().OfType<TextBlock>().First(t => t.FontSize == 14);
        string name = title.Text!;
        title.Text = "";

        r.I.NamesChanged();

        Assert.Equal(name, title.Text);
        Assert.Single(r.I.Added);
    }
}
