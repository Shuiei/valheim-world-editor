namespace TerrainEditor.App;

/// <summary>The system's password store could not be asked, or refused.</summary>
/// <param name="trouble">Why, in short.</param>
/// <param name="message">What the store said (never the secret).</param>
/// <param name="inner">What went wrong underneath, if anything.</param>
public sealed class SecretStoreException(SecretTrouble trouble, string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Why, in short.</summary>
    public SecretTrouble Trouble { get; } = trouble;
}
