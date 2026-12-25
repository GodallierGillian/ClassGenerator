using System.Globalization;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Schemas;

/// <summary>
/// Converts JSON Schema objects, which OpenAPI and AsyncAPI also use, into types.
/// </summary>
/// <remarks>
/// The fields of a class are read later, from a queue: circular references end, and a long chain of
/// references does not overflow the stack.
/// </remarks>
/// <param name="document">Document the <c>$ref</c> point into.</param>
/// <param name="types">Receives the classes and enumerations.</param>
internal sealed class JsonSchemaConverter(DataNode document, TypeRegistry types)
{
    /// <summary>Longest chain of references that only lead to other references.</summary>
    private const int MaxReferenceDepth = 100;

    private static readonly SchemaType Unknown = new(TypeRef.Primitive(TypeKind.Any), Nullable: false);

    private readonly Dictionary<string, SchemaType> _references = new(StringComparer.Ordinal);
    private readonly HashSet<string> _resolving = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _referenceNames = new(StringComparer.Ordinal);

    /// <summary>Types already declared: a schema shared by several parents gives a single type.</summary>
    private readonly Dictionary<DataNode, TypeRef> _declared = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<Action> _pending = new();

    /// <summary>Class whose fields are being read; <c>null</c> for a named schema.</summary>
    private string? _parent;

    /// <summary>A type, and whether <c>null</c> is accepted.</summary>
    internal readonly record struct SchemaType(TypeRef Type, bool Nullable);

    /// <summary>
    /// Converts a whole JSON Schema document.
    /// </summary>
    /// <param name="rootName">Name requested for the main class; empty to use the title.</param>
    /// <returns>The main type; <c>null</c> when the document only holds definitions.</returns>
    public TypeRef? ConvertDocument(string rootName)
    {
        string name = rootName.Length > 0 ? rootName : document.GetText("title") is { Length: > 0 and <= 60 } title ? title : "Root";
        _referenceNames["#"] = name;
        if (rootName.Length > 0 && document.GetText("$ref") is { } target)
            _referenceNames[target] = rootName;

        TypeRef root = ConvertReference("#").Type;
        ConvertPending();
        if (root.Kind == TypeKind.Object || (root.Kind == TypeKind.List && root.Element!.Kind == TypeKind.Object))
            return root;

        foreach (string section in new[] { "$defs", "definitions" })
            ConvertSection($"#/{section}");

        ConvertPending();
        return null;
    }

    /// <summary>
    /// Converts every named schema of a section, before the inline ones so that they keep their names.
    /// </summary>
    /// <param name="pointer">Section, e.g. "#/components/schemas".</param>
    public void ConvertSection(string pointer)
    {
        foreach (ObjectEntry entry in (Find(pointer) as ObjectNode)?.Entries ?? [])
            ConvertReference($"{pointer}/{Escape(entry.Name)}");
    }

    /// <summary>
    /// Reads the fields of every class declared so far, and of the classes they lead to.
    /// </summary>
    public void ConvertPending()
    {
        while (_pending.TryDequeue(out Action? action))
            action();
    }

    /// <summary>
    /// Follows the <c>$ref</c> of an object that is not a schema (response, message…).
    /// </summary>
    /// <param name="node">The object, or a reference to it.</param>
    /// <param name="name">Name of the object, replaced by the one of the reference.</param>
    /// <returns>The object and its name.</returns>
    public (DataNode Node, string Name) Resolve(DataNode node, string name)
    {
        for (int i = 0; i < MaxReferenceDepth && node.GetText("$ref") is { } pointer; i++)
            (node, name) = (FindReference(pointer), LastSegment(pointer));

        return (node, name);
    }

