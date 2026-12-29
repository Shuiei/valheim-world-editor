using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Sftp;
using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>
/// A server's files over SFTP, with SSH.NET: logs in as the tunnel does (password or key, a changed host key refused)
/// but asks for the file transfer alone, so an account without a shell (a game host's panel) is enough.
/// </summary>
internal sealed class SftpFiles : IRemoteFiles
{
    /// <summary>The connection.</summary>
    private readonly SftpClient _client;

    /// <summary>The key files read, closed with the connection.</summary>
    private readonly List<PrivateKeyFile> _keys;

    /// <summary>Takes a connection just made.</summary>
    internal SftpFiles(SftpClient client, List<PrivateKeyFile> keys, string? identity)
    {
        _client = client;
        _keys = keys;
        Identity = identity;
    }

    /// <inheritdoc/>
    public string? Identity { get; }

    /// <inheritdoc/>
    public string Home => _client.WorkingDirectory;

    /// <summary>Connects and logs in.</summary>
    /// <param name="r">The server and how to log in.</param>
    /// <param name="identity">The host key it must have (null: the saved servers', else the one it shows is taken).</param>
    /// <exception cref="RemoteException">Not connected: why, for the player.</exception>
    internal static SftpFiles Connect(Tunnel.Request r, string? identity)
    {
        var keys = new List<PrivateKeyFile>();
        SftpClient? client = null;
        try
        {
            var (login, error) = SshLogin.Make(r, keys);
            if (login == null)
            {
                throw new RemoteException(Said.Raw(error ?? "")) { Lost = true };
            }
            // A server that stops answering ends the call it leaves waiting, not the editor.
            client = new SftpClient(login.Info) { OperationTimeout = TimeSpan.FromSeconds(45), KeepAliveInterval = TimeSpan.FromSeconds(15) };
            var hostKey = new TunnelHostKey(identity ?? login.SameServer.FirstOrDefault()?.HostKey);
            hostKey.Attach(client);
            try
            {
                client.Connect();
            }
            catch (Exception ex)
            {
                Log.Caught(ex, "connecting to the server for its files (SFTP)");
                throw new RemoteException(Said.Raw(hostKey.ConnectFailure(ex, login.Host, login.Port, login.SameServer)), ex) { Lost = true };
            }
            return new SftpFiles(client, keys, hostKey.Seen);
        }
        catch
        {
            client?.Dispose();
            keys.ForEach(k => k.Dispose());
            throw;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<RemoteEntry> List(string folder) => Ask(() =>
        (IReadOnlyList<RemoteEntry>)[.. _client.ListDirectory(folder).Where(f => f.Name is not ("." or ".."))
            .Select(f => new RemoteEntry(f.Name, KindOf(f.Attributes), f.Attributes.Size, f.Attributes.LastWriteTimeUtc))]);

    /// <summary>What an entry is; one the server says nothing of is a file.</summary>
    private static RemoteKind KindOf(SftpFileAttributes a) =>
        a.IsDirectory ? RemoteKind.Folder
        : a.IsSymbolicLink || a.IsSocket || a.IsNamedPipe || a.IsBlockDevice || a.IsCharacterDevice ? RemoteKind.Other
        : RemoteKind.File;

    /// <inheritdoc/>
    public void Read(string path, Stream target) => Ask(() => { _client.DownloadFile(path, target); return true; });

    /// <inheritdoc/>
    public void Write(string path, Stream source) => Ask(() => { _client.UploadFile(source, path, canOverride: true); return true; });

    /// <inheritdoc/>
    public void Rename(string path, string newPath) => Ask(() => { _client.RenameFile(path, newPath); return true; });

    /// <inheritdoc/>
    public void Delete(string path) => Ask(() => { _client.DeleteFile(path); return true; });

    /// <summary>Asks the server something, its refusals and a lost connection said for the player.</summary>
    private T Ask<T>(Func<T> what)
    {
        try
        {
            return what();
        }
        catch (SftpPermissionDeniedException ex)
        {
            throw new RemoteException(Said.Of("remote.error.denied", ex.Message), ex);
        }
        catch (SftpPathNotFoundException ex)
        {
            throw new RemoteException(Said.Of("remote.error.missing", ex.Message), ex);
        }
        catch (Exception ex) when (ex is SshConnectionException or SshOperationTimeoutException or System.Net.Sockets.SocketException or ObjectDisposedException
            || (ex is SshException && !_client.IsConnected))
        {
            throw new RemoteException(Said.Of("remote.error.lost", ex.Message), ex) { Lost = true };
        }
        catch (SshException ex)
        {
            throw new RemoteException(Said.Of("remote.error.failed", ex.Message), ex);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            _client.Dispose();
        }
        catch (Exception ex) when (ex is SshException or System.Net.Sockets.SocketException or ObjectDisposedException)
        {
            Log.CaughtBrief(ex, "closing the connection to the server's files (dropped anyway)");
        }
        _keys.ForEach(k => k.Dispose());
    }
}
