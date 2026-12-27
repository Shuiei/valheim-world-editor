using System.Numerics;
using ValheimWorldEditor.Sdk;
using Keys = Railroads.WorldEditor.RailroadsMod.Keys;

namespace Railroads.WorldEditor;

/// <summary>
/// What the mod works out from where its pieces stand, set again wherever the editor places, pastes, moves or turns
/// them (the mod itself works it out only when a player builds them with the hammer, or as the world loads):
/// <list type="bullet">
/// <item>track and the old station keep their turn as their exact turn (<see cref="Keys.Turn"/>), which the mod gives
/// them back as the world loads: without it they would turn back; a fitted track takes its turn into its far end and
/// ways and stands unturned, as the mod builds it (<see cref="FittedTrack"/>);</item>
/// <item>a vehicle stands on the line of track nearest it, within 1.5 m, at that point of it and facing its way
/// (<see cref="Keys.Line"/>, <see cref="Keys.At"/>, <see cref="Keys.Dir"/>), as the mod puts a vehicle just built; with
/// none that near, on none (the mod puts it on track when a player first comes near). It stops: its trip, the lines its
/// wagons stood on, its speed and who sent it go, as when the mod ends a trip;</item>
/// <item>a station sign stops trains at the nearest point of straight track or of a loop's circle within 10 m
/// (<see cref="Keys.Stop"/>), as the mod sets it when the sign is built; with none, it is no stop;</item>
/// <item>a pasted train's turned wagons are the copy's own (<see cref="Keys.Flips"/>).</item>
/// </list>
/// Track placed in the same step counts (a station pasted with its track), track the step moves away does not.
/// </summary>
/// <param name="models">The mod's models, for the track's lines.</param>
/// <param name="canTurn">
/// The editor turns copies as a placer asks (<see cref="ICopy.SetTurn"/>, editor 1.119.0 on): a turned fitted track is
/// then left unturned in the editor too, so that turning it again turns its values once more by that turn only.
/// </param>
public sealed class RailPlacer(ModelLibrary models, bool canTurn = true) : IObjectPlacer
{
    /// <summary>How far from track the mod puts a vehicle on it, in metres.</summary>
    public const float VehicleReach = 1.5f;

    /// <summary>How far from track a station sign finds its stop, in metres.</summary>
    public const float SignReach = 10;

    /// <summary>Every prefab placed: the mod's pieces.</summary>
    public static string[] Prefabs => [.. RailroadsMod.Pieces.Select(p => p.Prefab)];

    /// <summary>A sent train's trip and the lines its wagons stood on: they go when it is put somewhere else.</summary>
    private static readonly string[] Trip = [Keys.Trail, Keys.Lead, Keys.Route, Keys.After, Keys.Legs];

    /// <inheritdoc/>
    public void Place(IReadOnlyList<ICopy> placed, IAreaView area)
    {
        foreach (var copy in placed.Where(c => Kind(c) == RailKind.Track || c.Prefab == RailroadsMod.OldStation))
        {
            if (copy.Prefab == RailroadsMod.FittedTrack)
            {
                Unturn(copy);
            }
            else
            {
                copy.SetQuaternion(Keys.Turn, copy.Orientation);
            }
        }
        if (!placed.Any(c => Kind(c) == RailKind.Vehicle || c.Prefab == RailroadsMod.Sign))
        {
            return;
        }
        var tracks = RailroadsMod.Pieces.Where(p => p.Kind == RailKind.Track).SelectMany(p => area.ObjectsOf(p.Prefab))
            .Concat(placed.Where(c => Kind(c) == RailKind.Track));
        var network = TrackNetwork.Of(tracks, models);
        foreach (var copy in placed)
        {
            if (Kind(copy) == RailKind.Vehicle)
            {
                PutOnTrack(copy, network);
            }
            else if (copy.Prefab == RailroadsMod.Sign)
            {
                var stop = network.Nearest(copy.Position, SignReach, network.StopsAt);
                copy.SetVector3(Keys.Stop, stop?.Point);
            }
        }
        foreach (var locomotive in placed.Where(c => c.Prefab == RailroadsMod.Locomotive))
        {
            Reflip(locomotive, placed);
        }
    }

