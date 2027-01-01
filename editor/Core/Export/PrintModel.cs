using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>How a building is printed.</summary>
/// <param name="Scale">How many times smaller than in the game: 100 for 1:100.</param>
public sealed record PrintSettings(float Scale)
{
    /// <summary>The least thickness of anything, in millimetres.</summary>
    public float Thickness { get; init; } = 0.8f;

    /// <summary>Whether a flat base is put under it.</summary>
    public bool Base { get; init; } = true;

    /// <summary>Whether the rooms stay empty, as they are in the game; else they are filled.</summary>
    public bool EmptyRooms { get; init; }

    /// <summary>Whether parts that are not joined to the rest are kept.</summary>
    public bool KeepLoose { get; init; }
}

/// <summary>A building made ready to print.</summary>
/// <param name="Mesh">Its surface, closed: in millimetres, z up, standing on z = 0, its middle at x = y = 0.</param>
/// <param name="Thickness">The least thickness it has, in millimetres: more than asked for a very large print.</param>
/// <param name="Thickened">How many of the building's objects had parts thinner than that.</param>
/// <param name="Loose">How many parts are not joined to the rest: they hang in the air.</param>
/// <param name="LargestLoose">The longest side of the largest of them, in millimetres.</param>
public sealed record PrintResult(SurfaceMesh Mesh, float Thickness, int Thickened, int Loose, float LargestLoose)
{
    /// <summary>Its size, in millimetres.</summary>
    public Vector3 Size { get; } = Mesh.Points.Length == 0 ? Vector3.Zero : Mesh.Points.Aggregate(Vector3.Max) - Mesh.Points.Aggregate(Vector3.Min);
}

/// <summary>
/// Makes a building one closed solid for a 3D printer. The game's models are not: pieces run into each other, straw and
/// cloth are sheets, and faces nobody sees are missing. Each piece is put in a grid (<see cref="PrintPiece"/>,
/// <see cref="PrintField"/>), what cannot be seen from outside is filled (<see cref="PrintInside"/>), the grid's marks are
/// smoothed away (<see cref="PrintSmooth"/>), and the surface of it all is taken (<see cref="SolidSurface"/>), then made of fewer triangles (<see cref="SurfaceSimplifier"/>).
/// </summary>
public static class PrintModel
{
    /// <summary>How many cells the least thickness is, and for a large print at least: fewer, and thin parts would break up.</summary>
    private const float CellsPerThickness = 4, LeastCellsPerThickness = 2.5f;

    /// <summary>The most cells along the longest side.</summary>
    private const float MostCells = 1200;

    /// <summary>The base's thickness, and how far it goes past the building, in millimetres.</summary>
    internal const float BaseThickness = 2, BaseMargin = 3;

    /// <summary>How far above the base things may stand for it to rise to them, in metres.</summary>
    private const float MostRise = 1;

    /// <summary>The widest gap closed between a part and the rest, in metres.</summary>
    private const float MostGap = 0.5f;

    /// <summary>How wide a closed hollow must be to be a room, in times the least thickness.</summary>
    private const float LeastRoom = 2;

    /// <summary>How far making it of fewer triangles may move the surface, in cells.</summary>
    private const float MostMoved = 0.45f;

    /// <summary>The printed size of a building in millimetres, its height last, before anything is made thicker.</summary>
    /// <param name="bounds">The box round it, in metres.</param>
    /// <param name="settings">How it is printed.</param>
    public static Vector3 SizeOf((Vector3 Min, Vector3 Max) bounds, PrintSettings settings)
    {
        float k = 1000 / settings.Scale;
        var size = (bounds.Max - bounds.Min) * k;
        float under = MathF.Max(0, BaseTop(bounds) - bounds.Min.Y) * k;
        return settings.Base ? new Vector3(size.X + 2 * BaseMargin, size.Z + 2 * BaseMargin, size.Y - under + BaseThickness) : new Vector3(size.X, size.Z, size.Y);
    }

    /// <summary>The scale at which a building's longest printed side is this long.</summary>
    /// <param name="bounds">The box round it, in metres.</param>
    /// <param name="longest">The longest side, in millimetres.</param>
    /// <param name="settings">How else it is printed.</param>
    public static float ScaleFor((Vector3 Min, Vector3 Max) bounds, float longest, PrintSettings settings)
    {
        // What the base adds does not change with the scale.
        var (small, added) = (SizeOf(bounds, settings with { Scale = 1 }), settings.Base ? new Vector3(2 * BaseMargin, 2 * BaseMargin, BaseThickness) : Vector3.Zero);
        var own = (small - added) / Vector3.Max(new Vector3(longest) - added, Vector3.One);
        return MathF.Max(own.X, MathF.Max(own.Y, own.Z));
    }

    /// <summary>The height of the base's top, in metres: the ground, or the building's lowest point when that is above it.</summary>
    private static float BaseTop((Vector3 Min, Vector3 Max) bounds) => MathF.Max(0, bounds.Min.Y);

