namespace TerrainEditor.App;

/// <summary>Which password store this computer has.</summary>
public static class SecretStores
{
    /// <summary>
    /// The store of the system the editor runs on, or null for one it knows none of. Whether it is really there
    /// (a Linux without a Secret Service) is asked with <see cref="SecretKeeper.Exists"/>.
    /// </summary>
    public static ISecretStore? ForThisComputer()
    {
        if (OperatingSystem.IsWindows())
        {
            return new ProtectedFileStore(Path.Combine(AppSettings.DataDir, "secrets.json"), WindowsProtection.Protect, WindowsProtection.Unprotect);
        }
        if (OperatingSystem.IsMacOS())
        {
            return new KeychainStore();
        }
        return OperatingSystem.IsLinux() ? new SecretServiceStore(SecretServiceStore.SessionBus()) : null;
    }
}
