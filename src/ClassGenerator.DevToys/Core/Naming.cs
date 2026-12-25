using System.Text;

namespace ClassGenerator.Core;

/// <summary>
/// Turns arbitrary source names ("first name", "user-ID", "2fa", "XMLHttpRequest") into identifiers.
/// </summary>
internal static class Naming
{
    /// <summary>
    /// Class names that would clash, in at least one target language, with a keyword or with a type
    /// the generated code uses (List, Optional, Vec, JsonElement…). They get a "Model" suffix.
    /// </summary>
    private static readonly HashSet<string> ReservedTypeNames = new(StringComparer.Ordinal)
    {
        "Any", "Boolean", "Box", "Callable", "Double", "Element", "Error", "False", "File", "Float", "Integer", "List",
        "Long", "Map", "None", "Object", "Option", "Optional", "Result", "Self", "String", "True", "TypeVar",
        "Vec", "JsonElement", "JsonNode", "Value", "Task", "Stream", "Type", "Enum", "Exception",
        "BigDecimal", "Date", "DateOnly", "DateTime", "DateTimeOffset", "Decimal", "Dictionary", "HashMap", "LocalDate", "OffsetDateTime",
        "Deserialize", "Serialize", "JsonProperty", "JsonMapper", "JavaTimeModule", "Err", "Ok", "Some",
        "Column", "Entity", "EnumType", "Enumerated", "GeneratedValue", "GenerationType", "Id", "IdClass", "Key", "LocalDateTime", "Objects",
        "Serializable", "Table", "XMLGregorianCalendar",
    };

    /// <summary>
    /// Splits a name into words on separators, lower-to-upper case changes and acronym ends.
    /// </summary>
    /// <param name="name">Source name, e.g. "XMLHttpRequest" or "first_name".</param>
    /// <returns>The words, e.g. ["XML", "Http", "Request"].</returns>
    public static List<string> Words(string name)
    {
        var words = new List<string>();
        var current = new StringBuilder();

        void Flush()
        {
            if (current.Length > 0)
            {
                words.Add(current.ToString());
                current.Clear();
            }
        }

        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (!char.IsLetterOrDigit(c))
            {
                Flush();
                continue;
            }

            if (current.Length > 0)
            {
                char previous = name[i - 1];
                bool lowerToUpper = char.IsUpper(c) && (char.IsLower(previous) || char.IsDigit(previous));

                // "XMLHttp": split before the last capital of an acronym.
                bool acronymEnd = char.IsUpper(c) && char.IsUpper(previous) && i + 1 < name.Length && char.IsLower(name[i + 1]);
                if (lowerToUpper || acronymEnd)
                    Flush();
            }

            current.Append(c);
        }

        Flush();
        return words;
    }

    /// <summary>
    /// Converts a name to PascalCase ("first name" → "FirstName").
    /// </summary>
    /// <param name="name">Source name.</param>
    /// <param name="fallback">Prefix used when the result is empty or starts with a digit.</param>
    /// <returns>A valid identifier.</returns>
    public static string Pascal(string name, string fallback = "Field")
    {
        string result = string.Concat(Words(name).Select(Capitalize));
        return EnsureStartsWithLetter(result, fallback);
    }

    /// <summary>
    /// Converts a name to camelCase ("First Name" → "firstName").
    /// </summary>
    /// <param name="name">Source name.</param>
    /// <param name="fallback">Prefix used when the result is empty or starts with a digit.</param>
    /// <returns>A valid identifier.</returns>
    public static string Camel(string name, string fallback = "field")
    {
        List<string> words = Words(name);
        if (words.Count == 0)
            return fallback;

        string result = words[0].ToLowerInvariant() + string.Concat(words.Skip(1).Select(Capitalize));
        return EnsureStartsWithLetter(result, fallback);
    }

    /// <summary>
    /// Converts a name to snake_case ("firstName" → "first_name").
    /// </summary>
    /// <param name="name">Source name.</param>
    /// <param name="fallback">Prefix used when the result is empty or starts with a digit.</param>
    /// <returns>A valid identifier.</returns>
    public static string Snake(string name, string fallback = "field")
    {
        string result = string.Join('_', Words(name).Select(w => w.ToLowerInvariant()));
        return EnsureStartsWithLetter(result, fallback + "_");
    }

    /// <summary>
    /// Upper-cases the first letter of a word and lower-cases the rest ("USER" → "User").
    /// </summary>
    /// <param name="word">A word.</param>
    /// <returns>The capitalized word.</returns>
    public static string Capitalize(string word) =>
        word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    /// <summary>
    /// Very small English singularizer used to name the class of list items ("users" → "user").
    /// Names that are not recognized as plurals get an "Item" suffix ("data" → "dataItem").
    /// </summary>
    /// <param name="name">Name of the list.</param>
    /// <returns>Name for one item.</returns>
    public static string Singular(string name)
    {
        if (name.EndsWith("ies", StringComparison.OrdinalIgnoreCase) && name.Length > 4)
            return name[..^3] + "y";
        if (name.EndsWith("sses", StringComparison.OrdinalIgnoreCase) || name.EndsWith("xes", StringComparison.OrdinalIgnoreCase))
            return name[..^2];
        if (name.EndsWith('s') && !name.EndsWith("ss", StringComparison.OrdinalIgnoreCase) && name.Length > 3)
            return name[..^1];

        return name + "Item";
    }

    /// <summary>
    /// Makes a class name safe in every target language by suffixing reserved names with "Model".
    /// </summary>
    /// <param name="name">PascalCase class name.</param>
    /// <returns>The name, or the name followed by "Model".</returns>
    public static string SafeTypeName(string name) => ReservedTypeNames.Contains(name) ? name + "Model" : name;

    /// <summary>
    /// Gives each name a unique value by appending a number: name, name2, name3…
    /// </summary>
    /// <param name="names">Candidate names, in order.</param>
    /// <param name="reserved">Names that are already taken.</param>
    /// <returns>Unique names, in the same order.</returns>
    public static List<string> Unique(IEnumerable<string> names, ISet<string>? reserved = null)
    {
        var used = new HashSet<string>(reserved ?? new HashSet<string>(), StringComparer.Ordinal);
        var result = new List<string>();
        foreach (string name in names)
        {
            string candidate = name;
            for (int n = 2; !used.Add(candidate); n++)
                candidate = name + n;

            result.Add(candidate);
        }

        return result;
    }

    /// <summary>
    /// Tells whether a name can be written as a bare identifier (JavaScript / TypeScript property key).
    /// </summary>
    /// <param name="name">A name.</param>
    /// <returns><c>true</c> when it only has letters, digits, '_' and '$' and does not start with a digit.</returns>
    public static bool IsSimpleIdentifier(string name) =>
        name.Length > 0
        && (char.IsLetter(name[0]) || name[0] is '_' or '$')
        && name.All(c => char.IsLetterOrDigit(c) || c is '_' or '$');

    /// <summary>
    /// Writes a double-quoted string literal, valid in C#, Java, Rust, TypeScript, Go and Python.
    /// </summary>
    /// <param name="value">Raw value.</param>
    /// <returns>The escaped literal, with its quotes.</returns>
    public static string Quote(string value)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in value)
        {
            sb.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ => c.ToString(),
            });
        }

        return sb.Append('"').ToString();
    }

    /// <summary>
    /// Prefixes an identifier that is empty or does not start with a letter.
    /// </summary>
    private static string EnsureStartsWithLetter(string identifier, string prefix)
    {
        if (identifier.Length == 0)
            return prefix.TrimEnd('_');

        return char.IsLetter(identifier[0]) ? identifier : prefix + identifier;
    }
}
