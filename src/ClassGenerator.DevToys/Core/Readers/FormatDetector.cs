using ClassGenerator.Models;

namespace ClassGenerator.Core.Readers;

/// <summary>
/// Guesses the format of a document and the separator of a CSV document.
/// </summary>
internal static class FormatDetector
{
    /// <summary>Candidate CSV separators, in order of preference when counts are equal.</summary>
    private static readonly char[] DelimiterCandidates = [',', ';', '\t', '|'];

    /// <summary>
    /// Detects the format from the first significant character: <c>{</c> or <c>[</c> is JSON,
    /// <c>&lt;</c> is XML, anything else is CSV.
    /// </summary>
    /// <param name="input">Source document.</param>
    /// <returns>The detected format, never <see cref="InputFormat.Auto"/>.</returns>
    public static InputFormat DetectFormat(string input)
    {
        string trimmed = input.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
            return InputFormat.Json;

        return trimmed.StartsWith('<') ? InputFormat.Xml : InputFormat.Csv;
    }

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
