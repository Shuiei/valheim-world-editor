using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// A server reached by files only (SFTP): most rented servers give a panel and access to the files, no way in for live
/// editing. The form finds the worlds there; opening one downloads it, and each save is uploaded.
/// </summary>
public sealed partial class StartPage
{
    /// <summary>The form's name for the server (optional).</summary>
    internal TextBox FName { get; } = new() { PlaceholderText = Lang.T("start.hint.name") };
    /// <summary>The server's address.</summary>
    internal TextBox FHost { get; } = new() { PlaceholderText = Lang.T("start.hint.filesHost") };
    /// <summary>The SFTP port (panels often have 2022).</summary>
    internal NumericUpDown FPort { get; } = new() { Value = 22, Minimum = 1, Maximum = 65535, FormatString = "0" };
    /// <summary>The SFTP account.</summary>
    internal TextBox FUser { get; } = new() { PlaceholderText = Lang.T("start.hint.filesUser") };
    /// <summary>Its password (or a key file instead).</summary>
    internal TextBox FPass { get; } = new() { PasswordChar = '•', PlaceholderText = Lang.T("start.hint.password") };
    /// <summary>The key file (optional).</summary>
    internal TextBox FKey { get; } = new() { PlaceholderText = Lang.T("start.hint.keyFile") };
    /// <summary>The key file's passphrase (never saved).</summary>
    internal TextBox FPhrase { get; } = new() { PasswordChar = '•' };
    /// <summary>The world's folder on the server; empty: the editor looks for the worlds.</summary>
    internal TextBox FFolder { get; } = new() { PlaceholderText = Lang.T("start.hint.filesFolder") };
    /// <summary>Save the password with the server.</summary>
    internal CheckBox FSave { get; } = new() { Content = Lang.T("start.label.savePassword") };
    /// <summary>The form's progress and errors.</summary>
    internal TextBlock FilesError { get; } = Err();
    /// <summary>The worlds found on the server, to choose from: how many, then a card each.</summary>
    internal StackPanel FoundWorlds { get; } = new() { Spacing = 6 };
    /// <summary>The form, folded.</summary>
    internal Expander FilesForm { get; } = new() { Header = new TextBlock { Text = Lang.T("start.label.filesServer"), FontWeight = FontWeight.SemiBold }, HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>Whether the form is on the page and open: F1 then helps with it.</summary>
    internal bool FilesFormShown => ServerPanel.IsVisible && FilesForm.IsExpanded;

    /// <summary>Builds the form for a server reached by files only, under the one for live servers.</summary>
    private void BuildFilesForm()
    {
        Control Field(string label, Control box)
        {
            var l = new TextBlock { Text = label, FontSize = 12, Foreground = Muted };
            Tips.Label(l, box);
            return new StackPanel { Spacing = 3, Children = { l, box } };
        }
        Control Two(Control a, Control b, string cols = "*,*") => new Grid { ColumnDefinitions = new ColumnDefinitions(cols), ColumnSpacing = 10, Children = { a, Ui.Col(b, 1) } };
        FName.Tip("start.name");
        FHost.Tip("start.filesHost");
        FPort.Tip("start.filesPort");
        FUser.Tip("start.filesUser");
        FPass.Tip("start.password");
        FKey.Tip("start.keyFile");
        FPhrase.Tip("start.passphrase");
        FFolder.Tip("start.filesFolder");
        FSave.Tip("start.savePassword");
        var keyBrowse = new Button { Content = Lang.T("common.browse"), VerticalAlignment = VerticalAlignment.Bottom }.Tip("start.browse");
        keyBrowse.Click += async (_, _) => { if (await PickFile(Lang.T("start.pickKey")) is string p) { FKey.Text = p; } };
        var find = new Button { Content = Lang.T("start.label.findWorlds"), HorizontalAlignment = HorizontalAlignment.Right }.Classed("primary").Tip("start.findWorlds");
        find.Click += async (_, _) => await FindRemoteWorlds();
        FilesForm.Content = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 0),
            Children =
            {
                new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Children = { Hint(Lang.T("start.hint.files")), Ui.Col(Ui.HelpButton(() => HelpTopics.RentedServer), 1) } },
                Field(Lang.T("dialog.label.name"), FName),
                Two(Field(Lang.T("start.label.host"), FHost), Field(Lang.T("start.label.sftpPort"), FPort), "*,110"),
                Two(Field(Lang.T("start.label.user"), FUser), Field(Lang.T("start.label.password"), FPass)),
                Two(Field(Lang.T("start.label.keyFile"), FKey), keyBrowse, "*,Auto"),
                Field(Lang.T("start.label.passphrase"), FPhrase),
                Field(Lang.T("start.label.worldFolder"), FFolder),
                new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { FSave, Ui.Col(find, 1) } },
                NoStoreNotes[1],
                FilesError,
                FoundWorlds,
                Hint(Lang.T("start.hint.stopServer")),
            },
        };
        ServerPanel.Children.Add(Card(FilesForm));
    }

    /// <summary>
    /// Logs in to the server the form describes and looks for its worlds: the only one is opened, several are listed to
    /// choose from.
    /// </summary>
    internal async Task FindRemoteWorlds()
    {
        await _filling;
        if (string.IsNullOrWhiteSpace(FHost.Text))
        {
            FilesError.Text = Lang.T("start.error.host");
            return;
        }
        var request = new Tunnel.Request(FHost.Text.Trim(), (int)(FPort.Value ?? 22), FUser.Text?.Trim() ?? "", string.IsNullOrEmpty(FPass.Text) ? null : FPass.Text, NullIfEmpty(FKey.Text), NullIfEmpty(FPhrase.Text), null, null,
            FSave.IsChecked == true, NullIfEmpty(FName.Text));
        string? folder = NullIfEmpty(FFolder.Text);
        FoundWorlds.Children.Clear();
        await OnServer(FilesError, Lang.T("start.msg.connectingTo", request.Host), async () =>
        {
            var (worlds, identity) = await Task.Run(() => LookForWorlds(request, folder));
            if (worlds.Count == 1)
            {
                await OpenRemote(request, worlds[0].Path, identity, FilesError);
                return;
            }
            FilesError.Text = worlds.Count == 0 ? Lang.T("start.error.noRemoteWorld") : "";
            if (worlds.Count > 0)
            {
                FoundWorlds.Children.Add(Hint(Lang.T("start.msg.chooseWorld", worlds.Count)));
            }
            foreach (var w in worlds)
            {
                FoundWorlds.Children.Add(FoundRow(w, request, identity));
            }
        });
    }

    /// <summary>The worlds on a server, and the host key it showed.</summary>
    private (List<RemoteFolders.Found> Worlds, string? Identity) LookForWorlds(Tunnel.Request request, string? folder)
    {
        using var files = ConnectFiles(request, null);
        return (RemoteFolders.Find(files, folder), files.Identity);
    }

    /// <summary>A world found on the server, to open.</summary>
    private Border FoundRow(RemoteFolders.Found w, Tunnel.Request request, string? identity)
    {
        var open = new Button { Content = Lang.T("common.open"), VerticalAlignment = VerticalAlignment.Center }.Classed("primary").Tip("start.openRemote");
        open.Click += async (_, _) => await OnServer(FilesError, Lang.T("start.msg.connectingTo", request.Host), () => OpenRemote(request, w.Path, identity, FilesError));
        return Card(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 10,
            Children =
            {
                new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = w.Name, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = Lang.T("start.server.foundWorld", w.Path, w.Saved.ToLocalTime()), FontSize = 11, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis },
                    },
                },
                Ui.Col(open, 1),
            },
        });
    }

    /// <summary>
    /// Does something with a server, one at a time (<see cref="_connecting"/>), its progress and what goes wrong said on
    /// a line of the page.
    /// </summary>
    private async Task OnServer(TextBlock error, string what, Func<Task> work)
    {
        if (_connecting)
        {
            return;
        }
        _connecting = true;
        error.Text = what;
        try
        {
            await work();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "reaching a server's files");
            error.Text = ex.Message;
        }
        finally
        {
            _connecting = false;
        }
    }

    /// <summary>
    /// Opens a server's world: remembers the server, asks what to do with a save that never got there, then has the
    /// window download the world and open it.
    /// </summary>
    /// <param name="request">The server and how to log in.</param>
    /// <param name="folder">The world's folder there.</param>
    /// <param name="identity">The host key the server showed: every later connection must show the same.</param>
    /// <param name="error">The line for progress and errors.</param>
    private async Task OpenRemote(Tunnel.Request request, string folder, string? identity, TextBlock error)
    {
        var (host, user) = TunnelTarget.Split(request);
        var server = new ServerConfig.Server
        {
            Name = request.Name ?? "",
            Host = host,
            SshPort = request.Port,
            User = user,
            Password = request.SavePassword ? request.Password : null,
            // Saved before and not read now (a key file logged in without it): it stays.
            PasswordKept = request.SavePassword && request.Password == null,
            KeyFile = request.KeyPath,
            HostKey = identity,
            WorldFolder = folder,
        };
        // From here on the folder is kept out of the log like the rest.
        Log.Private(folder);
        await Remember(server, error);
        var remote = new RemoteWorld($"{user}@{host}:{request.Port}", folder, () => ConnectFiles(request, identity)) { Server = server.Name };
        var found = await Task.Run(remote.Look);
        bool goOn = found is { NotUploaded: true, Changed: false } && await Choose(Lang.T("remote.ask.goOn.text"), Lang.T("remote.ask.goOn.yes"), Lang.T("remote.ask.goOn.no"));
        error.Text = "";
        _settings.LastMode = "server";
        _settings.Save();
        remote.Progress = said => ShowProgress(said.Shown);
        OpenRequested?.Invoke(() => Task.Run(() =>
        {
            remote.Prepare(goOn);
            return WorldSession.OpenRemote(remote);
        }), Lang.T("start.msg.downloadingWorld"));
    }

    /// <summary>Opens a saved server's world, with what is not saved given.</summary>
    /// <param name="s">The saved server.</param>
    /// <param name="password">The password typed for it, if any.</param>
    /// <param name="passphrase">Its key file's passphrase, if it has one.</param>
    /// <param name="error">The line for progress and errors.</param>
    private Task OpenSaved(ServerConfig.Server s, string? password, string? passphrase, TextBlock error)
    {
        string connecting = Lang.T("start.msg.connectingTo", s.Name);
        return OnServer(error, connecting, async () =>
        {
            // It has no token to read.
            if (await ReadLogin(s, password, null, error) is not var (savedPassword, _))
            {
                return;
            }
            error.Text = connecting;
            var request = new Tunnel.Request(s.Host, s.SshPort, s.User, savedPassword, s.KeyFile, string.IsNullOrEmpty(passphrase) ? null : passphrase, null, null, s.HasPassword, s.Name);
            // The host key first: remembered with the server, or shown now for the first time.
            string? identity = s.HostKey ?? await Task.Run(() => { using var files = ConnectFiles(request, null); return files.Identity; });
            await OpenRemote(request, s.WorldFolder!, identity, error);
        });
    }

    /// <summary>A saved server reached by files only: Open (asking for what is not saved), edit and forget.</summary>
    private Border FilesRow(ServerConfig.Server s)
    {
        var pass = AsksPassword(s) ? new TextBox { PlaceholderText = Lang.T("start.label.password"), PasswordChar = '•', Width = 180 }.Tip("start.savedPassword") : null;
        var phrase = s.KeyFile != null ? new TextBox { PlaceholderText = Lang.T("start.hint.savedPassphrase"), PasswordChar = '•', Width = 180 }.Tip("start.savedPassphrase") : null;
        var go = new Button { Content = Lang.T("common.open") }.Classed("primary").Tip("start.openRemote");
        go.Click += async (_, _) => await OpenSaved(s, pass?.Text, phrase?.Text, _savedError);
        var edit = new Button { Content = Lang.T("start.label.edit"), Foreground = Muted }.Classed("ghost").Tip("start.savedEdit");
        edit.Click += (_, _) =>
        {
            FilesForm.IsExpanded = true;
            // All of the form is this server's: nothing typed for another one is sent here.
            (FName.Text, FHost.Text, FPort.Value, FUser.Text, FKey.Text, FFolder.Text) = (s.Name, s.Host, s.SshPort, s.User, s.KeyFile, s.WorldFolder);
            (FPass.Text, FPhrase.Text, FSave.IsChecked) = (null, null, s.HasPassword);
            FoundWorlds.Children.Clear();
            _filling = FillSecrets(s, FilesError, "", FHost, FUser, FPass, null);
        };
        var forget = new Button { Content = Lang.T("start.label.forget"), Foreground = Muted }.Classed("ghost").Tip("start.savedForget");
        forget.Click += async (_, _) => await ForgetServer(s);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new StackPanel
        {
            Width = 330,
            Children =
            {
                new TextBlock { Text = s.Name, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = Lang.T("start.server.files", s.WorldFolder, $"{s.User}@{s.Host}:{s.SshPort}"), FontSize = 11, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis },
            },
        });
        foreach (var c in new Control?[] { pass, phrase, go, edit, forget }.OfType<Control>())
        {
            row.Children.Add(c);
        }
        return Card(row);
    }
}
