namespace ClassGenerator.Models;

/// <summary>
/// Kind of an inferred type.
/// </summary>
public enum TypeKind
{
    /// <summary>Text.</summary>
    String,

    /// <summary>Whole number that fits in 32 bits.</summary>
    Integer,

    /// <summary>Whole number that needs 64 bits.</summary>
    Long,

    /// <summary>Decimal number.</summary>
    Float,

    /// <summary>true / false.</summary>
    Boolean,

    /// <summary>Unknown or mixed type (only null values seen, or several JSON types).</summary>
    Any,

    /// <summary>List of <see cref="TypeRef.Element"/>.</summary>
    List,

    /// <summary>Instance of a generated class (<see cref="TypeRef.Class"/>).</summary>
    Object,
}
