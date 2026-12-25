using System.Text.RegularExpressions;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;

namespace ClassGenerator.Core.Readers;

/// <summary>
/// Guesses the format of a document and the separator of a CSV document.
/// </summary>
internal static partial class FormatDetector
{
    /// <summary>Candidate CSV separators, in order of preference when counts are equal.</summary>
    private static readonly char[] DelimiterCandidates = [',', ';', '\t', '|'];

    /// <summary>
    /// Detects the format from the first significant character: <c>{</c> or <c>[</c> is JSON (unless it opens
    /// a TOML table), <c>&lt;</c> is XML. Otherwise the first line that is not a comment tells TOML
    /// (<c>key = value</c>) from YAML (<c>key: value</c>, <c>- item</c>); anything else is CSV.
    /// SQL scripts and GraphQL schemas are recognized by their first keyword and one definition.
    /// </summary>
    /// <param name="input">Source document.</param>
    /// <returns>The detected format, never <see cref="InputFormat.Auto"/>.</returns>
    public static InputFormat DetectFormat(string input)
    {
        string trimmed = input.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (trimmed.StartsWith('<'))
            return InputFormat.Xml;
        if (trimmed.StartsWith('{'))
            return InputFormat.Json;

        if (SqlStartRegex().IsMatch(trimmed) && SqlTableRegex().IsMatch(trimmed))
            return InputFormat.Sql;

        if (DetectDefinitionFile(trimmed) is { } definitionFile)
            return definitionFile;

        string line = FirstSignificantLine(trimmed);
        if (GraphQlStartRegex().IsMatch(line) && GraphQlTypeRegex().IsMatch(trimmed))
            return InputFormat.GraphQl;
        if (TomlEntryRegex().IsMatch(line) || (TomlTableRegex().IsMatch(line) && TomlEntryLineRegex().IsMatch(trimmed)))
            return InputFormat.Toml;
        if (trimmed.StartsWith('['))
            return InputFormat.Json;

        return YamlLineRegex().IsMatch(line) ? InputFormat.Yaml : InputFormat.Csv;
    }

    /// <summary>
    /// Recognizes Protocol Buffers, Avro IDL, Thrift and FlatBuffers from their first keyword, then from a definition
    /// that only one of them has.
    /// </summary>
    private static InputFormat? DetectDefinitionFile(string text)
    {
        if (!DefinitionStartRegex().IsMatch(text))
            return null;
        if (ProtobufRegex().IsMatch(text))
            return InputFormat.Protobuf;
        if (AvroIdlRegex().IsMatch(text))
            return InputFormat.AvroIdl;
        if (FlatBuffersRegex().IsMatch(text))
            return InputFormat.FlatBuffers;

        return ThriftRegex().IsMatch(text) ? InputFormat.Thrift : null;
    }

    /// <summary>
    /// Gets the first line that is neither empty nor a comment (<c>#</c>, in TOML and YAML).
    /// </summary>
    private static string FirstSignificantLine(string text)
    {
        foreach (ReadOnlySpan<char> line in text.AsSpan().EnumerateLines())
        {
            ReadOnlySpan<char> content = line.Trim();
            if (!content.IsEmpty && content[0] != '#')
                return content.ToString();
        }

        return string.Empty;
    }

