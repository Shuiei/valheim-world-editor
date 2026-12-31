using System.Diagnostics;
using ValheimWorldEditor.Sdk;

namespace ValheimRAFT.WorldEditor;

/// <summary>
/// What the player's computer has to draw the mod's sails and ropes with: an editor that draws materials, a Valheim to
/// read them from, and the pictures kept as files beside the mod's plugin (Assets/Sails and Assets/Logos: the mod's own
/// up to its version 5, the player's in any). Looked for again every few seconds, each picture read once until its file
/// changes; for every thread drawing at once.
/// </summary>
/// <param name="host">The editor.</param>
/// <param name="editorVersion">Its version.</param>
/// <param name="log">Where a picture that cannot be read is told, once.</param>
internal sealed class Looks(IEditorHost host, string editorVersion, Action<string> log)
{
    /// <summary>The mod's plugin.</summary>
    public const string Plugin = "ValheimRAFT.dll";

    /// <summary>The folders of the pictures of whole sails and of logos, in the plugin's Assets folder.</summary>
    public const string Sails = "Sails", Logos = "Logos";

    /// <summary>The largest picture the editor takes, in bytes.</summary>
    private const long Largest = 16 << 20;

    /// <summary>The image files the mod reads.</summary>
    private static readonly string[] Endings = [".png", ".jpg", ".jpeg"];

    /// <summary>How long what was found is trusted before it is looked for again.</summary>
    public TimeSpan LookAgain { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Whether the editor draws shapes with materials (Shape.Material), and with textures by their names (Shape.Texture).</summary>
    private readonly bool _known = AtLeast(editorVersion, new Version(1, 151, 0)), _textures = AtLeast(editorVersion, new Version(1, 156, 0));

    private readonly object _gate = new();
    private readonly Stopwatch _since = new();
    private readonly HashSet<string> _told = new(StringComparer.Ordinal);
    private Dictionary<(string Folder, int Name), string> _files = [];
    private readonly Dictionary<string, (byte[]? File, DateTime Written)> _read = new(StringComparer.Ordinal);
    private bool _valheim;

    /// <summary>Whether a texture in the mod's own files can be drawn by its name: materials can, and the editor is newer still.</summary>
    public bool Textures => _textures && Materials;

    /// <summary>Whether the editor is this version or a later one.</summary>
    private static bool AtLeast(string editorVersion, Version version) => Version.TryParse(editorVersion, out var editor) && editor >= version;

    /// <summary>Whether materials can be drawn: a new enough editor, and a Valheim on the computer.</summary>
    public bool Materials
    {
        get
        {
            if (!_known)
            {
                return false;
            }
            lock (_gate)
            {
                Refresh();
                return _valheim;
            }
        }
    }

    /// <summary>A picture beside the plugin, by the hash of its name, as sails keep it; null: no such file, or it cannot be read.</summary>
    /// <param name="folder"><see cref="Sails"/> or <see cref="Logos"/>.</param>
    /// <param name="name">The game's hash of the file's name, without its ending.</param>
    public byte[]? Picture(string folder, int name)
    {
        lock (_gate)
        {
            Refresh();
            if (!_files.TryGetValue((folder, name), out string? path))
            {
                return null;
            }
            if (!_read.TryGetValue(path, out var kept))
            {
                _read[path] = kept = (Read(path), File.GetLastWriteTimeUtc(path));
            }
            return kept.File;
        }
    }

    /// <summary>Looks again for Valheim and the pictures when it is time; one whose file changed, or that could not be read, is read again.</summary>
    private void Refresh()
    {
        if (_since.IsRunning && _since.Elapsed < LookAgain)
        {
            return;
        }
        _since.Restart();
        _valheim = host.GameManagedFolder != null;
        _files = [];
        if (host.FindPlugin(Plugin) is { } plugin)
        {
            foreach (string folder in new[] { Sails, Logos })
            {
                Find(folder, Path.Combine(Path.GetDirectoryName(plugin.Dll) ?? "", "Assets", folder));
            }
        }
        foreach (var old in _read.Where(r => r.Value.File == null || File.GetLastWriteTimeUtc(r.Key) != r.Value.Written).ToList())
        {
            _read.Remove(old.Key);
        }
    }

    /// <summary>Lists a folder's pictures by the hash of their names (its "_normal" ones only shade another); most have none.</summary>
    private void Find(string folder, string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            return;
        }
        try
        {
            foreach (string file in Directory.GetFiles(path))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (Endings.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase) && !name.EndsWith("_normal", StringComparison.OrdinalIgnoreCase))
                {
                    _files[(folder, GameHash.Of(name))] = file;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Tell(path, e.GetType().Name + ": " + e.Message);
        }
    }

    /// <summary>Reads a picture; null, told once, when it cannot be read or is too large to draw.</summary>
    private byte[]? Read(string path)
    {
        try
        {
            if (new FileInfo(path).Length <= Largest)
            {
                return File.ReadAllBytes(path);
            }
            Tell(path, "larger than 16 MB");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Tell(path, e.GetType().Name + ": " + e.Message);
        }
        return null;
    }

    /// <summary>Says once why sails are drawn without a picture.</summary>
    private void Tell(string path, string why)
    {
        if (_told.Add(path + why))
        {
            log($"cannot read ValheimRAFT's sail pictures in {path} ({why}): sails are drawn without them");
        }
    }
}
