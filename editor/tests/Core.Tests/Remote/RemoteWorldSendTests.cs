using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Uploading a save (RemoteWorld.Send): the server has a complete save, the old or the new one, wherever it is cut
/// short; a world saved there meanwhile is never written over; and only what changed goes up.
/// </summary>
[Collection("World files")]
public sealed class RemoteWorldSendTests
{
    [Fact]
    public void OnlyWhatChangedGoesUpTheMarkerIsNamedLastAndTheOlderSaveGoesAfter()
    {
        using var r = new RemoteRun();
        r.Open();
        int before = Directory.GetFiles(r.Server.World, "*.chunk").Length;
        r.Save();
        Assert.True(r.World.NotUploaded);
        Assert.Equal(RemoteWorld.State.Same, r.World.Send());
        Assert.False(r.World.NotUploaded);
        Assert.Equal(r.Here, r.There);
        var done = r.Server.Done;
        int marker = done.FindIndex(d => d.StartsWith("name _main.", StringComparison.Ordinal) && d.EndsWith(".ok", StringComparison.Ordinal));
        Assert.True(marker > 0);
        Assert.All(done.Take(marker), d => Assert.False(d.StartsWith("drop", StringComparison.Ordinal), d));
        Assert.All(done.Skip(marker + 1), d => Assert.StartsWith("drop", d));
        // The older save's marker goes before its files.
        Assert.EndsWith(".ok", done[marker + 1]);
        Assert.All(done.Where(d => d.StartsWith("put", StringComparison.Ordinal)), d => Assert.StartsWith("put vwe-upload.", d));
        Assert.True(done.Count(d => d.StartsWith("put", StringComparison.Ordinal) && d.EndsWith(".chunk", StringComparison.Ordinal)) < before, string.Join("\n", done));
        // Nothing is left but the save.
        Assert.Equal(r.There.Split('\n').Length, Directory.GetFiles(r.Server.World).Length);
    }

    [Fact]
    public void ASecondSaveGoesUpFromTheFirst()
    {
        using var r = new RemoteRun();
        r.Open();
        for (int i = 0; i < 3; i++)
        {
            r.Save();
            Assert.Equal(RemoteWorld.State.Same, r.World.Check());
            Assert.Equal(RemoteWorld.State.Same, r.World.Send());
            Assert.Equal(r.Here, r.There);
        }
    }

    // Every step the connection can be lost at, before the server did it (a file half written) or after (its answer
    // lost): the server's save is whole, the older or the new one, and trying again finishes the upload.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AConnectionLostAtAnyStepLeavesACompleteSave(bool answerLost)
    {
        for (int step = 0; ; step++)
        {
            using var r = new RemoteRun();
            r.Open();
            string old = r.There;
            r.Save();
            (r.Server.CutAfter, r.Server.AnswerLost) = (step, answerLost);
            Exception? ex = Record.Exception(() => { r.World.Send(); });
            bool cut = r.Server.CutAfter < 0;
            string now = r.There;
            Assert.True(now == old || now == r.Here, $"step {step}: {now}");
            Assert.True(ex is null or RemoteException, $"step {step}: {ex}");
            r.Server.Heal();
            Assert.Equal(RemoteWorld.State.Same, r.World.Send());
            Assert.False(r.World.NotUploaded, $"step {step}");
            Assert.Equal(r.Here, r.There);
            Assert.DoesNotContain(Directory.GetFiles(r.Server.World), f => Path.GetFileName(f).StartsWith("vwe-", StringComparison.Ordinal));
            if (!cut)
            {
                Assert.True(step > 8, $"only {step} steps");
                return;
            }
        }
    }

