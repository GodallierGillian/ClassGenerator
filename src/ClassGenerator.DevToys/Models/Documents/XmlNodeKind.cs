namespace ClassGenerator.Models.Documents;

/// <summary>
/// Where a field comes from in an XML document. JSON and CSV fields are always <see cref="Element"/>.
/// </summary>
public enum XmlNodeKind
{
    /// <summary>Child element (or JSON key / CSV column).</summary>
    Element,

    /// <summary>Attribute of the element.</summary>
    Attribute,

    /// <summary>Text content of an element that also has attributes.</summary>
    Text,
}
