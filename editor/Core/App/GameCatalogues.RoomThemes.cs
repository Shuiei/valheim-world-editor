using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Dict = TerrainEditor.App.CatalogueJson.Dict;

namespace TerrainEditor.App;

public static partial class GameCatalogues
{
    /// <summary>
    /// The dungeon room themes by name, with their flag values (the game's Room.Theme), read from the game's code
    /// (assembly_valheim.dll's metadata; the assembly is not loaded) at the editor's start (GameData): Expand World
    /// Data's room and dungeon files name the themes. Empty when the code has no such list.
    /// </summary>
    /// <param name="valheim">Valheim's folder.</param>
    public static string RoomThemesJson(string valheim)
    {
        return CatalogueJson.Write(RoomThemesIn(Code(valheim)), new CatalogueJson.Style(",", ":"));
    }

    /// <summary>The game's code (assembly_valheim.dll) in its folder. Throws FileNotFoundException when it is not there.</summary>
    /// <param name="valheim">Valheim's folder.</param>
    private static string Code(string valheim) =>
        GameLook.DataDir(valheim) is string data && Path.Combine(data, "Managed", "assembly_valheim.dll") is var path && File.Exists(path)
            ? path : throw new FileNotFoundException("assembly_valheim.dll is not in the game's folder");

    /// <summary>
    /// The named values of the enum Theme nested in the class Room of a .NET assembly, as <see cref="EnumIn"/> reads them.
    /// </summary>
    /// <param name="dll">The assembly.</param>
    internal static Dict RoomThemesIn(string dll) => EnumIn(dll, "Theme", "Room");

    /// <summary>
    /// The named values of an enum of a .NET assembly, in their order: the values the metadata keeps for them (4-byte
    /// whole numbers); none for an assembly without it, or a file that is no assembly.
    /// </summary>
    /// <param name="dll">The assembly.</param>
    /// <param name="name">The enum's name.</param>
    /// <param name="within">The class it is nested in; null for one that is not.</param>
    internal static Dict EnumIn(string dll, string name, string? within = null)
    {
        var values = new Dict();
        using var pe = new PEReader(File.OpenRead(dll));
        if (!pe.HasMetadata)
        {
            return values;
        }
        var md = pe.GetMetadataReader();
        foreach (var handle in md.TypeDefinitions)
        {
            var type = md.GetTypeDefinition(handle);
            string? outer = type.GetDeclaringType() is { IsNil: false } o ? md.GetString(md.GetTypeDefinition(o).Name) : null;
            if (md.GetString(type.Name) != name || outer != within)
            {
                continue;
            }
            foreach (var f in type.GetFields().Select(md.GetFieldDefinition))
            {
                if (f.GetDefaultValue() is { IsNil: false } c && md.GetConstant(c) is { TypeCode: ConstantTypeCode.Int32 } constant)
                {
                    values[md.GetString(f.Name)] = (long)md.GetBlobReader(constant.Value).ReadInt32();
                }
            }
        }
        return values;
    }
}
