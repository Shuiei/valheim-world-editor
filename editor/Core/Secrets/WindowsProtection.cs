using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace TerrainEditor.App;

/// <summary>
/// Windows' own encryption of a user's data (DPAPI): Windows makes and keeps the key, tied to the user's account, so
/// the editor has none to hide. Called directly: the .NET package for it is only these two calls.
/// </summary>
[SupportedOSPlatform("windows")]
internal static partial class WindowsProtection
{
    /// <summary>Never a window of Windows' own: fail instead.</summary>
    private const uint NoWindow = 1;

    /// <summary>Encrypts for the current user, on this computer.</summary>
    /// <param name="plain">What to encrypt.</param>
    /// <exception cref="CryptographicException">Windows refused.</exception>
    internal static byte[] Protect(byte[] plain) => Call(plain, protect: true);

    /// <summary>Decrypts what the current user encrypted.</summary>
    /// <param name="kept">What <see cref="Protect"/> gave.</param>
    /// <exception cref="CryptographicException">Not encrypted by this user here, or damaged.</exception>
    internal static byte[] Unprotect(byte[] kept) => Call(kept, protect: false);

    private static unsafe byte[] Call(byte[] bytes, bool protect)
    {
        // Nothing at all still needs an address: Windows refuses a null one.
        fixed (byte* start = bytes.Length == 0 ? new byte[1] : bytes)
        {
            var from = new Blob((uint)bytes.Length, (nint)start);
            bool done = protect
                ? CryptProtectData(in from, null, 0, 0, 0, NoWindow, out Blob to)
                : CryptUnprotectData(in from, 0, 0, 0, 0, NoWindow, out to);
            if (!done)
            {
                throw new CryptographicException(new Win32Exception(Marshal.GetLastPInvokeError()).Message);
            }
            try
            {
                return new ReadOnlySpan<byte>((void*)to.Data, (int)to.Size).ToArray();
            }
            finally
            {
                // Windows' copy, the secret in clear among them, is emptied before it is given back.
                new Span<byte>((void*)to.Data, (int)to.Size).Clear();
                LocalFree(to.Data);
            }
        }
    }

    /// <summary>Bytes as the two calls take and give them (DATA_BLOB).</summary>
    /// <param name="Size">How many bytes.</param>
    /// <param name="Data">Where they are.</param>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Blob(uint Size, nint Data);

    [LibraryImport("crypt32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptProtectData(in Blob from, string? description, nint entropy, nint reserved, nint prompt, uint flags, out Blob to);

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptUnprotectData(in Blob from, nint description, nint entropy, nint reserved, nint prompt, uint flags, out Blob to);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint LocalFree(nint memory);
}
