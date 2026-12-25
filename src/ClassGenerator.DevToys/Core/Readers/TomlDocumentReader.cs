using System.Globalization;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;
using Tomlyn;
using Tomlyn.Model;

namespace ClassGenerator.Core.Readers;

/// <summary>
/// Reads a TOML document into a <see cref="DataNode"/> tree.
/// </summary>
internal static class TomlDocumentReader
{
    /// <summary>
    /// Parses the document.
    /// </summary>
    /// <param name="input">TOML text.</param>
    /// <returns>The root table.</returns>
    /// <exception cref="ClassGeneratorException">The text is not valid TOML.</exception>
    public static DataNode Read(string input)
    {
        try
        {
            return Convert(TomlSerializer.Deserialize<TomlTable>(input.TrimStart('\uFEFF')) ?? []);
        }
        catch (TomlException ex)
        {
            throw ClassGeneratorException.Format(Strings.Error_InvalidToml, ex.Message);
        }
    }

    /// <summary>
    /// Converts a TOML value and its descendants.
    /// </summary>
    private static DataNode Convert(object? value) => value switch
    {
        TomlTable table => new ObjectNode(table.Select(entry => new ObjectEntry(entry.Key, Convert(entry.Value))).ToList()),
        TomlTableArray tables => new ArrayNode(tables.Select(Convert).ToList()),
        TomlArray array => new ArrayNode(array.Select(Convert).ToList()),
        string text => new ScalarNode(text, ScalarHint.String),
        bool boolean => new ScalarNode(boolean ? "true" : "false", ScalarHint.Boolean),
        long integer => new ScalarNode(integer.ToString(CultureInfo.InvariantCulture), ScalarHint.Number),

        // The exponent keeps 1.0 a decimal.
        double number => new ScalarNode(number.ToString("E16", CultureInfo.InvariantCulture), ScalarHint.Number),

        // Dates and times: TOML libraries do not read them as text.
        _ => new ScalarNode(System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, ScalarHint.Other),
    };
}
