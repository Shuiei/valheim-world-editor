namespace TerrainEditor.App;

/// <summary>
/// The passwords and tokens the editor remembers, kept by the system for this user (<see cref="ISecretStore"/>). Each
/// question is asked on a thread of its own, one at a time, and given up after <see cref="Limit"/>: a store that waits
/// for the user, or never answers, holds nothing up. Nothing here throws: the answer says what went wrong.
/// </summary>
public static class SecretKeeper
{
    /// <summary>
    /// This computer's store, set when the program starts (<see cref="SecretStores"/>); null: none, nothing is kept.
    /// The tests set a stand-in, and never reach the user's own.
    /// </summary>
    public static ISecretStore? Store { get; set; }

    /// <summary>How long one question may take: the time to type the store's own password.</summary>
    public static TimeSpan Limit { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>One question at a time; one given up on holds its turn until the store lets go of it.</summary>
    private static readonly SemaphoreSlim Turn = new(1, 1);

    /// <summary>
    /// The name a secret is kept under. An editor with a data folder of its own (--data) has names of its own: it never
    /// takes or changes what the user's editor keeps.
    /// </summary>
    /// <param name="what">What it is, in words the system's password manager shows ("password of user@host:22").</param>
    public static string Key(string what) => AppSettings.DataDirOverride is { } folder ? $"{what} ({folder})" : what;

    /// <summary>Whether this computer has a store the editor can use. The user is asked nothing.</summary>
    public static async Task<bool> Exists()
    {
        SecretAnswer answer = await Ask("looking for the password store", async (store, stop) => await store.Exists(stop).ConfigureAwait(false) ? "yes" : null).ConfigureAwait(false);
        // One too slow to say is there all the same.
        return answer.Value != null || answer.Trouble == SecretTrouble.NoAnswer;
    }

    /// <summary>Reads a secret: <see cref="SecretTrouble.Gone"/> when the store does not hold it.</summary>
    /// <param name="key">The name it was kept under (<see cref="Key"/>).</param>
    public static async Task<SecretAnswer> Read(string key)
    {
        SecretAnswer answer = await Ask("reading a secret from the password store", (store, stop) => store.Read(key, stop)).ConfigureAwait(false);
        Log.Secret(answer.Value);
        return answer is { Value: null, Trouble: null } ? new SecretAnswer(null, SecretTrouble.Gone) : answer;
    }

    /// <summary>
    /// Keeps a secret, and reads it back: it is kept only when the store gives the same one again. One already there is
    /// not written again.
    /// </summary>
    /// <param name="key">The name to keep it under (<see cref="Key"/>).</param>
    /// <param name="secret">The secret.</param>
    public static Task<SecretAnswer> Keep(string key, string secret)
    {
        Log.Secret(secret);
        return Ask("keeping a secret in the password store", async (store, stop) =>
        {
            if (await Held(store, key, stop).ConfigureAwait(false) == secret)
            {
                return null;
            }
            await store.Keep(key, secret, stop).ConfigureAwait(false);
            return await store.Read(key, stop).ConfigureAwait(false) == secret
                ? null
                : throw new SecretStoreException(SecretTrouble.Failed, "it did not give back what was kept");
        });
    }

    /// <summary>Removes a secret; none there is no trouble.</summary>
    /// <param name="key">The name it was kept under (<see cref="Key"/>).</param>
    public static Task<SecretAnswer> Forget(string key) =>
        Ask("removing a secret from the password store", async (store, stop) =>
        {
            await store.Forget(key, stop).ConfigureAwait(false);
            return null;
        });

    /// <summary>What is kept now, before it is replaced; one that cannot be read any more is as good as none.</summary>
    private static async Task<string?> Held(ISecretStore store, string key, CancellationToken stop)
    {
        try
        {
            return await store.Read(key, stop).ConfigureAwait(false);
        }
        catch (SecretStoreException ex) when (ex.Trouble == SecretTrouble.Failed)
        {
            Log.Caught(ex, "reading the secret kept before (replaced by the new one)");
            return null;
        }
    }

    /// <summary>Asks the store, off the caller's thread and within <see cref="Limit"/>.</summary>
    /// <param name="doing">What for, in the log (never the name: it holds an address).</param>
    /// <param name="ask">The question; what it gives back becomes the answer's value.</param>
    private static async Task<SecretAnswer> Ask(string doing, Func<ISecretStore, CancellationToken, Task<string?>> ask)
    {
        if (Store is not { } store)
        {
            return new SecretAnswer(null, SecretTrouble.NoStore);
        }
        var limit = new CancellationTokenSource(Limit);
        CancellationToken stop = limit.Token;
        Task<string?>? work = null;
        try
        {
            await Turn.WaitAsync(stop).ConfigureAwait(false);
            // The one before may have waited for the user: this one has its time all the same.
            limit.CancelAfter(Limit);
            work = Task.Run(() => ask(store, stop), CancellationToken.None);
            return new SecretAnswer(await work.WaitAsync(stop).ConfigureAwait(false));
        }
        catch (SecretStoreException ex)
        {
            // Its own words say it: no store, or one the user left locked, is no fault to trace.
            Log.CaughtBrief(ex, doing);
            return new SecretAnswer(null, stop.IsCancellationRequested ? SecretTrouble.NoAnswer : ex.Trouble, ex.Message);
        }
        catch (OperationCanceledException ex)
        {
            Log.CaughtBrief(ex, $"{doing} (no answer in {Limit.TotalSeconds:0.#} s)");
            return new SecretAnswer(null, SecretTrouble.NoAnswer);
        }
        catch (Exception ex)
        {
            // A store is the system's: whatever it throws, the window goes on and says it.
            Log.Caught(ex, doing);
            return new SecretAnswer(null, SecretTrouble.Failed, ex.Message);
        }
        finally
        {
            if (work == null)
            {
                limit.Dispose();
            }
            else
            {
                _ = LetGo(work, limit, doing);
            }
        }
    }

    /// <summary>Gives the turn to the next question once the store is done with this one, given up on or not.</summary>
    private static async Task LetGo(Task<string?> work, CancellationTokenSource limit, string doing)
    {
        bool late = !work.IsCompleted;
        await ((Task)work).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        // What failed in time is said by Ask.
        if (late && work.Exception?.InnerException is { } ex)
        {
            Log.CaughtBrief(ex, $"{doing}, after it was given up on");
        }
        Turn.Release();
        limit.Dispose();
    }
}