    /// <summary>
    /// Converts a schema.
    /// </summary>
    /// <param name="node">The schema.</param>
    /// <param name="name">Name of the class or enumeration, if the schema declares one.</param>
    /// <returns>The type.</returns>
    public SchemaType Convert(DataNode node, string name)
    {
        if (node is not ObjectNode schema)
            return Unknown; // "true" accepts anything.

        bool nullable = schema.IsTrue("nullable") || schema.IsTrue("x-nullable");
        if (schema.GetText("$ref") is { } pointer)
            return WithNull(ConvertReference(pointer), nullable);

        List<string> typeNames = schema.Get("type") switch
        {
            ScalarNode single => [single.Text],
            ArrayNode several => several.Items.OfType<ScalarNode>().Select(t => t.Text).ToList(),
            _ => [],
        };
        nullable |= typeNames.Remove("null");

        if (_declared.TryGetValue(schema, out TypeRef? declared))
            return new(declared, nullable);

        if (schema.Get("enum") is ArrayNode { Items.Count: > 0 } values)
        {
            nullable |= values.Items.Any(v => v is NullNode);
            return new(ConvertEnum(schema, values.Items.OfType<ScalarNode>().ToList(), typeNames, name), nullable);
        }

        if (schema.Get("properties") is ObjectNode { Entries.Count: > 0 })
            return new(DeclareClass(schema, name), nullable);

        IReadOnlyList<DataNode> parts = schema.GetItems("allOf");
        if (parts.Count == 1)
            return WithNull(Convert(parts[0], name), nullable); // Usual way to add a description to a $ref.
        if (parts.Count > 1)
        {
            return CollectProperties(schema).Properties.Count > 0
                ? new(DeclareClass(schema, name), nullable)
                : WithNull(Convert(parts[0], name), nullable);
        }

        foreach (string keyword in new[] { "oneOf", "anyOf" })
        {
            if (schema.GetItems(keyword) is { Count: > 0 } variants)
                return WithNull(ConvertUnion(variants, name), nullable);
        }

        return new(ConvertByType(schema, typeNames, name), nullable);
    }

    /// <summary>
    /// Converts a schema without composition from its <c>type</c> and <c>format</c>.
    /// </summary>
    private TypeRef ConvertByType(ObjectNode schema, List<string> typeNames, string name)
    {
        if (typeNames.Count == 0)
        {
            if (schema.Get("const") is ScalarNode constant)
                return TypeRef.Primitive(KindOf(constant));
            if (schema.Get("items") is not null)
                typeNames = ["array"];
            else if (schema.Get("additionalProperties") is ObjectNode)
                typeNames = ["object"];
        }

        if (typeNames.Count > 1 && typeNames.All(t => t is "integer" or "number"))
            typeNames = ["number"];
        if (typeNames.Count != 1)
            return Unknown.Type;

        string? format = schema.GetText("format");
        return typeNames[0] switch
        {
            "string" => TypeRef.Primitive(format switch
            {
                "date" => TypeKind.Date,
                "date-time" => TypeKind.DateTime,
                _ => TypeKind.String,
            }),

            // Without a format the size is unknown: 64 bits is the safe choice.
            "integer" => TypeRef.Primitive(format == "int32" ? TypeKind.Integer : TypeKind.Long),
            "number" => TypeRef.Primitive(TypeKind.Float),
            "boolean" => TypeRef.Primitive(TypeKind.Boolean),
            "array" => TypeRef.ListOf(schema.Get("items") is ObjectNode items ? Convert(items, Naming.Singular(name)).Type : Unknown.Type),
            "object" => TypeRef.MapOf(ConvertMapValue(schema, name)),
            _ => Unknown.Type,
        };
    }

    /// <summary>
    /// Finds the type of the values of an object without fixed properties.
    /// </summary>
    private TypeRef ConvertMapValue(ObjectNode schema, string name)
    {
        DataNode? value = schema.Get("additionalProperties") as ObjectNode ?? schema.GetEntries("patternProperties").FirstOrDefault()?.Value;
        return value is ObjectNode { Entries.Count: > 0 } ? Convert(value, Naming.Singular(name)).Type : Unknown.Type;
    }

    /// <summary>
    /// Converts an enumeration of texts; for other values, only keeps their common type.
    /// </summary>
    private TypeRef ConvertEnum(ObjectNode schema, List<ScalarNode> values, List<string> typeNames, string name)
    {
        if (values.Count > 0 && ((typeNames.Count == 1 && typeNames[0] == "string") || values.All(v => v.Hint == ScalarHint.String)))
        {
            TypeRef type = TypeRef.EnumOf(types.DeclareEnum(name, values.Select(v => v.Text), _parent));
            _declared[schema] = type;
            return type;
        }

        if (typeNames.Count > 0)
            return ConvertByType(schema, typeNames, name);

        List<TypeKind> kinds = values.Select(KindOf).Distinct().ToList();
        return kinds.Count == 1 ? TypeRef.Primitive(kinds[0]) : Unknown.Type;
    }

    /// <summary>
    /// Converts a choice between schemas: the only one that is not <c>null</c>, or an unknown type when they differ.
    /// Their classes are generated in every case.
    /// </summary>
    private SchemaType ConvertUnion(IReadOnlyList<DataNode> variants, string name)
    {
        List<DataNode> candidates = variants.Where(v => v.GetText("type") != "null").ToList();
        bool nullable = candidates.Count < variants.Count;
        List<SchemaType> converted = candidates.Select(v => Convert(v, name)).ToList();
        nullable |= converted.Any(c => c.Nullable);

        bool same = converted.Count > 0
            && converted.All(c => ReferenceEquals(c.Type, converted[0].Type) || (c.Type.IsScalar && c.Type.Kind == converted[0].Type.Kind));
        return new(same ? converted[0].Type : Unknown.Type, nullable);
    }

