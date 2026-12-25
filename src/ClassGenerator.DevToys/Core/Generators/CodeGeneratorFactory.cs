using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Core.Generators;

/// <summary>
/// Creates the generator of a language and holds helpers shared by every generator.
/// </summary>
internal static class CodeGeneratorFactory
{
    /// <summary>Signature written at the top of the generated code.</summary>
    internal const string ToolName = "ClassGenerator (DevToys)";

    /// <summary>Names accepted for each language on the command line (case insensitive).</summary>
    private static readonly Dictionary<string, TargetLanguage> LanguageAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["csharp"] = TargetLanguage.CSharp,
        ["c#"] = TargetLanguage.CSharp,
        ["cs"] = TargetLanguage.CSharp,
        ["go"] = TargetLanguage.Go,
        ["golang"] = TargetLanguage.Go,
        ["java"] = TargetLanguage.Java,
        ["python"] = TargetLanguage.Python,
        ["py"] = TargetLanguage.Python,
        ["rust"] = TargetLanguage.Rust,
        ["rs"] = TargetLanguage.Rust,
        ["typescript"] = TargetLanguage.TypeScript,
        ["ts"] = TargetLanguage.TypeScript,
    };

    /// <summary>
    /// Creates the generator of a language.
    /// </summary>
    /// <param name="language">Target language.</param>
    /// <returns>A new generator.</returns>
    public static ICodeGenerator Create(TargetLanguage language) => language switch
    {
        TargetLanguage.CSharp => new CSharpGenerator(),
        TargetLanguage.Go => new GoGenerator(),
        TargetLanguage.Java => new JavaGenerator(),
        TargetLanguage.Python => new PythonGenerator(),
        TargetLanguage.Rust => new RustGenerator(),
        TargetLanguage.TypeScript => new TypeScriptGenerator(),
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };

    /// <summary>
    /// Parses a language name or alias ("csharp", "c#", "cs", "ts", "py", "rs", "golang"…).
    /// </summary>
    /// <param name="value">Name typed by the user.</param>
    /// <param name="language">The language, when recognized.</param>
    /// <returns><c>true</c> when the name is recognized.</returns>
    public static bool TryParseLanguage(string? value, out TargetLanguage language)
        => LanguageAliases.TryGetValue(value?.Trim() ?? string.Empty, out language);

    /// <summary>
    /// Gets the main name of every language, for help and error messages.
    /// </summary>
    /// <returns>e.g. "csharp, go, java, python, rust, typescript".</returns>
    public static string LanguageNames()
        => string.Join(", ", Enum.GetValues<TargetLanguage>().Select(l => l.ToString().ToLowerInvariant()));

    /// <summary>
    /// Gets the name of a format as written in the header comment of the generated code.
    /// </summary>
    /// <param name="format">Source format.</param>
    /// <returns>e.g. "JSON".</returns>
    internal static string FormatName(InputFormat format) => format switch
    {
        InputFormat.Json => "JSON",
        InputFormat.Csv => "CSV",
        InputFormat.Xml => "XML",
        InputFormat.Yaml => "YAML",
        InputFormat.Toml => "TOML",
        InputFormat.JsonSchema => "JSON Schema",
        InputFormat.OpenApi => "OpenAPI",
        InputFormat.AsyncApi => "AsyncAPI",
        InputFormat.Xsd => "XSD",
        InputFormat.GraphQl => "GraphQL",
        InputFormat.Sql => "SQL",
        InputFormat.Wsdl => "WSDL",
        InputFormat.Protobuf => "Protocol Buffers",
        InputFormat.AvroIdl => "Avro IDL",
        _ => format.ToString(),
    };

    /// <summary>
    /// Writes the CSV separator as a character literal, e.g. <c>','</c> or <c>'\t'</c>.
    /// </summary>
    /// <param name="c">Separator.</param>
    /// <returns>The literal.</returns>
    internal static string CharLiteral(char c) => c == '\t' ? "'\\t'" : $"'{c}'";

    /// <summary>
    /// Writes the CSV separator as a string literal, e.g. <c>","</c> or <c>"\t"</c>.
    /// </summary>
    /// <param name="c">Separator.</param>
    /// <returns>The literal.</returns>
    internal static string StringLiteral(char c) => c == '\t' ? "\"\\t\"" : $"\"{c}\"";

    /// <summary>
    /// Computes unique member names for the values of an enumeration.
    /// </summary>
    /// <param name="model">The enumeration.</param>
    /// <param name="naming">Converts a value to its member name in the target language.</param>
    /// <param name="reserved">Names that cannot be used.</param>
    /// <returns>One name per value, in the same order.</returns>
    internal static List<string> EnumNames(EnumModel model, Func<string, string> naming, params string[] reserved) =>
        Naming.Unique(model.Values.Select(naming), new HashSet<string>(reserved));

    /// <summary>
    /// Computes unique member names for the fields of a class.
    /// </summary>
    /// <param name="model">The class.</param>
    /// <param name="naming">Converts a field to its member name in the target language.</param>
    /// <param name="reserved">Names that cannot be used (class name, generated members…).</param>
    /// <returns>One name per field, in field order.</returns>
    internal static List<string> MemberNames(ClassModel model, Func<FieldModel, string> naming, params string[] reserved) =>
        Naming.Unique(model.Fields.Select(naming), new HashSet<string>(reserved));
}
