namespace ClassGenerator.Models;

/// <summary>
/// Format of the source document the classes are generated from.
/// </summary>
public enum InputFormat
{
    /// <summary>Detected from the first character: <c>{</c> / <c>[</c> is JSON, <c>&lt;</c> is XML, anything else CSV.</summary>
    Auto,

    /// <summary>JSON object or array of objects.</summary>
    Json,

    /// <summary>CSV with a header row.</summary>
    Csv,

    /// <summary>XML document.</summary>
    Xml,
}
