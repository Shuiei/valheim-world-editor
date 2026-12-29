using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace WorldEditor.Tests;

/// <summary>
/// A world generation mod whose every answer a test sets: what its header holds, the worlds it lays out and what it
/// throws. Its header is the game's file version alone and its ground flat at 40 m, unless told otherwise.
/// </summary>
public sealed class MadeUpGenerator : IWorldEditorExtension, IWorldGenerator, IWorldLayout
{
    /// <summary>Its settings, whatever the world.</summary>
    public static readonly GeneratorSettings Only = new("as made", "settings");

    /// <summary>Reads its header, after the game's file version.</summary>
    public Func<IWorldFileReader, GeneratorSettings> Read { get; init; } = _ => Only;

    /// <summary>Writes its header, after the game's file version.</summary>
    public Action<IWorldFileWriter> Write { get; init; } = _ => { };

    /// <summary>The settings of a new world.</summary>
    public Func<GeneratorSettings?> New { get; init; } = () => Only;

    /// <summary>What it answers when asked to get ready; null: itself.</summary>
    public Func<IWorldLayout>? Ready { get; init; }

    /// <summary>The ground it lays out.</summary>
    public IGroundLayout Ground { get; init; } = new Flat();

    public string Id => "test.madeup";

    public string PluginId => "test.madeup.plugin";

    public string Name => "Made up";

    public string Version => "1.2.3";

    public bool Slow => true;

    public void Register(IExtensionRegistry registry) => registry.AddWorldGenerator(this);

    public GeneratorSettings ReadHeader(IWorldFileReader file, out int fileVersion)
    {
        fileVersion = file.ReadInt();
        return Read(file);
    }

    public void WriteHeader(IWorldFileWriter file, int fileVersion, GeneratorSettings settings)
    {
        file.WriteInt(fileVersion);
        Write(file);
    }

    public string? Problem(GeneratorSettings settings) => null;

    public IWorldLayout Open(GeneratorSettings settings, string? gamePluginVersion) => Ready?.Invoke() ?? this;

    public GeneratorSettings? NewWorldSettings() => New();

    public IReadOnlyList<string> Notes(GeneratorSettings settings, ExpandWorldSettings expandWorld) => [];

    public IGroundLayout LayOut(int seed) => Ground;

    /// <summary>Plains at 40 m everywhere, half forest, asked for through Worldhalla or not.</summary>
    public sealed class Flat(bool throughWorldhalla = false) : IWorldhallaGround
    {
        public bool ThroughWorldhalla => throughWorldhalla;

        public int Biome(float x, float z) => 16;

        public float Height(float x, float z, out Vector4 mask)
        {
            mask = Vector4.Zero;
            return 40f;
        }

        public float Forest(float x, float z) => 0.5f;
    }

    /// <summary>A ground whose code cannot answer for any point (a fault).</summary>
    public sealed class Broken : IGroundLayout
    {
        public int Biome(float x, float z) => throw new NotSupportedException("no biome");

        public float Height(float x, float z, out Vector4 mask) => throw new NotSupportedException("no height");

        public float Forest(float x, float z) => throw new NotSupportedException("no forest");
    }
}
