using Avalonia.Headless.XUnit;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Mask's panel keeps its boxes and the mask in step.
/// </summary>
public class MaskPanelTests
{
    [AvaloniaFact]
    public void AMaskChangedElsewhereKeepsEverySetting()
    {
        var m = new Mask();
        var panel = new MaskPanel(m);
        m.On = true;
        m.Biomes.Add(8);
        m.SlopeMin = 10;
        m.SlopeMax = 30;
        m.Paint = Mask.PaintRule.Paved;
        m.Notify();
        Assert.Contains(8, m.Biomes);
        Assert.Equal(10, m.SlopeMin);
        Assert.Equal(30, m.SlopeMax);
        Assert.Equal(Mask.PaintRule.Paved, m.Paint);
        Assert.True(panel.BiomeButtons[8].IsChecked);
        Assert.Equal(30, (double)panel.SlopeMax.Value!, 2);
        Assert.Equal((int)Mask.PaintRule.Paved, panel.PaintBox.SelectedIndex);
    }

    [AvaloniaFact]
    public void TheSoftEdgesGoBothWaysAndAnEmptyBoxIsNone()
    {
        var m = new Mask();
        var panel = new MaskPanel(m);
        Assert.Equal(0, panel.HeightSoft.Value);
        Assert.Equal(0, panel.SlopeSoft.Value);
        panel.HeightSoft.Value = 2.5m;
        panel.SlopeSoft.Value = 10;
        Assert.Equal((2.5f, 10f), (m.HeightSoft, m.SlopeSoft));
        // Alt + Shift + click sets the height range and keeps the edge.
        m.PickHeight(40);
        Assert.Equal(2.5f, m.HeightSoft);
        Assert.Equal(2.5m, panel.HeightSoft.Value);
        m.SlopeSoft = 4;
        m.Notify();
        Assert.Equal(4, panel.SlopeSoft.Value);
        panel.HeightSoft.Value = null;
        panel.SlopeSoft.Value = null;
        Assert.Equal((0f, 0f), (m.HeightSoft, m.SlopeSoft));
    }
}
