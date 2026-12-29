using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The map under the mouse with nobody listening, then with someone: it slides and zooms the same, and tells where the
/// pointer is, what was clicked and that the view changed.
/// </summary>
public class MapViewUnheardTests
{
    [AvaloniaFact]
    public void TheMapSlidesAndZoomsWhoeverListens()
    {
        var map = new MapView();
        var surface = new Border { Background = Brushes.Transparent };
        map.Attach(surface);
        var w = new Window { Width = 400, Height = 300, Content = new Grid { Children = { map, surface } } };
        w.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        var at = new Point(150, 100);
        void Use()
        {
            map.LookAt(0, 0, 4);
            w.MouseMove(at);
            w.MouseDown(at, MouseButton.Left);
            w.MouseUp(at, MouseButton.Left);
            w.MouseDown(at, MouseButton.Left);
            w.MouseMove(at + new Point(20, 0));
            w.MouseUp(at + new Point(20, 0), MouseButton.Left);
            // 20 pixels of 4 m: what was in the middle is 80 m further right.
            Assert.Equal(new Vector2(-80, 0), map.Center);
            // On the map's middle, which stays where it is.
            w.MouseWheel(new Point(200, 150), new Avalonia.Vector(0, 1));
            Assert.Equal(3.2f, map.MetersPerPixel, 3);
            Assert.Equal(-80, map.Center.X, 1);
        }
        Use();
        int hovered = 0, changed = 0;
        var picked = new List<Vector2>();
        map.Hovered += (_, _) => hovered++;
        map.ViewChanged += () => changed++;
        map.Picked += (x, z) => picked.Add(new Vector2(x, z));
        Use();
        Assert.True(hovered >= 2);
        Assert.True(changed >= 2);
        Assert.Equal([new Vector2(-200, 200)], picked);
        w.Close();
    }
}
