using System.Globalization;
using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Objects tied to a root that names them (ObjectTies, a manifest's "ties"): read from the manifests, a root's group made
/// of the members naming one of its ids (a list of ids in a byte array, or a single int or long), and a pasted copy given
/// ids of its own: the root and its copied members renamed alike, members whose root was not copied let go, a list kept
/// to the members copied. Runs alone, without the player's own Valheim and profiles.
/// </summary>
[Collection("DataDir")]
public sealed class ObjectTiesTests : ModManifestsTestBase
{
    // A made-up mod's trains (a list of 12-byte ids in a byte array; each wagon names itself) and decks (a long).
    private const string Trains = """
        {
          "version": 1,
          "ties": [
            { "name": "train", "root": "Wagons", "member": "Self", "idBytes": 12 },
            { "root": "DeckKey", "member": "OnDeck" },
            { "root": "Broken" },
            { "root": "R", "member": "M", "idBytes": 0 }
          ]
        }
        """;

    private static readonly TieRule Train = new("train", StableHash.Of("Wagons"), StableHash.Of("Self"), 12);
    private static readonly TieRule Deck = new(LinkRule.DefaultName, StableHash.Of("DeckKey"), StableHash.Of("OnDeck"), 0);

    // The wagons a train pushes, named apart from those it pulls: the same members.
    private static readonly TieRule Pushed = new("train", StableHash.Of("Pushed"), StableHash.Of("Self"), 12);

    private static byte[] Id(byte n) => [n, 0, 0, 0, 0, 0, 0, 0, 7, 0, 0, 0];

    private static ObjectField Bytes(string key, params byte[][] ids) => new("bytes", StableHash.Of(key), Convert.ToBase64String([.. ids.SelectMany(i => i)]));

    private static ObjectField Long(string key, long v) => new("longs", StableHash.Of(key), v.ToString(CultureInfo.InvariantCulture));

    private static NewObject Made(params ObjectField[] data) => new(0, StableHash.Of("thing"), Vector3.Zero, Vector3.Zero, 0, Data: data);

    private static ZdoData Data(NewObject o)
    {
        var z = new ZdoData();
        foreach (var f in o.Data!)
        {
            z.Set(f.Section, f.Key, f.Value);
        }
        return z;
    }

    private static string? Value(NewObject o, string key) => o.Data!.Single(f => f.Key == StableHash.Of(key)).Value;

    [Fact]
    public void AManifestsTiesAreRead()
    {
        Manifest("Trains", Trains);

        Assert.Equal(1, ModManifests.Refresh(Settings));

        Assert.Equal([Train, Deck], ObjectTies.Current);
        ModManifests.Forget();
        Assert.Empty(ObjectTies.Current);
    }

    [Fact]
    public void ARootsGroupIsTheMembersNamingItsIds()
    {
        NewObject[] objects =
        [
            Made(Bytes("Wagons", Id(1), Id(2), Id(9))),
            Made(Bytes("Self", Id(2))),
            Made(Bytes("Self", Id(1))),
            Made(Bytes("Self", Id(5))),
            Made(Long("DeckKey", 77)),
            Made(Long("OnDeck", 77)),
            Made(Long("OnDeck", 78)),
        ];

        var groups = ObjectTies.Groups([.. objects.Select((o, i) => (i, Data(o)))], [Train, Deck]);

        // The train's wagons in its order (the one it names that is not there left out), the deck's piece; a wagon
        // and a piece no root names stand alone.
        Assert.Equal(2, groups.Count);
        Assert.Equal([0, 2, 1], groups[0].Group);
        Assert.Equal(Train, groups[0].Rule);
        Assert.Equal([4, 5], groups[1].Group);
        Assert.Equal(Deck, groups[1].Rule);
    }

    [Fact]
    public void GroupsSharingAnObjectMakeOne()
    {
        // A train whose second wagon is a deck holding a floor: the floor goes with the train.
        NewObject[] objects =
        [
            Made(Bytes("Wagons", Id(1), Id(2))),
            Made(Bytes("Self", Id(1))),
            Made(Bytes("Self", Id(2)), Long("DeckKey", 77)),
            Made(Long("OnDeck", 77)),
        ];

        var (group, rule) = Assert.Single(ObjectTies.Groups([.. objects.Select((o, i) => (i, Data(o)))], [Train, Deck]));

        Assert.Equal([0, 1, 2, 3], group);
        Assert.Equal(Train, rule);
    }

    [Fact]
    public void APastedTrainKeepsItsCopiedWagonsUnderIdsOfItsOwn()
    {
        NewObject[] copy =
        [
            Made(Bytes("Wagons", Id(1), Id(2), Id(3))),
            Made(Bytes("Self", Id(2)), new ObjectField("ints", StableHash.Of("Coal"), "5")),
            Made(Bytes("Self", Id(1))),
            Made(Bytes("Self", Id(8))),
        ];

        var made = ObjectTies.Remap(copy, [Train]);

        byte[] wagons = Convert.FromBase64String(Value(made[0], "Wagons")!);
        // The copy's two wagons, in the train's order; the third was not copied.
        Assert.Equal(24, wagons.Length);
        Assert.Equal(Value(made[2], "Self"), Convert.ToBase64String(wagons[..12]));
        Assert.Equal(Value(made[1], "Self"), Convert.ToBase64String(wagons[12..]));
        Assert.NotEqual(Convert.ToBase64String(Id(1)), Value(made[2], "Self"));
        Assert.Equal("5", Value(made[1], "Coal"));
        // A wagon of another train, not copied with it: no longer one.
        Assert.Null(Value(made[3], "Self"));
    }

    [Fact]
    public void TwoTiesOfOneMemberKeyKeepEachOthersMembers()
    {
        NewObject[] copy =
        [
            Made(Bytes("Wagons", Id(1)), Bytes("Pushed", Id(2), Id(3))),
            Made(Bytes("Self", Id(1))),
            Made(Bytes("Self", Id(2))),
            Made(Bytes("Self", Id(8))),
        ];

        var made = ObjectTies.Remap(copy, [Train, Pushed]);

        Assert.Equal(Value(made[1], "Self"), Value(made[0], "Wagons"));
        Assert.Equal(Value(made[2], "Self"), Value(made[0], "Pushed"));
        Assert.NotEqual(Convert.ToBase64String(Id(1)), Value(made[1], "Self"));
        Assert.NotEqual(Convert.ToBase64String(Id(2)), Value(made[2], "Self"));
        // Named by neither: let go.
        Assert.Null(Value(made[3], "Self"));
        var (group, _) = Assert.Single(ObjectTies.Groups([.. copy.Select((o, i) => (i, Data(o)))], [Train, Pushed]));
        Assert.Equal([0, 1, 2], group.Order());
    }

    [Fact]
    public void ANumberOfAnotherSizeThanTheIdsIsNoRoot()
    {
        // A cart keeps the player holding it where a train names the wagons it pushes.
        NewObject[] copy = [Made(Long("Pushed", 77)), Made(Bytes("Self", Id(1)))];

        var made = ObjectTies.Remap(copy, [Pushed]);

        Assert.Equal("77", Value(made[0], "Pushed"));
        Assert.Empty(ObjectTies.Groups([.. copy.Select((o, i) => (i, Data(o)))], [Pushed]));
    }

    [Fact]
    public void EachPastedCopyGetsIdsOfItsOwn()
    {
        NewObject[] copy = [Made(Long("DeckKey", 77)), Made(Long("OnDeck", 77))];

        var first = ObjectTies.Remap(copy, [Deck]);
        var second = ObjectTies.Remap(copy, [Deck]);

        Assert.Equal(Value(first[0], "DeckKey"), Value(first[1], "OnDeck"));
        Assert.NotEqual("77", Value(first[0], "DeckKey"));
        Assert.NotEqual(Value(first[0], "DeckKey"), Value(second[0], "DeckKey"));
    }

    [Fact]
    public void ARootAloneStillGetsANewSingleId()
    {
        var made = ObjectTies.Remap([Made(Long("DeckKey", 77)), Made(Long("OnDeck", 70))], [Deck]);

        Assert.NotEqual("77", Value(made[0], "DeckKey"));
        Assert.Null(Value(made[1], "OnDeck"));
    }

    [Fact]
    public void ObjectsWithoutTiesComeBackAsTheyWere()
    {
        NewObject[] copy = [Made(new ObjectField("ints", StableHash.Of("Coal"), "5")), new(0, 1, Vector3.Zero, Vector3.Zero, 0)];

        var made = ObjectTies.Remap(copy, [Train, Deck]);

        Assert.Same(copy[0], made[0]);
        Assert.Same(copy[1], made[1]);
        Assert.False(ObjectTies.AnyIn(copy, [Train, Deck]));
    }

    [Fact]
    public void EveryPieceOnADeckGoesWithIt()
    {
        // All the pieces built on a flatbed hold the flatbed's own number: only the first one went with it.
        NewObject[] objects =
        [
            Made(Long("OnDeck", 77)),
            Made(Long("DeckKey", 77)),
            Made(Long("OnDeck", 77)),
            Made(Long("OnDeck", 78)),
            Made(Long("OnDeck", 77)),
        ];

        var (group, rule) = Assert.Single(ObjectTies.Groups([.. objects.Select((o, i) => (i, Data(o)))], [Deck]));
        Assert.Equal([0, 1, 2, 4], group.Order());
        Assert.Equal(1, group[0]);
        Assert.Equal(Deck, rule);

        // Pasted: all of them on the new deck.
        var made = ObjectTies.Remap(objects, [Deck]);
        string id = Value(made[1], "DeckKey")!;
        Assert.NotEqual("77", id);
        Assert.Equal([id, id, null, id], made.Where((_, i) => i != 1).Select(o => Value(o, "OnDeck")));
    }

    private static ObjectField Int(string key, int v) => new("ints", StableHash.Of(key), v.ToString(CultureInfo.InvariantCulture));

    [Fact]
    public void AnIdMayBeAnInt()
    {
        NewObject[] objects = [Made(Int("DeckKey", 7)), Made(Int("OnDeck", 7)), Made(Int("OnDeck", 7)), Made(Int("OnDeck", 8))];

        Assert.Equal([0, 1, 2], Assert.Single(ObjectTies.Groups([.. objects.Select((o, i) => (i, Data(o)))], [Deck])).Group);

        // Pasted: a new int, the same in the deck and in each piece on it; a piece of no deck copied is let go.
        var made = ObjectTies.Remap(objects, [Deck]);
        string id = Value(made[0], "DeckKey")!;
        Assert.NotEqual("7", id);
        Assert.True(int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out _), id);
        Assert.Equal([id, id, null], made.Skip(1).Select(o => Value(o, "OnDeck")));
        Assert.All(made, o => Assert.Equal("ints", Assert.Single(o.Data!).Section), throwIfEmpty: true);
    }

    [Fact]
    public void AByteArrayIsOneIdWhereTheRuleGivesNoSize()
    {
        NewObject[] objects = [Made(Bytes("DeckKey", Id(1), Id(2))), Made(Bytes("OnDeck", Id(1), Id(2))), Made(Bytes("OnDeck", Id(1)))];

        Assert.Equal([0, 1], Assert.Single(ObjectTies.Groups([.. objects.Select((o, i) => (i, Data(o)))], [Deck])).Group);

        var made = ObjectTies.Remap(objects, [Deck]);
        Assert.Equal(24, Convert.FromBase64String(Value(made[0], "DeckKey")!).Length);
        Assert.Equal(Value(made[0], "DeckKey"), Value(made[1], "OnDeck"));
        Assert.Null(Value(made[2], "OnDeck"));
    }

    [Fact]
    public void AGroupSharingObjectsWithTwoOthersJoinsThem()
    {
        // Two trains, a wagon of the first a deck, a wagon of the second standing on it.
        NewObject[] objects =
        [
            Made(Bytes("Wagons", Id(1))),
            Made(Bytes("Self", Id(1)), Long("DeckKey", 77)),
            Made(Bytes("Wagons", Id(2))),
            Made(Bytes("Self", Id(2)), Long("OnDeck", 77)),
        ];

        var (group, rule) = Assert.Single(ObjectTies.Groups([.. objects.Select((o, i) => (i, Data(o)))], [Train, Deck]));

        Assert.Equal([0, 1, 2, 3], group);
        Assert.Equal(Train, rule);
    }

    [Theory]
    [InlineData("ints", "seven")]
    [InlineData("longs", "seven")]
    [InlineData("bytes", "not base64")]
    [InlineData("bytes", "")]
    public void AnIdThatCannotBeReadIsLeftAsItIs(string section, string value)
    {
        NewObject[] copy = [Made(new ObjectField(section, StableHash.Of("DeckKey"), value)), Made(new ObjectField(section, StableHash.Of("OnDeck"), value))];

        var made = ObjectTies.Remap(copy, [Deck]);

        Assert.Same(copy[0], made[0]);
        Assert.Same(copy[1], made[1]);
    }
}