    /// <summary>
    /// Declares a class and queues the reading of its fields.
    /// </summary>
    private TypeRef DeclareClass(ObjectNode schema, string name)
    {
        ClassModel model = types.DeclareClass(name, _parent);
        TypeRef type = TypeRef.ObjectOf(model);
        _declared[schema] = type;
        _pending.Enqueue(() =>
        {
            _parent = model.Name;
            (List<ObjectEntry> properties, HashSet<string> required) = CollectProperties(schema);
            foreach (ObjectEntry property in properties)
            {
                SchemaType field = Convert(property.Value, property.Name);
                model.Fields.Add(new FieldModel(property.Name, field.Type, field.Nullable || !required.Contains(property.Name), XmlNodeKind.Element));
            }

            _parent = null;
        });
        return type;
    }

    /// <summary>
    /// Gathers the properties of a schema and of the schemas it extends (<c>allOf</c>): the inheritance is
    /// flattened, since Go, Rust and the Java records have none.
    /// </summary>
    private (List<ObjectEntry> Properties, HashSet<string> Required) CollectProperties(ObjectNode schema)
    {
        var properties = new List<ObjectEntry>();
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        var required = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<DataNode>(ReferenceEqualityComparer.Instance);
        var remaining = new Stack<DataNode>([schema]);
        while (remaining.TryPop(out DataNode? current))
        {
            if (!visited.Add(current))
                continue;

            if (current.GetText("$ref") is { } pointer)
                remaining.Push(FindReference(pointer));

            foreach (DataNode part in current.GetItems("allOf").Reverse())
                remaining.Push(part);

            foreach (ScalarNode name in current.GetItems("required").OfType<ScalarNode>())
                required.Add(name.Text);

            foreach (ObjectEntry property in current.GetEntries("properties"))
            {
                // The schema itself is visited first: its own definition wins.
                if (positions.TryAdd(property.Name, properties.Count))
                    properties.Add(property);
            }
        }

        return (properties, required);
    }

    /// <summary>
    /// Converts the target of a <c>$ref</c>, once.
    /// </summary>
    private SchemaType ConvertReference(string pointer)
    {
        if (_references.TryGetValue(pointer, out SchemaType known))
            return known;

        DataNode target = FindReference(pointer);
        if (!_resolving.Add(pointer))
            return Unknown; // A reference that only leads to itself.
        if (_resolving.Count > MaxReferenceDepth)
            throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, pointer);

        string? parent = _parent;
        _parent = null;
        SchemaType type = Convert(target, _referenceNames.GetValueOrDefault(pointer) ?? LastSegment(pointer));
        _parent = parent;
        _resolving.Remove(pointer);
        _references[pointer] = type;
        return type;
    }

    /// <summary>
    /// Finds the target of a <c>$ref</c>, which must be in the document.
    /// </summary>
    private DataNode FindReference(string pointer)
        => Find(pointer) ?? throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, pointer);

    /// <summary>
    /// Finds a node from a JSON pointer ("#/components/schemas/User").
    /// </summary>
    private DataNode? Find(string pointer)
    {
        if (!pointer.StartsWith('#') || (pointer.Length > 1 && pointer[1] != '/'))
            return null;

        DataNode? node = document;
        foreach (string segment in pointer.Split('/').Skip(1).Select(Unescape))
        {
            node = node is ArrayNode array
                ? int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < array.Items.Count ? array.Items[index] : null
                : node.Get(segment);
        }

        return node;
    }

    private static string LastSegment(string pointer) => Unescape(pointer[(pointer.LastIndexOf('/') + 1)..]);

    private static string Escape(string segment) => segment.Replace("~", "~0").Replace("/", "~1").Replace("%", "%25");

    private static string Unescape(string segment) => Uri.UnescapeDataString(segment).Replace("~1", "/").Replace("~0", "~");

    private static SchemaType WithNull(SchemaType type, bool nullable) => type with { Nullable = type.Nullable || nullable };

    private static TypeKind KindOf(ScalarNode scalar) => scalar.Hint switch
    {
        ScalarHint.Boolean => TypeKind.Boolean,
        ScalarHint.Number => long.TryParse(scalar.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _) ? TypeKind.Long : TypeKind.Float,
        _ => TypeKind.String,
    };
}
