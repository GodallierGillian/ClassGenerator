namespace ClassGenerator.Models.Schemas;

/// <summary>
/// A class (struct, record, interface, dataclass, depending on the language) to generate.
/// </summary>
public sealed class ClassModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ClassModel"/> class.
    /// </summary>
    /// <param name="name">Class name, PascalCase and unique in the schema.</param>
    /// <param name="sourceName">Name of the key / XML element that produced the class.</param>
    public ClassModel(string name, string sourceName)
    {
        Name = name;
        SourceName = sourceName;
    }

    /// <summary>Gets the class name, PascalCase and unique in the schema.</summary>
    public string Name { get; }

    /// <summary>Gets the name of the key / XML element that produced the class.</summary>
    public string SourceName { get; }

    /// <summary>Gets the fields, in the order they first appear in the source document.</summary>
    public List<FieldModel> Fields { get; } = [];

    /// <summary>Gets or sets the name of the XML root element holding the class; <c>null</c> when it is never a root.</summary>
    public string? XmlRootName { get; set; }

    /// <summary>Gets or sets the namespace of the XML root element; <c>null</c> without one.</summary>
    public string? XmlRootNamespace { get; set; }

    /// <summary>Gets or sets the XML namespace of the class, which its elements share; <c>null</c> without one.</summary>
    public string? XmlNamespace { get; set; }

    /// <summary>Gets or sets the SQL schema of the table, when the script gives it.</summary>
    public string? SourceSchema { get; set; }
}
