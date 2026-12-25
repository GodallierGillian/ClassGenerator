using ClassGenerator.Models.Documents;

namespace ClassGenerator.Models.Schemas;

/// <summary>
/// A field (property) of a generated class.
/// </summary>
public sealed class FieldModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FieldModel"/> class.
    /// </summary>
    /// <param name="sourceName">Name of the key / column / XML node in the source document.</param>
    /// <param name="type">Inferred type.</param>
    /// <param name="optional">Whether the value is missing or null in at least one sample.</param>
    /// <param name="xmlKind">Kind of XML node the field comes from.</param>
    public FieldModel(string sourceName, TypeRef type, bool optional, XmlNodeKind xmlKind)
    {
        SourceName = sourceName;
        Type = type;
        Optional = optional;
        XmlKind = xmlKind;
    }

    /// <summary>Gets the name of the key / column / XML node in the source document.</summary>
    public string SourceName { get; }

    /// <summary>Gets the inferred type.</summary>
    public TypeRef Type { get; }

    /// <summary>Gets a value indicating whether the value is missing or null in at least one sample.</summary>
    public bool Optional { get; }

    /// <summary>Gets the kind of XML node the field comes from.</summary>
    public XmlNodeKind XmlKind { get; }

    /// <summary>Gets the namespace of the XML element, empty without one; <c>null</c> when it is the one of the class.</summary>
    public string? XmlNamespace { get; init; }

    /// <summary>Gets a value indicating whether the SQL column is in the primary key.</summary>
    public bool IsKey { get; init; }

    /// <summary>Gets a value indicating whether the database gives the value of the SQL column.</summary>
    public bool IsGenerated { get; init; }
}
