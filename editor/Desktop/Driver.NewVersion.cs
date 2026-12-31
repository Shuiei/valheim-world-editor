namespace TerrainEditor.Desktop;

/// <summary>The command that shows the start page as it is once a newer version of the editor is out.</summary>
public static partial class Driver
{
    /// <summary>The 'newversion' command (see the class summary).</summary>
    /// <param name="call">The command as given.</param>
    private static async Task<string> CmdNewVersion(Call call)
    {
        if (call.Args is not [var latest])
        {
            throw new ArgumentException("newversion <version>");
        }
        var version = Version.Parse(latest);
        VersionCheck.Shared = new VersionCheck(BuildInfo.Version, _ => Task.FromResult(version)) { Settings = call.W.Settings };
        call.W.ShowNewStart();
        await VersionCheck.Shared.Look();
        return State(call.W);
    }
}
