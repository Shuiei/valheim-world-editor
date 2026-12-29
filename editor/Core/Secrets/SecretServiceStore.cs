using System.Runtime.InteropServices;

namespace TerrainEditor.App;

/// <summary>
/// Linux's Secret Service (org.freedesktop.secrets on the session bus: GNOME Keyring, KWallet, KeePassXC), spoken to
/// over D-Bus with Tmds.DBus.Protocol, which the window's toolkit already brings. One connection per question, closed
/// after it. Secrets cross the user's own bus as they are (the protocol's "plain" session): only this user's programs
/// can listen there, and they can ask the service itself.
/// </summary>
/// <param name="address">The session bus's address, or null when there is none.</param>
public sealed partial class SecretServiceStore(string? address) : ISecretStore
{
    /// <summary>The editor's name, as the system's password manager shows it.</summary>
    internal const string Application = "Valheim World Editor";

    /// <summary>
    /// The session bus: the address in the environment, else the user's bus where systemd puts it (Claude's programs are
    /// started without the variable). Null when there is neither.
    /// </summary>
    public static string? SessionBus()
    {
        if (Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS") is { Length: > 0 } given)
        {
            return given;
        }
        string folder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime ? runtime : $"/run/user/{UserId()}";
        string bus = Path.Combine(folder, "bus");
        return File.Exists(bus) ? "unix:path=" + bus : null;
    }

    /// <inheritdoc/>
    public async Task<bool> Exists(CancellationToken cancel)
    {
        if (address == null)
        {
            return false;
        }
        try
        {
            using Session session = await Session.Connect(address, cancel).ConfigureAwait(false);
            return await session.ServiceExists().ConfigureAwait(false);
        }
        catch (SecretStoreException ex) when (ex.Trouble == SecretTrouble.NoStore)
        {
            Log.CaughtBrief(ex, "looking for the Secret Service (none)");
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task Keep(string key, string secret, CancellationToken cancel)
    {
        using Session session = await Session.Open(address, cancel).ConfigureAwait(false);
        if (await session.Find(key).ConfigureAwait(false) is { } item)
        {
            await session.SetSecret(item, secret).ConfigureAwait(false);
            return;
        }
        string collection = await session.DefaultCollection(make: true).ConfigureAwait(false)
            ?? throw new SecretStoreException(SecretTrouble.Failed, "it has no keyring to put the secret in");
        await session.Unlock(collection).ConfigureAwait(false);
        await session.Create(collection, key, secret).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<string?> Read(string key, CancellationToken cancel)
    {
        using Session session = await Session.Open(address, cancel).ConfigureAwait(false);
        string? item = await session.Find(key).ConfigureAwait(false);
        // A locked keyring may not tell what it holds.
        if (item == null && await session.DefaultCollection(make: false).ConfigureAwait(false) is { } collection
            && await session.Unlock(collection).ConfigureAwait(false))
        {
            item = await session.Find(key).ConfigureAwait(false);
        }
        return item == null ? null : await session.GetSecret(item).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task Forget(string key, CancellationToken cancel)
    {
        using Session session = await Session.Open(address, cancel).ConfigureAwait(false);
        while (await session.Find(key).ConfigureAwait(false) is { } item)
        {
            await session.Delete(item).ConfigureAwait(false);
        }
    }

    /// <summary>The user's number, in the name of their runtime folder.</summary>
    [LibraryImport("libc", EntryPoint = "geteuid")]
    private static partial uint UserId();
}
