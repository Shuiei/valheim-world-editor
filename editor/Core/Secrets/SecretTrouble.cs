namespace TerrainEditor.App;

/// <summary>Why the system's password store did not do what it was asked.</summary>
public enum SecretTrouble
{
    /// <summary>This computer has no store the editor can use.</summary>
    NoStore,

    /// <summary>The store is locked, and the user did not unlock it.</summary>
    Locked,

    /// <summary>The store gave no answer in time (it may be waiting for the user).</summary>
    NoAnswer,

    /// <summary>The store works but does not hold the secret (a servers.cfg copied from another computer).</summary>
    Gone,

    /// <summary>Anything else: the store's own words say what.</summary>
    Failed,
}
