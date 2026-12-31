namespace TerrainEditor.App;

/// <summary>
/// The folders kept beside the program (addons, lang): next to its file, and on macOS next to the app, since the
/// program's own folder (…/ValheimWorldEditor.app/Contents/MacOS) is inside its signed bundle.
/// </summary>
internal static class BesideProgram
{
    /// <summary>
    /// The places a folder kept beside the program can be: next to the program first; on macOS then next to the app,
    /// the last being where a new one is made.
    /// </summary>
    /// <param name="program">The folder the program is in.</param>
    /// <param name="name">The folder's name ("addons").</param>
    internal static List<string> Folders(string program, string name)
    {
        var dir = new DirectoryInfo(Path.GetFullPath(program));
        var folders = new List<string> { Path.Combine(dir.FullName, name) };
        if (dir is { Name: "MacOS", Parent: { Name: "Contents", Parent: { Parent: { } holder } app } } && app.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
        {
            folders.Add(Path.Combine(holder.FullName, name));
        }
        return folders;
    }
}
