using TerrainEditor.App;

namespace WorldEditor.Tests;

/// <summary>
/// The editor's password store for one test: in memory, and made to refuse, to stay silent or to give back something
/// else when the test says so. The store and the time limit there were come back when it is disposed.
/// </summary>
public sealed class StandInStore : ISecretStore, IDisposable
{
    private readonly ISecretStore? _store = SecretKeeper.Store;
    private readonly TimeSpan _limit = SecretKeeper.Limit;
    private readonly MemorySecretStore _memory = new();

    /// <summary>Makes it the editor's store.</summary>
    public StandInStore() => SecretKeeper.Store = this;

    /// <summary>What is kept, by name.</summary>
    public IDictionary<string, string> Kept => _memory.Kept;

    /// <summary>What was asked, in order: "keep", "read", "forget" and the name.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>Whether it says it exists.</summary>
    public bool There { get; set; } = true;

    /// <summary>What every question but <see cref="Exists"/> is refused with; null: answered.</summary>
    public SecretTrouble? Trouble { get; set; }

    /// <summary>Called before each question, with what is asked: may change the rest, or wait.</summary>
    public Func<string, Task>? Before { get; set; }

    /// <summary>What it gives back instead of what was kept, when set.</summary>
    public Func<string?, string?>? Altered { get; set; }

    /// <summary>The value kept under the only name that starts so.</summary>
    /// <param name="start">How the name starts.</param>
    public string? One(string start) => Kept.SingleOrDefault(k => k.Key.StartsWith(start, StringComparison.Ordinal)).Value;

    /// <inheritdoc/>
    public Task<bool> Exists(CancellationToken cancel) => Task.FromResult(There);

    /// <inheritdoc/>
    public async Task Keep(string key, string secret, CancellationToken cancel)
    {
        await Ask("keep " + key);
        await _memory.Keep(key, secret, cancel);
    }

    /// <inheritdoc/>
    public async Task<string?> Read(string key, CancellationToken cancel)
    {
        await Ask("read " + key);
        string? kept = await _memory.Read(key, cancel);
        return Altered == null ? kept : Altered(kept);
    }

    /// <inheritdoc/>
    public async Task Forget(string key, CancellationToken cancel)
    {
        await Ask("forget " + key);
        await _memory.Forget(key, cancel);
    }

    /// <summary>Notes the question, and refuses it when the test wants that.</summary>
    private async Task Ask(string what)
    {
        lock (Asked)
        {
            Asked.Add(what);
        }
        if (Before != null)
        {
            await Before(what);
        }
        if (Trouble is { } trouble)
        {
            throw new SecretStoreException(trouble, "the stand-in refuses");
        }
    }

    /// <inheritdoc/>
    public void Dispose() => (SecretKeeper.Store, SecretKeeper.Limit) = (_store, _limit);
}
