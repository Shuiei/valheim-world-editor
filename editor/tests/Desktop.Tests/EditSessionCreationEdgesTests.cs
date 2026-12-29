using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Mods' creation rules at their edges (EditSession.Created): rules that change nothing, that only turn an object, that
/// add one the game does not have, or that meet a kind nobody knows; and a step that takes away what is gone already.
/// Runs alone (the extensions in use are shared).
/// </summary>
[Collection("DataDir")]
public sealed class EditSessionCreationEdgesTests : IDisposable
{
    private static readonly int Rock = StableHash.Of("Rock_4"), Oak = StableHash.Of("Oak1");

    /// <summary>Forgets the extensions in use.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>Does this to every step that makes something, whatever the kinds.</summary>
    private sealed class Rules(Action<ICreation> made) : IWorldEditorExtension, ICreationRules
    {
        public void Register(IExtensionRegistry registry) => registry.AddCreationRules(this);

        public bool Covers(string prefab) => true;

        public void Created(ICreation creation) => made(creation);
    }

    private static (NewObject, bool) New(int prefab, Vector3 at, float turn = 0f, float scale = 0f) => (new NewObject(0, prefab, at, new Vector3(0, turn, 0), scale), false);

    [Fact]
    public void RulesThatChangeNothingLeaveTheStepAsItIs()
    {
        int steps = 0;
        ModExtensions.UseForTests(("Watching", new Rules(_ => steps++)));
        var s = TestScenes.Flat(1);

        int made = Assert.Single(s.Commit("Put", null, [], [New(Oak, new Vector3(12, 30, 5), 45f)]));

        Assert.Equal(1, steps);
        var oak = s.Scene.Things[made];
        Assert.Equal((Oak, new Vector3(12, 30, 5), new Vector3(0, 45, 0)), (oak.Prefab, oak.Position, oak.Rotation));
    }

    [Fact]
    public void AnObjectTheRulesTurnKeepsItsSize()
    {
        ModExtensions.UseForTests(("Unturned", new Rules(made =>
        {
            foreach (var obj in made.Objects)
            {
                obj.SetTurn(Quaternion.Identity);
            }
        })));
        var s = TestScenes.Flat(1);

        int made = Assert.Single(s.Commit("Put", null, [], [New(Rock, new Vector3(10, 30, 5), 90f, 2f)]));

        Assert.Equal(Vector3.Zero, s.Scene.Things[made].Rotation);
        Assert.Equal(2f, s.Scene.Things[made].Scale);
    }

    [Fact]
    public void AnObjectTheGameDoesNotHaveIsNotAdded()
    {
        ModExtensions.UseForTests(("Adding", new Rules(made =>
        {
            made.Add("vwe_no_such_thing", new Vector3(14, 30, 5), Vector3.Zero);
            made.Add("Oak1", new Vector3(16, 30, 5), Vector3.Zero);
        })));
        var s = TestScenes.Flat(1);

        var made = s.Commit("Put", null, [], [New(Rock, new Vector3(10, 30, 5))]);

        Assert.Equal([Rock, Oak], made.Select(i => s.Scene.Things[i].Prefab));
        Assert.Equal(new Vector3(16, 30, 5), s.Scene.Things[made[1]].Position);
    }

    [Fact]
    public void AKindNobodyKnowsHasNoNameForTheRules()
    {
        var seen = new List<string>();
        ModExtensions.UseForTests(("Watching", new Rules(made => seen.AddRange(made.Objects.Select(o => o.Prefab)))));
        var s = TestScenes.Flat(1);
        int unknown = StableHash.Of("vwe_no_such_thing");

        int made = Assert.Single(s.Commit("Put", null, [], [New(unknown, new Vector3(10, 30, 5))]));

        Assert.Equal("", Assert.Single(seen));
        Assert.Equal(unknown, s.Scene.Things[made].Prefab);
    }

    [Fact]
    public void AnObjectPutWhereOneAlreadyGoneStoodIsMade()
    {
        var s = TestScenes.Flat(1);
        var at = new Vector3(10, 30, 5);
        int rock = Assert.Single(s.Commit("Put", null, [], [New(Rock, at)]));
        s.Commit("Delete", null, [rock], []);
        int steps = 0;
        ModExtensions.UseForTests(("Watching", new Rules(_ => steps++)));

        // The indices of no thing are passed over too.
        s.Commit("Put", null, [rock, -1, 999], [New(Rock, at)]);

        Assert.Equal(1, steps);
        Assert.Equal(1, s.Scene.Things.Count(t => !t.Gone));
    }
}
