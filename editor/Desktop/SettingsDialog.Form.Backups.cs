using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public static partial class SettingsDialog
{
    internal sealed partial class Form
    {
        /// <summary>The most copies that can be asked for: each is a whole world.</summary>
        private const int MostBackups = 99;

        private CheckBox _backups = null!;
        private TextBox _backupsKept = null!;

        /// <summary>
        /// Builds the Backups section: whether a world's folder is copied before its first save of a session, and how many
        /// copies are kept for each world.
        /// </summary>
        private StackPanel BuildBackups()
        {
            _backups = new CheckBox { Name = "BackupBeforeSave", Content = Lang.T("settings.backupsOn"), IsChecked = _settings.BackupBeforeSave }.Tip("settings.backupsOn");
            _backupsKept = new TextBox
            {
                Name = "BackupsKept",
                Text = Math.Max(1, _settings.BackupsKept).ToString(CultureInfo.InvariantCulture),
                Width = 60,
                IsEnabled = _settings.BackupBeforeSave,
            }.Tip("settings.backupsKept");
            _backups.IsCheckedChanged += (_, _) => _backupsKept.IsEnabled = _backups.IsChecked == true;
            var help = Ui.HelpButton(() => HelpTopics.Backups);
            // Level with the heading, whose room is above it.
            help.VerticalAlignment = VerticalAlignment.Bottom;
            return new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { H2(Lang.T("settings.backups")), help } },
                    _backups,
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = Lang.T("settings.backupsKeptLabel"), VerticalAlignment = VerticalAlignment.Center }, _backupsKept } },
                    Hint(Lang.T("settings.backupsHint")),
                },
            };
        }

        /// <summary>The number of copies typed; null when it is not a whole number from 1 to 99.</summary>
        private int? ReadBackupsKept() =>
            int.TryParse(_backupsKept.Text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int kept) && kept is >= 1 and <= MostBackups ? kept : null;
    }
}
