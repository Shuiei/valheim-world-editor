namespace TerrainEditor.App;

/// <summary>
/// The saved servers' passwords and tokens: kept by the system's password store (<see cref="SecretKeeper"/>), read when
/// a server is connected to, and moved there out of a servers.cfg that still holds them.
/// </summary>
public static partial class ServerConfig
{
    /// <summary>
    /// One change of the servers at a time: the store may take a while (the user unlocks it), and the file is written
    /// after it. Reading the servers never waits for this.
    /// </summary>
    private static readonly SemaphoreSlim Changing = new(1, 1);

    /// <summary>
    /// The name a server's password or token is kept under: by what tells servers apart (<see cref="Server.Id"/>), so
    /// two accounts on one address have their own, and a new name for the server changes nothing.
    /// </summary>
    /// <param name="id">The server's <see cref="Server.Id"/>.</param>
    /// <param name="password">Its password, or its plugin's token.</param>
    internal static string SecretKey(string id, bool password) => SecretKeeper.Key($"{(password ? "password" : "plugin token")} of {id}");

    /// <summary>
    /// Adds or updates a server (matched by its <see cref="Server.Id"/>), most recent first. With no name it keeps the
    /// saved one's, else takes the host. Its password and token go in the password store; one the store cannot keep is
    /// not saved at all, never written in the file, unless the file held that very one already. No password: the one
    /// kept before is forgotten, unless the server still says it is kept (it was not read).
    /// </summary>
    /// <param name="server">The server; on return it says what was kept.</param>
    /// <returns>Done, or why a secret was not saved (the server is, all the same).</returns>
    /// <exception cref="ArgumentException">A value (other than the name) holds a line break.</exception>
    public static async Task<SecretAnswer> Remember(Server server)
    {
        // Refused before anything is kept.
        ServerConfigFile.Format([server]);
        await Changing.WaitAsync().ConfigureAwait(false);
        try
        {
            Server? old = Load().FirstOrDefault(s => s.Id == server.Id);
            (server.Password, server.PasswordKept, SecretAnswer password) =
                await Put(SecretKey(server.Id, password: true), server.Password, server.PasswordKept, old?.Password, old?.PasswordKept == true).ConfigureAwait(false);
            (server.Token, server.TokenKept, SecretAnswer token) =
                await Put(SecretKey(server.Id, password: false), server.Token, server.TokenKept, old?.Token, old?.TokenKept == true).ConfigureAwait(false);
            lock (Lock)
            {
                List<Server> list = Load();
                if (list.Find(s => s.Id == server.Id) is { } before)
                {
                    list.Remove(before);
                    if (string.IsNullOrEmpty(server.Name))
                    {
                        server.Name = before.Name;
                    }
                }
                if (string.IsNullOrEmpty(server.Name))
                {
                    server.Name = server.Host;
                }
                list.Insert(0, server);
                Write(list);
            }
            return password.Trouble != null ? password : token;
        }
        finally
        {
            Changing.Release();
        }
    }

    /// <summary>
    /// Removes the saved server with this <see cref="Server.Id"/>, its password and token from the password store first.
    /// When the store has them and does not let go of them, the server stays, so that it can be tried again; with no
    /// store there is nothing left to remove.
    /// </summary>
    /// <param name="id">The server's <see cref="Server.Id"/>.</param>
    /// <returns>Done, or why the server stays.</returns>
    public static async Task<SecretAnswer> Forget(string id)
    {
        await Changing.WaitAsync().ConfigureAwait(false);
        try
        {
            Server? server = Load().Find(s => s.Id == id);
            foreach (bool password in new[] { true, false })
            {
                // Asked for one the file does not mark too: an older editor drops the marks when it writes the file.
                SecretAnswer answer = await SecretKeeper.Forget(SecretKey(id, password)).ConfigureAwait(false);
                if (answer.Trouble is null or SecretTrouble.NoStore)
                {
                    continue;
                }
                if (server is { PasswordKept: true } or { TokenKept: true })
                {
                    return answer;
                }
                break;
            }
            lock (Lock)
            {
                Write([.. Load().Where(s => s.Id != id)]);
            }
            return SecretAnswer.Done;
        }
        finally
        {
            Changing.Release();
        }
    }

