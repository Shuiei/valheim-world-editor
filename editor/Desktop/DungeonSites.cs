using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

/// <summary>A dungeon of an open area, found from its entrance or from inside it, as it is now.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Entrance">Where its entrance is, on the ground; null when none is known (a dungeon built by a mod or by hand).</param>
/// <param name="Arrival">Where a player arrives in it.</param>
/// <param name="Facing">The way they face.</param>
/// <param name="Layout">Its rooms, level by level.</param>
/// <param name="Doors">Its doors and gates, open or not.</param>
/// <param name="Found">What is inside.</param>
/// <param name="Things">Everything in it, by index among the area's things.</param>
/// <param name="Rooms">How many rooms the game's list has; null: it has no such list.</param>
/// <param name="Problem">Why there is nothing to look into (the game has not made it yet, its data cannot be read); null when there is.</param>
internal sealed record DungeonSite(Said Name, Vector3? Entrance, Vector3 Arrival, Vector3 Facing, DungeonLayout Layout, IReadOnlyList<Vector3> Doors,
    IReadOnlyList<DungeonContents.Found> Found, IReadOnlyList<int> Things, int? Rooms, Said? Problem)
{
    /// <summary>The level a player arrives on.</summary>
    public int ArrivalLevel => Layout.LevelOf(Arrival);

    /// <summary>The floor of a level, in world metres (where a player arrives, when no floor is known).</summary>
    /// <param name="level">The level.</param>
    public float FloorOf(int level) => Layout.FloorAt(level) ?? Arrival.Y;
}

/// <summary>
/// The dungeons of an open area: the entrance under the pointer, and all about the dungeon at a place. The game's own,
/// and those placed from the editor, of rooms or of building pieces.
/// </summary>
internal static class DungeonSites
{
    /// <summary>How far from an entrance the inside of a dungeon without rooms reaches (a troll cave), in metres.</summary>
    private const float Around = 48;

    /// <summary>The dungeon entrances of an area.</summary>
    /// <param name="s">The area.</param>
    public static IEnumerable<LocationParts.Shown> Entrances(WorldScene s) => LocationParts.Of(s).Where(l => DungeonEntrances.LeadsIn(l.Location));

    /// <summary>How near its middle a doorway is clicked, in metres.</summary>
    private const float Doorway = 1.5f;

    /// <summary>The dungeon entrance a ray meets first, its walls or its open doorway; null when it meets none.</summary>
    /// <param name="s">The area.</param>
    /// <param name="models">The game's models.</param>
    /// <param name="o">The ray's origin, in the world.</param>
    /// <param name="d">Its direction, normalised.</param>
    /// <param name="reach">How far along it an entrance counts, in metres.</param>
    public static LocationParts.Shown? EntranceAt(WorldScene s, ModelStore? models, Vector3 o, Vector3 d, float reach)
    {
        float best = reach;
        LocationParts.Shown? hit = null;
        foreach (var l in Entrances(s))
        {
            if (MathF.Min(RoomSurfaces.Hit(l, models, o, d) ?? float.MaxValue, IntoDoorway(l, o, d) ?? float.MaxValue) is var t && t < best)
            {
                (best, hit) = (t, l);
            }
        }
        return hit;
    }

    /// <summary>How far along a ray an entrance's doorway is; null when the ray passes beside it, or its place is not known.</summary>
    private static float? IntoDoorway(LocationParts.Shown entrance, Vector3 o, Vector3 d)
    {
        if (LocationPrefabs.Get(entrance.Location)?.Entrance is not { } door)
        {
            return null;
        }
        var to = entrance.Position + Vector3.Transform(door.Position, BlueprintFormats.FromEuler(entrance.Rotation)) - o;
        float along = Vector3.Dot(to, d);
        return along > 0 && Vector3.DistanceSquared(to, d * along) < Doorway * Doorway ? along : null;
    }

