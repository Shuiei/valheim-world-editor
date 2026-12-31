namespace TerrainEditor.Desktop;

public sealed partial class MainWindow
{
    /// <summary>The newer version told of since the start: once each.</summary>
    private string? _versionTold;

    /// <summary>The pop-up about a newer version, while it is open (tests wait for it).</summary>
    internal Task NewVersionTold { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Asks whether a newer version of the editor is out, and tells of it over the start page; when something else is open
    /// by then, once the start page is back.
    /// </summary>
    internal async Task LookForNewVersion()
    {
        await VersionCheck.Shared.Look();
        NewVersionTold = TellNewVersion();
    }

    /// <summary>
    /// Tells of a newer version, once, when there is one and the start page is shown (nothing is open then); updated, the
    /// editor closes and the new version starts.
    /// </summary>
    private async Task TellNewVersion()
    {
        var check = VersionCheck.Shared;
        if (check.Newer is not { } newer || newer == _versionTold || !IsVisible || StartPage == null || _pages.Content != StartPage.View)
        {
            return;
        }
        _versionTold = newer;
        if (await NewVersionDialog.Show(this, check, newer, address => StartPage.OpenUrl(address)))
        {
            Program.StartAgain = check.Update;
            Close();
        }
    }
}
