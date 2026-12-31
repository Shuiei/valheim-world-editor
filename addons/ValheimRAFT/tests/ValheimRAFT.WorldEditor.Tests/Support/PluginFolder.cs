namespace ValheimRAFT.WorldEditor.Tests;

/// <summary>The mod's plugin in a folder of its own, with the pictures a test puts beside it; deleted at the end.</summary>
internal sealed class PluginFolder : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("valheimraft-").FullName;

    /// <summary>The plugin's file (its name only: nothing reads it).</summary>
    public string Plugin => Path.Join(_folder, WorldEditor.Looks.Plugin);

    /// <summary>Puts a picture in Assets/Sails or Assets/Logos.</summary>
    /// <returns>Its path.</returns>
    public string Put(string folder, string name, byte[] picture)
    {
        string path = Path.Join(Directory.CreateDirectory(Path.Join(_folder, "Assets", folder)).FullName, name);
        File.WriteAllBytes(path, picture);
        return path;
    }

    /// <summary>What the add-on finds with a Valheim and an editor that draws materials.</summary>
    /// <param name="log">Where what cannot be read is told.</param>
    /// <param name="editor">The editor's version.</param>
    public Looks Looks(Action<string>? log = null, string editor = "1.151.0") =>
        new(new FakeHost { Plugin = Plugin, GameManagedFolder = _folder }, editor, log ?? (_ => { })) { LookAgain = TimeSpan.Zero };

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
