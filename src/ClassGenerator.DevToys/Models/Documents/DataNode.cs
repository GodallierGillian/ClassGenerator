using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Models.Documents;

/// <summary>
/// Format-independent tree built from the source document (JSON, CSV, XML, YAML or TOML).
/// The type inference only works on this tree, so adding an input format only needs a new reader.
/// </summary>
public abstract class DataNode
{
}

/// <summary>
/// A null value, or an empty CSV cell / XML node.
/// </summary>
public sealed class NullNode : DataNode
{
    /// <summary>The single instance.</summary>
    public static readonly NullNode Instance = new();

    /// <summary>
    /// Prevents the creation of other instances: use <see cref="Instance"/>.
    /// </summary>
    private NullNode()
    {
    }
}

/// <summary>
/// A scalar value (string, number, boolean) with the way it was written in the source.
/// </summary>
public sealed class ScalarNode : DataNode
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ScalarNode"/> class.
    /// </summary>
    /// <param name="text">Raw text of the value.</param>
    /// <param name="hint">How the value was written in the source.</param>
    public ScalarNode(string text, ScalarHint hint)
    {
        Text = text;
        Hint = hint;
    }

    /// <summary>Gets the raw text of the value.</summary>
    public string Text { get; }

    /// <summary>Gets how the value was written in the source.</summary>
    public ScalarHint Hint { get; }
}

/// <summary>
/// A list of values (JSON array, CSV rows, repeated XML elements).
/// </summary>
public sealed class ArrayNode : DataNode
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArrayNode"/> class.
    /// </summary>
    /// <param name="items">The items.</param>
    public ArrayNode(List<DataNode> items)
    {
        Items = items;
    }

    /// <summary>Gets the items.</summary>
    public List<DataNode> Items { get; }
}

/// <summary>
/// A set of named values (JSON object, CSV row, XML element with children or attributes).
/// </summary>
public sealed class ObjectNode : DataNode
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ObjectNode"/> class.
    /// </summary>
    /// <param name="entries">The named values, in source order.</param>
    public ObjectNode(List<ObjectEntry> entries)
    {
        Entries = entries;
    }

    /// <summary>Gets the named values, in source order.</summary>
    public List<ObjectEntry> Entries { get; }
}

/// <summary>
/// A named value of an <see cref="ObjectNode"/>.
/// </summary>
/// <param name="Name">Key, column or XML node name.</param>
/// <param name="Value">The value.</param>
/// <param name="Kind">Kind of XML node; <see cref="XmlNodeKind.Element"/> for JSON and CSV.</param>
public sealed record ObjectEntry(string Name, DataNode Value, XmlNodeKind Kind = XmlNodeKind.Element);
