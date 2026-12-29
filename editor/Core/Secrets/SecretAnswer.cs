namespace TerrainEditor.App;

/// <summary>What came of asking the system's password store.</summary>
/// <param name="Value">The secret read, or null.</param>
/// <param name="Trouble">Why it did not work, or null when it did.</param>
/// <param name="Detail">The store's own words, for <see cref="SecretTrouble.Failed"/>.</param>
public sealed record SecretAnswer(string? Value, SecretTrouble? Trouble = null, string Detail = "")
{
    /// <summary>It worked, and there is nothing to give back.</summary>
    public static SecretAnswer Done { get; } = new((string?)null);

    /// <summary>What went wrong, for the user; empty when it worked.</summary>
    public Said Why => Trouble switch
    {
        null => Said.Empty,
        SecretTrouble.NoStore => Said.Of("secrets.noStore"),
        SecretTrouble.Locked => Said.Of("secrets.locked"),
        SecretTrouble.NoAnswer => Said.Of("secrets.noAnswer"),
        SecretTrouble.Gone => Said.Of("secrets.gone"),
        _ => Said.Of("secrets.failed", Detail),
    };

    /// <summary>The trouble without the secret: a record would write it out.</summary>
    public override string ToString() => $"SecretAnswer {{ Trouble = {Trouble} }}";
}
