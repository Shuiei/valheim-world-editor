using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>Where a <see cref="HelpLanguageCard"/> is.</summary>
public enum HelpCardPlace
{
    /// <summary>The start page: the offer, once, and the download it starts.</summary>
    Start,

    /// <summary>Settings, under the language chosen there.</summary>
    Settings,

    /// <summary>The Help window, under its contents.</summary>
    Help,
}

/// <summary>
/// The card that offers a translated Help: what it is and its size, Download (or Update) and Keep the English help; how
/// far the download is, and a button to stop it; why it failed; and once it is there, Remove. The start page, Settings and the Help
/// window each show one, all following the same download (HelpDownloads). Hidden when there is nothing to say: English,
/// a language without a translated Help, a build that downloads nothing.
/// </summary>
public sealed class HelpLanguageCard
{
    /// <summary>Builds the card; it follows the downloads while it is on screen.</summary>
    /// <param name="place">Where it is.</param>
    /// <param name="code">The language it is about.</param>
    public HelpLanguageCard(HelpCardPlace place, string code)
    {
        _place = place;
        _code = code;
        _name = NameOf(code);
        _offered = place != HelpCardPlace.Start || HelpDownloads.Shared.Asks(code);
        DownloadButton.Tip("helpLang.download");
        KeepButton.Tip("helpLang.keep");
        CancelButton.Tip("helpLang.cancel");
        RemoveButton.Tip("helpLang.remove");
        DownloadButton.Click += async (_, _) => await HelpDownloads.Shared.Download(_code);
        KeepButton.Click += (_, _) =>
        {
            _offered = _place != HelpCardPlace.Start;
            HelpDownloads.Shared.Keep(_code);
        };
        CancelButton.Click += (_, _) => HelpDownloads.Shared.Cancel();
        RemoveButton.Click += (_, _) => HelpDownloads.Shared.Remove(_code);
        var card = Ui.Card(new StackPanel
        {
            Spacing = 6,
            Children = { Message, Bar, Error, new WrapPanel { Children = { DownloadButton, KeepButton, CancelButton, RemoveButton } } },
        });
        card.Margin = place == HelpCardPlace.Help ? new Thickness(8) : new Thickness(0, 6, 0, 8);
        _card = card;
        _card.AttachedToVisualTree += (_, _) =>
        {
            _follows = HelpDownloads.Shared;
            _follows.Changed += Refresh;
            Refresh();
        };
        _card.DetachedFromVisualTree += (_, _) =>
        {
            if (_follows is { } followed)
            {
                followed.Changed -= Refresh;
            }
        };
        Refresh();
    }

    /// <summary>Where it is.</summary>
    private readonly HelpCardPlace _place;

    /// <summary>The language it is about.</summary>
    private string _code;

    /// <summary>The language's name, in that language.</summary>
    private string _name;

    /// <summary>Whether it is shown at all: on the start page, only when it offers something, until the answer is no.</summary>
    private bool _offered;

    /// <summary>The downloads it follows while it is on screen.</summary>
    private HelpDownloads? _follows;

    /// <summary>The card.</summary>
    private readonly Border _card;

    /// <summary>The card, to put in the page.</summary>
    public Control View => _card;

    /// <summary>The language it is about (Settings changes it with the language chosen).</summary>
    public string Code
    {
        get => _code;
        set
        {
            _code = value;
            _name = NameOf(value);
            Refresh();
        }
    }