    /// <summary>First keyword of an SQL script, after its comments.</summary>
    [GeneratedRegex(@"^(?>(?:(?:--|\#)[^\n]*\n\s*|/\*(?>(?:[^*]+|\*(?!/))*)\*/;?\s*)*)(?:CREATE|ALTER|DROP|SET|USE|BEGIN|START|IF|INSERT|COMMENT|PRAGMA|SELECT|LOCK|GO|REM|PROMPT)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SqlStartRegex();

    /// <summary>Creation of a table.</summary>
    [GeneratedRegex(@"^[ \t]*CREATE[ \t]+(?:[A-Z]+[ \t]+){0,4}TABLE\s", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SqlTableRegex();

    /// <summary>First line of a GraphQL schema: a definition or its description.</summary>
    [GeneratedRegex("^(?:\"|(?:extend|type|input|interface|enum|union|scalar|schema|directive)\\b(?!\\s*[:,;|=]))", RegexOptions.CultureInvariant)]
    private static partial Regex GraphQlStartRegex();

    /// <summary>GraphQL type with its fields.</summary>
    [GeneratedRegex(@"^[ \t]*(?:extend[ \t]+)?(?:type|input|interface|enum)[ \t]+\w+(?:[ \t]+[^={};\r\n]*)?\s*\{", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex GraphQlTypeRegex();

    /// <summary>First keyword of a definition file, after its comments.</summary>
    [GeneratedRegex(@"^(?>(?:(?://|\#)[^\n]*\n\s*|/\*(?>(?:[^*]+|\*(?!/))*)\*/\s*)*)(?:@\w|(?:syntax|edition)\s*=\s*[""'](?:proto|\d)|(?:package|import|option|message|enum|service|extend|protocol|namespace|schema|record|error|fixed|include|cpp_include|native_include|typedef|const|struct|union|exception|table|attribute|root_type|file_identifier|file_extension|rpc_service)\b(?!\s*[:,|=]))", RegexOptions.CultureInvariant)]
    private static partial Regex DefinitionStartRegex();

    /// <summary>Version or message of Protocol Buffers.</summary>
    [GeneratedRegex(@"^[ \t]*(?:(?:syntax|edition)\s*=\s*[""'](?:proto[23]|\d{4})[""']\s*;|message\s+\w+\s*\{)", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex ProtobufRegex();

    /// <summary>Protocol or record of Avro IDL.</summary>
    [GeneratedRegex(@"^[ \t]*(?:protocol|record)\s+[\w`.]+\s*\{", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex AvroIdlRegex();

    /// <summary>Table of FlatBuffers.</summary>
    [GeneratedRegex(@"^[ \t]*table\s+\w+\s*(?:\([^)]*\)\s*)?\{", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex FlatBuffersRegex();

    /// <summary>Numbered field of Thrift, e.g. "1: required string name".</summary>
    [GeneratedRegex(@"(?:^|[{,;(])\s*-?\d+\s*:\s*(?:(?:required|optional)\s+)?[A-Za-z_][\w.]*(?:\s*<|\s+&?\s*\w)", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex ThriftRegex();

    private const string TomlKey = """(?:[A-Za-z0-9_-]+|"[^"]*"|'[^']*')""";
    private const string TomlDottedKey = TomlKey + @"(?:[ \t]*\.[ \t]*" + TomlKey + ")*";

    /// <summary>TOML entry: <c>key = value</c>.</summary>
    [GeneratedRegex("^" + TomlDottedKey + @"[ \t]*=[ \t]*\S", RegexOptions.CultureInvariant)]
    private static partial Regex TomlEntryRegex();

    /// <summary>TOML entry on any line.</summary>
    [GeneratedRegex(@"^[ \t]*" + TomlDottedKey + @"[ \t]*=[ \t]*\S", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex TomlEntryLineRegex();

    /// <summary>TOML table header, <c>[server]</c> or <c>[[servers]]</c>. <c>[1]</c> is also a JSON array: an entry must follow.</summary>
    [GeneratedRegex(@"^\[{1,2}[ \t]*" + TomlDottedKey + @"[ \t]*\]{1,2}[ \t]*(?:#.*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex TomlTableRegex();

    /// <summary>YAML directive, document start, sequence item or mapping entry. A key holding a CSV separator is a CSV header.</summary>
    [GeneratedRegex("""^(?:%YAML |---(?:\s|$)|-\s|(?:"[^"]*"|'[^']*'|[^\s"',;|:#][^,;|\t:]*):(?:\s|$))""", RegexOptions.CultureInvariant)]
    private static partial Regex YamlLineRegex();

    /// <summary>
    /// Resolves <see cref="InputFormat.Auto"/> to the detected format; returns other values unchanged.
    /// </summary>
    /// <param name="format">Requested format.</param>
    /// <param name="input">Source document.</param>
    /// <returns>A concrete format.</returns>
    public static InputFormat Resolve(InputFormat format, string input)
        => format == InputFormat.Auto ? DetectFormat(input) : format;

    /// <summary>
    /// Picks the separator that appears most often (outside quotes) in the header row.
    /// </summary>
    /// <param name="input">CSV document.</param>
    /// <returns>The separator; ',' when none is found.</returns>
    public static char DetectCsvDelimiter(string input)
    {
        string firstLine = input.TrimStart('\uFEFF').Split('\n', 2)[0];
        char best = ',';
        int bestCount = 0;
        foreach (char candidate in DelimiterCandidates)
        {
            int count = CountOutsideQuotes(firstLine, candidate);
            if (count > bestCount)
            {
                best = candidate;
                bestCount = count;
            }
        }

        return best;
    }

    /// <summary>
    /// Converts a <see cref="CsvDelimiter"/> to its character, detecting it for <see cref="CsvDelimiter.Auto"/>.
    /// </summary>
    /// <param name="delimiter">Requested separator.</param>
    /// <param name="input">CSV document, used for detection.</param>
    /// <returns>The separator character.</returns>
    public static char ToChar(CsvDelimiter delimiter, string input) => delimiter switch
    {
        CsvDelimiter.Comma => ',',
        CsvDelimiter.Semicolon => ';',
        CsvDelimiter.Tab => '\t',
        CsvDelimiter.Pipe => '|',
        _ => DetectCsvDelimiter(input),
    };

    /// <summary>
    /// Counts the occurrences of a character that are not inside double quotes.
    /// </summary>
    private static int CountOutsideQuotes(string line, char c)
    {
        int count = 0;
        bool inQuotes = false;
        foreach (char ch in line)
        {
            if (ch == '"')
                inQuotes = !inQuotes;
            else if (ch == c && !inQuotes)
                count++;
        }

        return count;
    }
}
