using System.Globalization;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TerrainEditor.App;
using TerrainEditor.Export;

namespace TerrainEditor.Desktop;

/// <summary>
/// Export 3D model, from the Workshop: writes the building for Blender, or for a 3D printer at the size chosen, and says
/// what was made and what may print badly. The building is read while the window opens; all of it goes on beside the window,
/// which shows how far it is and can stop it.
/// </summary>
internal sealed partial class ExportDialog : IDisposable
{
    /// <summary>The longest side a print has at first, in centimetres.</summary>
    private const float FirstLongest = 15;

    /// <summary>The window.</summary>
    private readonly Window _dialog = Dialogs.Modal(Lang.T("export.title"), 540);

    /// <summary>Who the building is for: Blender or a printer.</summary>
    private readonly RadioButton _blender = Choice("export.label.blender", "export.hint.blender"), _printer = Choice("export.label.printer", "export.hint.printer");

    /// <summary>A printer's kind of file.</summary>
    private readonly ComboBox _file = new ComboBox { ItemsSource = new[] { "3MF", "STL" }, SelectedIndex = 0, FontSize = 12.5, MinWidth = 90 }.Tip("export.file");

    /// <summary>The scale (1 to this many), the longest side in centimetres, and the least thickness in millimetres.</summary>
    private readonly NumericUpDown _scale = Number(1, 10000, 5, "0.#").Tip("export.scale"), _longest = Number(1, 300, 1, "0.0").Tip("export.longest"),
        _thickness = Number(0.2m, 10, 0.1m, "0.0#").Tip("export.thickness");

    /// <summary>Whether it has a base, whether its rooms stay empty, and whether what hangs in the air is left out.</summary>
    private readonly CheckBox _base = new CheckBox { Content = Lang.T("export.label.base"), FontSize = 12.5 }.Tip("export.base"),
        _rooms = new CheckBox { Content = Lang.T("export.label.rooms"), FontSize = 12.5 }.Tip("export.rooms"),
        _joined = new CheckBox { Content = Lang.T("export.label.joined"), FontSize = 12.5 }.Tip("export.joined");

    /// <summary>The printed size, what goes on, and what was written.</summary>
    private readonly TextBlock _size = Text(""), _says = Text(Lang.T("export.msg.reading"));

