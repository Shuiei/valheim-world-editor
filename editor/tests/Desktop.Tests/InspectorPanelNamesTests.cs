using Avalonia.Headless.XUnit;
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
        string name = r.I.Title.Text!;
        r.I.Title.Text = "";

        r.I.NamesChanged();

        Assert.NotEmpty(name);
        Assert.Equal(name, r.I.Title.Text);
        Assert.Single(r.I.Added);
    }
}
