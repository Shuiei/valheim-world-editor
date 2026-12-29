using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Linux's password store (SecretServiceStore) spoken to over a bus of the tests' own, with a stand-in service: secrets
/// kept, read, replaced and removed, a locked or missing keyring opened by asking the user, and everything that can go
/// wrong told apart.
/// </summary>
[Collection("DataDir")]
public sealed class SecretServiceStoreTests(LocalBus bus) : IClassFixture<LocalBus>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ASecretIsKeptReadReplacedAndRemoved()
    {
        var store = new SecretServiceStore(bus.Need());
        using FakeSecretService service = await FakeSecretService.Start(bus.Need());

        Assert.True(await store.Exists(Cancel));
        Assert.Null(await store.Read("a", Cancel));
        await store.Keep("a", " pässword = #1 ", Cancel);
        await store.Keep("b", "other", Cancel);
        Assert.Equal(" pässword = #1 ", await store.Read("a", Cancel));
        await store.Keep("a", "new", Cancel);
        Assert.Equal(("new", "other"), (await store.Read("a", Cancel), await store.Read("b", Cancel)));
        // Found again by the editor's name and the secret's, as the password manager lists them.
        Assert.Equal(2, service.Items.Count);
        Assert.All(service.Items, i => Assert.Equal(SecretServiceStore.Application, i.Attributes["application"]));

        await store.Forget("a", Cancel);
        await store.Forget("a", Cancel);

        Assert.Null(await store.Read("a", Cancel));
        Assert.Equal("other", Assert.Single(service.Items).Secret);
        Assert.Equal(0, service.Questions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ALockedKeyringIsUnlockedByTheUser(bool hides)
    {
        var store = new SecretServiceStore(bus.Need());
        using FakeSecretService service = await FakeSecretService.Start(bus.Need());
        await store.Keep("a", "secret", Cancel);
        (service.Locked, service.HidesLocked) = (true, hides);

        // Not to know whether it is there.
        Assert.True(await store.Exists(Cancel));
        Assert.Equal(0, service.Questions);
        Assert.Equal("secret", await store.Read("a", Cancel));

        Assert.Equal(1, service.Questions);
        service.Locked = true;
        await store.Keep("b", "more", Cancel);
        Assert.Equal(2, service.Items.Count);
    }

    [Fact]
    public async Task AKeyringIsMadeWhenThereIsNone()
    {
        var store = new SecretServiceStore(bus.Need());
        using FakeSecretService service = await FakeSecretService.Start(bus.Need());
        service.HasKeyring = false;

        // Reading makes none.
        Assert.Null(await store.Read("a", Cancel));
        Assert.Equal(0, service.Questions);
        await store.Keep("a", "secret", Cancel);

        Assert.Equal(1, service.Questions);
        Assert.Equal("secret", await store.Read("a", Cancel));
    }

    [Fact]
    public async Task AQuestionTheUserClosesLeavesItLocked()
    {
        var store = new SecretServiceStore(bus.Need());
        using FakeSecretService service = await FakeSecretService.Start(bus.Need());
        await store.Keep("a", "secret", Cancel);
        (service.Locked, service.User) = (true, false);

        var refused = await Assert.ThrowsAsync<SecretStoreException>(() => store.Read("a", Cancel));

        Assert.Equal(SecretTrouble.Locked, refused.Trouble);
        Assert.Equal("secret", Assert.Single(service.Items).Secret);
    }

    [Fact]
    public async Task AQuestionLeftOpenIsGivenUpOn()
    {
        var store = new SecretServiceStore(bus.Need());
        using FakeSecretService service = await FakeSecretService.Start(bus.Need());
        await store.Keep("a", "secret", Cancel);
        (service.Locked, service.User) = (true, null);
        using var keeper = new StandInStore();
        SecretKeeper.Store = store;
        SecretKeeper.Limit = TimeSpan.FromSeconds(2);

        SecretAnswer answer = await SecretKeeper.Read("a");

        Assert.Equal((null, SecretTrouble.NoAnswer), (answer.Value, answer.Trouble));
        // The next question is asked all the same.
        service.User = true;
        SecretKeeper.Limit = TimeSpan.FromSeconds(30);
        Assert.Equal("secret", (await SecretKeeper.Read("a")).Value);
    }

    [Theory]
    [InlineData("OpenSession", "org.freedesktop.DBus.Error.NoReply", SecretTrouble.NoAnswer)]
    [InlineData("GetSecret", "org.freedesktop.Secret.Error.IsLocked", SecretTrouble.Locked)]
    [InlineData("GetSecret", "org.example.Error", SecretTrouble.Failed)]
    public async Task WhatTheServiceRefusesIsTold(string method, string error, SecretTrouble expected)
    {
        var store = new SecretServiceStore(bus.Need());
        using FakeSecretService service = await FakeSecretService.Start(bus.Need());
        await store.Keep("a", "secret", Cancel);
        service.Fails = (method, error);

        var refused = await Assert.ThrowsAsync<SecretStoreException>(() => store.Read("a", Cancel));

        Assert.Equal(expected, refused.Trouble);
        Assert.Contains("the test says so", refused.Message);
    }

    [Fact]
    public async Task WithNoServiceOnTheBusThereIsNoStore()
    {
        var store = new SecretServiceStore(bus.Need());

        Assert.False(await store.Exists(Cancel));
        var refused = await Assert.ThrowsAsync<SecretStoreException>(() => store.Keep("a", "secret", Cancel));

        Assert.Equal(SecretTrouble.NoStore, refused.Trouble);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unix:path=/nowhere/at/all")]
    [InlineData("not an address")]
    public async Task WithNoBusThereIsNoStore(string? address)
    {
        var store = new SecretServiceStore(address);

        Assert.False(await store.Exists(Cancel));
        var refused = await Assert.ThrowsAsync<SecretStoreException>(() => store.Read("a", Cancel));

        Assert.Equal(SecretTrouble.NoStore, refused.Trouble);
    }

    [Theory]
    [InlineData("org.freedesktop.DBus.Error.ServiceUnknown", SecretTrouble.NoStore)]
    [InlineData("org.freedesktop.DBus.Error.NameHasNoOwner", SecretTrouble.NoStore)]
    [InlineData("org.freedesktop.DBus.Error.Spawn.ExecFailed", SecretTrouble.NoStore)]
    [InlineData("org.freedesktop.DBus.Error.Timeout", SecretTrouble.NoAnswer)]
    [InlineData("org.freedesktop.DBus.Error.TimedOut", SecretTrouble.NoAnswer)]
    [InlineData("org.freedesktop.DBus.Error.AccessDenied", SecretTrouble.Failed)]
    public void AnErrorsNameTellsWhatHappened(string error, SecretTrouble expected) =>
        Assert.Equal(expected, SecretServiceStore.TroubleOf(error));

    [Fact]
    public void TheBusIsFoundWithoutItsVariable()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the session bus is Linux's");
        string? address = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS"), runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        string dir = Path.Combine(Path.GetTempPath(), "vwe-run-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        try
        {
            Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", "unix:path=/given");
            Assert.Equal("unix:path=/given", SecretServiceStore.SessionBus());
            Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", null);
            Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", dir);
            Assert.Null(SecretServiceStore.SessionBus());
            File.WriteAllText(Path.Combine(dir, "bus"), "");
            Assert.Equal($"unix:path={dir}/bus", SecretServiceStore.SessionBus());
            // Neither: where systemd puts it, for this user. Only the address: nothing is asked there.
            Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", null);
            string? usual = SecretServiceStore.SessionBus();
            Assert.True(usual == null || usual.StartsWith("unix:path=/run/user/", StringComparison.Ordinal), usual);
        }
        finally
        {
            Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", address);
            Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", runtime);
            Directory.Delete(dir, true);
        }
    }
}
