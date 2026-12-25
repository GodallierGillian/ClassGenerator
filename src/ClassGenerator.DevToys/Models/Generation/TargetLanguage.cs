namespace ClassGenerator.Models.Generation;

/// <summary>
/// Programming language of the generated code.
/// </summary>
public enum TargetLanguage
{
    /// <summary>C# classes (System.Text.Json, CsvHelper, XmlSerializer).</summary>
    CSharp,

    /// <summary>Go structs with tags (encoding/json, encoding/csv, encoding/xml).</summary>
    Go,

    /// <summary>Java records annotated for Jackson.</summary>
    Java,

    /// <summary>Python dataclasses (standard library only).</summary>
    Python,

    /// <summary>Rust structs deriving serde.</summary>
    Rust,

    /// <summary>TypeScript interfaces.</summary>
    TypeScript,
}
