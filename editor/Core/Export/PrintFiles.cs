using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Xml;

namespace TerrainEditor.Export;

/// <summary>
/// Writes a printable surface (<see cref="PrintResult"/>) as the files slicers open: .stl, and .3mf, which is smaller and
/// says it is in millimetres.
/// </summary>
public static class PrintFiles
{
    /// <summary>The namespace of a .3mf's model (3MF Core Specification 1.3).</summary>
    private const string Core = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";

    /// <summary>Writes a binary .stl.</summary>
    /// <param name="mesh">The surface, in millimetres.</param>
    /// <param name="to">Where to.</param>
    public static void WriteStl(SurfaceMesh mesh, Stream to)
    {
        byte[] header = new byte[84];
        // (Not starting with "solid", which marks the text kind.)
        "Valheim World Editor, in millimetres"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(80), mesh.Triangles.Length / 3);
        to.Write(header);
        Span<byte> triangle = stackalloc byte[50];
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            var (a, b, c) = (mesh.Points[mesh.Triangles[t]], mesh.Points[mesh.Triangles[t + 1]], mesh.Points[mesh.Triangles[t + 2]]);
            var way = Vector3.Cross(b - a, c - a);
            float size = way.Length();
            Put(triangle, size > 0 ? way / size : Vector3.Zero);
            Put(triangle[12..], a);
            Put(triangle[24..], b);
            Put(triangle[36..], c);
            to.Write(triangle);
        }
    }

    /// <summary>Puts a point's three numbers.</summary>
    private static void Put(Span<byte> at, Vector3 p)
    {
        BinaryPrimitives.WriteSingleLittleEndian(at, p.X);
        BinaryPrimitives.WriteSingleLittleEndian(at[4..], p.Y);
        BinaryPrimitives.WriteSingleLittleEndian(at[8..], p.Z);
    }

    /// <summary>Writes a .3mf: a zip with the model in it, and two small files that say where.</summary>
    /// <param name="mesh">The surface, in millimetres.</param>
    /// <param name="name">The building's name.</param>
    /// <param name="to">Where to.</param>
    public static void Write3mf(SurfaceMesh mesh, string name, Stream to)
    {
        using var zip = new ZipArchive(to, ZipArchiveMode.Create, leaveOpen: true);
        Text(zip, "[Content_Types].xml", """<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/></Types>""");
        Text(zip, "_rels/.rels", """<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Target="/3D/3dmodel.model" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/></Relationships>""");
        using var model = zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Fastest).Open();
        using var x = XmlWriter.Create(model, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
        x.WriteStartElement("model", Core);
        x.WriteAttributeString("unit", "millimeter");
        x.WriteStartElement("resources", Core);
        x.WriteStartElement("object", Core);
        x.WriteAttributeString("id", "1");
        x.WriteAttributeString("type", "model");
        // (A name may hold what XML cannot.)
        x.WriteAttributeString("name", string.Concat(name.Where(XmlConvert.IsXmlChar)));
        WriteMesh(x, mesh);
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteStartElement("build", Core);
        x.WriteStartElement("item", Core);
        x.WriteAttributeString("objectid", "1");
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteEndElement();
    }

    /// <summary>A small text file of the zip.</summary>
    private static void Text(ZipArchive zip, string name, string text)
    {
        using var to = zip.CreateEntry(name).Open();
        to.Write(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>The surface's points, then its triangles.</summary>
    private static void WriteMesh(XmlWriter x, SurfaceMesh mesh)
    {
        x.WriteStartElement("mesh", Core);
        x.WriteStartElement("vertices", Core);
        foreach (var p in mesh.Points)
        {
            x.WriteStartElement("vertex", Core);
            x.WriteAttributeString("x", p.X.ToString("0.#####", CultureInfo.InvariantCulture));
            x.WriteAttributeString("y", p.Y.ToString("0.#####", CultureInfo.InvariantCulture));
            x.WriteAttributeString("z", p.Z.ToString("0.#####", CultureInfo.InvariantCulture));
            x.WriteEndElement();
        }
        x.WriteEndElement();
        x.WriteStartElement("triangles", Core);
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            x.WriteStartElement("triangle", Core);
            x.WriteAttributeString("v1", mesh.Triangles[t].ToString(CultureInfo.InvariantCulture));
            x.WriteAttributeString("v2", mesh.Triangles[t + 1].ToString(CultureInfo.InvariantCulture));
            x.WriteAttributeString("v3", mesh.Triangles[t + 2].ToString(CultureInfo.InvariantCulture));
            x.WriteEndElement();
        }
        x.WriteEndElement();
        x.WriteEndElement();
    }
}
