namespace TerrainEditor.App;

/// <summary>
/// Where the system keeps this user's passwords: the Keychain, the Secret Service, Windows' protection of a user's
/// data, or a test's stand-in. Asked only through <see cref="SecretKeeper"/>, which gives it a time limit and its own
/// thread: a call may wait for the user to unlock the store.
/// </summary>
/// <remarks>Every call throws <see cref="SecretStoreException"/> when the store cannot be asked or refuses.</remarks>
public interface ISecretStore
{
    /// <summary>Whether this computer has the store, without opening it or asking the user anything.</summary>
    /// <param name="cancel">Ends the wait.</param>
    Task<bool> Exists(CancellationToken cancel);

    /// <summary>Keeps a secret under a name, in place of the one kept there before.</summary>
    /// <param name="key">The name; the system's own password manager shows it.</param>
    /// <param name="secret">The secret.</param>
    /// <param name="cancel">Ends the wait.</param>
    Task Keep(string key, string secret, CancellationToken cancel);

    /// <summary>The secret kept under a name, or null when there is none.</summary>
    /// <param name="key">The name.</param>
    /// <param name="cancel">Ends the wait.</param>
    Task<string?> Read(string key, CancellationToken cancel);

    /// <summary>Removes the secret kept under a name; none there is no error.</summary>
    /// <param name="key">The name.</param>
    /// <param name="cancel">Ends the wait.</param>
    Task Forget(string key, CancellationToken cancel);
}