    /// <summary>
    /// A pasted train's turned wagons (<see cref="Keys.Flips"/>) named again by the copy's own ids: the copy keeps the
    /// originals', which the copy's wagons no longer have (the train's tie gave them new ones), so the mod would lay them
    /// out facing the train's way. A wagon is turned when it faces the train's back, as the mod turns it as it couples
    /// (Railroads 0.4.4): away from the vehicle ahead of it, or towards the one behind it for a wagon the locomotive
    /// pushes (0.5.10). A train whose turned wagons are all its own (moved, not pasted) keeps them.
    /// </summary>
    private static void Reflip(ICopy locomotive, IReadOnlyList<ICopy> placed)
    {
        if (!locomotive.TryGetBytes(Keys.Flips, out byte[] flipBytes) || ObjectIds.Read(flipBytes) is not { } flips)
        {
            return;
        }
        var pulled = Coupled(locomotive, Keys.Wagons);
        var pushed = Coupled(locomotive, Keys.Front);
        if (flips.All(id => pulled.Contains(id) || pushed.Contains(id)))
        {
            return;
        }
        var byId = new Dictionary<(long, uint), ICopy>();
        foreach (var copy in placed)
        {
            if (copy.TryGetBytes(Keys.Self, out byte[] self) && ObjectIds.Read(self) is { Count: 1 } own)
            {
                byId[own[0]] = copy;
            }
        }
        var turned = new List<(long User, uint Id)>();
        // From the locomotive outwards, each wagon by where the vehicle it is coupled to stands: ahead of it, or behind.
        void Turned(List<(long User, uint Id)> wagons, float towards)
        {
            IObjectView last = locomotive;
            foreach (var id in wagons)
            {
                if (!byId.TryGetValue(id, out var wagon))
                {
                    continue;
                }
                if (Vector3.Dot(Vector3.Transform(Vector3.UnitZ, wagon.Orientation), last.Position - wagon.Position) * towards < 0)
                {
                    turned.Add(id);
                }
                last = wagon;
            }
        }
        Turned(pulled, 1);
        Turned(pushed, -1);
        locomotive.SetBytes(Keys.Flips, turned.Count > 0 ? ObjectIds.Write(turned) : null);
    }

    /// <summary>The wagons a locomotive names under a key, the nearest first (none when it names none).</summary>
    private static List<(long User, uint Id)> Coupled(ICopy locomotive, string key) =>
        locomotive.TryGetBytes(key, out byte[] bytes) ? ObjectIds.Read(bytes) ?? [] : [];

    /// <summary>A vehicle on the track nearest it (or on none), stopped.</summary>
    private static void PutOnTrack(ICopy copy, TrackNetwork network)
    {
        foreach (string key in Trip)
        {
            copy.SetBytes(key, null);
            copy.SetString(key, null);
        }
        copy.SetInt(Keys.Moving, null);
        copy.SetInt(Keys.Way, null);
        copy.SetFloat(Keys.Stop, null);
        copy.SetFloat(Keys.Speed, null);
        copy.SetFloat(Keys.TripCoal, null);
        copy.SetString(Keys.Destination, null);
        copy.SetLong(Keys.SentBy, null);
        copy.SetString(Keys.Line, null);
        if (network.Nearest(copy.Position, VehicleReach) is not var (line, at, _))
        {
            copy.SetBytes(Keys.Line, null);
            copy.SetFloat(Keys.At, null);
            copy.SetInt(Keys.Dir, null);
            return;
        }
        copy.SetBytes(Keys.Line, TrackLines.Write([(line.A, line.B)]));
        copy.SetFloat(Keys.At, at);
        // The mod keeps the way only when it is backward (1 is its default).
        bool forward = Vector3.Dot(line.ForwardAt(at), Vector3.Transform(Vector3.UnitZ, copy.Orientation)) >= 0;
        copy.SetInt(Keys.Dir, forward ? null : -1);
    }

    /// <summary>What a placed object is, null for what is not one of the mod's pieces.</summary>
    private static RailKind? Kind(IObjectView obj) => RailroadsMod.Pieces.FirstOrDefault(p => p.Prefab == obj.Prefab)?.Kind;

    /// <summary>
    /// A fitted track turned (pasted or moved turned): the mod builds it unturned with its far end and ways along the
    /// world's axes, so the turn goes into them, and the piece is unturned, as the mod would have built it there; its
    /// exact turn (which the mod gives it back as the world loads) is none.
    /// </summary>
    private void Unturn(ICopy copy)
    {
        var turn = copy.Orientation;
        foreach (string key in new[] { Keys.FitEnd, Keys.FitWayA, Keys.FitWayB })
        {
            if (copy.TryGetVector3(key, out var v))
            {
                copy.SetVector3(key, Vector3.Transform(v, turn));
            }
        }
        copy.SetQuaternion(Keys.Turn, Quaternion.Identity);
        if (canTurn)
        {
            TurnBack(copy);
        }
    }

    /// <summary>The copy unturned (apart, so an older editor without <see cref="ICopy.SetTurn"/> never reaches it).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void TurnBack(ICopy copy) => copy.SetTurn(Quaternion.Identity);
}
