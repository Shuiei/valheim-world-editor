namespace TerrainEditor.Desktop;

/// <summary>What to do with work kept against a crash.</summary>
internal enum RecoveryAnswer
{
    /// <summary>Nothing yet: it is offered again the next time.</summary>
    NotNow,
    /// <summary>Bring it back: it is pending again.</summary>
    BringBack,
    /// <summary>Throw it away.</summary>
    ThrowAway,
}