    [Fact]
    public void AnUploadWhoseEndWasNotKnownIsFoundByAnotherRun()
    {
        using var r = new RemoteRun();
        r.Open();
        r.Save();
        r.Server.AnswerLost = true;
        r.Server.Before = d =>
        {
            if (d.StartsWith("name", StringComparison.Ordinal) && d.EndsWith(".ok", StringComparison.Ordinal))
            {
                r.Server.CutAfter = 0;
            }
        };
        Assert.True(Assert.Throws<RemoteException>(() => { r.World.Send(); }).Lost);
        r.Server.Before = null;
        r.Server.Heal();
        Assert.Equal(new RemoteWorld.Found(NotUploaded: false, Changed: false), r.Again().Look());
    }

    // The first try's last step takes effect only while the next try uploads: the server's save is that one now, and
    // none of its files may be taken for something left over.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEarlierUploadThatEndsDuringTheNextOneIsKept(bool savedAgain)
    {
        using var r = new RemoteRun();
        r.Open();
        r.Save();
        string first = r.Here;
        int number = WorldSave.CommittedSave(r.World.Copy);
        // Lost before the marker gets its name, every other file in place.
        r.Server.Before = d => r.Server.CutAfter = d.StartsWith("name", StringComparison.Ordinal) && d.EndsWith(".ok", StringComparison.Ordinal) ? 0 : null;
        Assert.Throws<RemoteException>(() => { r.World.Send(); });
        r.Server.Heal();
        if (savedAgain)
        {
            r.Save();
        }
        string marker = RemoteListing.MainFile(number, ".ok");
        bool ended = false;
        r.Server.Before = d =>
        {
            if (!ended && d.StartsWith("put", StringComparison.Ordinal))
            {
                ended = true;
                File.Copy(Path.Combine(r.World.Copy, marker), Path.Combine(r.Server.World, marker));
                Assert.Equal(first, r.There);
            }
            else if (ended)
            {
                // Whole at every change after it.
                _ = r.There;
            }
        };
        Assert.Equal(RemoteWorld.State.Same, r.World.Send());
        Assert.True(ended);
        Assert.False(r.World.NotUploaded);
        Assert.Equal(r.Here, r.There);
        Assert.DoesNotContain(Directory.GetFiles(r.Server.World), f => Path.GetFileName(f).StartsWith("vwe-", StringComparison.Ordinal));
    }

    [Fact]
    public void AWorldSavedOnTheServerSinceIsNotWrittenOver()
    {
        using var r = new RemoteRun();
        r.Open();
        r.Save();
        r.Server.GameSaves();
        string game = r.There;
        Assert.Equal(RemoteWorld.State.Changed, r.World.Check());
        Assert.Equal(WorldSave.CommittedSave(r.Server.World), r.World.Newer);
        Assert.Equal(RemoteWorld.State.Changed, r.World.Send());
        Assert.Empty(r.Server.Done);
        Assert.Equal(game, r.There);
    }