    /// <summary>
    /// All about the dungeon at a place: its entrance's, or somewhere in it. Reads the objects' data: away from the
    /// window's thread.
    /// </summary>
    /// <param name="s">The area.</param>
    /// <param name="at">The place, in world metres.</param>
    /// <returns>Null when there is no dungeon there.</returns>
    public static DungeonSite? At(WorldScene s, Vector3 at)
    {
        var zone = DungeonEntrances.ZoneCentre(at);
        var entrance = Entrances(s).Where(l => DungeonEntrances.ZoneCentre(l.Position) == zone).Select(l => (LocationParts.Shown?)l).MinBy(l => Flat(l!.Value.Position, at));
        var rooms = DungeonRooms.Of(s).Where(d => d.Kind.Interior && DungeonEntrances.ZoneCentre(d.Thing.Position) == zone).MinBy(d => MathF.Abs(d.Thing.Position.Y - at.Y));
        var prefab = entrance is { } e ? LocationPrefabs.Get(e.Location) : null;
        var things = Inside(s, zone, rooms, entrance, prefab);
        if (entrance == null && rooms == null && things.Count == 0)
        {
            return null;
        }
        var name = rooms != null ? DungeonTool.KindName(rooms.Kind) : entrance is { } from && things.Count == 0 ? DungeonEntrances.NameBehind(from.Location)
            : prefab != null && DungeonEntrances.Dungeon(prefab) == null ? DungeonEntrances.NameBehind(prefab.Hash) : Said.Of("inside.name.pieces");
        var layout = rooms is { Rooms.Count: > 0 } ? DungeonLayout.OfRooms(rooms.Rooms) : DungeonLayout.OfPieces(Floors(things));
        var (arrival, facing) = Arrive(entrance, prefab, rooms, things);
        var problem = rooms?.Problem ?? (rooms == null && things.Count == 0 ? Said.Of("dungeon.error.notLaidOut") : null);
        var found = DungeonContents.Read(things.Select(t => new DungeonContents.Thing(t.Index, t.Thing.Prefab, t.Thing.Position, t.Thing.Piece)), i => s.ObjectBytes(s.Things[i]));
        return new DungeonSite(name, entrance?.Position, arrival, facing, layout, [.. things.Where(t => IsDoor(t.Thing)).Select(t => t.Thing.Position)], found, things.ConvertAll(t => t.Index), rooms?.Rooms.Count, problem);
    }

    /// <summary>How far two places are from each other on the map, squared.</summary>
    private static float Flat(Vector3 a, Vector3 b) => Vector2.DistanceSquared(new(a.X, a.Z), new(b.X, b.Z));

    /// <summary>
    /// The things of the dungeon of a zone: those high over it. For a dungeon that stands on the ground (Hildir's sealed
    /// tower), those in its rooms; for one without a dungeon object (a troll cave, which may reach over the zone's edge),
    /// those nearer its entrance than any other's.
    /// </summary>
    private static List<(int Index, WorldScene.Thing Thing)> Inside(WorldScene s, Vector3 zone, DungeonRooms.Dungeon? rooms, LocationParts.Shown? entrance, LocationPrefabs.Prefab? prefab)
    {
        Func<Vector3, bool> within;
        if (rooms is { Thing.Position.Y: < GlView.InteriorHeight })
        {
            var boxes = rooms.Rooms.ConvertAll(Dungeons.Box);
            within = p => boxes.Exists(b =>
            {
                var local = Vector3.Transform(p - b.Center, Quaternion.Inverse(b.Rotation));
                return MathF.Abs(local.X) <= b.Half.X + 0.5f && MathF.Abs(local.Y) <= b.Half.Y + 0.5f && MathF.Abs(local.Z) <= b.Half.Z + 0.5f;
            });
        }
        else if (rooms == null && entrance is { } mine && prefab is { Interior: true } && DungeonEntrances.Dungeon(prefab) == null)
        {
            var others = Entrances(s).Where(l => l != mine).Select(l => l.Position).ToList();
            within = p => p.Y > GlView.InteriorHeight && Flat(p, mine.Position) < Around * Around && others.TrueForAll(o => Flat(p, o) >= Flat(p, mine.Position));
        }
        else
        {
            within = p => p.Y > GlView.InteriorHeight && DungeonEntrances.ZoneCentre(p) == zone;
        }
        lock (s.Things)
        {
            return [.. s.Things.Select((t, i) => (Index: i, Thing: t)).Where(t => !t.Thing.Gone && within(t.Thing.Position))];
        }
    }

