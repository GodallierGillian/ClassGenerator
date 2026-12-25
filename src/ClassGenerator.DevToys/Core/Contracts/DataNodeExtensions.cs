using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Core.Contracts;

/// <summary>
/// Reads the properties of a contract loaded as a <see cref="DataNode"/> tree. A missing or unexpected value gives <c>null</c>.
/// </summary>
internal static class DataNodeExtensions
{
    /// <summary>Gets a property of an object.</summary>
    public static DataNode? Get(this DataNode? node, string name)
        => (node as ObjectNode)?.Entries.Find(e => e.Name == name)?.Value;

    /// <summary>Gets the text of a scalar property.</summary>
    public static string? GetText(this DataNode? node, string name) => (node.Get(name) as ScalarNode)?.Text;

    /// <summary>Gets the entries of an object property; none when it is missing.</summary>
    public static IReadOnlyList<ObjectEntry> GetEntries(this DataNode? node, string name)
        => (node.Get(name) as ObjectNode)?.Entries ?? [];

    /// <summary>Gets the items of an array property; none when it is missing.</summary>
    public static IReadOnlyList<DataNode> GetItems(this DataNode? node, string name)
        => (node.Get(name) as ArrayNode)?.Items ?? [];

    /// <summary>Tells whether a property is the boolean <c>true</c>.</summary>
    public static bool IsTrue(this DataNode? node, string name)
        => node.Get(name) is ScalarNode { Hint: ScalarHint.Boolean } scalar && scalar.Text.Equals("true", StringComparison.OrdinalIgnoreCase);
}