    /// <summary>Makes it.</summary>
    /// <param name="scene">The building.</param>
    /// <param name="settings">How it is printed.</param>
    /// <param name="progress">Told how far it is (0..1).</param>
    /// <param name="cancel">Stops it.</param>
    /// <returns>It; null when there is nothing to print.</returns>
    public static PrintResult? Make(ExportScene scene, PrintSettings settings, IProgress<float>? progress = null, CancellationToken cancel = default)
    {
        if (scene.Bounds() is not { } bounds)
        {
            return null;
        }
        float perMetre = 1000 / settings.Scale;
        var size = SizeOf(bounds, settings);
        float cell = MathF.Max(settings.Thickness / CellsPerThickness, MathF.Max(size.X, MathF.Max(size.Y, size.Z)) / MostCells);
        float least = MathF.Max(settings.Thickness, cell * LeastCellsPerThickness);
        // A block free all round: the surface ends before the grid does.
        var room = new Vector3(BaseMargin + BaseThickness + least) / cell + new Vector3(FieldGrid.Side + FieldGrid.Band);
        var toGrid = Matrix4x4.CreateTranslation(-bounds.Min) * Matrix4x4.CreateScale(perMetre / cell) * Matrix4x4.CreateTranslation(room);
        var far = (bounds.Max - bounds.Min) * perMetre / cell + 2 * room;
        var grid = new FieldGrid(Blocks(far.X), Blocks(far.Y), Blocks(far.Z));
        var field = new PrintField(grid);
        int thickened = AddPieces(scene, field, toGrid, least / cell, progress, cancel);
        progress?.Report(0.5f);
        var margin = new Vector3(BaseMargin / cell, 0, BaseMargin / cell);
        float top = room.Y + (BaseTop(bounds) - bounds.Min.Y) * perMetre / cell;
        // (A little into the building, which then stands on it.)
        var plate = settings.Base ? new PrintBase(grid, (Vector3.Transform(bounds.Min, toGrid) - margin) with { Y = top - BaseThickness / cell },
            (Vector3.Transform(bounds.Max, toGrid) + margin) with { Y = top + PrintPiece.LeastThicken }) : null;
        if (Surface(grid, plate, (perMetre / cell, least / cell), settings.EmptyRooms, cancel) is not var (surface, parts))
        {
            return null;
        }
        progress?.Report(0.7f);
        // What is left out first: it need not be made simpler.
        IEnumerable<int> kept = settings.KeepLoose ? parts.Loose.Prepend(parts.Main).Concat(parts.Rooms).SelectMany(p => p.Triangles) : parts.Rooms.Prepend(parts.Main).SelectMany(p => p.Triangles);
        var mesh = SurfaceSimplifier.Of(SurfaceSimplifier.Used(surface.Points, [.. kept]), MostMoved, 48, done => progress?.Report(0.7f + 0.3f * done), cancel);
        SurfaceFolds.Open(mesh);
        float largest = parts.Loose.Select(p => p.Longest).DefaultIfEmpty().Max();
        return new PrintResult(Standing(mesh, cell), least, thickened, parts.Loose.Count, largest * cell);
    }

    /// <summary>The surface of what is in the grid and the base under it, what is loose but near joined to the rest.</summary>
    /// <param name="grid">The building.</param>
    /// <param name="plate">The base; null for none.</param>
    /// <param name="cells">How many cells a metre is, and the least thickness.</param>
    /// <param name="rooms">Whether the rooms stay empty.</param>
    /// <param name="cancel">Stops it.</param>
    /// <returns>It and its parts; null when there is nothing.</returns>
    private static (SurfaceMesh Mesh, SurfaceParts Parts)? Surface(FieldGrid grid, PrintBase? plate, (float PerMetre, float Least) cells, bool rooms, CancellationToken cancel)
    {
        float rise = MostRise * cells.PerMetre;
        plate?.JoinTo(grid);
        PrintInside.Fill(grid, plate?.Top ?? float.MinValue, plate == null ? 1 : rise, rooms, cancel);
        PrintTidy.Clean(grid, cancel);
        PrintSmooth.Do(grid, cancel);
        PrintTidy.Clean(grid, cancel);
        float? room = rooms ? LeastRoom * cells.Least : null;
        var mesh = SolidSurface.Of(grid, cancel);
        var parts = SurfaceParts.Of(mesh, plate != null, room);
        if (parts != null && plate?.RiseTo(mesh, parts.Loose, rise) == true)
        {
            plate.JoinTo(grid);
            Again();
        }
        if (parts != null && PrintGaps.Close(grid, mesh, parts, MostGap * cells.PerMetre, cells.Least))
        {
            Again();
        }
        return parts == null ? null : (mesh, parts);

        void Again()
        {
            PrintTidy.Clean(grid, cancel);
            mesh = SolidSurface.Of(grid, cancel);
            parts = SurfaceParts.Of(mesh, plate != null, room);
        }
    }

    /// <summary>How many blocks these cells are.</summary>
    private static int Blocks(float cells) => (int)MathF.Ceiling(cells / FieldGrid.Side) + 1;

    /// <summary>Puts every object in the grid, several at once.</summary>
    /// <returns>How many had parts too thin.</returns>
    private static int AddPieces(ExportScene scene, PrintField field, Matrix4x4 toGrid, float least, IProgress<float>? progress, CancellationToken cancel)
    {
        int done = 0, thin = 0;
        // One at a time each, the next one free taking the next: some have a hundred times the triangles of others.
        var next = System.Collections.Concurrent.Partitioner.Create(scene.Objects, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering);
        Parallel.ForEach(next, new ParallelOptions { CancellationToken = cancel }, o =>
        {
            var piece = new PrintPiece(scene, o, toGrid, least);
            field.Add(piece, cancel);
            if (piece.Thin)
            {
                Interlocked.Increment(ref thin);
            }
            progress?.Report(0.5f * Interlocked.Increment(ref done) / scene.Objects.Count);
        });
        return thin;
    }

    /// <summary>The surface in millimetres, z up, in the middle of the printer's bed.</summary>
    private static SurfaceMesh Standing(SurfaceMesh mesh, float cell)
    {
        var (min, max) = (mesh.Points.Aggregate(Vector3.Min), mesh.Points.Aggregate(Vector3.Max));
        var from = ((min + max) / 2) with { Y = min.Y };
        return mesh with { Points = Array.ConvertAll(mesh.Points, p => new Vector3(p.X - from.X, from.Z - p.Z, p.Y - from.Y) * cell) };
    }
}
