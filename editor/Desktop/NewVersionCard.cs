using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The start page's card that says a newer version of the editor is out (<see cref="VersionCheck"/>), with the pages to get
/// it from: the user downloads it, never the editor. Hidden when there is none, or it was skipped.
/// </summary>
public sealed class NewVersionCard
{
    /// <summary>The editor's files on Nexus Mods.</summary>
    internal static readonly Uri NexusPage = new("https://www.nexusmods.com/valheim/mods/4348?tab=files");

    /// <summary>The plugin on Thunderstore and on Hexium, which have no editor.</summary>
    internal static readonly Uri ThunderstorePage = new("https://thunderstore.io/c/valheim/p/Tie/WorldEditorBridge/"), HexiumPage = new("https://valheim.hexium.gg/mods/Tie/WorldEditorBridge");

    /// <summary>Builds the card; it follows the check while it is on screen.</summary>
    /// <param name="open">Opens a web page with the system, or says that it cannot.</param>
    public NewVersionCard(Func<Uri, Task<bool>> open)
    {
        GitHubButton.Tip("newVersion.github");
        NexusButton.Tip("newVersion.nexus");
        ThunderstoreButton.Tip("newVersion.thunderstore");
        HexiumButton.Tip("newVersion.hexium");
        SkipButton.Tip("newVersion.skip");
        GitHubButton.Click += async (_, _) => await open(GitHubPage);
        NexusButton.Click += async (_, _) => await open(NexusPage);
        ThunderstoreButton.Click += async (_, _) => await open(ThunderstorePage);
        HexiumButton.Click += async (_, _) => await open(HexiumPage);
        SkipButton.Click += (_, _) => VersionCheck.Shared.Skip();
        _card = Ui.Card(new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Message,
                new WrapPanel { Children = { GitHubButton, NexusButton } },
                new TextBlock { Text = Lang.T("newVersion.msg.bridge"), TextWrapping = TextWrapping.Wrap, FontSize = 12.5 },
                new WrapPanel { Children = { ThunderstoreButton, HexiumButton } },
                SkipButton,
            },
        });
        _card.Margin = new Thickness(0, 6, 0, 8);
        _card.AttachedToVisualTree += (_, _) =>
        {
            _follows = VersionCheck.Shared;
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

    /// <summary>The check it follows while it is on screen.</summary>
    private VersionCheck? _follows;

    /// <summary>The card.</summary>
    private readonly Border _card;

    /// <summary>The card, to put in the page.</summary>
    public Control View => _card;

    /// <summary>The new version's page on GitHub.</summary>
    internal Uri GitHubPage { get; private set; } = new(ReleaseFile.Releases);

    /// <summary>Which version is out, and which one this is.</summary>
    internal TextBlock Message { get; } = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold };

    /// <summary>Opens the new version's page on GitHub.</summary>
    internal Button GitHubButton { get; } = Row(new Button { Content = "GitHub" }.Classed("primary"));

    /// <summary>Opens the editor's files on Nexus Mods.</summary>
    internal Button NexusButton { get; } = Row(new Button { Content = "Nexus Mods" });

    /// <summary>Opens the plugin on Thunderstore.</summary>
    internal Button ThunderstoreButton { get; } = Row(new Button { Content = "Thunderstore" });

    /// <summary>Opens the plugin on Hexium.</summary>
    internal Button HexiumButton { get; } = Row(new Button { Content = "Hexium" });

    /// <summary>Hides the card until the version after this one.</summary>
    internal Button SkipButton { get; } = new Button { Content = Lang.T("newVersion.label.skip"), FontSize = 12 }.Classed("ghost");

    /// <summary>A button of a row, with room around it for when the row wraps.</summary>
    /// <param name="button">The button.</param>
    private static Button Row(Button button)
    {
        button.Margin = new Thickness(0, 2, 8, 2);
        return button;
    }

    /// <summary>Shows how things are now.</summary>
    internal void Refresh()
    {
        var check = VersionCheck.Shared;
        _card.IsVisible = check.Newer != null;
        if (check.Newer is { } newer)
        {
            Message.Text = Lang.T("newVersion.msg.editor", newer, check.Current);
            GitHubPage = new Uri($"{ReleaseFile.Releases}/tag/v{newer}");
        }
    }
}
