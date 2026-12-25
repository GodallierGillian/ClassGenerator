using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Schemas;

/// <summary>
/// Reads an Avro schema (<c>.avsc</c>).
/// </summary>
/// <param name="types">Receives the classes and enumerations.</param>
/// <param name="rootName">Name requested for the first record; empty to keep its own.</param>
internal sealed class AvroReader(TypeRegistry types, string rootName)
{
    /// <summary>Named types, by full name (with the namespace).</summary>
    private readonly Dictionary<string, TypeRef> _named = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the schema.
    /// </summary>
    /// <param name="document">The schema, or a list of schemas.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <param name="rootName">Name requested for the first record; empty to keep its own.</param>
    /// <exception cref="ClassGeneratorException">The schema uses an unknown type.</exception>
    public static void Read(DataNode document, TypeRegistry types, string rootName)
        => new AvroReader(types, rootName).Convert(document, string.Empty);

    /// <summary>
    /// Converts a type: a name, a union (array) or a definition (object).
    /// </summary>
    private (TypeRef Type, bool Nullable) Convert(DataNode node, string scope)
    {
        switch (node)
        {
            case ScalarNode name:
                return (ConvertName(name.Text, scope), name.Text == "null");

            case ArrayNode union:
                {
                    List<(TypeRef Type, bool Nullable)> variants = union.Items.Select(i => Convert(i, scope)).ToList();
                    List<TypeRef> values = variants.Where(v => !v.Nullable).Select(v => v.Type).ToList();
                    return (values.Count == 1 ? values[0] : TypeRef.Primitive(TypeKind.Any), values.Count < variants.Count);
                }

            case ObjectNode definition:
                return ConvertDefinition(definition, scope);

            default:
                throw ClassGeneratorException.Format(Strings.Error_UnknownAvroType, "null");
        }
    }

    private (TypeRef Type, bool Nullable) ConvertDefinition(ObjectNode definition, string scope)
    {
        if (definition.Get("type") is not ScalarNode type)
        {
            return definition.Get("type") is { } nested
                ? Convert(nested, scope)
                : throw ClassGeneratorException.Format(Strings.Error_UnknownAvroType, definition.GetText("name") ?? "?");
        }

        switch (type.Text)
        {
            case "record" or "error":
                {
                    (string name, string recordScope) = FullName(definition, scope);
                    ClassModel model = types.DeclareClass(types.Classes.Count == 0 && rootName.Length > 0 ? rootName : ShortName(name));
                    TypeRef record = TypeRef.ObjectOf(model);
                    _named[name] = record; // Before the fields, which can refer to it.
                    foreach (DataNode field in definition.GetItems("fields"))
                    {
                        string fieldName = field.GetText("name") ?? "field";
                        (TypeRef fieldType, bool nullable) = Convert(field.Get("type") ?? NullNode.Instance, recordScope);
                        model.Fields.Add(new FieldModel(fieldName, fieldType, nullable, XmlNodeKind.Element));
                    }

                    return (record, false);
                }

            case "enum":
                {
                    (string name, _) = FullName(definition, scope);
                    TypeRef values = TypeRef.EnumOf(types.DeclareEnum(ShortName(name), definition.GetItems("symbols").OfType<ScalarNode>().Select(s => s.Text)));
                    return (_named[name] = values, false);
                }

            case "array":
                return (TypeRef.ListOf(Convert(definition.Get("items") ?? NullNode.Instance, scope).Type), false);

            case "map":
                return (TypeRef.MapOf(Convert(definition.Get("values") ?? NullNode.Instance, scope).Type), false);
        }

        TypeRef result = LogicalType(definition.GetText("logicalType")) is { } logicalType
            ? TypeRef.Primitive(logicalType)
            : type.Text == "fixed" ? TypeRef.Primitive(TypeKind.Binary) : ConvertName(type.Text, scope);
        if (type.Text == "fixed")
            _named[FullName(definition, scope).Name] = result;

        return (result, type.Text == "null");
    }

    /// <summary>
    /// Gets the type a logical type stands for.
    /// </summary>
    /// <param name="name">Name of the logical type.</param>
    /// <returns>The type; <c>null</c> when the underlying one has to be used.</returns>
    public static TypeKind? LogicalType(string? name) => name switch
    {
        "date" => TypeKind.Date,
        "timestamp-millis" or "timestamp-micros" or "timestamp-nanos" => TypeKind.DateTime,
        "local-timestamp-millis" or "local-timestamp-micros" or "local-timestamp-nanos" => TypeKind.LocalDateTime,
        "decimal" => TypeKind.Decimal,
        _ => null,
    };

    /// <summary>
    /// Converts a primitive type, or finds a type already defined.
    /// </summary>
    private TypeRef ConvertName(string name, string scope) => name switch
    {
        "string" => TypeRef.Primitive(TypeKind.String),
        "int" => TypeRef.Primitive(TypeKind.Integer),
        "long" => TypeRef.Primitive(TypeKind.Long),
        "float" or "double" => TypeRef.Primitive(TypeKind.Float),
        "boolean" => TypeRef.Primitive(TypeKind.Boolean),
        "bytes" => TypeRef.Primitive(TypeKind.Binary),
        "null" => TypeRef.Primitive(TypeKind.Any),
        _ => _named.GetValueOrDefault(Qualify(name, scope))
            ?? _named.GetValueOrDefault(name)
            ?? throw ClassGeneratorException.Format(Strings.Error_UnknownAvroType, name),
    };

    /// <summary>
    /// Gets the full name of a definition, and the namespace its content inherits.
    /// </summary>
    private static (string Name, string Scope) FullName(ObjectNode definition, string scope)
    {
        string name = Qualify(definition.GetText("name") ?? "Record", definition.GetText("namespace") ?? scope);
        int dot = name.LastIndexOf('.');
        return (name, dot < 0 ? string.Empty : name[..dot]);
    }

    private static string Qualify(string name, string scope) => name.Contains('.') || scope.Length == 0 ? name : $"{scope}.{name}";

    private static string ShortName(string name) => name[(name.LastIndexOf('.') + 1)..];
}
