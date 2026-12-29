using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace TerrainEditor.Desktop;

/// <summary>
/// A level of a dungeon seen from above, north up: its rooms, and dots for its doors and what is in it. The
/// generator's plan and the plan of a dungeon looked into are both drawn by it.
/// </summary>
internal sealed class DungeonPlanView : Canvas
{
    /// <summary>The empty edge kept around the rooms, in pixels.</summary>
    private const double Edge = 4;

    /// <summary>A room, or a part of one.</summary>
    /// <param name="Corners">Its corners in order round it (x, z), in metres.</param>
    /// <param name="Fill">Its colour.</param>
    /// <param name="Outline">How thick its outline is, in pixels (0: none).</param>
    /// <param name="Name">Its name, shown under the pointer; null: none.</param>
    public readonly record struct Shape(IReadOnlyList<Vector2> Corners, Color Fill, double Outline, string? Name);

    /// <summary>A dot.</summary>
    /// <param name="At">Where it is (x, z), in metres.</param>
    /// <param name="Size">How wide it is, in pixels.</param>
    /// <param name="Fill">Its colour.</param>
    /// <param name="Name">What is shown under the pointer; null: nothing.</param>
    /// <param name="Clicked">What a click on it does; null: nothing.</param>
    public readonly record struct Dot(Vector2 At, double Size, Color Fill, string? Name = null, Action? Clicked = null);

    /// <summary>The colour of the rooms' outlines.</summary>
    private static readonly Color Outlines = Color.Parse("#b8b2a8");

    /// <summary>An empty plan.</summary>
    /// <param name="width">Its width, in pixels.</param>
    /// <param name="height">Its height, in pixels.</param>
    public DungeonPlanView(double width, double height)
    {
        (Width, Height, Background, ClipToBounds) = (width, height, Ui.Bg, true);
    }

    /// <summary>Draws a level, in place of the last one.</summary>
    /// <param name="all">Corners of the whole dungeon: every level is drawn at the same scale and place.</param>
    /// <param name="shapes">The level's rooms, drawn in this order.</param>
    /// <param name="dots">Its dots, over the rooms.</param>
    public void Draw(IEnumerable<Vector2> all, IEnumerable<Shape> shapes, IEnumerable<Dot> dots)
    {
        Children.Clear();
        Vector2 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var c in all)
        {
            (min, max) = (Vector2.Min(min, c), Vector2.Max(max, c));
        }
        if (min.X > max.X)
        {
            return;
        }
        double scale = Math.Min((Width - 2 * Edge) / Math.Max(1, max.X - min.X), (Height - 2 * Edge) / Math.Max(1, max.Y - min.Y));
        Point At(Vector2 p) => new(Edge + (p.X - min.X) * scale, Height - Edge - (p.Y - min.Y) * scale);
        foreach (var s in shapes)
        {
            var room = new Polygon
            {
                Points = [.. s.Corners.Select(At)],
                Fill = new SolidColorBrush(s.Fill),
                Stroke = s.Outline > 0 ? new SolidColorBrush(Outlines) : null,
                StrokeThickness = s.Outline,
            };
            ToolTip.SetTip(room, s.Name);
            Children.Add(room);
        }
        foreach (var d in dots)
        {
            var dot = new Ellipse { Width = d.Size, Height = d.Size, Fill = new SolidColorBrush(d.Fill) };
            ToolTip.SetTip(dot, d.Name);
            if (d.Clicked is { } clicked)
            {
                dot.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
                dot.PointerPressed += (_, e) => { clicked(); e.Handled = true; };
            }
            var at = At(d.At);
            SetLeft(dot, at.X - d.Size / 2);
            SetTop(dot, at.Y - d.Size / 2);
            Children.Add(dot);
        }
    }
}
