using Renci.SshNet;

namespace TerrainEditor.App;

/// <summary>
/// What logging in to a server over SSH needs, for the tunnel and for a server reached by files only (SFTP): the
/// address and account checked, the ways to log in, and the server's identity as known from the saved servers.
/// </summary>
/// <param name="Info">How to connect and log in.</param>
/// <param name="Host">The server's address.</param>
/// <param name="Port">The SSH port.</param>
/// <param name="User">The account.</param>
/// <param name="Servers">Every saved server.</param>
/// <param name="SameServer">The saved entries for this address and port that hold a host key.</param>
internal sealed record SshLogin(ConnectionInfo Info, string Host, int Port, string User, List<ServerConfig.Server> Servers, List<ServerConfig.Server> SameServer)
{
    /// <summary>
    /// Checks what the player entered, reads the keys and the saved servers. The address, account and secrets are kept
    /// out of the log from here on, whatever fails.
    /// </summary>
    /// <param name="r">What the player entered.</param>
    /// <param name="keys">Where the key files read are kept, for the caller to close.</param>
    /// <returns>The login, or the message for the player.</returns>
    internal static (SshLogin? Login, string? Error) Make(Tunnel.Request r, List<PrivateKeyFile> keys)
    {
        var (host, user) = TunnelTarget.Split(r);
        int port = r.Port > 0 ? r.Port : 22;
        // None of these goes in the log, whatever fails from here on.
        Log.Private(host, user, r.Name, r.KeyPath, r.GameFolder);
        Log.Secret(r.Password, r.Passphrase, r.Token);
        if (TunnelTarget.Problem(r, host, user, port) is { } problem)
        {
            return (null, problem);
        }
        var (methods, authError) = TunnelAuthentication.Methods(r, user, keys);
        if (authError != null)
        {
            return (null, authError);
        }
        // The server's key as known for this address and port, whatever the account (logging in as
        // another user is still the same server: a different key there is refused too). Not read: no connection, as
        // the key it holds could not be checked.
        List<ServerConfig.Server> saved;
        try
        {
            saved = ServerConfig.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "reading servers.cfg before connecting (not connected)");
            return (null, $"The saved servers could not be read ({ex.Message}): {ServerConfig.FilePath}.");
        }
        var info = new ConnectionInfo(host, port, user, [.. methods]) { Timeout = TimeSpan.FromSeconds(12) };
        return (new SshLogin(info, host, port, user, saved, TunnelHostKey.SameServerEntries(saved, host, port)), null);
    }
}
