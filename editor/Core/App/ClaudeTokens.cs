namespace TerrainEditor.App;

/// <summary>
/// The token of the connection for Claude: kept by the system's password store (<see cref="SecretKeeper"/>), not in
/// settings.json. The editor makes this one itself and it opens only the editor, on this computer: with no password
/// store it stays in the settings file, as before, and Settings says so (Claude could not connect any more
/// otherwise).
/// </summary>
public static class ClaudeTokens
{
    /// <summary>The name it is kept under.</summary>
    internal static string Key => SecretKeeper.Key("token for Claude's connection");

    /// <summary>Reads the token kept into the settings, when they do not have it yet.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>Done, or why it could not be read.</returns>
    public static async Task<SecretAnswer> Read(AppSettings settings)
    {
        if (!settings.ClaudeTokenKept || !string.IsNullOrEmpty(settings.ClaudeToken))
        {
            return SecretAnswer.Done;
        }
        SecretAnswer answer = await SecretKeeper.Read(Key).ConfigureAwait(false);
        settings.ClaudeToken = answer.Value;
        return answer with { Value = null };
    }

    /// <summary>
    /// Keeps the settings' token in the password store, and takes it out of the settings file once it can be read back.
    /// With no store it is written in the file; with one that does not take it, it stays where it was.
    /// </summary>
    /// <param name="settings">The settings; saved when something changed.</param>
    /// <returns>Done, or why it is not in the store.</returns>
    public static async Task<SecretAnswer> Keep(AppSettings settings)
    {
        if (settings.ClaudeTokenKept || string.IsNullOrEmpty(settings.ClaudeToken))
        {
            return SecretAnswer.Done;
        }
        SecretAnswer answer = await SecretKeeper.Keep(Key, settings.ClaudeToken).ConfigureAwait(false);
        bool inFile = answer.Trouble == SecretTrouble.NoStore || answer.Trouble != null && settings.ClaudeTokenInFile;
        if (answer.Trouble == null || inFile != settings.ClaudeTokenInFile)
        {
            (settings.ClaudeTokenKept, settings.ClaudeTokenInFile) = (answer.Trouble == null, inFile);
            settings.Save();
        }
        return answer;
    }

    /// <summary>Puts another token in the settings, in place of the one kept; <see cref="Keep"/> then keeps it.</summary>
    /// <param name="settings">The settings, not saved here.</param>
    /// <param name="token">The new token.</param>
    public static void Replace(AppSettings settings, string token) =>
        (settings.ClaudeToken, settings.ClaudeTokenKept, settings.ClaudeTokenInFile) = (token, false, false);
}
