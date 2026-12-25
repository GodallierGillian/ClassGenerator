namespace ClassGenerator.Models.Schemas;

/// <summary>
/// A type: a primitive, a list or dictionary of something, or a reference to a generated class or enumeration.
/// Instances are immutable and created with the static factory methods.
/// </summary>
public sealed class TypeRef
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TypeRef"/> class.
    /// </summary>
    private TypeRef(TypeKind kind, TypeRef? element = null, ClassModel? @class = null, EnumModel? @enum = null)
    {
        Kind = kind;
        Element = element;
        Class = @class;
        Enum = @enum;
    }

    /// <summary>Gets the kind of the type.</summary>
    public TypeKind Kind { get; }

    /// <summary>Gets the element type when <see cref="Kind"/> is <see cref="TypeKind.List"/> or <see cref="TypeKind.Map"/>.</summary>
    public TypeRef? Element { get; }

    /// <summary>Gets the referenced class when <see cref="Kind"/> is <see cref="TypeKind.Object"/>.</summary>
    public ClassModel? Class { get; }

    /// <summary>Gets the referenced enumeration when <see cref="Kind"/> is <see cref="TypeKind.Enum"/>.</summary>
    public EnumModel? Enum { get; }

    /// <summary>Gets a value indicating whether the kind says everything: neither a list, a dictionary, a class nor an enumeration.</summary>
    public bool IsScalar => Kind is not (TypeKind.List or TypeKind.Map or TypeKind.Object or TypeKind.Enum);

    /// <summary>Gets a value indicating whether the type is a number.</summary>
    public bool IsNumeric => Kind is TypeKind.Integer or TypeKind.Long or TypeKind.Float;

    /// <summary>
    /// Creates a primitive type.
    /// </summary>
    /// <param name="kind">A kind that needs no other information.</param>
    /// <returns>The type.</returns>
    public static TypeRef Primitive(TypeKind kind) => new(kind);

    /// <summary>
    /// Creates a list type.
    /// </summary>
    /// <param name="element">Type of the items.</param>
    /// <returns>The type.</returns>
    public static TypeRef ListOf(TypeRef element) => new(TypeKind.List, element);

    /// <summary>
    /// Creates a dictionary type, whose keys are texts.
    /// </summary>
    /// <param name="element">Type of the values.</param>
    /// <returns>The type.</returns>
    public static TypeRef MapOf(TypeRef element) => new(TypeKind.Map, element);

    /// <summary>
    /// Creates a reference to a generated enumeration.
    /// </summary>
    /// <param name="enum">The referenced enumeration.</param>
    /// <returns>The type.</returns>
    public static TypeRef EnumOf(EnumModel @enum) => new(TypeKind.Enum, @enum: @enum);

    /// <summary>
    /// Tells whether the type is of a kind, or is a list or dictionary holding it.
    /// </summary>
    /// <param name="kind">Kind to look for.</param>
    /// <returns><c>true</c> when it is found.</returns>
    public bool Contains(TypeKind kind) => Kind == kind || (Element?.Contains(kind) ?? false);

    /// <summary>
    /// Creates a reference to a generated class.
    /// </summary>
    /// <param name="class">The referenced class.</param>
    /// <returns>The type.</returns>
    public static TypeRef ObjectOf(ClassModel @class) => new(TypeKind.Object, @class: @class);
}
