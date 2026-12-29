using Avalonia.Controls;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The saved servers' passwords and tokens, in the system's password store: read when a server is connected to or
/// edited, kept when it is remembered, moved there out of an older servers.cfg. The store may wait for the user to
/// unlock it: the page stays usable meanwhile, and says what is going on.
/// </summary>
public sealed partial class StartPage
{
    /// <summary>Whether this computer has a password store; taken for granted until it is known.</summary>
    private bool _hasStore = true;

    /// <summary>The servers whose saved password or token could not be read: their rows have boxes to type it.</summary>
    private readonly HashSet<string> _unread = [];

    /// <summary>Why passwords are still in servers.cfg, once moving them was tried.</summary>
    private string _whyPlain = "";

    /// <summary>The saved password and token being read into a form; Connect waits for them.</summary>
    private Task _filling = Task.CompletedTask;

    /// <summary>Above the saved servers: the secrets being moved to the password store, or those still in servers.cfg.</summary>
    internal TextBlock StoreNote { get; } = Warning("");

    /// <summary>In each form, under Save password: this computer has no password store.</summary>
    internal TextBlock[] NoStoreNotes { get; } = [Warning(Lang.T("start.hint.noStore")), Warning(Lang.T("start.hint.noStore"))];

    /// <summary>The look for the password store, and the move there of what servers.cfg still holds (the tests wait for it).</summary>
    internal Task SecretsMoved { get; private set; } = Task.CompletedTask;

    /// <summary>Tells the user something they must know before going on (the window's dialog).</summary>
    internal Func<string, Task> Tell { get; set; } = _ => Task.CompletedTask;

    /// <summary>A line in the colour of warnings, hidden while it has nothing to say.</summary>
    private static TextBlock Warning(string text) => new() { Text = text, Foreground = Ui.Warn, TextWrapping = TextWrapping.Wrap, FontSize = 12, IsVisible = false };