    /// <summary>
    /// Where a player arrives in a dungeon, and the way they face: before the door out of it; at the first room's way in;
    /// at a portal; else in the middle of what is there.
    /// </summary>
    private static (Vector3 At, Vector3 Facing) Arrive(LocationParts.Shown? entrance, LocationPrefabs.Prefab? prefab, DungeonRooms.Dungeon? rooms, List<(int Index, WorldScene.Thing Thing)> things)
    {
        if (entrance is { } e && prefab != null && DungeonEntrances.ExitPose(prefab, e.Position, BlueprintFormats.FromEuler(e.Rotation)) is { } exit)
        {
            return (DungeonEntrances.Landing(exit), exit.Forward);
        }
        if (rooms is { Rooms.Count: > 0 })
        {
            // The way in is where the dungeon object is, on the first room's side.
            var way = rooms.Rooms[0].Position - rooms.Thing.Position;
            way = new Vector3(way.X, 0, way.Z);
            way = way.Length() > 0.5f ? Vector3.Normalize(way) : Vector3.UnitZ;
            return (rooms.Thing.Position + way, way);
        }
        if (things.Find(t => PrefabCatalog.NameOf(t.Thing.Prefab)?.StartsWith("portal", StringComparison.Ordinal) == true) is { Thing.Prefab: not 0 } portal)
        {
            var facing = Vector3.Transform(Vector3.UnitZ, BlueprintFormats.FromEuler(portal.Thing.Rotation));
            return (portal.Thing.Position + facing * 1.5f, facing);
        }
        return things.Count == 0 ? (entrance?.Position ?? Vector3.Zero, Vector3.UnitZ)
            : (things.Aggregate(Vector3.Zero, (a, t) => a + t.Thing.Position) / things.Count, Vector3.UnitZ);
    }

    /// <summary>
    /// What stands on a floor, in metres: how far round a small one's middle it may be, how far in from a big one's edge
    /// (the walls of a higher hall beside it stand there), and how far under and over its top.
    /// </summary>
    private const float NearMiddle = 3, Within = 0.6f, Under = 0.3f, Over = 2.5f;

    /// <summary>
    /// The floor pieces among a dungeon's things (all its building pieces when none is a floor), but those nothing stands
    /// on: they are a roof.
    /// </summary>
    private static List<DungeonLayout.Tile> Floors(List<(int Index, WorldScene.Thing Thing)> things)
    {
        var pieces = things.Select(t => (t.Thing, Piece: PieceCatalog.Get(t.Thing.Prefab)!)).Where(t => t.Piece != null).ToList();
        static bool IsFloor(PieceCatalog.Info piece) => piece.Name.Contains("floor", StringComparison.OrdinalIgnoreCase);
        static DungeonLayout.Tile TileOf(WorldScene.Thing t, PieceCatalog.Info piece) =>
            new(t.Position, BlueprintFormats.FromEuler(t.Rotation), new(piece.MinX, piece.MinY, piece.MinZ), new(piece.MaxX, piece.MaxY, piece.MaxZ));
        var floors = pieces.Where(t => IsFloor(t.Piece)).Select(t => TileOf(t.Thing, t.Piece)).ToList();
        if (floors.Count == 0)
        {
            return [.. pieces.Where(t => t.Piece.IsBuildPiece).Select(t => TileOf(t.Thing, t.Piece))];
        }
        var standing = things.Where(t => PieceCatalog.Get(t.Thing.Prefab) is not { } piece || !IsFloor(piece)).Select(t => t.Thing.Position).ToList();
        var stoodOn = floors.FindAll(f =>
        {
            var turn = Quaternion.Inverse(f.Rotation);
            float x = MathF.Max(NearMiddle, f.Max.X - Within), z = MathF.Max(NearMiddle, f.Max.Z - Within);
            return standing.Exists(p => p.Y >= f.Top - Under && p.Y <= f.Top + Over
                && Vector3.Transform(p - f.Position, turn) is var local && MathF.Abs(local.X) <= x && MathF.Abs(local.Z) <= z);
        });
        return stoodOn.Count > 0 ? stoodOn : floors;
    }

    /// <summary>Whether a thing is a door: one of those the game puts between rooms, or named a door or a gate.</summary>
    private static bool IsDoor(WorldScene.Thing t) => PrefabCatalog.NameOf(t.Prefab) is { } name
        && (name.Contains("door", StringComparison.OrdinalIgnoreCase) || name.Contains("gate", StringComparison.OrdinalIgnoreCase) || Dungeons.Kinds.Any(k => k.Doors.Any(d => d.Prefab == name)));
}
