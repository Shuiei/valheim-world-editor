namespace ValheimWorldEditor.Sdk;

/// <summary>
/// A picture of the mod's own a <see cref="Shape"/> is drawn with. Make it once and give the same one to every shape: the
/// editor reads each once. Since editor 1.151.0.
/// </summary>
public sealed class ShapePicture
{
    /// <summary>A picture.</summary>
    /// <param name="file">The picture file's bytes: PNG, JPEG or WebP, 16 MB at most (drawn no larger than 1024 pixels a side).</param>
    public ShapePicture(byte[] file)
    {
        File = file;
    }

    /// <summary>The picture file's bytes (not to be changed once given).</summary>
    public byte[] File { get; }
}
