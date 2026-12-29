using TerrainEditor.App;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// ModGenerator, around a made-up generator: its header written and read value by value, what it says for the player
/// passed on, and its faults said as the mod having failed (its extension told to turn off).
/// </summary>
public class ModGeneratorTests
{
    private readonly List<Exception> _faults = [];

    /// <summary>The generator as the editor calls it, its faults kept in <see cref="_faults"/>.</summary>
    private ModGenerator Of(MadeUpGenerator generator) => new(generator, _faults.Add);

    /// <summary>What the player is told of a fault of it.</summary>
    private static string Failed => Lang.T("worldgen.failed", "Made up");

    /// <summary>Reads a header from these bytes after the game's file version (42).</summary>
    private static GeneratorSettings Read(ModGenerator generator, byte[] header, out int version)
    {
        using ValheimReader pkg = new(new MemoryStream([42, 0, 0, 0, .. header]));
        return generator.ReadHeader(pkg, out version);
    }

    [Fact]
    public void EveryValueOfAHeaderIsReadBackAsItWasWritten()
    {
        var generator = Of(new MadeUpGenerator
        {
            Write = w =>
            {
                w.WriteString("Rivière");
                w.WriteLong(-5_000_000_000L);
                w.WriteBool(true);
                w.WriteSingle(1.5f);
                w.WriteByte(100);
                // A count of 128 or more is in two bytes, the first with its high bit set.
                w.WriteByte(0x81);
                w.WriteByte(2);
            },
            Read = r => new GeneratorSettings("read", (r.ReadString(), r.ReadLong(), r.ReadBool(), r.ReadSingle(), r.ReadCount(), r.ReadCount())),
        });
        using MemoryStream file = new();
        using BinaryWriter w = new(file);

        generator.WriteHeader(w, 42, MadeUpGenerator.Only);
        w.Flush();
        var read = Read(generator, file.ToArray()[4..], out int version);

        Assert.Equal(42, version);
        Assert.Equal(("Rivière", -5_000_000_000L, true, 1.5f, 100, 258), read.Value);
        Assert.Empty(_faults);
    }

    [Fact]
    public void ADamagedStringIsADamagedHeaderNotAFault()
    {
        var generator = Of(new MadeUpGenerator { Read = r => new GeneratorSettings(r.ReadString(), "") });

        // A length whose every byte says another follows.
        Assert.Throws<GeneratorHeaderException>(() => Read(generator, [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF], out _));

        Assert.Empty(_faults);
    }

    [Fact]
    public void AFaultWithAHeaderIsSaidAsTheModHavingFailed()
    {
        var generator = Of(new MadeUpGenerator { Read = _ => throw new NotSupportedException("read"), Write = _ => throw new NotSupportedException("write") });
        using BinaryWriter w = new(new MemoryStream());

        Assert.Equal(Failed, Assert.Throws<GeneratorHeaderException>(() => Read(generator, [], out _)).Message);
        Assert.Equal(Failed, Assert.Throws<InvalidOperationException>(() => generator.WriteHeader(w, 42, MadeUpGenerator.Only)).Message);
        Assert.Equal(["read", "write"], _faults.Select(e => e.Message));
    }

    [Fact]
    public void AGeneratorThatCannotMakeNewWorldsGivesNoSettings()
    {
        // Said for the player (its settings are missing), or a fault: none either way, and only the fault is one.
        Assert.Null(Of(new MadeUpGenerator { New = () => throw new InvalidOperationException("no settings") }).NewWorldSettings());
        Assert.Empty(_faults);
        Assert.Null(Of(new MadeUpGenerator { New = () => throw new NotSupportedException("broken") }).NewWorldSettings());
        Assert.Single(_faults);
    }

    [Fact]
    public void AFaultWithNoExtensionToTurnOffIsSaidAllTheSame()
    {
        var generator = new ModGenerator(new MadeUpGenerator { Ready = () => throw new NotSupportedException("broken") }, null);

        Assert.Equal(Failed, Assert.Throws<InvalidOperationException>(() => generator.Rules(MadeUpGenerator.Only, null)).Message);
    }

    [Fact]
    public void AWorldItLaysOutAnswersForItsPoints()
    {
        var rules = Of(new MadeUpGenerator()).Rules(MadeUpGenerator.Only, null);
        var ground = rules.LayOut(1);

        Assert.Equal(("Made up", "1.2.3", "as made", true), (rules.Name, rules.Version, rules.Settings, rules.Slow));
        Assert.Equal((16, 40f, 0.5f), (ground.Biome(1f, 2f), ground.Height(1f, 2f, out _), ground.Forest(1f, 2f)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhetherTheGameAsksWorldhallaForItIsPassedOn(bool through)
    {
        var rules = Of(new MadeUpGenerator { Ground = new MadeUpGenerator.Flat(through) }).Rules(MadeUpGenerator.Only, null);

        Assert.Equal(through, Assert.IsAssignableFrom<IWorldhallaGround>(rules.LayOut(1)).ThroughWorldhalla);
    }

    [Fact]
    public void AFaultAnsweringForAPointIsSaidWhateverWasAsked()
    {
        var ground = Of(new MadeUpGenerator { Ground = new MadeUpGenerator.Broken() }).Rules(MadeUpGenerator.Only, null).LayOut(1);

        Assert.False(Assert.IsAssignableFrom<IWorldhallaGround>(ground).ThroughWorldhalla);
        Assert.Equal(Failed, Assert.Throws<InvalidOperationException>(() => ground.Biome(0f, 0f)).Message);
        Assert.Equal(Failed, Assert.Throws<InvalidOperationException>(() => ground.Height(0f, 0f, out _)).Message);
        Assert.Equal(Failed, Assert.Throws<InvalidOperationException>(() => ground.Forest(0f, 0f)).Message);
        Assert.Equal(["no biome", "no height", "no forest"], _faults.Select(e => e.Message));
    }
}
