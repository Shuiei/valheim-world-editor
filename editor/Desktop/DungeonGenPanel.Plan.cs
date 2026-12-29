using System.Numerics;
using Avalonia.Media;

namespace TerrainEditor.Desktop;

/// <summary>
/// The plan of the level shown: its rooms from above, and the doors.
/// </summary>
public sealed partial class DungeonGenPanel
{
    /// <summary>
    /// The level's rooms seen from above: the way through brighter, the boss red, treasure gold, the key
    /// chest's room green, doorways as dots (the boss's gate magenta, hidden ones cyan).
    /// </summary>
    private void DrawPlan()
    {
        var map = _result?.Map ?? [];
        var shapes = new List<DungeonPlanView.Shape>();
        foreach (var r in map.Where(r => r.Level == _level))
        {
            var fill = r.Corridor ? Color.Parse("#3a3f4a") : r.Key ? Color.Parse("#2f7d4a") : r.Name == "Arena" ? Color.Parse("#8a2b2b")
                : r.Name is "Treasury" or "Hidden cache" ? Color.Parse("#9a8424") : r.Main ? Color.Parse("#7a5c3a") : Color.Parse("#5a4632");
            // A shaped room: its parts, each with a thin outline (a thick one would cut it up).
            double outline = r.Corridor ? 0 : r.Parts == null ? 0.6 : 0.3;
            shapes.AddRange(r.Floor.Select(p => new DungeonPlanView.Shape([new(p.X0, p.Z0), new(p.X1, p.Z0), new(p.X1, p.Z1), new(p.X0, p.Z1)], fill, outline, r.Name)));
        }
        var dots = (_result?.Doors ?? []).Where(d => d.Level == _level).Select(d => new DungeonPlanView.Dot(new(d.X, d.Z), 4,
            d.Kind switch { "Key" => Colors.Magenta, "Secret" => Colors.Cyan, "Open" => Color.Parse("#7bc47f"), _ => Color.Parse("#e0a64b") }));
        _plan.Draw(map.SelectMany(r => new[] { new Vector2(r.X0, r.Z0), new Vector2(r.X1, r.Z1) }), shapes, dots);
    }
}
