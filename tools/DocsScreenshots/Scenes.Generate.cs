namespace TerrainEditor.DocsScreenshots;

/// <summary>The pictures of zones generated from the editor (map.md, new-world.md), on a copy of the Docs world that is saved.</summary>
public sealed partial class Scenes
{
    /// <summary>The zone picked: past the Docs world's generated ones (16 each way), with land all round.</summary>
    private const int NewZoneX = 21, NewZoneZ = -3;

    /// <summary>
    /// map-generate.webp: a spot picked beside the generated zones and a radius set, the zones it takes in shaded green;
    /// map-generate-ask.webp: the question, those zones still shaded behind it; generate-before-after.webp: the spot in 3D
    /// before (left) and after (right), the same camera.
    /// </summary>
    private void Generate(Editor e)
    {
        WaitForLook(e);
        // In the stand-in home's own worlds folder, as a player has it: the question names the folder.
        string world = System.IO.Path.GetFullPath(System.IO.Path.Combine(e.DataFolder, "..", "..", "..", ".config", "unity3d", "IronGate", "Valheim", "worlds_local", "Docs"));
        Directory.CreateDirectory(world);
        foreach (string f in Directory.GetFiles(World))
        {
            File.Copy(f, System.IO.Path.Combine(world, System.IO.Path.GetFileName(f)));
        }
        string before = Out("generate-before.png"), after = Out("generate-after.png");
        e.Send($"world {world}");
        NewZones(e, before);
        e.Send("map");
        e.Send($"mapview {NewZoneX * 64 - 60} {NewZoneZ * 64} 0.9");
        e.Send($"mappick {NewZoneX} {NewZoneZ}");
        e.Send("set zone(s) round|4");
        e.Send("wait 3000");
        e.Shot(Out("map-generate.webp"));
        e.Send("click Generate round it…");
        e.Send("wait 8000");
        e.Shot(Out("map-generate-ask.webp"));
        e.Send("click Generate");
        e.Send("wait 9000");
        e.Send("click OK");
        NewZones(e, after);
        Halves(Out("generate-before-after.webp"), GeneratePair, before, after, new HalvesCut(740, Left: RailRight));
    }

    /// <summary>The picked zone and those round it in 3D, the same view each time.</summary>
    private static void NewZones(Editor e, string file)
    {
        e.Send($"area {NewZoneX} {NewZoneZ} 5");
        e.CloseLocationNote();
        e.Send("panel none");
        e.Send($"camera {NewZoneX * 64} {NewZoneZ * 64} 200 30 150");
        e.Send("wait 6000");
        e.Shot(file);
    }

    /// <summary>The tool rail's right edge in the window: no tool panel is open in these views.</summary>
    private const int RailRight = 92;

    /// <summary>generate-before-after.webp's halves.</summary>
    private static readonly Pair GeneratePair = new("Before", "After Generate");

    /// <summary>new-world-zones.webp: the New world page with Generate the zones round the start switched on.</summary>
    private void NewWorldZones(Editor e)
    {
        WaitForLook(e);
        e.Send("click A new world");
        e.Send("click Make a new world");
        e.Send("wait 1500");
        e.Send("type My world|Fjordheim");
        e.Send("type Up to 10|5DCcdIcuYJ");
        e.Send("click Generate world");
        e.Send("click Generate the zones round the start");
        e.Send("wait 15000");
        e.Shot(Out("new-world-zones.webp"));
    }
}
