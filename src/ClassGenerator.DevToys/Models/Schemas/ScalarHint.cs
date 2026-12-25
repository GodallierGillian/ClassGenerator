namespace ClassGenerator.Models.Schemas;

/// <summary>
/// How a scalar was written in the source document.
/// </summary>
public enum ScalarHint
{
    /// <summary>Raw text (CSV cell, XML text): its type is guessed from its content.</summary>
    Untyped,

    /// <summary>Text (quoted, or not looking like anything else in YAML).</summary>
    String,

    /// <summary>Number.</summary>
    Number,

    /// <summary>Boolean.</summary>
    Boolean,

    /// <summary>Typed value without equivalent in <see cref="TypeKind"/> (TOML date or time).</summary>
    Other,
}
