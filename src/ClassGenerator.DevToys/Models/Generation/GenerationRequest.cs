using ClassGenerator.Models.Documents;

namespace ClassGenerator.Models.Generation;

/// <summary>
/// Everything needed to turn a source document into code.
/// </summary>
public sealed record GenerationRequest
{
    /// <summary>Gets the source document (JSON, CSV, XML, YAML or TOML text).</summary>
    public required string Input { get; init; }

    /// <summary>Gets the target language.</summary>
    public TargetLanguage Language { get; init; } = TargetLanguage.CSharp;

    /// <summary>Gets the source format; <see cref="InputFormat.Auto"/> detects it.</summary>
    public InputFormat Format { get; init; } = InputFormat.Auto;

    /// <summary>Gets the CSV separator; <see cref="Documents.CsvDelimiter.Auto"/> detects it.</summary>
    public CsvDelimiter CsvDelimiter { get; init; } = CsvDelimiter.Auto;

    /// <summary>Gets the name of the root class; empty to derive it from the document.</summary>
    public string RootClassName { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the parsing code is generated too.</summary>
    public bool IncludeParser { get; init; }
}