    /// <summary>
    /// Reads a saved server's password and token from the password store into it, those it does not have yet.
    /// </summary>
    /// <param name="server">The server, as <see cref="Load"/> gave it.</param>
    /// <param name="password">Whether its password is needed.</param>
    /// <param name="token">Whether its token is needed.</param>
    /// <returns>Done, or why one could not be read (the other may be).</returns>
    public static async Task<SecretAnswer> ReadSecrets(Server server, bool password = true, bool token = true)
    {
        SecretAnswer first = SecretAnswer.Done, second = SecretAnswer.Done;
        if (password && server is { PasswordKept: true, Password: null })
        {
            first = await SecretKeeper.Read(SecretKey(server.Id, password: true)).ConfigureAwait(false);
            server.Password = first.Value;
        }
        // One that hangs, or that the user left locked, is not asked a second time.
        if (token && server is { TokenKept: true, Token: null } && first.Trouble is null or SecretTrouble.Gone)
        {
            second = await SecretKeeper.Read(SecretKey(server.Id, password: false)).ConfigureAwait(false);
            server.Token = second.Value;
        }
        return first.Trouble != null ? first with { Value = null } : second with { Value = null };
    }

    /// <summary>How many passwords and tokens are in the file itself.</summary>
    public static int InPlainText() => Load().Sum(s => (s.Password != null ? 1 : 0) + (s.Token != null ? 1 : 0));

    /// <summary>
    /// Moves the passwords and tokens that are in the file (saved by an older editor, or written there by hand) to the
    /// password store. Each is taken out of the file only once the store has given it back; stopped at any moment,
    /// each is still in one of the two.
    /// </summary>
    /// <returns>Done (or nothing to move), or why some are still in the file.</returns>
    public static async Task<SecretAnswer> MoveSecrets()
    {
        await Changing.WaitAsync().ConfigureAwait(false);
        try
        {
            var moved = new Dictionary<string, string>();
            SecretAnswer trouble = SecretAnswer.Done;
            // A server written twice by hand: the first one's secrets are its own, the other's stay where they are.
            foreach (Server s in Load().DistinctBy(s => s.Id))
            {
                foreach (var (value, key) in new[] { (s.Password, SecretKey(s.Id, password: true)), (s.Token, SecretKey(s.Id, password: false)) })
                {
                    if (value == null)
                    {
                        continue;
                    }
                    SecretAnswer answer = await SecretKeeper.Keep(key, value).ConfigureAwait(false);
                    if (answer.Trouble == null)
                    {
                        moved[key] = value;
                    }
                    else if (trouble.Trouble == null)
                    {
                        trouble = answer;
                    }
                    if (answer.Trouble is not (null or SecretTrouble.Failed))
                    {
                        // No store, a locked one, or no answer: the same for the next.
                        TakeOut(moved);
                        return trouble;
                    }
                }
            }
            TakeOut(moved);
            return trouble;
        }
        finally
        {
            Changing.Release();
        }
    }

    /// <summary>Takes the secrets now in the store out of the file, those still written there as they were moved.</summary>
    private static void TakeOut(Dictionary<string, string> moved)
    {
        if (moved.Count == 0)
        {
            return;
        }
        lock (Lock)
        {
            WriteText(ServerConfigFile.WithoutKept(File.ReadAllLines(FilePath), (s, value, password) => moved.GetValueOrDefault(SecretKey(s.Id, password)) == value));
        }
        Console.WriteLine($"Saved servers: {moved.Count} passwords and tokens moved from servers.cfg to the password store");
    }

    /// <summary>Puts a server's secret in the store, or removes the one there when there is none any more.</summary>
    /// <param name="key">The name it is kept under.</param>
    /// <param name="secret">The secret, or null for none.</param>
    /// <param name="stays">No secret given, but the one kept before is still wanted (it was not read).</param>
    /// <param name="inFile">The one the file holds itself, if any.</param>
    /// <param name="kept">Whether the store has one already, as the file says.</param>
    /// <returns>What the file is to say (the secret itself only when it held it already), and the store's answer.</returns>
    private static async Task<(string? Secret, bool Kept, SecretAnswer Answer)> Put(string key, string? secret, bool stays, string? inFile, bool kept)
    {
        if (string.IsNullOrEmpty(secret))
        {
            if (stays)
            {
                return (null, kept, SecretAnswer.Done);
            }
            // The mark stays while the store does: "forget" then tries again.
            SecretAnswer gone = kept ? await SecretKeeper.Forget(key).ConfigureAwait(false) : SecretAnswer.Done;
            return (null, gone.Trouble is not (null or SecretTrouble.NoStore), gone);
        }
        SecretAnswer answer = await SecretKeeper.Keep(key, secret).ConfigureAwait(false);
        return answer.Trouble == null ? (secret, true, answer) : (secret == inFile ? secret : null, kept, answer);
    }
}
