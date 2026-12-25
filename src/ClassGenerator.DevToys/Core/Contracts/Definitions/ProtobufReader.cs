using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>
/// Reads the messages and enumerations of a Protocol Buffers file (<c>.proto</c>), proto2, proto3 or edition.
/// Fields take their JSON name (<c>user_id</c> is <c>userId</c>), as the JSON mapping of the specification does.
/// </summary>
internal sealed class ProtobufReader
{
    /// <summary>Deepest nesting of messages accepted.</summary>
    private const int MaxDepth = 64;

    private static readonly Dictionary<string, TypeKind> Scalars = new(StringComparer.Ordinal)
    {
        ["double"] = TypeKind.Float,
        ["float"] = TypeKind.Float,
        ["int32"] = TypeKind.Integer,
        ["sint32"] = TypeKind.Integer,
        ["sfixed32"] = TypeKind.Integer,
        ["uint32"] = TypeKind.Long,
        ["fixed32"] = TypeKind.Long,
        ["int64"] = TypeKind.Long,
        ["sint64"] = TypeKind.Long,
        ["sfixed64"] = TypeKind.Long,
        ["uint64"] = TypeKind.Long,
        ["fixed64"] = TypeKind.Long,
        ["bool"] = TypeKind.Boolean,
        ["string"] = TypeKind.String,
        ["bytes"] = TypeKind.Binary,
    };

    /// <summary>Messages every compiler provides, which files import from Google.</summary>
    private static readonly Dictionary<string, TypeRef> WellKnownTypes = new(StringComparer.Ordinal)
    {
        ["google.protobuf.Timestamp"] = TypeRef.Primitive(TypeKind.DateTime),
        ["google.protobuf.Duration"] = TypeRef.Primitive(TypeKind.String),
        ["google.protobuf.FieldMask"] = TypeRef.Primitive(TypeKind.String),
        ["google.protobuf.Any"] = TypeRef.Primitive(TypeKind.Any),
        ["google.protobuf.Value"] = TypeRef.Primitive(TypeKind.Any),
        ["google.protobuf.Struct"] = TypeRef.MapOf(TypeRef.Primitive(TypeKind.Any)),
        ["google.protobuf.Empty"] = TypeRef.MapOf(TypeRef.Primitive(TypeKind.Any)),
        ["google.protobuf.ListValue"] = TypeRef.ListOf(TypeRef.Primitive(TypeKind.Any)),
        ["google.protobuf.DoubleValue"] = TypeRef.Primitive(TypeKind.Float),
        ["google.protobuf.FloatValue"] = TypeRef.Primitive(TypeKind.Float),
        ["google.protobuf.Int32Value"] = TypeRef.Primitive(TypeKind.Integer),
        ["google.protobuf.UInt32Value"] = TypeRef.Primitive(TypeKind.Long),
        ["google.protobuf.Int64Value"] = TypeRef.Primitive(TypeKind.Long),
        ["google.protobuf.UInt64Value"] = TypeRef.Primitive(TypeKind.Long),
        ["google.protobuf.BoolValue"] = TypeRef.Primitive(TypeKind.Boolean),
        ["google.protobuf.StringValue"] = TypeRef.Primitive(TypeKind.String),
        ["google.protobuf.BytesValue"] = TypeRef.Primitive(TypeKind.Binary),
    };

    private readonly TokenCursor _tokens;
    private readonly List<Definition> _definitions = [];
    private string _package = string.Empty;

    private ProtobufReader(string input) => _tokens = DefinitionTokenizer.Read(input, "Protocol Buffers");

    /// <summary>
    /// Reads the file.
    /// </summary>
    /// <param name="input">Text of the file.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <exception cref="ClassGeneratorException">The text is not valid, or uses a type of another file.</exception>
    public static void Read(string input, TypeRegistry types)
    {
        var reader = new ProtobufReader(input);
        while (!reader._tokens.AtEnd)
            reader.ReadDefinition();

        reader.Declare(types);
    }

    private void ReadDefinition()
    {
        if (_tokens.Take(";"))
            return;

        string keyword = _tokens.Name();
        switch (keyword)
        {
            case "package":
                _package = _tokens.QualifiedName();
                _tokens.Expect(";");
                break;
            case "message":
                ReadMessage(_package, null);
                break;
            case "enum":
                ReadEnum(_package, null);
                break;
            case "service" or "extend":
                SkipExtension();
                break;
            case "syntax" or "edition" or "import" or "option":
                _tokens.SkipStatement();
                break;
            default:
                _tokens.Back();
                throw _tokens.Unexpected();
        }
    }

    private void SkipBlock()
    {
        if (!_tokens.Is("{"))
            throw _tokens.Unexpected();
        _tokens.SkipGroup();
    }

