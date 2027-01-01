using System.Collections.Concurrent;
using System.Numerics;
using TerrainEditor.App;
using ValheimWorldEditor.Sdk;

namespace TerrainEditor.Desktop;

/// <summary>
/// The materials the mods' extensions' shapes are drawn with: the game's they name (Shape.Material, Shape.Texture),
/// read by name from the game's and the mods' files, and the mods' own pictures (Shape.Picture). Asked by the drawing thread, read on a worker, each
/// once; until one is read, and when it cannot be, the shape is drawn in its plain colour.
/// </summary>
/// <param name="claim">Claims a texture to read (GlView.ClaimTexture): false when it is on the graphics card or another
/// loader has it.</param>
/// <param name="release">Lets go of a claimed texture that was not read, so another loader may read it.</param>
/// <param name="read">Told on the worker thread once what was asked is read: draw again.</param>
/// <param name="note">Writes a line to the log.</param>
internal sealed partial class ShapeLooks(Func<string, bool> claim, Action<string> release, Action read, Action<string> note)
{
    /// <summary>The most materials and pictures kept: an extension making new ones all the time stops there.</summary>
    internal const int Most = 512;

    /// <summary>
    /// What a shape asks for: a material's name, and a texture's name or a picture's id (see <see cref="IdOf"/>) in place of
    /// the material's own texture; or either alone.
    /// </summary>
    private readonly record struct Asked(string? Material, string? Texture, string? Picture);

    /// <summary>Held while the looks are read or written.</summary>
    private readonly Lock _sync = new();

    /// <summary>The looks asked for so far: null when not read yet, or when nothing asked for could be.</summary>
    private readonly Dictionary<Asked, ModelStore.MaterialData?> _looks = [];

    /// <summary>The pictures asked for so far, by their ids (see <see cref="IdOf"/>).</summary>
    private readonly Dictionary<string, ShapePicture> _pictures = [];

    /// <summary>Those asked for and not handed to a worker yet, with the picture's file.</summary>
    private readonly List<(Asked Asked, ShapePicture? Picture)> _waiting = [];

    /// <summary>What was said in the log already, once each.</summary>
    private readonly HashSet<string> _said = [];

    /// <summary>The textures read, for the drawing thread to send to the graphics card.</summary>
    public ConcurrentQueue<(string Id, ModelStore.ImageData Image)> Images { get; } = [];

    /// <summary>The models the materials are read from.</summary>
    private ModelStore? _models;

    /// <summary>Goes up when the looks are forgotten: what a worker reads for the ones before is left out.</summary>
    private int _generation;

    /// <summary>Goes up when a look was read or all were forgotten: the shapes made with the ones before are made again.</summary>
    private int _version;

    /// <inheritdoc cref="_version"/>
    public int Version => Volatile.Read(ref _version);

    /// <summary>Everything read is forgotten (the textures left the graphics card): asked again, it is read again.</summary>
    public void Forget()
    {
        lock (_sync)
        {
            _looks.Clear();
            _pictures.Clear();
            _waiting.Clear();
            _generation++;
            Volatile.Write(ref _version, _version + 1);
        }
    }

    /// <summary>Says which models the materials are read from (null: no Valheim); others than before forget what was read.</summary>
    public void Use(ModelStore? models)
    {
        if (!ReferenceEquals(models, _models))
        {
            _models = models;
            Forget();
        }
    }

    /// <summary>
    /// How a shape is drawn now: with its material, texture or picture tinted by its colour when read, else in its plain colour
    /// (what it asks for is then read at the next <see cref="ReadAsked"/>).
    /// </summary>
    /// <param name="shape">The shape, checked (ModExtensions.CanDraw).</param>
    /// <param name="textured">Whether the game's look is on: off, everything is drawn in its plain colour.</param>
    public ModelStore.MaterialData Of(Shape shape, bool textured = true)
    {
        if (shape.Material == null && shape.Texture == null && shape.Picture == null)
        {
            return Plain(shape, shape.Color);
        }
        return textured && Find(shape) is { } look ? Tinted(shape, look) : Plain(shape, shape.PlainColor ?? shape.Color);
    }

    /// <summary>A shape in one colour, as given.</summary>
    private static ModelStore.MaterialData Plain(Shape shape, Vector4 color) =>
        new(color, null, 0, shape.BothSides, new Vector4(1, 1, 0, 0), Transparent: color.W < 1);

    /// <summary>
    /// A material tinted by a shape's colour: multiplied. The colour is in sRGB, as Unity's colours are (the material's
    /// was made linear when read). See-through when either is; what it cuts out stays the same however see-through the
    /// shape is.
    /// </summary>
    internal static ModelStore.MaterialData Tinted(Shape shape, ModelStore.MaterialData look)
    {
        // Above 1 brightens; far above, there is nothing left to see.
        const float Brightest = 16;
        var c = Vector4.Clamp(shape.Color, Vector4.Zero, new Vector4(Brightest, Brightest, Brightest, 1));
        var tint = new Vector4(ModelStore.Linear(c.X), ModelStore.Linear(c.Y), ModelStore.Linear(c.Z), c.W);
        return look with
        {
            Color = look.Color * tint,
            Cutoff = look.Cutoff * c.W,
            DoubleSided = look.DoubleSided || shape.BothSides,
            Transparent = look.Transparent || c.W < 1,
        };
    }

