namespace ClassGenerator.Models;

/// <summary>
/// How a scalar was written in the source document.
/// </summary>
public enum ScalarHint
{
    /// <summary>Raw text (CSV cell, XML text): its type is guessed from its content.</summary>
    Untyped,

    /// <summary>JSON string.</summary>
    String,

    /// <summary>JSON number.</summary>
    Number,

    /// <summary>JSON boolean.</summary>
    Boolean,
}
