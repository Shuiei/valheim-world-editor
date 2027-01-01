using System.Globalization;
using TerrainEditor.App;
using TerrainEditor.Export;

namespace TerrainEditor.Desktop;

// Reading the building and writing it, beside the window, and what is said of it.
internal sealed partial class ExportDialog
{
    /// <summary>Reads the building, then lets it be written.</summary>
    /// <param name="read">Reads it.</param>
    private async Task Read(Func<CancellationToken, BuildingReader.Result> read)
    {
        var cancel = _closed.Token;
        try
        {
            var building = await Task.Run(() => read(cancel), cancel);
            if (building.Scene.Bounds() is not { } bounds)
            {
                Say(Lang.T("export.error.nothing"));
                return;
            }
            (_building, _bounds) = (building, bounds);
            _longest.Value = (decimal)FirstLongest;
            Sizes(fromScale: false);
            Say(Left(building));
            _export.IsEnabled = true;
        }
        catch (OperationCanceledException ex)
        {
            Log.CaughtBrief(ex, "reading the building to export (the window was closed)");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Caught(ex, "reading the building to export");
            Say(Lang.T("export.error.failed", ex.Message));
        }
    }

    /// <summary>What is not in the building that is written: what the view hides, and what has no model.</summary>
    private static string Left(BuildingReader.Result building)
    {
        const int Named = 5;
        var lines = new List<string>();
        if (building.Hidden > 0)
        {
            lines.Add(Lang.T("export.msg.hidden", building.Hidden));
        }
        if (building.Missing.Count > 0)
        {
            lines.Add(Lang.T("export.msg.missing", string.Join(", ", building.Missing.Take(Named)) + (building.Missing.Count > Named ? "…" : "")));
        }
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>Nothing goes on any more: this is said, when there is something to say.</summary>
    private void Say(string text)
    {
        _bar.IsVisible = false;
        _says.Text = text;
        _says.IsVisible = text.Length > 0;
    }

    /// <summary>Writes the building where the player says.</summary>
    internal async Task Export()
    {
        if (_building is not { } building || _running != null)
        {
            return;
        }
        var (format, settings) = (Format, Settings);
        Keep();
        if (await AskPath(_dialog, _name, format) is not { } path || _closed.IsCancellationRequested)
        {
            return;
        }
        using var run = new CancellationTokenSource();
        _running = run;
        Busy(true);
        var progress = new Progress<float>(done =>
        {
            // Reports are posted: the last may come once it has ended.
            if (_running == run)
            {
                _bar.Value = done;
            }
        });
        try
        {
            var made = await Task.Run(() => BuildingExport.Write(building.Scene, format, settings, path, progress, run.Token), run.Token);
            Result(Written(path, building, made, settings.KeepLoose));
        }
        catch (OperationCanceledException ex)
        {
            Log.CaughtBrief(ex, "exporting a building (stopped)");
            Result(Lang.T("export.msg.stopped"));
        }
        catch (Exception ex)
        {
            Log.Caught(ex, "exporting a building");
            Result(ex is OutOfMemoryException ? Lang.T("export.error.memory") : Lang.T("export.error.failed", (ex as AggregateException)?.InnerException?.Message ?? ex.Message));
        }
        finally
        {
            _running = null;
            Busy(false);
        }
    }

    /// <summary>Keeps the choices for the next time.</summary>
    private void Keep()
    {
        _prefs.Set("export.printer", _printer.IsChecked == true);
        _prefs.Set("export.stl", _file.SelectedIndex == 1);
        _prefs.Set("export.thickness", _thickness.Value ?? 0.8m);
        _prefs.Set("export.base", _base.IsChecked == true);
        _prefs.Set("export.rooms", _rooms.IsChecked == true);
        _prefs.Set("export.joined", _joined.IsChecked == true);
    }

    /// <summary>What was written: where, how large, and what may print badly.</summary>
    private static string Written(string path, BuildingReader.Result building, PrintResult? made, bool looseKept)
    {
        var lines = new List<string> { Lang.T("export.msg.written", path) };
        if (made == null)
        {
            lines.Add(Lang.T("export.msg.objects", building.Scene.Objects.Count));
            return string.Join(Environment.NewLine, lines);
        }
        var size = made.Size / 10;
        lines.Add(Lang.T("export.msg.printed", Short(size.X), Short(size.Y), Short(size.Z), (made.Mesh.Triangles.Length / 3).ToString("N0", CultureInfo.InvariantCulture)));
        if (made.Thickened > 0)
        {
            lines.Add(Lang.T("export.msg.thickened", made.Thickened, made.Thickness.ToString("0.0#", CultureInfo.InvariantCulture)));
        }
        if (made.Loose > 0)
        {
            lines.Add(Lang.T(looseKept ? "export.msg.looseKept" : "export.msg.looseLeft", made.Loose, Short(made.LargestLoose)));
        }
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>Says how it ended.</summary>
    private void Result(string text)
    {
        _result.Text = text;
        _result.IsVisible = true;
    }

    /// <summary>While it is written, only Stop (and Close, which stops it too).</summary>
    private void Busy(bool busy)
    {
        _bar.IsIndeterminate = false;
        _bar.Value = 0;
        _bar.IsVisible = _stop.IsVisible = busy;
        _result.IsVisible &= !busy;
        _export.IsVisible = _blender.IsEnabled = _printer.IsEnabled = _print.IsEnabled = !busy;
    }
}