    private void ReadEnum(string scope, Definition? parent)
    {
        var definition = new Definition(_tokens.Name(), scope, parent, IsEnum: true);
        _definitions.Add(definition);
        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            if (_tokens.Take(";"))
                continue;

            // "option allow_alias = true;" and "reserved 2;" are not values; "option = 1;" is.
            string name = _tokens.Name();
            if (_tokens.Is("="))
                definition.Values.Add(name);
            _tokens.SkipStatement();
        }
    }

    private void ReadMessage(string scope, Definition? parent)
        => ReadFields(AddMessage(_tokens.Name(), scope, parent));

    private Definition AddMessage(string name, string scope, Definition? parent)
    {
        var definition = new Definition(name, scope, parent, IsEnum: false);
        if (definition.Depth > MaxDepth)
            throw _tokens.Unexpected();
        _definitions.Add(definition);
        return definition;
    }

    private void ReadFields(Definition message, bool isOneOf = false)
    {
        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            // "option (x) = 1;" and "reserved 2;" are statements; "option = 1;" would end a field.
            bool isStatement = _tokens.Peek(1).Kind is not TokenKind.Symbol || _tokens.Peek(1).Text is "(" or "." or "-";
            if (_tokens.Take(";"))
                continue;
            else if (_tokens.Take("message"))
                ReadMessage(message.FullName, message);
            else if (_tokens.Take("enum"))
                ReadEnum(message.FullName, message);
            else if (!isOneOf && _tokens.Take("oneof"))
                ReadOneOf(message);
            else if (_tokens.Take("extend"))
                SkipExtension();
            else if (isStatement && (_tokens.Is("option") || _tokens.Is("reserved") || _tokens.Is("extensions")))
                _tokens.SkipStatement();
            else
                ReadField(message, isOneOf);
        }
    }

    private void ReadOneOf(Definition message)
    {
        _tokens.Name();
        ReadFields(message, isOneOf: true);
    }

    private void SkipExtension()
    {
        _tokens.QualifiedName();
        SkipBlock();
    }

    private void ReadField(Definition message, bool isOneOf)
    {
        bool isList = false;
        bool isOptional = isOneOf;
        if (_tokens.Take("repeated"))
            isList = true;
        else if (_tokens.Take("optional"))
            isOptional = true;
        else
            _tokens.Take("required");

        bool isMap = _tokens.Is("map", "<");
        bool isGroup = false;
        string type;
        if (isMap)
        {
            _tokens.Take("map", "<");
            _tokens.QualifiedName(); // JSON keys are always texts.
            _tokens.Expect(",");
            type = _tokens.QualifiedName();
            _tokens.Expect(">");
        }
        else
        {
            isGroup = _tokens.Take("group");
            type = isGroup ? _tokens.Current.Text : _tokens.QualifiedName();
        }

        string name = _tokens.Name();
        string jsonName = JsonName(isGroup ? name.ToLowerInvariant() : name);
        _tokens.Expect("=");
        _tokens.Next();
        if (_tokens.Is("["))
        {
            _tokens.Take("[");
            for (int depth = 1; depth > 0;)
            {
                if (_tokens.AtEnd)
                    throw _tokens.Unexpected();
                if (_tokens.Is("json_name", "=") && _tokens.Peek(2).Kind == TokenKind.Literal)
                    jsonName = _tokens.Peek(2).Text;
                depth += _tokens.Is("[") ? 1 : _tokens.Is("]") ? -1 : 0;
                _tokens.Next();
            }
        }

        message.Fields.Add(new Field(jsonName, type, isMap, isList, isOptional));
        if (isGroup)
            ReadFields(AddMessage(name, message.FullName, message)); // proto2: the field also declares its message.
        else
            _tokens.Expect(";");
    }

    /// <summary>Converts a field name the way protoc does: "user_id" gives "userId".</summary>
    private static string JsonName(string name)
    {
        var result = new System.Text.StringBuilder(name.Length);
        bool upper = false;
        foreach (char c in name)
        {
            if (c != '_')
                result.Append(upper ? char.ToUpperInvariant(c) : c);
            upper = c == '_';
        }

        return result.Length == 0 ? name : result.ToString();
    }

    private void Declare(TypeRegistry types)
    {
        // The outer types first: they keep their names, the nested ones take the one of their parent if needed.
        var declared = new Dictionary<string, TypeRef>(StringComparer.Ordinal);
        foreach (Definition definition in _definitions.OrderBy(d => d.Depth))
        {
            string? parent = definition.Parent is null ? null : declared[definition.Parent.FullName].Class?.Name;
            declared[definition.FullName] = definition.IsEnum
                ? TypeRef.EnumOf(types.DeclareEnum(definition.Name, definition.Values, parent))
                : TypeRef.ObjectOf(types.DeclareClass(definition.Name, parent));
        }

        foreach (Definition message in _definitions.Where(d => !d.IsEnum))
        {
            foreach (Field field in message.Fields)
            {
                (TypeRef type, bool isMessage) = Resolve(field.Type, message.FullName, declared);
                if (field.IsMap)
                    type = TypeRef.MapOf(type);
                else if (field.IsList)
                    type = TypeRef.ListOf(type);

                // A missing message is null; other missing values have a default one.
                bool optional = field.IsOptional || (isMessage && !field.IsMap && !field.IsList);
                declared[message.FullName].Class!.Fields.Add(new FieldModel(field.Name, type, optional, XmlNodeKind.Element));
            }
        }
    }

    private static (TypeRef Type, bool IsMessage) Resolve(string name, string scope, Dictionary<string, TypeRef> declared)
    {
        if (Scalars.TryGetValue(name, out TypeKind kind))
            return (TypeRef.Primitive(kind), false);
        if (ScopedNames.Find(declared, name, scope) is { } type)
            return (type, type.Kind == TypeKind.Object);

        return WellKnownTypes.TryGetValue(name.TrimStart('.'), out TypeRef? wellKnown)
            ? (wellKnown, true)
            : throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, name);
    }

    private sealed record Definition(string Name, string Scope, Definition? Parent, bool IsEnum)
    {
        public string FullName { get; } = ScopedNames.Join(Scope, Name);

        public int Depth { get; } = Parent is null ? 0 : Parent.Depth + 1;

        public List<string> Values { get; } = [];

        public List<Field> Fields { get; } = [];
    }

    private sealed record Field(string Name, string Type, bool IsMap, bool IsList, bool IsOptional);
}
