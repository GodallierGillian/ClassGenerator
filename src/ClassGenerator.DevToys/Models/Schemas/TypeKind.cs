namespace ClassGenerator.Models.Schemas;

/// <summary>
/// Kind of a type.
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

    /// <summary>Dictionary from texts to <see cref="TypeRef.Element"/>.</summary>
    Map,

    /// <summary>Value of a generated enumeration (<see cref="TypeRef.Enum"/>).</summary>
    Enum,

    /// <summary>Date without time.</summary>
    Date,

    /// <summary>Date and time with an offset.</summary>
    DateTime,

    /// <summary>Date and time without offset (SQL).</summary>
    LocalDateTime,

    /// <summary>Exact decimal number.</summary>
    Decimal,

    /// <summary>Bytes.</summary>
    Binary,
}
