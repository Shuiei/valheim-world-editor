using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace TerrainEditor.App;

/// <summary>
/// The Mac's Keychain, through the Security framework in this process (the "security" command would show the secret to
/// other programs, on its command line). A generic password per secret, in the user's default keychain: the service is
/// the editor's name, the account the secret's. The calls are the ones for file keychains, which need no signed
/// entitlement; the newer ones do.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed partial class KeychainStore : ISecretStore
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    /// <summary>The Keychain's "no such item".</summary>
    private const int NotFound = -25300;

    /// <summary>The service every secret is under: what Keychain Access lists.</summary>
    private static readonly byte[] Service = Encoding.UTF8.GetBytes(SecretServiceStore.Application);

    /// <inheritdoc/>
    public Task<bool> Exists(CancellationToken cancel) => Task.FromResult(true);

    /// <inheritdoc/>
    public Task Keep(string key, string secret, CancellationToken cancel)
    {
        byte[] account = Encoding.UTF8.GetBytes(key), value = Encoding.UTF8.GetBytes(secret);
        if (Find(account, out _) is { } item)
        {
            using (item)
            {
                Check(SecKeychainItemModifyAttributesAndData(item.Ref, 0, (uint)value.Length, value));
            }
        }
        else
        {
            Check(SecKeychainAddGenericPassword(0, (uint)Service.Length, Service, (uint)account.Length, account, (uint)value.Length, value, 0));
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<string?> Read(string key, CancellationToken cancel)
    {
        Find(Encoding.UTF8.GetBytes(key), out string? secret)?.Dispose();
        return Task.FromResult(secret);
    }

    /// <inheritdoc/>
    public Task Forget(string key, CancellationToken cancel)
    {
        using Item? item = Find(Encoding.UTF8.GetBytes(key), out _);
        if (item != null)
        {
            Check(SecKeychainItemDelete(item.Ref));
        }
        return Task.CompletedTask;
    }

    /// <summary>What an error of the Keychain's means for the user: refused or cancelled is locked, no keychain is no store.</summary>
    /// <param name="status">The Security framework's OSStatus.</param>
    internal static SecretTrouble TroubleOf(int status) => status switch
    {
        // errSecUserCanceled, errSecAuthFailed, errSecInteractionNotAllowed.
        -128 or -25293 or -25308 => SecretTrouble.Locked,
        // errSecNotAvailable, errSecNoSuchKeychain, errSecNoDefaultKeychain.
        -25291 or -25294 or -25307 => SecretTrouble.NoStore,
        _ => SecretTrouble.Failed,
    };

    private static void Check(int status)
    {
        if (status != 0)
        {
            throw new SecretStoreException(TroubleOf(status), $"the Keychain's error {status}");
        }
    }

    /// <summary>The item under this account and its secret; null when there is none.</summary>
    private static Item? Find(byte[] account, out string? secret)
    {
        secret = null;
        int status = SecKeychainFindGenericPassword(0, (uint)Service.Length, Service, (uint)account.Length, account, out uint length, out nint data, out nint found);
        if (status == NotFound)
        {
            return null;
        }
        Check(status);
        try
        {
            secret = Marshal.PtrToStringUTF8(data, (int)length);
        }
        finally
        {
            // The framework empties its copy of the secret as it frees it.
            Check(SecKeychainItemFreeContent(0, data));
        }
        return new Item(found);
    }

    /// <summary>An item of the Keychain, let go when done with.</summary>
    /// <param name="reference">The framework's reference to it.</param>
    private sealed class Item(nint reference) : IDisposable
    {
        /// <summary>The framework's reference to it.</summary>
        public nint Ref { get; } = reference;

        /// <inheritdoc/>
        public void Dispose() => CFRelease(Ref);
    }

    [LibraryImport(Security)]
    private static partial int SecKeychainFindGenericPassword(nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, out uint length, out nint data, out nint item);

    [LibraryImport(Security)]
    private static partial int SecKeychainAddGenericPassword(nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, uint length, byte[] data, nint item);

    [LibraryImport(Security)]
    private static partial int SecKeychainItemModifyAttributesAndData(nint item, nint attributes, uint length, byte[] data);

    [LibraryImport(Security)]
    private static partial int SecKeychainItemFreeContent(nint attributes, nint data);

    [LibraryImport(Security)]
    private static partial int SecKeychainItemDelete(nint item);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRelease(nint reference);
}