    // Saved between the first look and the last step, at every step: the game's save stays, and the upload's files go.
    [Fact]
    public void AWorldSavedDuringTheUploadIsNotWrittenOver()
    {
        for (int step = 0; ; step++)
        {
            using var r = new RemoteRun();
            r.Open();
            r.Save();
            int at = 0;
            bool marked = false;
            string? game = null;
            r.Server.Before = d =>
            {
                marked |= d.StartsWith("name", StringComparison.Ordinal) && d.EndsWith(".ok", StringComparison.Ordinal);
                if (at++ == step && !marked)
                {
                    r.Server.GameSaves();
                    game = r.There;
                }
            };
            var state = r.World.Send();
            if (game == null)
            {
                Assert.True(step > 4, $"only {step} steps");
                return;
            }
            Assert.Equal(RemoteWorld.State.Changed, state);
            Assert.Equal(game, r.There);
            Assert.DoesNotContain(Directory.GetFiles(r.Server.World), f => Path.GetFileName(f).StartsWith("vwe-", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void AServerWritingASaveIsLeftAloneAndWhatStaysTheSameIsNoSave()
    {
        using var r = new RemoteRun();
        r.Open();
        r.Save();
        int next = WorldSave.CommittedSave(r.Server.World) + 1;
        string half = Path.Combine(r.Server.World, $"_main.{next}.db2");
        File.WriteAllText(half, "half");
        Assert.Equal(RemoteWorld.State.Saving, r.World.Check());
        File.AppendAllText(half, "more");
        Assert.Equal(RemoteWorld.State.Saving, r.World.Check());
        Assert.Equal(RemoteWorld.State.Same, r.World.Check());
        Assert.Equal(RemoteWorld.State.Same, r.World.Send());
        Assert.Equal(r.Here, r.There);
    }

    [Fact]
    public void AServerThatRefusesToWriteKeepsItsSaveAndTheCopyItsOwn()
    {
        using var r = new RemoteRun();
        r.Open();
        string old = r.There;
        r.Save();
        r.Server.ReadOnly = true;
        Assert.Throws<RemoteException>(() => { r.World.Send(); });
        Assert.Equal(old, r.There);
        Assert.True(r.World.NotUploaded);
        r.Server.ReadOnly = false;
        Assert.Equal(RemoteWorld.State.Same, r.World.Send());
        Assert.Equal(r.Here, r.There);
    }

    [Fact]
    public void AFileThatDidNotArriveWholeIsNotNamed()
    {
        using var r = new RemoteRun();
        r.Open();
        string old = r.There;
        r.Save();
        // A full disk that says nothing: what is read back is cut short.
        var cut = new RemoteWorld("user@host:22", StandInServer.Folder, () => new Shortening(r.Server.Connect()), r.Copies);
        cut.Look();
        cut.Prepare(goOn: true);
        Assert.Equal("remote.error.size", RemoteWorldOpenTests.KeyOf(Assert.Throws<RemoteException>(() => { cut.Send(); })));
        Assert.True(cut.NotUploaded);
        Assert.Equal(old, r.There);
        Assert.DoesNotContain(Directory.GetFiles(r.Server.World), f => Path.GetFileName(f).StartsWith("vwe-", StringComparison.Ordinal));
    }

    [Fact]
    public void ANewDateOnTheSameContentsIsTheSameWorld()
    {
        using var r = new RemoteRun();
        r.Open();
        foreach (string f in Directory.GetFiles(r.Server.World))
        {
            File.SetLastWriteTimeUtc(f, new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        }
        Assert.Equal(RemoteWorld.State.Same, r.World.Check());
        // The same size and another date, with other contents: another world.
        string chunk = Directory.GetFiles(r.Server.World, "*.chunk")[0];
        byte[] bytes = File.ReadAllBytes(chunk);
        bytes[^1] ^= 1;
        File.WriteAllBytes(chunk, bytes);
        Assert.Equal(RemoteWorld.State.Changed, r.World.Check());
    }

    [Fact]
    public void WhatIsNotTheWorldsOnTheServerIsNeverTouched()
    {
        using var r = new RemoteRun();
        File.WriteAllText(Path.Combine(r.Server.World, "notes.txt"), "mine");
        r.Open();
        Assert.False(File.Exists(Path.Combine(r.World.Copy, "notes.txt")));
        r.Save();
        r.World.Send();
        Assert.Equal("mine", File.ReadAllText(Path.Combine(r.Server.World, "notes.txt")));
    }

    /// <summary>A server that keeps half of every file, and says nothing.</summary>
    private sealed class Shortening(IRemoteFiles files) : IRemoteFiles
    {
        public string Home => files.Home;
        public string? Identity => files.Identity;
        public IReadOnlyList<RemoteEntry> List(string folder) => files.List(folder);
        public void Read(string path, Stream target) => files.Read(path, target);
        public void Rename(string path, string newPath) => files.Rename(path, newPath);
        public void Delete(string path) => files.Delete(path);
        public void Dispose() => files.Dispose();

        public void Write(string path, Stream source)
        {
            byte[] half = new byte[source.Length / 2];
            source.ReadExactly(half);
            files.Write(path, new MemoryStream(half));
        }
    }
}
