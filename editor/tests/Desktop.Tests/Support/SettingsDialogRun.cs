using Avalonia.Controls;
using Avalonia.LogicalTree;
using TerrainEditor.App;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Settings window tests' setup: a temporary folder for the folders the window is given, a shown owner window, and
/// the window's boxes and buttons found.
/// </summary>
internal static class SettingsDialogRun
{
    /// <summary>
    /// A temporary folder for the folders the Settings window is given; deleted when disposed. How many copies of a world
    /// are kept, which saving the settings sets for the whole editor, is then put back as it was: the next tests make none.
    /// </summary>
    internal sealed class Temp : IDisposable
    {
        private readonly int _backups = SaveBackups.Kept;

        public string Root { get; } = Path.Combine(Path.GetTempPath(), "vwe-settings-ui-" + Guid.NewGuid().ToString("N")[..8]);

        /// <summary>
        /// A new folder of this name in the temporary folder.
        /// </summary>
        public string Dir(string name)
        {
            string d = Path.Combine(Root, name);
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>
        /// A folder that looks like the game's (valheim_Data/StreamingAssets/SoftRef/Bundles).
        /// </summary>
        public string Game()
        {
            string g = Dir("Valheim");
            Directory.CreateDirectory(Path.Combine(g, "valheim_Data", "StreamingAssets", "SoftRef", "Bundles"));
            return g;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            SaveBackups.Kept = _backups;
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, true);
            }
        }
    }

    /// <summary>
    /// A shown 900 × 700 window to own the Settings window.
    /// </summary>
    internal static Window Owner()
    {
        var w = new Window { Width = 900, Height = 700 };
        w.Show();
        return w;
    }

    /// <summary>
    /// The folders' boxes (not Claude's port and command, nor the history's steps and the backups kept).
    /// </summary>
    internal static List<TextBox> Boxes(Window d) => [.. d.GetLogicalDescendants().OfType<TextBox>().Where(b => b.Name?.StartsWith("Claude", StringComparison.Ordinal) != true && b.Name is not ("HistorySteps" or "BackupsKept"))];

    /// <summary>
    /// The text box with this name.
    /// </summary>
    internal static TextBox Named(Window d, string name) => d.GetLogicalDescendants().OfType<TextBox>().Single(b => b.Name == name);

    /// <summary>
    /// The buttons with this label.
    /// </summary>
    internal static List<Button> Buttons(Window d, string label) => [.. d.GetLogicalDescendants().OfType<Button>().Where(b => b.Content as string == label)];

    /// <summary>
    /// Every text block's text in the window, joined with " | ".
    /// </summary>
    internal static string Texts(Window d) => string.Join(" | ", d.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text));
}
