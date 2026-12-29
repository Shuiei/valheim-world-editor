using Renci.SshNet;

namespace TerrainEditor.App;

public static partial class Tunnel
{
    /// <inheritdoc cref="Start"/>
    /// <param name="r">What the player entered.</param>
    /// <param name="keys">Where the key files read are kept, for the caller to close.</param>
    private static async Task<Result> StartOnce(Request r, List<PrivateKeyFile> keys)
    {
        Close();
        int closes;
        lock (Sync)
        {
            closes = _closes;
        }
        var (login, loginError) = SshLogin.Make(r, keys);
        if (login == null)
        {
            return Fail(loginError ?? "The tunnel could not be opened.");
        }
        var (info, host, port, user, savedServers, sameServer) = login;
        var client = new SshClient(info) { KeepAliveInterval = TimeSpan.FromSeconds(30) };
        string id = $"{user}@{host}:{port}";
        ServerConfig.Server? saved = savedServers.FirstOrDefault(s => s.WorldFolder == null && s.Id == id);
        // The saved token, when none was typed: from the password store, which may ask the user to unlock it.
        if (saved != null && string.IsNullOrWhiteSpace(r.Token) && await ServerConfig.ReadSecrets(saved, password: false).ConfigureAwait(false) is { Trouble: not null } unread)
        {
            client.Dispose();
            return Fail(unread.Why.Shown);
        }
        var hostKey = new TunnelHostKey(saved?.HostKey ?? sameServer.FirstOrDefault()?.HostKey);
        hostKey.Attach(client);
        try
        {
            await Task.Run(client.Connect).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Caught(ex, "connecting to the server over SSH");
            client.Dispose();
            return Fail(hostKey.ConnectFailure(ex, host, port, sameServer));
        }
        // Connected: whatever fails from here on (the server's answer, the local port taken meanwhile) closes the
        // connection again and is said, rather than leaving it open and the start page waiting.
        var (opened, openError) = await OpenForward(r, client, saved, closes).ConfigureAwait(false);
        if (openError != null || opened is null)
        {
            return Fail(openError ?? "The tunnel could not be opened.");
        }
        return new Result(opened.LocalPort, opened.Token, null, hostKey.Seen, TunnelSavedServer.Build(r, saved, host, port, user, hostKey.Seen, opened));
    }
}
