namespace TerrainEditor.Editing;

public sealed partial class EditStore
{
    /// <summary>
    /// The world's settings changed (its global keys and its time), against the world as loaded; the World page's undo
    /// is the session's (WorldSession.Settings).
    /// </summary>
    public SettingsEdit Settings
    {
        get
        {
            lock (_lock)
            {
                return field;
            }
        }
        set
        {
            lock (_lock)
            {
                field = value;
                Version++;
            }
        }
    } = SettingsEdit.None;
}
