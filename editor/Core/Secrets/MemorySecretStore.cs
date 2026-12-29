using System.Collections.Concurrent;

namespace TerrainEditor.App;

/// <summary>
/// A stand-in store that forgets everything when the program ends: for the tests and the documentation's pictures
/// (--secret-store memory), which never touch the user's own.
/// </summary>
public sealed class MemorySecretStore : ISecretStore
{
    /// <summary>What is kept, by name.</summary>
    public ConcurrentDictionary<string, string> Kept { get; } = [];

    /// <inheritdoc/>
    public Task<bool> Exists(CancellationToken cancel) => Task.FromResult(true);

    /// <inheritdoc/>
    public Task Keep(string key, string secret, CancellationToken cancel)
    {
        Kept[key] = secret;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<string?> Read(string key, CancellationToken cancel) => Task.FromResult(Kept.GetValueOrDefault(key));

    /// <inheritdoc/>
    public Task Forget(string key, CancellationToken cancel)
    {
        Kept.TryRemove(key, out _);
        return Task.CompletedTask;
    }
}
