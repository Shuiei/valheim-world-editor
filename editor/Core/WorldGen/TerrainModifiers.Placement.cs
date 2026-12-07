using System.Numerics;
using TerrainEditor.Save;

namespace TerrainEditor.Terrain;

public sealed partial class TerrainModifiers
{
    /// <summary>
    /// The modifiers of a world's placed locations and objects.
    /// </summary>
    public TerrainModifiers(WorldSave world) : this(world.Placed, world.Seed)
    {
    }

    /// <summary>
    /// From any set of placed objects (Uplift: the world's with ground discs added or taken away).
    /// </summary>
    /// <param name="placed">The objects.</param>
    /// <param name="worldSeed">The world's seed, which some dungeon generators add to their rooms' rolls.</param>
    public TerrainModifiers(IEnumerable<PlacedObject> placed, int worldSeed = 0)
    {
        List<Modifier> all = [];
        foreach (PlacedObject p in placed)
        {
            if (p.Rooms != null && Editing.Dungeons.KindOf(p.Prefab) is { } kind)
            {
                AddRooms(all, p, kind, worldSeed);
                continue;
            }
            int key = p.Location != 0 ? p.Location : p.Prefab;
            if (!_prefabs.TryGetValue(key, out var prefab) || prefab.Room || prefab.Location != (p.Location != 0))
            {
                continue;
            }
            // Quaternion.Euler in Unity applies z, then x, then y: the same as yaw/pitch/roll here.
            var rot = Quaternion.CreateFromYawPitchRoll(Deg(p.Rotation.Y), Deg(p.Rotation.X), Deg(p.Rotation.Z));
            // A location's random parts, rolled from its proxy's seed as the game spawns it: a modifier under a part
            // rolled away is not made.
            bool[]? kept = prefab.Location && p.Seed is int seed ? Editing.LocationPrefabs.ModifiersKept(prefab.Name, [.. prefab.Mods.Select(t => t.Offset)], p.Position.Y, seed) : null;
            // The game sizes an object from its saved scale only when its ZNetView keeps it (m_syncInitialScale); a
            // location's proxy is never scaled.
            Vector3 size = !prefab.Location && PrefabCatalog.Get(p.Prefab) is { SyncScale: true } ? p.Size : Vector3.One;
            if (prefab.Location && (kept == null || kept.Contains(true)))
            {
                LocationsWithModifiers++;
            }
            for (int i = 0; i < prefab.Mods.Count; i++)
            {
                if (kept is { } k && !k[i])
                {
                    continue;
                }
                Template t = prefab.Mods[i];
                // A child of the object: its offset grows with the object's scale, then turns with it (the radii do not).
                Vector3 pos = p.Position + Vector3.Transform(t.Offset * size, rot);
                all.Add(new Modifier(pos, t.Level, t.LevelOffset, t.LevelRadius, t.Square, t.Smooth, t.SmoothRadius, t.SmoothPower, t.PaintCleared, t.PaintRadius, t.PaintType, t.PaintStrength, t.PaintHeightCheck, t.SortOrder, t.Player, prefab.Location ? 0 : p.TimeCreated,
                    prefab.Location && Editing.Uplift.IsDisc(p.Location)));
            }
        }
        SortByModifiers(all);
        IndexByZone(all);
        Count = all.Count;
    }

    /// <summary>
    /// Adds the modifiers of a dungeon generator's rooms (a village's houses level the ground around them): each room of its
    /// saved list that has modifiers, those its random parts keep, at the room's place and turn. A damaged list adds none
    /// and is said in the log.
    /// </summary>
    private static void AddRooms(List<Modifier> all, PlacedObject generator, Editing.Dungeons.Kind kind, int worldSeed)
    {
        List<Editing.Dungeons.Placed> rooms;
        try
        {
            rooms = Editing.Dungeons.Read(generator.Rooms!);
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            App.Log.CaughtBrief(e, $"reading the room list of the {kind.Name} at {generator.Position} (its rooms' ground changes left out)");
            return;
        }
        foreach (var room in rooms)
        {
            if (!_prefabs.TryGetValue(room.Hash, out var prefab) || !prefab.Room)
            {
                continue;
            }
            bool[]? kept = Editing.Dungeons.RoomModifiersKept(room, [.. prefab.Mods.Select(t => t.Offset)], kind, generator.Position, worldSeed);
            for (int i = 0; i < prefab.Mods.Count; i++)
            {
                if (kept is { } k && !k[i])
                {
                    continue;
                }
                Template t = prefab.Mods[i];
                // Rooms are not networked: no creation time, ordered as a location's modifiers are.
                all.Add(new Modifier(room.ToWorld(t.Offset), t.Level, t.LevelOffset, t.LevelRadius, t.Square, t.Smooth, t.SmoothRadius, t.SmoothPower, t.PaintCleared, t.PaintRadius,
                    t.PaintType, t.PaintStrength, t.PaintHeightCheck, t.SortOrder, t.Player, 0));
            }
        }
    }
}
