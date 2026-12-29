using System.Numerics;
using System.Text;

namespace Railroads.WorldEditor.Tests;

/// <summary>Model files made for a test, in the mod's form (ModelFile), and a stand-in for the mod's folder holding them.</summary>
internal static class ModelBytes
{
    /// <summary>The way every corner faces.</summary>
    public static readonly Vector3 Normal = Vector3.UnitY;

    /// <summary>Every corner's place on its texture.</summary>
    public static readonly Vector2 Uv = new(0.25f, 0.75f);

    /// <summary>
    /// A model file of parts (each its slot, corners and triangles), lines and axles; boxes given (standing straight) and
    /// more of no use, and snap points, given in number only; with places given, the form of Railroads 0.6.4 on, those
    /// places and one measure after the rest.
    /// </summary>
    public static byte[] Write(IReadOnlyList<(string Slot, Vector3[] Corners, int[] Triangles)> parts, IReadOnlyList<Vector3[]>? lines = null,
        IReadOnlyList<Vector3>? axles = null, int boxes = 1, int snaps = 2, IReadOnlyList<RailModel.Box>? given = null,
        IReadOnlyList<(string Name, Vector3 At)>? places = null)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(Encoding.ASCII.GetBytes(places == null ? ModelFile.Magic : ModelFile.MagicNamed));
        w.Write(parts.Count);
        foreach (var (slot, corners, triangles) in parts)
        {
            Name(w, slot);
            w.Write(corners.Length);
            foreach (var c in corners)
            {
                foreach (float f in new[] { c.X, c.Y, c.Z, Normal.X, Normal.Y, Normal.Z, Uv.X, Uv.Y })
                {
                    w.Write(f);
                }
            }
            w.Write(triangles.Length);
            foreach (int i in triangles)
            {
                w.Write(i);
            }
        }
        w.Write((given?.Count ?? 0) + boxes);
        foreach (var box in given ?? [])
        {
            // Its centre and size, then forward and up.
            foreach (float f in new[] { box.Center.X, box.Center.Y, box.Center.Z, box.Size.X, box.Size.Y, box.Size.Z, 0, 0, 1, 0, 1, 0 })
            {
                w.Write(f);
            }
        }
        for (int i = 0; i < boxes * 12; i++)
        {
            w.Write(0.5f);
        }
        w.Write(snaps);
        for (int i = 0; i < snaps * 3; i++)
        {
            w.Write(1f);
        }
        w.Write(lines?.Count ?? 0);
        foreach (var line in lines ?? [])
        {
            w.Write(line.Length);
            foreach (var p in line)
            {
                w.Write(p.X);
                w.Write(p.Y);
                w.Write(p.Z);
            }
        }
        w.Write(axles?.Count ?? 0);
        foreach (var a in axles ?? [])
        {
            w.Write(a.X);
            w.Write(a.Y);
            w.Write(a.Z);
        }
        if (places != null)
        {
            Named(w, places);
        }
        w.Flush();
        return stream.ToArray();
    }

    /// <summary>The named places, then one named measure.</summary>
    private static void Named(BinaryWriter w, IReadOnlyList<(string Name, Vector3 At)> places)
    {
        w.Write(places.Count);
        foreach (var (name, at) in places)
        {
            Name(w, name);
            w.Write(at.X);
            w.Write(at.Y);
            w.Write(at.Z);
        }
        w.Write(1);
        Name(w, "big_radius");
        w.Write(0.85f);
    }

    /// <summary>A name: its length in bytes and its UTF-8 text.</summary>
    private static void Name(BinaryWriter w, string name)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(name);
        w.Write(bytes.Length);
        w.Write(bytes);
    }

    /// <summary>A model of one triangle in one slot, its first corner at <paramref name="at"/>.</summary>
    public static byte[] Triangle(string slot, Vector3 at, IReadOnlyList<Vector3>? axles = null) =>
        Write([(slot, [at, at + Vector3.UnitZ, at + Vector3.UnitX], [0, 1, 2])], axles: axles);
}

/// <summary>A stand-in for the mod's folder in a BepInEx folder of the test's own: its plugin file and its models; deleted when disposed.</summary>
internal sealed class ModFolder : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "railroads-addon-" + Guid.NewGuid().ToString("N")[..8]);

    public ModFolder()
    {
        Directory.CreateDirectory(Meshes);
        File.WriteAllBytes(Plugin, [0]);
    }

    /// <summary>The mod's plugin file.</summary>
    public string Plugin => Path.Combine(_dir, "BepInEx", "plugins", "VladasZ-Railroads", RailroadsMod.DllName);

    /// <summary>The folder of its models.</summary>
    public string Meshes => Path.Combine(Path.GetDirectoryName(Plugin)!, RailroadsMod.MeshFolder);

    /// <summary>Puts a model file in its folder.</summary>
    public void Put(string model, byte[] bytes) => File.WriteAllBytes(Path.Combine(Meshes, model + ".bfm"), bytes);

    /// <summary>The picture of iron plates, in the folder beside its models.</summary>
    public string Plates => Path.Combine(Path.GetDirectoryName(Meshes)!, RailroadsMod.TextureFolder, RailroadsMod.PlatesPicture);

    /// <summary>Puts the picture of iron plates in its folder.</summary>
    public void PutPlates(byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Plates)!);
        File.WriteAllBytes(Plates, bytes);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}
