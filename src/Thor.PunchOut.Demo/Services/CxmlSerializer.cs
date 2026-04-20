using System.Text;
using System.Xml;
using System.Xml.Serialization;
using Thor.PunchOut.Demo.Models;

namespace Thor.PunchOut.Demo.Services;

/// <summary>
/// cXML 序列化与反序列化工具，支持自定义 XML 声明和 DOCTYPE
/// </summary>
public static class CxmlSerializer
{
    private static readonly XmlSerializer Serializer = new(typeof(CxmlDocument));

    private static readonly XmlSerializerNamespaces EmptyNamespaces = CreateEmptyNamespaces();

    private static XmlSerializerNamespaces CreateEmptyNamespaces()
    {
        var ns = new XmlSerializerNamespaces();
        ns.Add(string.Empty, string.Empty);
        return ns;
    }

    public static string Serialize(CxmlDocument document)
    {
        var settings = new XmlWriterSettings
        {
            Indent = true,
            Encoding = new UTF8Encoding(false),
            OmitXmlDeclaration = false,
        };

        using var stringWriter = new Utf8StringWriter();
        stringWriter.WriteLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        stringWriter.WriteLine("<!DOCTYPE cXML SYSTEM \"http://xml.cxml.org/schemas/cXML/1.2.014/cXML.dtd\">");

        var writerSettings = new XmlWriterSettings
        {
            Indent = true,
            OmitXmlDeclaration = true,
            Encoding = Encoding.UTF8,
        };

        using var xmlWriter = XmlWriter.Create(stringWriter, writerSettings);
        Serializer.Serialize(xmlWriter, document, EmptyNamespaces);
        return stringWriter.ToString();
    }

    public static CxmlDocument? Deserialize(string xml)
    {
        using var reader = new StringReader(xml);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
        };
        using var xmlReader = XmlReader.Create(reader, settings);
        return Serializer.Deserialize(xmlReader) as CxmlDocument;
    }

    public static CxmlDocument? Deserialize(Stream stream)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
        };
        using var xmlReader = XmlReader.Create(stream, settings);
        return Serializer.Deserialize(xmlReader) as CxmlDocument;
    }

    private class Utf8StringWriter : StringWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
    }
}
