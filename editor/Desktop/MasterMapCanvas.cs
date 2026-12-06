using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The master map being drawn (the Draw a world page), north up: the left button paints with the tool chosen (a brush
/// of the kind chosen, a fill, the start point, or a marker), the right or middle button drags the view, the wheel zooms where
/// the pointer is, a double click with the right button shows all of it. The world's edge (its 10 km circle), the
/// start and the markers are drawn over the cells.
/// </summary>
public sealed class MasterMapCanvas : Control, IDisposable
{
    /// <summary>What the left button does.</summary>
    public enum Tool
    {
        /// <summary>Paints discs of the kind chosen along the drag.</summary>
        Brush,
        /// <summary>Fills the connected cells of the kind clicked with the kind chosen.</summary>
        Fill,
        /// <summary>Puts the start point where clicked.</summary>
        Start,
        /// <summary>Puts the marker chosen (<see cref="Marking"/>) where clicked.</summary>
        Marker,
        /// <summary>Paints the zone chosen (<see cref="Zoning"/>) along the drag, with the brush's size.</summary>
        ZoneBrush,
        /// <summary>Puts the connected area of the ground kind clicked into the zone chosen.</summary>
        ZoneFill,
        /// <summary>Takes the cells along the drag out of any zone.</summary>
        ZoneErase,
    }

    /// <summary>The map drawn on.</summary>
    public MasterMap Map { get; private set; } = new();

    /// <summary>What the left button does.</summary>
    public Tool Using { get; set; } = Tool.Brush;

    /// <summary>The marker the Marker tool puts.</summary>
    public MasterMap.Marker Marking { get; set; } = MasterMap.Marker.Eikthyr;

    /// <summary>The kind the brush and the fill paint.</summary>
    public MasterMap.Kind Paint { get; set; } = MasterMap.Kind.Meadows;

    /// <summary>The brush's radius, metres.</summary>
    public float BrushMetres
    {
        get;
        set
        {
            field = Math.Clamp(value, MasterMap.CellMetres / 2, 3000f);
            InvalidateVisual();
        }
    } = 400f;

    /// <summary>The world x at the middle of the view.</summary>
    public float CenterX { get; private set; }

    /// <summary>The world z at the middle of the view.</summary>
    public float CenterZ { get; private set; }

    /// <summary>Metres a screen pixel: the zoom.</summary>
    public float MetersPerPixel { get; private set; } = 40;

    /// <summary>A change is about to be made (a stroke, a fill, the start or a marker moved): the page keeps the map as it was, to undo.</summary>
    public event Action? Changing;

    /// <summary>A stroke, a fill or the start's move is done.</summary>
    public event Action? Changed;

    /// <summary>The zone the zone tools paint (1 up in the map's zones).</summary>
    public int Zoning { get; set; } = 1;

    /// <summary>Another map is shown (opened, made new, or an undo or redo).</summary>
    public event Action? Shown;

    /// <summary>The pointer is over this world point (x, z).</summary>
    public event Action<float, float>? Hovered;

    /// <summary>The cells as a picture, one pixel a cell.</summary>
    private readonly WriteableBitmap _picture = new(new PixelSize(MasterMap.Size, MasterMap.Size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

    /// <summary>
    /// The land outside the Mountain as high as mountains (MasterMapChecks.HighGround), red over the cells; null when
    /// there is none.
    /// </summary>
    private WriteableBitmap? _high;

    /// <summary>The legend's colours, as the picture's pixels (blue, green, red, alpha).</summary>
    private static readonly int[] Pixels = [.. MasterMap.Legend.Select(e => unchecked((int)(0xFF000000u | ((uint)e.R << 16) | ((uint)e.G << 8) | e.B)))];

    /// <summary>All of the map is in view, and stays so when the canvas is resized.</summary>
    private bool _fit = true;

    /// <summary>Where the view's drag last was, while dragging it.</summary>
    private Point? _drag;

    /// <summary>The last cell painted in the stroke under way, or null when none is.</summary>
    private (int Column, int Row)? _stroke;

    /// <summary>The pointer's place on the canvas (for the brush's outline), or null when it is not over it.</summary>
    private Point? _pointer;

    private static readonly IBrush Outside = new SolidColorBrush(Color.FromRgb(18, 22, 28));
    private static readonly Pen Edge = new(new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), 1, new DashStyle([6, 4], 0));
    private static readonly Pen BrushLine = new(Brushes.White, 1.2);
    private static readonly Pen BrushShadow = new(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), 3);
    private static readonly IBrush StartFill = new SolidColorBrush(Color.FromRgb(MasterMap.StartColour.R, MasterMap.StartColour.G, MasterMap.StartColour.B));
    private static readonly Pen StartRing = new(Brushes.White, 2);
    private static readonly Pen MarkerLine = new(Brushes.Black, 1.5);
    private static readonly IBrush[] MarkerFills = [.. MasterMap.Markers.Select(m => new SolidColorBrush(Color.FromRgb(m.R, m.G, m.B)))];
    private static readonly IBrush NameText = Brushes.White;
    private static readonly IBrush NameShadow = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0));
    private static readonly Pen NameDot = new(Brushes.Black, 1.5);

    /// <summary>The zones over the cells: each a light wash of its colour, its outline full.</summary>
    private readonly WriteableBitmap _zones = new(new PixelSize(MasterMap.Size, MasterMap.Size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

    /// <summary>Where each zone's name is written (MasterMap.ZoneLabels), worked out after each change.</summary>
    private (int Column, int Row)?[] _labels = [];
    private static readonly Typeface NameFace = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Pen MiddleRing = new(new SolidColorBrush(Color.FromArgb(200, 255, 0, 255)), 2, new DashStyle([3, 3], 0));

    /// <summary>An empty sea to draw on.</summary>
    public MasterMapCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.Cross);
        Show(Map);
    }

    /// <summary>Frees the pictures.</summary>
    public void Dispose()
    {
        _picture.Dispose();
        _zones.Dispose();
        _high?.Dispose();
    }

    /// <summary>
    /// Shows the land outside the Mountain as high as mountains in red over the cells (from the drawing's checks); null
    /// for none.
    /// </summary>
    /// <param name="high">Each cell's flag, row by row as the map's cells, or null.</param>
    public void ShowHigh(bool[]? high)
    {
        _high?.Dispose();
        _high = null;
        if (high != null)
        {
            _high = new WriteableBitmap(new PixelSize(MasterMap.Size, MasterMap.Size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            using var fb = _high.Lock();
            // Red at 55 % (premultiplied), nothing elsewhere.
            const int Red = unchecked((int)0x8C8C0000);
            int[] row = new int[MasterMap.Size];
            for (int r = 0; r < MasterMap.Size; r++)
            {
                for (int c = 0; c < MasterMap.Size; c++)
                {
                    row[c] = high[r * MasterMap.Size + c] ? Red : 0;
                }
                System.Runtime.InteropServices.Marshal.Copy(row, 0, fb.Address + r * fb.RowBytes, MasterMap.Size);
            }
        }
        InvalidateVisual();
    }

    /// <summary>Draws on another map (opened, made new, or an undo).</summary>
    public void Show(MasterMap map)
    {
        Map = map;
        Repaint(0, 0, MasterMap.Size, MasterMap.Size);
        ShowZones();
        Shown?.Invoke();
    }

    /// <summary>Takes a marker off the map (an undoable change); nothing when it is not on it.</summary>
    public void Unmark(MasterMap.Marker marker)
    {
        if (!Map.Marked.ContainsKey(marker))
        {
            return;
        }
        Changing?.Invoke();
        Map.Marked.Remove(marker);
        InvalidateVisual();
        Changed?.Invoke();
    }

    /// <summary>A name as the canvas writes it.</summary>
    private static FormattedText NameLabel(string text) =>
        new(text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, NameFace, 13, NameText);

    /// <summary>
    /// Draws the zones again, all of them, and where their names go: after the zones' list changed (a zone added,
    /// renamed, recoloured or taken away), an undo, or another map.
    /// </summary>
    public void ShowZones()
    {
        RepaintZones(0, 0, MasterMap.Size, MasterMap.Size);
        _labels = Map.ZoneLabels();
        InvalidateVisual();
    }

    /// <summary>Copies a rectangle of the zones (and the cells round it, whose outline it may change) into their picture.</summary>
    private void RepaintZones(int x, int y, int w, int h)
    {
        int x0 = Math.Max(0, x - 1), y0 = Math.Max(0, y - 1);
        int x1 = Math.Min(MasterMap.Size - 1, x + w), y1 = Math.Min(MasterMap.Size - 1, y + h);
        byte[]? zones = Map.ZoneCells;
        int[] colours = [0, .. Map.Zones.Select(z => z.Colour)];
        using var fb = _zones.Lock();
        int[] line = new int[x1 - x0 + 1];
        for (int r = y0; r <= y1; r++)
        {
            for (int c = x0; c <= x1; c++)
            {
                line[c - x0] = zones == null ? 0 : ZonePixel(zones, colours, c, r);
            }
            System.Runtime.InteropServices.Marshal.Copy(line, 0, fb.Address + r * fb.RowBytes + x0 * 4, line.Length);
        }
    }

    /// <summary>
    /// A cell's pixel over the map (premultiplied): its zone's colour full on the zone's outline, at a fifth inside it,
    /// clear in no zone.
    /// </summary>
    private static int ZonePixel(byte[] zones, int[] colours, int c, int r)
    {
        int z = zones[r * MasterMap.Size + c];
        if (z == 0 || z >= colours.Length)
        {
            return 0;
        }
        uint a = OnZoneEdge(zones, c, r, z) ? 255u : 51u;
        uint red = (uint)(colours[z] >> 16 & 0xFF) * a / 255, green = (uint)(colours[z] >> 8 & 0xFF) * a / 255, blue = (uint)(colours[z] & 0xFF) * a / 255;
        return unchecked((int)(a << 24 | red << 16 | green << 8 | blue));
    }

    /// <summary>Whether a cell of a zone has a cell of another zone (or of none) beside it, sideways or up and down.</summary>
    private static bool OnZoneEdge(byte[] zones, int c, int r, int z) =>
        (c > 0 && zones[r * MasterMap.Size + c - 1] != z) || (c < MasterMap.Size - 1 && zones[r * MasterMap.Size + c + 1] != z)
        || (r > 0 && zones[(r - 1) * MasterMap.Size + c] != z) || (r < MasterMap.Size - 1 && zones[(r + 1) * MasterMap.Size + c] != z);

    /// <summary>Copies a rectangle of cells into the picture and redraws.</summary>
    private void Repaint(int x, int y, int w, int h)
    {
        using (var fb = _picture.Lock())
        {
            int[] row = new int[w];
            for (int r = y; r < y + h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    int i = r * MasterMap.Size + x + c;
                    row[c] = Map.Heights is { } heights ? Shaded(Pixels[Map.Cells[i]], heights, i) : Pixels[Map.Cells[i]];
                }
                System.Runtime.InteropServices.Marshal.Copy(row, 0, fb.Address + r * fb.RowBytes + x * 4, w);
            }
        }
        InvalidateVisual();
    }

    /// <summary>
    /// A cell's colour with the relief of the map's heights: lighter higher up, and lit from the north-west (brighter
    /// on slopes facing it), so the land's shape shows under the kinds' colours.
    /// </summary>
    private static int Shaded(int pixel, ushort[] heights, int i)
    {
        double h = DrawnWorlds.DrawnLand.ContinentOf(heights[i]);
        // The north-west neighbour; on the top row and the west column none (the cell's own height: flat).
        bool edge = i < MasterMap.Size || i % MasterMap.Size == 0;
        double nw = edge ? h : DrawnWorlds.DrawnLand.ContinentOf(heights[i - MasterMap.Size - 1]);
        double f = Math.Clamp(0.85 + (h - 0.15) * 0.4 + (h - nw) * 40.0, 0.5, 1.35);
        int r = Math.Min(255, (int)(((pixel >> 16) & 0xFF) * f)), g = Math.Min(255, (int)(((pixel >> 8) & 0xFF) * f)), b = Math.Min(255, (int)((pixel & 0xFF) * f));
        return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
    }

    // ---- The view.

    /// <summary>All of the map in view.</summary>
    public void Fit()
    {
        _fit = true;
        CenterX = CenterZ = 0;
        double side = Math.Min(Bounds.Width, Bounds.Height);
        MetersPerPixel = side > 0 ? (float)(2 * MasterMap.Half / side) : 40;
        InvalidateVisual();
    }

    /// <summary>Closer (factor &lt; 1) or farther around a screen point (the middle when null).</summary>
    public void Zoom(double factor, Point? at = null)
    {
        float most = (float)(2.5 * MasterMap.Half / Math.Max(1, Math.Min(Bounds.Width, Bounds.Height)));
        var (zoom, x, z) = PlanView.Zoom(Bounds.Size, CenterX, CenterZ, MetersPerPixel, factor, at, 0.5f, most);
        MetersPerPixel = zoom;
        CenterX = Math.Clamp(x, -MasterMap.Half, MasterMap.Half);
        CenterZ = Math.Clamp(z, -MasterMap.Half, MasterMap.Half);
        _fit = false;
        InvalidateVisual();
    }

    /// <summary>Where a world point (x, z) is on the canvas, in pixels.</summary>
    public Point ScreenOf(float x, float z) => PlanView.ScreenOf(Bounds.Size, CenterX, CenterZ, MetersPerPixel, x, z);

    /// <summary>The world point under a point of the canvas.</summary>
    public (float X, float Z) WorldAt(Point p) => PlanView.WorldAt(Bounds.Size, CenterX, CenterZ, MetersPerPixel, p);

    /// <inheritdoc/>
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_fit)
        {
            Fit();
        }
    }

    // ---- Drawing.

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Outside, new Rect(Bounds.Size));
        var topLeft = ScreenOf(-MasterMap.Half, MasterMap.Half);
        var bottomRight = ScreenOf(MasterMap.Half, -MasterMap.Half);
        // Cells stay sharp squares close up, and are averaged far out.
        var mode = MetersPerPixel < MasterMap.CellMetres ? BitmapInterpolationMode.None : BitmapInterpolationMode.MediumQuality;
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = mode }))
        {
            context.DrawImage(_picture, new Rect(0, 0, MasterMap.Size, MasterMap.Size), new Rect(topLeft, bottomRight));
            if (_high != null)
            {
                context.DrawImage(_high, new Rect(0, 0, MasterMap.Size, MasterMap.Size), new Rect(topLeft, bottomRight));
            }
            if (Map.Zones.Count > 0)
            {
                context.DrawImage(_zones, new Rect(0, 0, MasterMap.Size, MasterMap.Size), new Rect(topLeft, bottomRight));
            }
        }
        // The world's edge: past it the game sinks everything into the sea.
        var middle = ScreenOf(0, 0);
        double radius = MasterMap.Half / MetersPerPixel;
        context.DrawEllipse(null, Edge, middle, radius, radius);
        // The start: where drawn, or the middle when none is (dashed).
        if (Map.Start is { } s)
        {
            var (x, z) = MasterMap.CenterOf(s.Column, s.Row);
            context.DrawEllipse(StartFill, StartRing, ScreenOf(x, z), 6, 6);
        }
        else
        {
            context.DrawEllipse(null, MiddleRing, middle, 6, 6);
        }
        // The markers: a square of each one's colour.
        foreach (var (marker, (column, row)) in Map.Marked)
        {
            var (x, z) = MasterMap.CenterOf(column, row);
            var at = ScreenOf(x, z);
            context.DrawRectangle(MarkerFills[(int)marker], MarkerLine, new Rect(at.X - 5, at.Y - 5, 10, 10));
        }
        // The zones' names: a dot where each is written (filled when it has an icon on the game's map), the name beside.
        for (int i = 0; i < Map.Zones.Count && i < _labels.Length; i++)
        {
            if (_labels[i] is not var (column, row))
            {
                continue;
            }
            var zone = Map.Zones[i];
            var (x, z) = MasterMap.CenterOf(column, row);
            var at = ScreenOf(x, z);
            context.DrawEllipse(zone.Icon == MasterMap.NameIcon.None ? null : Brushes.White, NameDot, at, 4, 4);
            var label = NameLabel(zone.Text);
            var top = new Point(at.X + 8, at.Y - label.Height / 2);
            context.DrawRectangle(NameShadow, null, new Rect(top.X - 2, top.Y, label.Width + 4, label.Height), 3, 3);
            context.DrawText(label, top);
        }
        if (_pointer is { } p && Using is Tool.Brush or Tool.ZoneBrush or Tool.ZoneErase)
        {
            double r = Math.Max(2, BrushMetres / MetersPerPixel);
            context.DrawEllipse(null, BrushShadow, p, r, r);
            context.DrawEllipse(null, BrushLine, p, r, r);
        }
    }

    // ---- The pointer.

    /// <inheritdoc/>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Zoom(Math.Pow(1.25, -e.Delta.Y), e.GetPosition(this));
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        var at = e.GetPosition(this);
        Focus();
        if (point.Properties.IsRightButtonPressed || point.Properties.IsMiddleButtonPressed)
        {
            if (e.ClickCount == 2)
            {
                Fit();
                return;
            }
            _drag = at;
            e.Pointer.Capture(this);
            return;
        }
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }
        var (x, z) = WorldAt(at);
        Press(MasterMap.CellOf(x, z), e.Pointer);
        e.Handled = true;
    }

    /// <summary>Whether a zone of the map is chosen, to paint or fill with.</summary>
    private bool ZoneChosen => Zoning >= 1 && Zoning <= Map.Zones.Count;

    /// <summary>The chosen tool used at a cell, with the left button.</summary>
    private void Press((int Column, int Row) cell, IPointer pointer)
    {
        switch (Using)
        {
            case Tool.Brush:
            case Tool.ZoneErase:
            case Tool.ZoneBrush when ZoneChosen:
                Stroke(cell, pointer);
                break;
            case Tool.ZoneBrush:
                break;
            case Tool.Fill:
                FillAt(cell);
                break;
            case Tool.Start:
                Put(() =>
                {
                    Map.Start = cell;
                    // The player's start: the picture's others are gone with it.
                    Map.StartsDrawn = 0;
                });
                break;
            case Tool.Marker:
                Put(() =>
                {
                    Map.Marked[Marking] = cell;
                    Map.MarkedTwice.Remove(Marking);
                });
                break;
            case Tool.ZoneFill:
                ZoneFillAt(cell);
                break;
            default:
                throw new InvalidOperationException($"No such tool: {Using}.");
        }
    }

    /// <summary>Starts a stroke of the brush (the kind's or a zone's) at a cell, following the pointer.</summary>
    private void Stroke((int Column, int Row) cell, IPointer pointer)
    {
        Changing?.Invoke();
        _stroke = cell;
        PaintDisc(cell);
        pointer.Capture(this);
    }

    /// <summary>Puts the start or a marker, as one change.</summary>
    private void Put(Action put)
    {
        Changing?.Invoke();
        put();
        InvalidateVisual();
        Changed?.Invoke();
    }

    /// <summary>Fills the area at a cell with the kind chosen, as one change, unless it is of that kind already.</summary>
    private void FillAt((int Column, int Row) cell)
    {
        if (Map.At(cell.Column, cell.Row) == Paint)
        {
            return;
        }
        Changing?.Invoke();
        if (Map.Fill(cell.Column, cell.Row, Paint) is { } box)
        {
            Repaint(box.X, box.Y, box.W, box.H);
        }
        Changed?.Invoke();
    }

    /// <summary>Puts the area at a cell into the chosen zone, as one change.</summary>
    private void ZoneFillAt((int Column, int Row) cell)
    {
        if (!ZoneChosen)
        {
            return;
        }
        Changing?.Invoke();
        if (Map.ZoneFill(cell.Column, cell.Row, Zoning) is { } zoned)
        {
            RepaintZones(zoned.X, zoned.Y, zoned.W, zoned.H);
            _labels = Map.ZoneLabels();
            InvalidateVisual();
        }
        Changed?.Invoke();
    }

    /// <inheritdoc/>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var at = e.GetPosition(this);
        _pointer = at;
        if (_drag is { } from)
        {
            CenterX = Math.Clamp(CenterX - (float)(at.X - from.X) * MetersPerPixel, -MasterMap.Half, MasterMap.Half);
            CenterZ = Math.Clamp(CenterZ + (float)(at.Y - from.Y) * MetersPerPixel, -MasterMap.Half, MasterMap.Half);
            _drag = at;
            _fit = false;
        }
        var (x, z) = WorldAt(at);
        if (_stroke is { } last)
        {
            // Discs along the way, close enough to make a line however fast the pointer moves.
            var cell = MasterMap.CellOf(x, z);
            int dx = cell.Column - last.Column, dy = cell.Row - last.Row;
            float step = Math.Max(1f, BrushMetres / MasterMap.CellMetres / 2);
            int steps = (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) / step);
            for (int i = 1; i <= steps; i++)
            {
                PaintDisc((last.Column + dx * i / steps, last.Row + dy * i / steps));
            }
            _stroke = cell;
        }
        Hovered?.Invoke(x, z);
        InvalidateVisual();
    }

    /// <inheritdoc/>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        EndStroke();
        e.Pointer.Capture(null);
    }

    /// <inheritdoc/>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        // No release comes after a lost capture: the stroke or the pan ends here.
        base.OnPointerCaptureLost(e);
        EndStroke();
    }

    /// <summary>Ends a pan, and a stroke (Changed).</summary>
    private void EndStroke()
    {
        _drag = null;
        if (_stroke != null)
        {
            _stroke = null;
            if (Using is Tool.ZoneBrush or Tool.ZoneErase)
            {
                _labels = Map.ZoneLabels();
                InvalidateVisual();
            }
            Changed?.Invoke();
        }
    }

    /// <inheritdoc/>
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer = null;
        InvalidateVisual();
    }

    /// <summary>Paints one disc of the brush at a cell.</summary>
    private void PaintDisc((int Column, int Row) cell)
    {
        if (Using is Tool.ZoneBrush or Tool.ZoneErase)
        {
            if (Map.ZoneDisc(cell.Column, cell.Row, BrushMetres / MasterMap.CellMetres, Using == Tool.ZoneBrush ? Zoning : 0) is { } zoned)
            {
                RepaintZones(zoned.X, zoned.Y, zoned.W, zoned.H);
                InvalidateVisual();
            }
            return;
        }
        if (Map.Disc(cell.Column, cell.Row, BrushMetres / MasterMap.CellMetres, Paint) is { } box)
        {
            Repaint(box.X, box.Y, box.W, box.H);
        }
    }
}
