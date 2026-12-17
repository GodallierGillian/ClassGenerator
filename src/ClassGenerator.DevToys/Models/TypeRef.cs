namespace ClassGenerator.Models;

/// <summary>
/// An inferred type: a primitive, a list of something, or a reference to a generated class.
/// Instances are immutable and created with the static factory methods.
/// </summary>
public sealed class TypeRef
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TypeRef"/> class.
    /// </summary>
    private TypeRef(TypeKind kind, TypeRef? element = null, ClassModel? @class = null)
    {
        Kind = kind;
        Element = element;
        Class = @class;
    }

    /// <summary>Gets the kind of the type.</summary>
    public TypeKind Kind { get; }

    /// <summary>Gets the element type when <see cref="Kind"/> is <see cref="TypeKind.List"/>.</summary>
    public TypeRef? Element { get; }

    /// <summary>Gets the referenced class when <see cref="Kind"/> is <see cref="TypeKind.Object"/>.</summary>
    public ClassModel? Class { get; }

    /// <summary>Gets a value indicating whether the type is neither a list nor a class.</summary>
    public bool IsPrimitive => Kind is not (TypeKind.List or TypeKind.Object);

    /// <summary>Gets a value indicating whether the type is a number.</summary>
    public bool IsNumeric => Kind is TypeKind.Integer or TypeKind.Long or TypeKind.Float;

    /// <summary>
    /// Creates a primitive type.
    /// </summary>
    /// <param name="kind">A kind other than <see cref="TypeKind.List"/> and <see cref="TypeKind.Object"/>.</param>
    /// <returns>The type.</returns>
    public static TypeRef Primitive(TypeKind kind) => new(kind);

    /// <summary>
    /// Creates a list type.
    /// </summary>
    /// <param name="element">Type of the items.</param>
    /// <returns>The type.</returns>
    public static TypeRef ListOf(TypeRef element) => new(TypeKind.List, element);

    /// <summary>
    /// Creates a reference to a generated class.
    /// </summary>
    /// <param name="class">The referenced class.</param>
    /// <returns>The type.</returns>
    public static TypeRef ObjectOf(ClassModel @class) => new(TypeKind.Object, @class: @class);
}
