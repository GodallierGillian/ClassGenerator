using System.Xml;
using System.Xml.Linq;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Readers;

/// <summary>
/// Reads an XML document into a <see cref="DataNode"/> tree: attributes and child elements become
/// entries, repeated child elements become lists, and the text of an element that also has
/// attributes becomes a <see cref="XmlTextEntryName"/> entry.
/// </summary>
internal static class XmlDocumentReader
{
    /// <summary>Name given to the text content of an XML element that also has attributes.</summary>
    public const string XmlTextEntryName = "value";

    /// <summary>Namespace of xsi:type, xsi:nil…, which are serializer hints rather than data.</summary>
    private const string XmlSchemaInstanceNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>Reader settings that refuse DTDs and never resolve external resources.</summary>
    private static readonly XmlReaderSettings SafeSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
    };

    /// <summary>Deepest nesting accepted: elements are read recursively.</summary>
    private const int MaxDepth = 256;

    /// <summary>
    /// Parses the document into the tree the types are inferred from.
    /// </summary>
    /// <param name="input">XML text.</param>
    /// <returns>The local name of the root element and its content.</returns>
    /// <exception cref="ClassGeneratorException">The text is not well-formed XML.</exception>
    public static (string RootName, DataNode Root) Read(string input) => Read(Load(input));

    /// <summary>
    /// Converts a parsed document into the tree the types are inferred from.
    /// </summary>
    /// <param name="root">Root element.</param>
    /// <returns>The local name of the root element and its content.</returns>
    public static (string RootName, DataNode Root) Read(XElement root)
    {
        DataNode node = Convert(root);
        if (node is not ObjectNode)
        {
            // A root with only text: wrap it so that there is something to generate.
            node = new ObjectNode([new(XmlTextEntryName, node, XmlNodeKind.Text)]);
        }

        return (root.Name.LocalName, node);
    }

    /// <summary>
    /// Parses the document. DTDs are refused, which protects against entity expansion ("billion laughs")
    /// and external entity attacks: <see cref="XDocument.Parse(string)"/> alone would process them.
    /// </summary>
    /// <param name="input">XML text.</param>
    /// <returns>The root element.</returns>
    /// <exception cref="ClassGeneratorException">The text is not well-formed XML, or is nested too deeply.</exception>
    public static XElement Load(string input)
    {
        XDocument document;
        try
        {
            // Checked first: XDocument takes a time that grows with the square of the depth.
            using (var depthReader = XmlReader.Create(new StringReader(input), SafeSettings))
            {
                while (depthReader.Read())
                {
                    if (depthReader.Depth > MaxDepth)
                        throw ClassGeneratorException.Format(Strings.Error_InvalidXml, $"More than {MaxDepth} nested levels.");
                }
            }

            using var reader = XmlReader.Create(new StringReader(input), SafeSettings);
            document = XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            throw ClassGeneratorException.Format(Strings.Error_InvalidXml, ex.Message);
        }

        return document.Root ?? throw new ClassGeneratorException(Strings.Error_XmlNoRoot);
    }

    /// <summary>
    /// Converts an element and its descendants. Namespaces are ignored: only local names are kept.
    /// </summary>
    private static DataNode Convert(XElement element)
    {
        var entries = new List<ObjectEntry>();
        foreach (XAttribute attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration || attribute.Name.NamespaceName == XmlSchemaInstanceNamespace)
                continue;

            entries.Add(new ObjectEntry(attribute.Name.LocalName, Untyped(attribute.Value), XmlNodeKind.Attribute));
        }

        List<XElement> children = element.Elements().ToList();
        if (children.Count == 0)
        {
            string text = element.Value.Trim();
            if (entries.Count == 0)
                return Untyped(text);

            if (text.Length > 0)
                entries.Add(new ObjectEntry(XmlTextEntryName, Untyped(text), XmlNodeKind.Text));

            return new ObjectNode(entries);
        }

        // Children with the same name become a list.
        foreach (IGrouping<string, XElement> group in children.GroupBy(c => c.Name.LocalName))
        {
            List<DataNode> values = group.Select(Convert).ToList();
            entries.Add(new ObjectEntry(group.Key, values.Count == 1 ? values[0] : new ArrayNode(values), XmlNodeKind.Element));
        }

        return new ObjectNode(entries);
    }

    /// <summary>
    /// Wraps raw text whose type will be guessed from its content; empty text is a null value.
    /// </summary>
    private static DataNode Untyped(string text) => text.Length == 0 ? NullNode.Instance : new ScalarNode(text, ScalarHint.Untyped);
}