    /// <summary>What there is to say.</summary>
    internal TextBlock Message { get; } = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };

    /// <summary>Why the download or the removal failed.</summary>
    internal TextBlock Error { get; } = new() { Foreground = new SolidColorBrush(Color.FromRgb(224, 96, 75)), TextWrapping = TextWrapping.Wrap, FontSize = 12 };

    /// <summary>How far the download is (0..1).</summary>
    internal ProgressBar Bar { get; } = new() { Minimum = 0, Maximum = 1, Height = 6, MinHeight = 6 };

    /// <summary>Downloads the Help, or the newer one.</summary>
    internal Button DownloadButton { get; } = Row(new Button().Classed("primary"));

    /// <summary>Answers no: the English Help, or the one there, stays.</summary>
    internal Button KeepButton { get; } = Row(new Button());

    /// <summary>Stops the download; its words say so, as Settings has a Cancel of its own.</summary>
    internal Button CancelButton { get; } = Row(new Button { Content = Lang.T("helpLang.label.stop") });

    /// <summary>Removes the Help downloaded.</summary>
    internal Button RemoveButton { get; } = Row(new Button { Content = Lang.T("helpLang.label.remove") });

    /// <summary>A button of the row, with room around it for when the row wraps.</summary>
    /// <param name="button">The button.</param>
    private static Button Row(Button button)
    {
        button.Margin = new Thickness(0, 2, 8, 2);
        button.VerticalAlignment = VerticalAlignment.Center;
        return button;
    }

    /// <summary>A language's name, in that language; its code when the app has no texts in it.</summary>
    /// <param name="code">The language's code.</param>
    private static string NameOf(string code) => Lang.Available().FirstOrDefault(l => l.Code == code)?.Name ?? code;

    /// <summary>A size in megabytes, at least one.</summary>
    /// <param name="bytes">The size in bytes.</param>
    private static long Megabytes(long bytes) => Math.Max(1, (bytes + 500_000) / 1_000_000);

    /// <summary>Shows how things are now.</summary>
    internal void Refresh()
    {
        var downloads = HelpDownloads.Shared;
        var state = downloads.State(_code);
        var run = downloads.Running is { } r && r.Help.Code == _code ? r : null;
        _card.IsVisible = _offered && downloads.Enabled && (state != HelpState.Nothing || run != null);
        if (!_card.IsVisible)
        {
            return;
        }
        long size = Megabytes(downloads.File(_code)?.File.Size ?? 0);
        Message.Text = Says(state, run, size);
        Bar.IsVisible = CancelButton.IsVisible = run != null;
        Bar.Value = run == null ? 0 : (double)run.Had / run.Help.File.Size;
        Error.Text = downloads.Problem(_code) ?? "";
        Error.IsVisible = Error.Text.Length > 0;
        bool can = run == null && (state is HelpState.Missing or HelpState.Old);
        DownloadButton.IsVisible = can;
        // One download at a time.
        DownloadButton.IsEnabled = downloads.Running == null;
        DownloadButton.Content = Lang.T(state == HelpState.Old ? "helpLang.label.update" : "helpLang.label.download", size);
        KeepButton.IsVisible = can && (_place == HelpCardPlace.Start || (state == HelpState.Missing && !downloads.HasAnswer(_code)));
        KeepButton.Content = Lang.T(state == HelpState.Old ? "helpLang.label.notNow" : "helpLang.label.keep");
        RemoveButton.IsVisible = run == null && (state is HelpState.Old or HelpState.Here) && _place != HelpCardPlace.Start;
    }

    /// <summary>What the card says.</summary>
    /// <param name="state">What there is to say about the language's Help.</param>
    /// <param name="run">Its download, while it goes on.</param>
    /// <param name="size">The download's size in megabytes.</param>
    private string Says(HelpState state, HelpDownload? run, long size)
    {
        if (run != null)
        {
            return Lang.T("helpLang.msg.downloading", _name, run.Had / 1_000_000, size);
        }
        string folder = Ui.Tilde(TranslatedHelp.Folder);
        return state switch
        {
            HelpState.Missing => Lang.T("helpLang.msg.missing", _name, size, folder),
            HelpState.Old => Lang.T("helpLang.msg.old", _name, TranslatedHelp.VersionOf(_code)),
            HelpState.Here => Lang.T("helpLang.msg.here", _name, Path.Combine(folder, _code)),
            _ => Lang.T("helpLang.msg.unavailable", _name),
        };
    }
}