    /// <summary>What a shape asks for, as read; null while it is not, or could not be.</summary>
    private ModelStore.MaterialData? Find(Shape shape)
    {
        var asked = new Asked(shape.Material, shape.Texture, shape.Picture == null ? null : IdOf(shape.Picture));
        lock (_sync)
        {
            if (_looks.TryGetValue(asked, out var look))
            {
                return look;
            }
            if (_looks.Count < Most)
            {
                _looks[asked] = null;
                if (shape.Picture != null)
                {
                    _pictures[asked.Picture!] = shape.Picture;
                }
                _waiting.Add((asked, shape.Picture));
                return null;
            }
        }
        Say($"The mods' extensions ask for more than {Most} materials, textures and pictures: the rest is drawn in plain colours");
        return null;
    }

    /// <summary>Reads what was asked for since the last time on a worker thread, all of it together.</summary>
    /// <returns>The reading (done already when nothing was asked).</returns>
    public Task ReadAsked()
    {
        (Asked, ShapePicture?)[] waiting;
        int generation;
        lock (_sync)
        {
            if (_waiting.Count == 0)
            {
                return Task.CompletedTask;
            }
            waiting = [.. _waiting];
            _waiting.Clear();
            generation = _generation;
        }
        var models = _models;
        return Task.Run(() => Read(waiting, models, generation));
    }

    /// <summary>Reads these looks and their textures, then has the shapes drawn again.</summary>
    private void Read((Asked Asked, ShapePicture? Picture)[] waiting, ModelStore? models, int generation)
    {
        var found = waiting.Select(w => (w.Asked, Material: Read(w.Asked, w.Picture, models))).ToList();
        lock (_sync)
        {
            if (generation != _generation)
            {
                return;
            }
            foreach (var (asked, material) in found)
            {
                _looks[asked] = material;
            }
            Volatile.Write(ref _version, _version + 1);
        }
        read();
    }

    /// <summary>One look, its texture queued for the graphics card; null when it cannot be read (said once in the log).</summary>
    private ModelStore.MaterialData? Read(Asked asked, ShapePicture? picture, ModelStore? models)
    {
        try
        {
            var material = asked.Material == null ? null : ReadMaterial(asked.Material, models);
            if (picture != null && ReadPicture(asked.Picture!, picture))
            {
                return With(material, asked.Picture!);
            }
            if (asked.Texture != null && ReadNamed(asked.Texture, material, models) is { } named)
            {
                return With(material, named);
            }
            return material is { Map: { } map } && !ReadTexture(map, () => models!.LoadTexture(map)) ? null : material;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.Caught(e, "reading the material of a mod's shape (drawn in its plain colour)");
            return null;
        }
    }

    /// <summary>A material with another texture; without one, opaque and cut out at half (a leaf, a grille).</summary>
    private static ModelStore.MaterialData With(ModelStore.MaterialData? material, string map) =>
        (material ?? new ModelStore.MaterialData(Vector4.One, null, 0.5f, false, default)) with { Map = map, UvTransform = new Vector4(1, 1, 0, 0) };

    /// <summary>
    /// The texture so named, read (with its edges bled when it is drawn cut out): its id; null when there is none or it
    /// cannot be read, said once in the log.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="material">The material it is drawn with, if any.</param>
    /// <param name="models">Where it is read from.</param>
    private string? ReadNamed(string name, ModelStore.MaterialData? material, ModelStore? models)
    {
        if (models?.TextureNamed(name, (material?.Cutoff ?? 0.5f) > 0) is { } id && ReadTexture(id, () => models.LoadTexture(id)))
        {
            return id;
        }
        Say(models == null
            ? $"No Valheim files to read the texture \"{Shown(name)}\" of a mod's shapes from: drawn without it"
            : $"No texture is named \"{Shown(name)}\", or it cannot be read, which a mod's shapes ask for: drawn without it");
        return null;
    }

    /// <summary>A name a mod gave, for the log: nothing in it may break the log's line.</summary>
    private static string Shown(string name) => string.Concat(name.Select(c => char.IsControl(c) ? '?' : c));

    /// <summary>The material so named; null when there is none, said once in the log.</summary>
    private ModelStore.MaterialData? ReadMaterial(string name, ModelStore? models)
    {
        if (models?.MaterialNamed(name) is { } id)
        {
            return models.Material(id);
        }
        Say(models == null
            ? $"No Valheim files to read the material \"{Shown(name)}\" of a mod's shapes from: drawn in their plain colour"
            : $"No material is named \"{Shown(name)}\", which a mod's shapes ask for: drawn in their plain colour");
        return null;
    }

    /// <summary>Reads a mod's own picture; false, said in the log, when it is none.</summary>
    private bool ReadPicture(string id, ShapePicture picture)
    {
        try
        {
            return ReadTexture(id, () => Decode(picture));
        }
        catch (InvalidDataException e)
        {
            Log.CaughtBrief(e, "reading a picture a mod's extension gave for its shapes (not drawn)");
            return false;
        }
    }

    /// <summary>
    /// Reads a texture, unless it is on the graphics card or another loader has it, and queues it for the drawing thread.
    /// </summary>
    /// <returns>False when it could not be read (another loader may try again).</returns>
    private bool ReadTexture(string id, Func<ModelStore.ImageData?> load)
    {
        if (!claim(id))
        {
            return true;
        }
        ModelStore.ImageData? image = null;
        try
        {
            image = load();
        }
        finally
        {
            if (image == null)
            {
                release(id);
            }
        }
        if (image != null)
        {
            Images.Enqueue((id, image));
        }
        return image != null;
    }

    /// <summary>Says something in the log, once.</summary>
    private void Say(string what)
    {
        lock (_sync)
        {
            if (!_said.Add(what))
            {
                return;
            }
        }
        note(what);
    }
}
