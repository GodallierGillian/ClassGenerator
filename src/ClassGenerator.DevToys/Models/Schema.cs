namespace ClassGenerator.Models;

/// <summary>
/// Result of the type inference: every class to generate and the shape of the document root.
/// This is the language-independent input of the code generators.
/// </summary>
public sealed class Schema
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Schema"/> class.
    /// </summary>
    /// <param name="format">Resolved source format (never <see cref="InputFormat.Auto"/>).</param>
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
    }

    /// <summary>Gets the resolved source format (never <see cref="InputFormat.Auto"/>).</summary>
    public InputFormat Format { get; }

    /// <summary>Gets the class of the document root, or of its items when <see cref="RootIsList"/> is true.</summary>
    public ClassModel RootClass { get; }

    /// <summary>Gets a value indicating whether the document is a list of <see cref="RootClass"/> (JSON array, CSV rows).</summary>
    public bool RootIsList { get; }

    /// <summary>Gets every class to generate, root first.</summary>
    public IReadOnlyList<ClassModel> Classes { get; }

    /// <summary>Gets the CSV column separator (',' for other formats).</summary>
    public char CsvDelimiter { get; }
}
