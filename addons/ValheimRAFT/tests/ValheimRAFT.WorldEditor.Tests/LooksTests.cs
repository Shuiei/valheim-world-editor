using ValheimWorldEditor.Sdk;
using Xunit;

namespace ValheimRAFT.WorldEditor.Tests;

public sealed class LooksTests : IDisposable
{
    private readonly PluginFolder _mod = new();
    private readonly List<string> _log = [];

    public void Dispose() => _mod.Dispose();

    [Theory]
    [InlineData("1.151.0", true)]
    [InlineData("2.0.0", true)]
    [InlineData("1.150.9", false)]
    [InlineData("unknown", false)]
    public void MaterialsNeedAnEditorThatDrawsThem(string editor, bool drawn) =>
        Assert.Equal(drawn, new Looks(new FakeHost { GameManagedFolder = "Managed" }, editor, _log.Add).Materials);

    [Theory]
    [InlineData("1.156.0", "Managed", true)]
    [InlineData("1.156.0", null, false)]
    [InlineData("1.155.9", "Managed", false)]
    public void TexturesByNameNeedANewerEditorStillAndValheim(string editor, string? game, bool drawn) =>
        Assert.Equal(drawn, new Looks(new FakeHost { GameManagedFolder = game }, editor, _log.Add).Textures);

    [Fact]
    public void MaterialsNeedValheim() => Assert.False(new Looks(new FakeHost(), "1.151.0", _log.Add).Materials);

    [Fact]
    public void APictureIsFoundByTheHashOfItsNameAndReadOnce()
    {
        _mod.Put(Looks.Sails, "waves.PNG", [1, 2, 3]);
        _mod.Put(Looks.Sails, "waves_normal.png", [4]);
        _mod.Put(Looks.Sails, "readme.txt", [5]);
        _mod.Put(Looks.Logos, "bear.jpg", [6]);
        var looks = _mod.Looks(_log.Add);

        byte[]? waves = looks.Picture(Looks.Sails, GameHash.Of("waves"));

        Assert.Equal([1, 2, 3], waves);
        Assert.Same(waves, looks.Picture(Looks.Sails, GameHash.Of("waves")));
        Assert.Equal([6], looks.Picture(Looks.Logos, GameHash.Of("bear")));
        Assert.All(["bear", "waves_normal", "readme"], n => Assert.Null(looks.Picture(Looks.Sails, GameHash.Of(n))));
        Assert.Empty(_log);
    }

    [Fact]
    public void APictureThatChangedIsReadAgain()
    {
        string path = _mod.Put(Looks.Logos, "bear.png", [1]);
        var looks = _mod.Looks();
        Assert.Equal([1], looks.Picture(Looks.Logos, GameHash.Of("bear")));

        _mod.Put(Looks.Logos, "bear.png", [2]);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));

        Assert.Equal([2], looks.Picture(Looks.Logos, GameHash.Of("bear")));
    }

    [Fact]
    public void ThePluginIsNotLookedForAtEachDraw()
    {
        var host = new FakeHost { Plugin = _mod.Plugin, GameManagedFolder = "Managed" };
        var looks = new Looks(host, "1.151.0", _log.Add);

        Assert.True(looks.Materials);
        Assert.Null(looks.Picture(Looks.Sails, 1));
        Assert.True(looks.Materials);

        Assert.Equal(1, host.Looks);
    }

    [Fact]
    public void APictureThatCannotBeReadIsToldOnceAndReadOnceItCan()
    {
        string path = _mod.Put(Looks.Logos, "bear.png", [1]);
        var looks = _mod.Looks(_log.Add);
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Null(looks.Picture(Looks.Logos, GameHash.Of("bear")));
            Assert.Null(looks.Picture(Looks.Logos, GameHash.Of("bear")));
        }

        Assert.Contains("bear.png", Assert.Single(_log), StringComparison.Ordinal);
        Assert.Equal([1], looks.Picture(Looks.Logos, GameHash.Of("bear")));
    }

    [Fact]
    public void APictureTooLargeToDrawIsTold()
    {
        string path = _mod.Put(Looks.Sails, "huge.png", []);
        using (var file = File.OpenWrite(path))
        {
            file.SetLength((16 << 20) + 1);
        }

        Assert.Null(_mod.Looks(_log.Add).Picture(Looks.Sails, GameHash.Of("huge")));
        Assert.Contains("16 MB", Assert.Single(_log), StringComparison.Ordinal);
    }

    [Fact]
    public void AFolderThatCannotBeListedIsTold()
    {
        // A file in the folder's place: no account can list it.
        string assets = Path.GetDirectoryName(Path.GetDirectoryName(_mod.Put(Looks.Logos, "bear.png", [1])))!;
        File.WriteAllBytes(Path.Join(assets, Looks.Sails), []);
        var looks = _mod.Looks(_log.Add);

        Assert.Null(looks.Picture(Looks.Sails, GameHash.Of("waves")));
        // The other folder's pictures are still there.
        Assert.Equal([1], looks.Picture(Looks.Logos, GameHash.Of("bear")));
        Assert.Contains(Looks.Sails, Assert.Single(_log), StringComparison.Ordinal);
    }
}
