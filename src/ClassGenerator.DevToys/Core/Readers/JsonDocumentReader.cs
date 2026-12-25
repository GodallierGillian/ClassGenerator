using System.Text.Json;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Readers;

/// <summary>
/// Reads a JSON document into a <see cref="DataNode"/> tree. Comments and trailing commas are tolerated.
/// </summary>
internal static class JsonDocumentReader
{
    /// <summary>Lenient options: JSON copied from config files often has comments or trailing commas.</summary>
    private static readonly JsonDocumentOptions Options = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>
    /// Parses the document.
    /// </summary>
    /// <param name="input">JSON text.</param>
    /// <returns>The root node.</returns>
    /// <exception cref="ClassGeneratorException">The text is not valid JSON.</exception>
    public static DataNode Read(string input)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(input, Options);
            return Convert(document.RootElement);
        }
        catch (JsonException ex)
        {
            throw ClassGeneratorException.Format(Strings.Error_InvalidJson, ex.Message);
        }
    }

    /// <summary>
    /// Converts a JSON element and its descendants. Numbers keep their raw text so that 64-bit
    /// integers and decimals can be told apart later.
    /// </summary>
    private static DataNode Convert(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => new ObjectNode(element.EnumerateObject().Select(p => new ObjectEntry(p.Name, Convert(p.Value))).ToList()),
        JsonValueKind.Array => new ArrayNode(element.EnumerateArray().Select(Convert).ToList()),
        JsonValueKind.String => new ScalarNode(element.GetString() ?? string.Empty, ScalarHint.String),
        JsonValueKind.Number => new ScalarNode(element.GetRawText(), ScalarHint.Number),
        JsonValueKind.True => new ScalarNode("true", ScalarHint.Boolean),
        JsonValueKind.False => new ScalarNode("false", ScalarHint.Boolean),
        _ => NullNode.Instance,
    };
}
