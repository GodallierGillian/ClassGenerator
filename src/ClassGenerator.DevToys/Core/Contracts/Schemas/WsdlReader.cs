using System.Xml.Linq;
using ClassGenerator.Models;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Schemas;

/// <summary>
/// Reads the requests and responses of a WSDL file (1.1 or 2.0): the XML schemas it holds, then the messages made of
/// several typed parts (RPC style).
/// </summary>
internal static class WsdlReader
{
    private static readonly XNamespace Wsdl1 = "http://schemas.xmlsoap.org/wsdl/";
    private static readonly XNamespace Wsdl2 = "http://www.w3.org/ns/wsdl";

    /// <summary>Messages ASP.NET adds to call the service without SOAP: they repeat the others.</summary>
    private static readonly string[] HttpSuffixes = ["HttpGetIn", "HttpGetOut", "HttpPostIn", "HttpPostOut"];

    /// <summary>
    /// Tells whether an XML document is a WSDL file.
    /// </summary>
    /// <param name="root">Root element.</param>
    /// <returns><c>true</c> for a WSDL.</returns>
    public static bool IsWsdl(XElement root) => root.Name == Wsdl1 + "definitions" || root.Name == Wsdl2 + "description";

    /// <summary>
    /// Reads the file.
    /// </summary>
    /// <param name="root">Root element.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <exception cref="ClassGeneratorException">The document is not a WSDL, or refers to another file.</exception>
    public static void Read(XElement root, TypeRegistry types)
    {
        if (!IsWsdl(root))
            throw new ClassGeneratorException(Strings.Error_NotWsdl);

        List<XElement> schemas = root.Elements(root.Name.Namespace + "types").Elements().Where(XsdReader.IsSchema).ToList();
        IEnumerable<(string Name, IEnumerable<XElement> Parts)> messages = root.Elements(Wsdl1 + "message")
            .Select(m => (Name: (string?)m.Attribute("name") ?? "Message", Parts: m.Elements(Wsdl1 + "part").Where(p => p.Attribute("type") is not null)))
            .Where(m => m.Parts.Any() && !HttpSuffixes.Any(s => m.Name.EndsWith(s, StringComparison.Ordinal)));

        XsdReader.ReadWsdl(schemas, messages, types);
    }
}
