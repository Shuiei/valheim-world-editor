namespace TerrainEditor.DocsScreenshots;

/// <summary>The pictures of symmetry while building (build.md).</summary>
public sealed partial class Scenes
{
    /// <summary>One of a gatehouse's two towers, 4 m square and 6 m high with battlements, its middle at x.</summary>
    private static IEnumerable<Part> GateTower(double x)
    {
        for (int row = 0; row < 3; row++)
        {
            foreach (var wall in Ring("stone_wall_4x2", 2, 4, 1 + 2 * row))
            {
                yield return wall with { X = wall.X + x };
            }
        }
        foreach (double dx in new[] { -1.5, 0.5 })
        {
            yield return new Part("stone_wall_1x1", x + dx, 6.5, -2);
            yield return new Part("stone_wall_1x1", x + dx, 6.5, 2);
        }
    }

    /// <summary>
    /// build-symmetry.webp: one axis through the middle of a gatehouse on the Workshop's plot: the gate's leaf and the
    /// torch put down on one side stand on the other too, and the wall that follows the pointer beside the left tower
    /// shows see-through beside the right one as well.
    /// </summary>
    private void BuildSymmetry(Editor e)
    {
        string gatehouse = WriteBlueprint("Gatehouse", [.. GateTower(-4), .. GateTower(4), new Part("stone_wall_4x2", 0, 5, 0)]);
        e.Send($"workshop {gatehouse}");
        SymmetryChosen(e, "One axis");
        // From the front, so the clicks go through the gateway.
        e.Send("camera 0 -2 0 25 24");
        PutAt(e, 0, -4);
        PieceAt(e, "piece_groundtorch_wood", -2, -4);
        PieceAt(e, "darkwood_gate", -1, 0);
        Piece(e, "stone_wall_4x2");
        // The camera looks at a point nearer than the gatehouse: the Build dock hides the lower part of the view.
        PlotCamera(e, 0, -9, 20, 32, 28, -8, 0);
        e.Send("wait 1000");
        e.Shot(Out("build-symmetry.webp"));
    }

    /// <summary>
    /// build-symmetry-tower.webp: a round tower, 8 times round a point: one wall put down three times, higher each time,
    /// and one torch; the fence that follows the pointer shows see-through all round it.
    /// </summary>
    private void BuildSymmetryTower(Editor e)
    {
        e.Send("workshop");
        SymmetryChosen(e, "Around a point × 8");
        // From above, so each wall's click is on the one below.
        e.Send("camera 0 0 0 89 34");
        PutAt(e, 0, 0);
        PieceAt(e, "piece_groundtorch_wood", 0, 7);
        e.Send("camera 0 5 0 89 34");
        for (int row = 0; row < 3; row++)
        {
            PieceAt(e, "stone_wall_4x2", 0, 5);
        }
        Piece(e, "wood_fence");
        e.Send("key R");
        PlotCamera(e, 0, -7, 20, 35, 30, -10, 0);
        e.Send("wait 1000");
        e.Shot(Out("build-symmetry-tower.webp"));
    }

    /// <summary>On the plot just opened: pieces put on the 1 m grid without snapping or support tints, with this symmetry.</summary>
    private static void SymmetryChosen(Editor e, string symmetry)
    {
        e.Send("wait 1500");
        e.Send("click Support check");
        e.Send("click Free");
        e.Send("set Grid|1 m");
        e.Send($"choose {symmetry}");
        e.Send("panel none");
    }

    /// <summary>The piece put down with a click at x, z of the plot.</summary>
    private static void PieceAt(Editor e, string prefab, double x, double z)
    {
        Piece(e, prefab);
        PutAt(e, x, z);
    }

    /// <summary>A click at x, z of the plot.</summary>
    private static void PutAt(Editor e, double x, double z)
    {
        Click(e, (x, z));
        e.Send("wait 300");
    }
}
