namespace ClassGenerator.Models.Documents;

/// <summary>
/// Column separator of a CSV document.
/// </summary>
public enum CsvDelimiter
{
    /// <summary>The most frequent candidate of the header row (<c>,</c> <c>;</c> tab <c>|</c>).</summary>
    Auto,

    /// <summary>Comma (<c>,</c>).</summary>
    Comma,

    /// <summary>Semicolon (<c>;</c>), common with European locales.</summary>
    Semicolon,

    /// <summary>Tab character (TSV).</summary>
    Tab,

    /// <summary>Vertical bar (<c>|</c>).</summary>
    Pipe,
}
