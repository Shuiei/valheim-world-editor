using TerrainEditor.App;
using ValheimGen;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The running extensions' world rules providers (ModExtensions.FirstRules, MadeBy): asked in the order they registered
/// until one answers; one that throws turns its extension off, its other providers no longer asked. Runs alone (the
/// extensions in use are shared).
/// </summary>
[Collection("DataDir")]
public sealed class ModExtensionsWorldRulesTests : IDisposable
{
    /// <summary>Forgets the extensions in use.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>An extension registering these providers.</summary>
    private sealed class Providers(params IWorldRulesProvider[] providers) : IWorldEditorExtension
    {
        public void Register(IExtensionRegistry registry)
        {
            foreach (var p in providers)
            {
                registry.AddWorldRules(p);
            }
        }
    }

    /// <summary>A provider that throws for a new world, and names this mod as a world's maker.</summary>
    private sealed class Provider(string? mod, bool fail = false) : IWorldRulesProvider
    {
        public int Asked { get; private set; }

        public Task<WorldRules?> ForWorld(WorldRulesRequest world) => ForNewWorld();

        public Task<WorldRules?> ForNewWorld()
        {
            Asked++;
            return fail ? throw new InvalidOperationException("no") : Task.FromResult<WorldRules?>(null);
        }

        public string? MadeBy(IReadOnlyList<string> startingGlobalKeys) => startingGlobalKeys.Contains("made_by_test") ? mod : null;
    }

    [Fact]
    public async Task AfterAProviderThrowsItsExtensionsOthersAreNotAsked()
    {
        Provider broken = new(null, fail: true), beside = new(null), fine = new(null);
        ModExtensions.UseForTests(("Broken", new Providers(broken, beside)), ("Fine", new Providers(fine)));

        Assert.Null(await ModExtensions.FirstRules(p => p.ForNewWorld()));

        Assert.Equal((1, 0, 1), (broken.Asked, beside.Asked, fine.Asked));
        Assert.Equal(ModExtensions.Status.Failed, ModExtensions.Offered.Single(e => e.Mod == "Broken").State);
        Assert.Equal(ModExtensions.Status.Running, ModExtensions.Offered.Single(e => e.Mod == "Fine").State);
    }

    [Fact]
    public void AWorldsMakerIsTheFirstNamed()
    {
        ModExtensions.UseForTests(("Mod", new Providers(new Provider(null), new Provider(""), new Provider("World Maker"), new Provider("Another"))));

        Assert.Equal("World Maker", ModExtensions.MadeBy(["made_by_test"]));
        Assert.Null(ModExtensions.MadeBy(["other"]));
    }
}
