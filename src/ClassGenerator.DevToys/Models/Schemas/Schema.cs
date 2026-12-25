using ClassGenerator.Models.Documents;

namespace ClassGenerator.Models.Schemas;

/// <summary>
/// Every type to generate and the shape of the document root.
/// This is the language-independent input of the code generators.
/// </summary>
public sealed class Schema
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Schema"/> class.
    /// </summary>
    /// <param name="format">Format of the data the classes are made for.</param>
    /// <param name="rootClass">Class of the document root (or of its items).</param>
    /// <param name="rootIsList">Whether the document is a list of <paramref name="rootClass"/>.</param>
    /// <param name="classes">Every class, root first.</param>
    /// <param name="csvDelimiter">Resolved CSV separator (',' for other formats).</param>
    public Schema(InputFormat format, ClassModel rootClass, bool rootIsList, IReadOnlyList<ClassModel> classes, char csvDelimiter)
    {
        Format = format;
        RootClass = rootClass;
        RootIsList = rootIsList;
        Classes = classes;
        CsvDelimiter = csvDelimiter;
        Source = format;
    }

    /// <summary>Gets the format of the data the classes are made for: XML for an XSD or a WSDL, SQL for tables, JSON for the other contracts.</summary>
    public InputFormat Format { get; }

    /// <summary>Gets the format of the source document (never <see cref="InputFormat.Auto"/>).</summary>
    public InputFormat Source { get; init; }

    /// <summary>Gets a value indicating whether the source describes one main class, whose documents can be parsed.</summary>
    public bool HasRoot { get; init; } = true;

    /// <summary>Gets a value indicating whether some XML elements are in a namespace.</summary>
    public bool HasXmlNamespaces => Classes.Any(c => (c.XmlNamespace ?? c.XmlRootNamespace) is not null);

    /// <summary>Gets every enumeration to generate.</summary>
    public IReadOnlyList<EnumModel> Enums { get; init; } = [];

    /// <summary>Gets the class of the document root, or of its items when <see cref="RootIsList"/> is true.</summary>
    public ClassModel RootClass { get; }

    /// <summary>Gets a value indicating whether the document is a list of <see cref="RootClass"/> (JSON array, CSV rows).</summary>
    public bool RootIsList { get; }

    /// <summary>Gets every class to generate, root first.</summary>
    public IReadOnlyList<ClassModel> Classes { get; }

    /// <summary>Gets the CSV column separator (',' for other formats).</summary>
    public char CsvDelimiter { get; }

    /// <summary>
    /// Tells whether a type is used by at least one field.
    /// </summary>
    /// <param name="kind">Kind to look for, including inside lists and dictionaries.</param>
    /// <returns><c>true</c> when it is found.</returns>
    public bool Uses(TypeKind kind) => Classes.Any(c => c.Fields.Any(f => f.Type.Contains(kind)));
}
