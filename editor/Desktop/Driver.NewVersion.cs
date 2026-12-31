using System.Security.Cryptography;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>The commands about a newer version of the editor: told of, and put in place from a folder.</summary>
public static partial class Driver
{
    /// <summary>The 'newversion' command (see the class summary).</summary>
    /// <param name="call">The command as given.</param>
    private static async Task<string> CmdNewVersion(Call call)
    {
        if (call.Args is not [var latest, ..])
        {
            throw new ArgumentException("newversion <version> [folder]");
        }
        var version = Version.Parse(latest);
        VersionCheck.Shared = new VersionCheck(BuildInfo.Version, _ => Task.FromResult(version)) { Settings = call.W.Settings, Update = FromFolder(string.Join(' ', call.Args.Skip(1))) };
        call.W.ShowNewStart();
        await call.W.LookForNewVersion();
        return State(call.W);
    }

    /// <summary>The 'update' command (see the class summary).</summary>
    /// <param name="call">The command as given.</param>
    private static async Task<string> CmdUpdate(Call call)
    {
        await Task.Run(() => FromFolder(string.Join(' ', call.Args)).Install(BuildInfo.Version, null, CancellationToken.None));
        return $"updated {BuildInfo.Version}";
    }

    /// <summary>An update of this editor whose packages are in a folder instead of on GitHub.</summary>
    /// <param name="folder">The folder.</param>
    private static EditorUpdate FromFolder(string folder) => new(AppContext.BaseDirectory,
        async (version, name, cancel) =>
        {
            await using var package = File.OpenRead(Path.Combine(folder, name));
            return new ReleaseFile(version, name, package.Length, Convert.ToHexStringLower(await SHA256.HashDataAsync(package, cancel)));
        },
        (file, to, progress, _) =>
        {
            File.Copy(Path.Combine(folder, file.Name), to);
            progress?.Report(file.Size);
            return Task.CompletedTask;
        });
}