    /// <summary>What empty rooms need.</summary>
    private readonly TextBlock _roomsNote = new() { Text = Lang.T("export.msg.rooms"), FontSize = 12, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28, -6, 0, 0) };

    /// <summary>What was written, or went wrong: to be copied.</summary>
    private readonly SelectableTextBlock _result = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, IsVisible = false };

    /// <summary>How far it is.</summary>
    private readonly ProgressBar _bar = new() { Minimum = 0, Maximum = 1, Height = 6, MinHeight = 6, IsIndeterminate = true };

    /// <summary>What a printer needs to know.</summary>
    private readonly StackPanel _print = new() { Spacing = 8, Margin = new Thickness(28, 0, 0, 0) };

    /// <summary>Writes it, stops that, closes the window.</summary>
    private readonly Button _export = new Button { Content = Lang.T("export.label.export"), IsDefault = true, IsEnabled = false }.Classed("primary").Tip("export.export"),
        _stop = new Button { Content = Lang.T("export.label.stop"), IsVisible = false }.Tip("export.stop"),
        _close = new Button { Content = Lang.T("export.label.close"), IsCancel = true }.Tip("export.close");

    /// <summary>The choices made before.</summary>
    private readonly Prefs _prefs;

    /// <summary>The building's name.</summary>
    private readonly string _name;

    /// <summary>Stops the reading when the window closes, and the writing going on (null: none).</summary>
    private readonly CancellationTokenSource _closed = new();

    /// <inheritdoc cref="_closed"/>
    private CancellationTokenSource? _running;

    /// <summary>The building, once read, and the box round it.</summary>
    private BuildingReader.Result? _building;

    /// <inheritdoc cref="_building"/>
    private (Vector3 Min, Vector3 Max) _bounds;

    /// <summary>The scale and the longest side are being set from one another.</summary>
    private bool _setting;

    /// <summary>Asks where to write a file (tests: answered at once); null when cancelled.</summary>
    internal static Func<Window, string, ModelFormat, Task<string?>> AskPath { get; set; } = PickPath;

    /// <summary>Builds it.</summary>
    private ExportDialog(string name, Prefs prefs)
    {
        (_name, _prefs) = (name, prefs);
        bool printer = prefs.Get("export.printer", false);
        _printer.IsChecked = printer;
        _blender.IsChecked = !printer;
        _file.SelectedIndex = prefs.Get("export.stl", false) ? 1 : 0;
        _thickness.Value = Math.Clamp(prefs.Get("export.thickness", 0.8m), _thickness.Minimum, _thickness.Maximum);
        _base.IsChecked = prefs.Get("export.base", true);
        _rooms.IsChecked = _roomsNote.IsVisible = prefs.Get("export.rooms", false);
        _joined.IsChecked = prefs.Get("export.joined", true);
        _print.Children.AddRange([
            Ui.Row(Lang.T("export.label.file"), _file, columns: "150,Auto"),
            Ui.Row(Lang.T("export.label.scale"), _scale, columns: "150,Auto"),
            Ui.Row(Lang.T("export.label.longest"), _longest, columns: "150,Auto"),
            _size,
            Ui.Row(Lang.T("export.label.thickness"), _thickness, columns: "150,Auto"),
            _base,
            _rooms,
            _roomsNote,
            _joined,
        ]);
        _print.IsVisible = printer;
        _dialog.Content = new StackPanel
        {
            Margin = new Thickness(18),
            Spacing = 10,
            Children =
            {
                _blender, _printer, _print, new Separator(), Text(Lang.T("export.msg.personal")), _says, _bar, _result,
                Dialogs.ButtonRow(Ui.HelpButton(() => HelpTopics.Export), _export, _stop, _close),
            },
        };
        Wire();
    }

    /// <summary>What the boxes and buttons do.</summary>
    private void Wire()
    {
        _printer.IsCheckedChanged += (_, _) => _print.IsVisible = _printer.IsChecked == true;
        _scale.ValueChanged += (_, _) => Sizes(fromScale: true);
        _longest.ValueChanged += (_, _) => Sizes(fromScale: false);
        _base.IsCheckedChanged += (_, _) => Sizes(fromScale: true);
        _rooms.IsCheckedChanged += (_, _) => _roomsNote.IsVisible = _rooms.IsChecked == true;
        _export.Click += async (_, _) => await Export();
        _stop.Click += (_, _) => _running?.Cancel();
        _close.Click += (_, _) => _dialog.Close();
        _dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.F1)
            {
                HelpWindow.Open(HelpTopics.Export);
                e.Handled = true;
            }
        };
        _dialog.Closed += (_, _) =>
        {
            _closed.Cancel();
            _running?.Cancel();
        };
    }

    /// <summary>Shows it, until it is closed.</summary>
    /// <param name="owner">The window it is modal to.</param>
    /// <param name="name">The building's name.</param>
    /// <param name="read">Reads the building, on another thread.</param>
    /// <param name="prefs">Where the choices are kept.</param>
    public static async Task Show(Window owner, string name, Func<CancellationToken, BuildingReader.Result> read, Prefs prefs)
    {
        using var shown = new ExportDialog(name, prefs);
        var open = shown._dialog.ShowDialog(owner);
        await shown.Read(read);
        await open;
    }

    /// <inheritdoc/>
    public void Dispose() => _closed.Dispose();

    /// <summary>A choice: its words, and under them what it is for.</summary>
    private static RadioButton Choice(string label, string hint) => new()
    {
        GroupName = "export",
        Content = new StackPanel
        {
            Spacing = 2,
            Children = { new TextBlock { Text = Lang.T(label), FontSize = 13.5, FontWeight = FontWeight.SemiBold }, new TextBlock { Text = Lang.T(hint), FontSize = 12, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap, MaxWidth = 450 } },
        },
    };

    /// <summary>A box for a number.</summary>
    private static NumericUpDown Number(decimal least, decimal most, decimal step, string format) => new()
    {
        Minimum = least,
        Maximum = most,
        Increment = step,
        FormatString = format,
        FontSize = 12.5,
        MinWidth = 110,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    /// <summary>A line of text.</summary>
    private static TextBlock Text(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };

    /// <summary>How it is printed, by the boxes.</summary>
    private PrintSettings Settings => new((float)(_scale.Value ?? 100))
    {
        Thickness = (float)(_thickness.Value ?? 0.8m),
        Base = _base.IsChecked == true,
        EmptyRooms = _rooms.IsChecked == true,
        KeepLoose = _joined.IsChecked != true,
    };

    /// <summary>What it is written as, by the choices.</summary>
    private ModelFormat Format => _printer.IsChecked != true ? ModelFormat.Glb : _file.SelectedIndex == 1 ? ModelFormat.Stl : ModelFormat.ThreeMf;

    /// <summary>Sets the longest side from the scale, or the scale from it, and says the printed size.</summary>
    private void Sizes(bool fromScale)
    {
        if (_setting || _building == null)
        {
            return;
        }
        _setting = true;
        if (!fromScale)
        {
            _scale.Value = Math.Clamp((decimal)PrintModel.ScaleFor(_bounds, (float)(_longest.Value ?? (decimal)FirstLongest) * 10, Settings), _scale.Minimum, _scale.Maximum);
        }
        var size = PrintModel.SizeOf(_bounds, Settings) / 10;
        if (fromScale)
        {
            _longest.Value = Math.Clamp((decimal)MathF.Max(size.X, MathF.Max(size.Y, size.Z)), _longest.Minimum, _longest.Maximum);
        }
        _size.Text = Lang.T("export.msg.size", Short(size.X), Short(size.Y), Short(size.Z));
        _setting = false;
    }

    /// <summary>A number with one decimal.</summary>
    private static string Short(float n) => n.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Asks the system where to write a file.</summary>
    private static async Task<string?> PickPath(Window owner, string name, ModelFormat format)
    {
        string extension = BuildingExport.Extension(format);
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Lang.T("export.title"),
            SuggestedFileName = Path.GetFileNameWithoutExtension(Homestead.FileName(name)) + "." + extension,
            DefaultExtension = extension,
            FileTypeChoices = [new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = ["*." + extension] }],
        });
        return file?.Path is { IsFile: true } path ? path.LocalPath : null;
    }
}
