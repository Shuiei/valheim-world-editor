using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The store in a file (ProtectedFileStore, what Windows has): nothing in it reads as the secret, and a file that is
/// damaged or from somewhere else is told and loses nothing. On Windows, with Windows' own encryption too.
/// </summary>
public sealed class ProtectedFileStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vwe-secrets-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _file;

    /// <summary>Makes the test's folder.</summary>
    public ProtectedFileStoreTests()
    {
        Directory.CreateDirectory(_dir);
        _file = Path.Combine(_dir, "secrets.json");
    }

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, true);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>A stand-in for the system's encryption: this "user"'s mark, then every bit turned.</summary>
    private static byte[] Protect(byte[] plain) => [7, .. plain.Select(b => (byte)~b)];

    private static byte[] Unprotect(byte[] kept) => kept[0] == 7 ? [.. kept.Skip(1).Select(b => (byte)~b)] : throw new CryptographicException("not this user's");

    [Fact]
    public async Task SecretsAreKeptEncryptedAndRemoved()
    {
        var store = new ProtectedFileStore(_file, Protect, Unprotect);
        Assert.True(await store.Exists(Cancel));
        Assert.Null(await store.Read("a", Cancel));
        await store.Forget("a", Cancel);
        Assert.False(File.Exists(_file));

        await store.Keep("a", " pässword ", Cancel);
        await store.Keep("b", "other", Cancel);
        await store.Keep("b", "newer", Cancel);

        Assert.Equal((" pässword ", "newer"), (await store.Read("a", Cancel), await store.Read("b", Cancel)));
        string text = File.ReadAllText(_file);
        Assert.DoesNotContain("newer", text);
        Assert.DoesNotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes("newer")), text);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(_file));
        }
        await store.Forget("b", Cancel);
        Assert.DoesNotContain("\"b\"", File.ReadAllText(_file));
    }

    [Fact]
    public async Task AFileFromAnotherAccountOpensNothing()
    {
        await new ProtectedFileStore(_file, plain => [9, .. plain], Unprotect).Keep("a", "secret", Cancel);
        var store = new ProtectedFileStore(_file, Protect, Unprotect);

        var refused = await Assert.ThrowsAsync<SecretStoreException>(() => store.Read("a", Cancel));

        Assert.Equal((SecretTrouble.Failed, "not this user's"), (refused.Trouble, refused.Message));
        await store.Keep("a", "typed again", Cancel);
        Assert.Equal("typed again", await store.Read("a", Cancel));
    }

    [Fact]
    public async Task ADamagedFileIsPutAside()
    {
        File.WriteAllText(_file, "{ not json");
        var store = new ProtectedFileStore(_file, Protect, Unprotect);

        Assert.Null(await store.Read("a", Cancel));
        Assert.Equal("{ not json", File.ReadAllText(_file + ".bad"));

        File.WriteAllText(_file, """{"a":"not base64!"}""");
        var refused = await Assert.ThrowsAsync<SecretStoreException>(() => store.Read("a", Cancel));
        Assert.Equal(SecretTrouble.Failed, refused.Trouble);
    }

    // The real thing: Windows' encryption for the account the tests run under, in a file of the test's own.
    [Fact]
    public async Task WindowsEncryptsForThisUser()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows' own encryption");
            return;
        }
        await Windows(new ProtectedFileStore(_file, WindowsProtection.Protect, WindowsProtection.Unprotect));
    }

    [SupportedOSPlatform("windows")]
    private static async Task Windows(ProtectedFileStore store)
    {
        await store.Keep("a", " pässword ", Cancel);
        await store.Keep("empty", "", Cancel);

        Assert.Equal((" pässword ", ""), (await store.Read("a", Cancel), await store.Read("empty", Cancel)));
        byte[] kept = WindowsProtection.Protect(Encoding.UTF8.GetBytes("secret"));
        Assert.True(kept.AsSpan().IndexOf("secret"u8) < 0);
        kept[^1] ^= 1;
        Assert.NotEqual("", Assert.Throws<CryptographicException>(() => WindowsProtection.Unprotect(kept)).Message);
    }
}
