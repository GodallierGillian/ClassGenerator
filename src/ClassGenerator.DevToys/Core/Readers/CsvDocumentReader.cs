using System.Text;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Readers;

/// <summary>
/// Reads a CSV document with a header row into a list of objects (one per data row).
/// </summary>
internal static class CsvDocumentReader
{
    /// <summary>
    /// Parses the document: the first non-empty row is the header, the others are records.
    /// Empty cells become null values so that their column is inferred as optional.
    /// </summary>
    /// <param name="input">CSV text.</param>
    /// <param name="delimiter">Column separator.</param>
    /// <returns>An array with one object per data row.</returns>
    /// <exception cref="ClassGeneratorException">The document is empty or only has a header row.</exception>
    public static ArrayNode Read(string input, char delimiter)
    {
        List<List<string>> rows = Parse(input.TrimStart('\uFEFF'), delimiter);
        rows.RemoveAll(r => r.All(string.IsNullOrWhiteSpace));
        if (rows.Count == 0)
            throw new ClassGeneratorException(Strings.Error_CsvEmpty);
        if (rows.Count == 1)
            throw new ClassGeneratorException(Strings.Error_CsvHeaderOnly);

        List<string> header = MakeUnique(rows[0].Select((h, i) => string.IsNullOrWhiteSpace(h) ? $"column{i + 1}" : h.Trim()).ToList());

        var items = new List<DataNode>(rows.Count - 1);
        foreach (List<string> row in rows.Skip(1))
        {
            var entries = new List<ObjectEntry>(header.Count);
            for (int i = 0; i < header.Count; i++)
            {
                string cell = i < row.Count ? row[i].Trim() : string.Empty;
                entries.Add(new ObjectEntry(header[i], cell.Length == 0 ? NullNode.Instance : new ScalarNode(cell, ScalarHint.Untyped)));
            }

            items.Add(new ObjectNode(entries));
        }

        return new ArrayNode(items);
    }

    /// <summary>
    /// RFC 4180 parser: quoted fields, doubled quotes and line breaks inside quotes; CRLF, LF and CR line endings.
    /// </summary>
    /// <param name="text">CSV text.</param>
    /// <param name="delimiter">Column separator.</param>
    /// <returns>The rows, each a list of raw cells.</returns>
    public static List<List<string>> Parse(string text, char delimiter)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c != '"')
                {
                    field.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = false;
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == delimiter)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;

                row.Add(field.ToString());
                field.Clear();
                rows.Add(row);
                row = [];
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }

    /// <summary>
    /// Renames duplicated header cells: <c>name, name</c> becomes <c>name, name_2</c>.
    /// </summary>
    private static List<string> MakeUnique(List<string> names)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>(names.Count);
        foreach (string name in names)
        {
            string candidate = name;
            for (int n = 2; !seen.Add(candidate); n++)
                candidate = $"{name}_{n}";

            result.Add(candidate);
        }

        return result;
    }
}
