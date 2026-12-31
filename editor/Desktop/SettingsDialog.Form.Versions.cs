using Avalonia.Controls;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public static partial class SettingsDialog
{
    internal sealed partial class Form
    {
        private CheckBox _versions = null!;

        /// <summary>
        /// Builds the New versions section: whether the editor asks at its start if a newer version of it is out. Hidden in a
        /// build that never asks.
        /// </summary>
        private StackPanel BuildVersions()
        {
            _versions = new CheckBox { Name = "CheckVersions", Content = Lang.T("settings.versionsOn"), IsChecked = _settings.CheckVersions }.Tip("settings.versionsOn");
            return new StackPanel
            {
                Spacing = 6,
                IsVisible = VersionCheck.Shared.Enabled,
                Children = { H2(Lang.T("settings.versions")), _versions, Hint(Lang.T("settings.versionsHint")) },
            };
        }
    }
}