    /// <summary>
    /// Looks for the password store, then moves there the passwords and tokens servers.cfg still holds (saved by an
    /// older editor, or written by hand).
    /// </summary>
    private async Task MoveSecrets()
    {
        SSave.IsCheckedChanged += (_, _) => ShowStore();
        FSave.IsCheckedChanged += (_, _) => ShowStore();
        _hasStore = await SecretKeeper.Exists();
        ShowStore();
        try
        {
            if (ServerConfig.InPlainText() == 0)
            {
                return;
            }
            if (_hasStore)
            {
                Note(Lang.T("start.msg.movingSecrets"));
            }
            SecretAnswer moved = await ServerConfig.MoveSecrets();
            _whyPlain = moved.Why.Shown;
            NotePlain(ServerConfig.InPlainText());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "moving the saved passwords out of servers.cfg (they stay there)");
            Note(Lang.T("start.error.serversFile", ex.Message));
        }
    }

    /// <summary>
    /// Save password can be ticked only where there is a password store; one ticked for a password already in
    /// servers.cfg can be unticked.
    /// </summary>
    private void ShowStore()
    {
        foreach (var save in new[] { SSave, FSave })
        {
            save.IsEnabled = _hasStore || save.IsChecked == true;
        }
        foreach (var note in NoStoreNotes)
        {
            note.IsVisible = !_hasStore;
        }
    }

    /// <summary>Says how many passwords and tokens are still in servers.cfg, and why; nothing when none is.</summary>
    /// <param name="plain">How many.</param>
    private void NotePlain(int plain) => Note(plain == 0 ? "" : Lang.T("start.hint.plainLeft", plain, _whyPlain));

    /// <summary>Says something above the saved servers.</summary>
    private void Note(string text)
    {
        StoreNote.Text = text;
        StoreNote.IsVisible = text.Length > 0;
    }

    /// <summary>Whether a saved server's row has a box for the password: none saved (nor a key), or it could not be read.</summary>
    private bool AsksPassword(ServerConfig.Server s) => s.PasswordKept ? _unread.Contains(s.Id) : s.Password == null && s.KeyFile == null;

    /// <summary>Whether a saved server's row has a box for the token: none saved, or it could not be read.</summary>
    private bool AsksToken(ServerConfig.Server s) => s.TokenKept ? _unread.Contains(s.Id) : s.Token == null;

    /// <summary>
    /// What to log in to a saved server with: what was typed in its row, else what was saved. When the password store
    /// does not give it, the row gets boxes to type it.
    /// </summary>
    /// <param name="s">The saved server.</param>
    /// <param name="password">The password typed, if any.</param>
    /// <param name="token">The token typed, if any.</param>
    /// <param name="error">The line for progress and errors.</param>
    /// <returns>The password and the token, or null when one is missing (said on the line).</returns>
    private async Task<(string? Password, string? Token)?> ReadLogin(ServerConfig.Server s, string? password, string? token, TextBlock error)
    {
        bool readPassword = string.IsNullOrEmpty(password), readToken = string.IsNullOrEmpty(token);
        if (readPassword && s is { PasswordKept: true, Password: null } || readToken && s is { TokenKept: true, Token: null })
        {
            error.Text = Lang.T("start.msg.readingSecret");
        }
        SecretAnswer read = await ServerConfig.ReadSecrets(s, readPassword, readToken);
        // A key file logs in without the password saved beside it.
        if (readPassword && s is { PasswordKept: true, Password: null, KeyFile: null } || readToken && s is { TokenKept: true, Token: null })
        {
            _unread.Add(s.Id);
            if (error == _homeError)
            {
                error.Text = Lang.T("start.error.secretAtHome", read.Why.Shown);
            }
            else
            {
                FillServers();
                error.Text = Lang.T("start.error.typeSecret", read.Why.Shown);
            }
            return null;
        }
        _unread.Remove(s.Id);
        return (readPassword ? s.Password : password, readToken ? s.Token : token);
    }

    /// <summary>Connects to a saved server edited live, with what was typed in its row and what was saved.</summary>
    /// <param name="s">The saved server.</param>
    /// <param name="password">The password typed, if any.</param>
    /// <param name="token">The token typed, if any.</param>
    /// <param name="passphrase">Its key's passphrase, if any.</param>
    /// <param name="error">The line for progress and errors.</param>
    private async Task ConnectSaved(ServerConfig.Server s, string? password, string? token, string? passphrase, TextBlock error)
    {
        if (_connecting)
        {
            return;
        }
        _connecting = true;
        try
        {
            if (await ReadLogin(s, password, token, error) is var (savedPassword, savedToken))
            {
                await ConnectOnce(new Tunnel.Request(s.Host, s.SshPort, s.User, savedPassword, s.KeyFile, string.IsNullOrEmpty(passphrase) ? null : passphrase, savedToken, null,
                    s.HasPassword, s.Name, s.GameFolder), error, Lang.T("start.msg.connectingTo", s.Name));
            }
        }
        finally
        {
            _connecting = false;
        }
    }

    /// <summary>
    /// Reads a saved server's password and token into the form it is edited in, as long as the form is still that
    /// server's.
    /// </summary>
    /// <param name="s">The saved server.</param>
    /// <param name="line">The form's line for progress and errors.</param>
    /// <param name="after">What the line says once done.</param>
    /// <param name="host">The form's address.</param>
    /// <param name="user">The form's account.</param>
    /// <param name="password">The form's password.</param>
    /// <param name="token">The form's token, if it has one.</param>
    private static async Task FillSecrets(ServerConfig.Server s, TextBlock line, string after, TextBox host, TextBox user, TextBox password, TextBox? token)
    {
        line.Text = Lang.T("start.msg.readingSecret");
        SecretAnswer read = await ServerConfig.ReadSecrets(s, token: token != null);
        if ((host.Text, user.Text) != (s.Host, s.User))
        {
            return;
        }
        // Not over what was typed meanwhile.
        foreach (var (box, saved) in new[] { (password, s.Password), (token, s.Token) })
        {
            if (box != null && string.IsNullOrEmpty(box.Text))
            {
                box.Text = saved;
            }
        }
        line.Text = read.Trouble == null ? after : $"{read.Why.Shown} {after}".TrimEnd();
    }

    /// <summary>Remembers a server that was connected to; what could not be saved is told before going on.</summary>
    /// <param name="server">The server.</param>
    /// <param name="error">The line for progress.</param>
    private async Task Remember(ServerConfig.Server server, TextBlock error)
    {
        bool forgets = server is { Password: null, PasswordKept: false };
        error.Text = _hasStore ? Lang.T("start.msg.keepingSecret") : error.Text;
        string? problem = null;
        try
        {
            SecretAnswer kept = await ServerConfig.Remember(server);
            _unread.Remove(server.Id);
            // With no store at all, the forms say so all along.
            if (kept.Trouble is not (null or SecretTrouble.NoStore))
            {
                problem = Lang.T(forgets && server.PasswordKept ? "start.error.notForgotten" : "start.msg.notSaved", server.Name, kept.Why.Shown);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "remembering a server (connected all the same)");
            problem = Lang.T("start.error.serversFile", ex.Message);
        }
        if (problem != null)
        {
            await Tell(problem);
        }
    }

    /// <summary>Forgets a saved server, once the user agrees; it stays when its secrets could not be removed.</summary>
    /// <param name="s">The saved server.</param>
    private async Task ForgetServer(ServerConfig.Server s)
    {
        if (!await Confirm(Lang.T("start.ask.forget.text", s.Name)))
        {
            return;
        }
        string problem;
        try
        {
            SecretAnswer gone = await ServerConfig.Forget(s.Id);
            problem = gone.Trouble == null ? "" : Lang.T("start.error.notForgotten", s.Name, gone.Why.Shown);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "forgetting a saved server");
            problem = Lang.T("start.error.serversFile", ex.Message);
        }
        FillServers();
        _savedError.Text = problem;
    }
}
