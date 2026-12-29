using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TerrainEditor.App;

/// <summary>
/// Secrets in a file of the data folder, each encrypted by the system for this user (Windows: DPAPI,
/// <see cref="WindowsProtection"/>). A copy of the file on another computer, or in another account, opens nothing.
/// </summary>
/// <param name="path">The file (secrets.json): each secret's name and its encrypted bytes, in base64.</param>
/// <param name="protect">Encrypts for this user.</param>
/// <param name="unprotect">Decrypts; throws CryptographicException for what this user did not encrypt here.</param>
public sealed class ProtectedFileStore(string path, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect) : ISecretStore
{
    /// <inheritdoc/>
    public Task<bool> Exists(CancellationToken cancel) => Task.FromResult(true);

    /// <inheritdoc/>
    public Task Keep(string key, string secret, CancellationToken cancel) => Try(() =>
    {
        Dictionary<string, string> all = Load();
        all[key] = Convert.ToBase64String(protect(Encoding.UTF8.GetBytes(secret)));
        Save(all);
        return null;
    });

    /// <inheritdoc/>
    public Task<string?> Read(string key, CancellationToken cancel) => Try(() =>
        Load().TryGetValue(key, out string? kept) ? Encoding.UTF8.GetString(unprotect(Convert.FromBase64String(kept))) : null);

    /// <inheritdoc/>
    public Task Forget(string key, CancellationToken cancel) => Try(() =>
    {
        Dictionary<string, string> all = Load();
        if (all.Remove(key))
        {
            Save(all);
        }
        return null;
    });

    /// <summary>The file's names and encrypted secrets; one that is not valid JSON is put aside as .bad, and none are left.</summary>
    private Dictionary<string, string> Load()
    {
        if (!File.Exists(path))
        {
            return [];
        }
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? [];
        }
        catch (JsonException ex)
        {
            Log.Caught(ex, "reading secrets.json (kept as secrets.json.bad, starting again without)");
            File.Move(path, path + ".bad", overwrite: true);
            return [];
        }
    }

    private void Save(Dictionary<string, string> all) =>
        SafeFile.WriteAllText(path, JsonSerializer.Serialize(all), UnixFileMode.UserRead | UnixFileMode.UserWrite);

    /// <summary>Does it, what the file or the system refuses told as the store's trouble.</summary>
    private static Task<string?> Try(Func<string?> work)
    {
        try
        {
            return Task.FromResult(work());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or FormatException)
        {
            return Task.FromException<string?>(new SecretStoreException(SecretTrouble.Failed, ex.Message, ex));
        }
    }
}
