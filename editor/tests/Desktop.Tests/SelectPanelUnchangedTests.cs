using System.Numerics;
using Avalonia.Headless.XUnit;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Move there: with nothing selected and with no box changed it does nothing; with every box changed the object goes
/// exactly there.
/// </summary>
[Collection("World files")]
public class SelectPanelUnchangedTests
{
    [AvaloniaFact]
    public void OnlyTheBoxesChangedMoveTheSelection()
    {
        var r = SelectToolRun.Open(new WorldScene.Thing(1, SelectToolRun.Beech, new Vector3(40, 30, 40), Vector3.Zero, 1, false));
        var p = r.W.SelectPanel;
        p.XBox.Value = 50;
        Click(p.ApplyButton);
        Assert.False(r.S.CanUndo);

        r.W.View.Select([0]);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(40m, p.XBox.Value);
        Click(p.ApplyButton);
        Assert.False(r.S.CanUndo);

        (p.XBox.Value, p.YBox.Value, p.ZBox.Value, p.TurnBox.Value) = (42, 31, 44, 30);
        Click(p.ApplyButton);
        Assert.True(r.S.CanUndo);
        Assert.True(Vector3.Distance(new Vector3(42, 31, 44), r.Last.Position) < 0.001f, r.Last.Position.ToString());
        Assert.Equal(30, r.Last.Rotation.Y, 2);
    }
}
