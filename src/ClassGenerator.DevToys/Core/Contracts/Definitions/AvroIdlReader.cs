using ClassGenerator.Core.Contracts.Schemas;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>
/// Reads the records and enumerations of an Avro IDL file (<c>.avdl</c>), with or without protocol.
/// </summary>
internal sealed class AvroIdlReader
{
    /// <summary>Deepest container type accepted.</summary>
    private const int MaxDepth = 64;

    private static readonly Dictionary<string, TypeKind> Scalars = new(StringComparer.Ordinal)
    {
        ["null"] = TypeKind.Any,
        ["boolean"] = TypeKind.Boolean,
        ["int"] = TypeKind.Integer,
        ["long"] = TypeKind.Long,
        ["float"] = TypeKind.Float,
        ["double"] = TypeKind.Float,
        ["string"] = TypeKind.String,
        ["bytes"] = TypeKind.Binary,
        ["uuid"] = TypeKind.String,
        ["date"] = TypeKind.Date,
        ["time_ms"] = TypeKind.Integer,
        ["timestamp_ms"] = TypeKind.DateTime,
        ["local_timestamp_ms"] = TypeKind.LocalDateTime,
        ["decimal"] = TypeKind.Decimal,
    };

    private readonly TokenCursor _tokens;
    private readonly TypeRegistry _types;
    private readonly Dictionary<string, TypeRef> _declared = new(StringComparer.Ordinal);
    private readonly List<(ClassModel Model, string Scope, string Name, Reference Type)> _fields = [];

    /// <summary>Namespace of the protocol, or of the file.</summary>
    private string _namespace = string.Empty;

    private AvroIdlReader(string input, TypeRegistry types)
    {
        _tokens = DefinitionTokenizer.Read(input, "Avro IDL");
        _types = types;
    }

    /// <summary>
    /// Reads the file.
    /// </summary>
    /// <param name="input">Text of the file.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <exception cref="ClassGeneratorException">The text is not valid, or uses a type of another file.</exception>
    public static void Read(string input, TypeRegistry types)
    {
        var reader = new AvroIdlReader(input, types);
        while (!reader._tokens.AtEnd)
            reader.ReadDefinition(isInProtocol: false);

        // The fields can use a type defined later.
        foreach ((ClassModel model, string scope, string name, Reference reference) in reader._fields)
        {
            (TypeRef type, bool nullable) = reader.Resolve(reference, scope);
            model.Fields.Add(new FieldModel(name, type, nullable, XmlNodeKind.Element));
        }
    }

    private void ReadDefinition(bool isInProtocol)
    {
        if (_tokens.Take(";"))
            return;

        Dictionary<string, string> annotations = ReadAnnotations();
        string scope = annotations.GetValueOrDefault("namespace", _namespace);
        if (!isInProtocol && _tokens.Take("protocol"))
        {
            _namespace = scope;
            _tokens.Name();
            _tokens.Expect("{");
            while (!_tokens.Take("}"))
                ReadDefinition(isInProtocol: true);
        }
        else if (!isInProtocol && _tokens.Take("namespace"))
        {
            _namespace = _tokens.QualifiedName();
            _tokens.Expect(";");
        }
        else if (!isInProtocol && _tokens.Take("schema"))
        {
            ReadType(0);
            _tokens.Expect(";");
        }
        else if (_tokens.Take("import"))
        {
            _tokens.SkipStatement();
        }
        else if (_tokens.Take("record") || _tokens.Take("error"))
        {
            ReadRecord(scope);
        }
        else if (_tokens.Take("enum"))
        {
            ReadEnum(scope);
        }
        else if (_tokens.Take("fixed"))
        {
            _declared.TryAdd(FullName(scope, _tokens.Name()), TypeRef.Primitive(LogicalType(annotations) ?? TypeKind.Binary));
            _tokens.SkipStatement();
        }
        else if (isInProtocol)
        {
            _tokens.SkipStatement(); // Message of the protocol: a call, not data.
        }
        else
        {
            throw _tokens.Unexpected();
        }
    }

    private void ReadEnum(string scope)
    {
        string name = _tokens.Name();
        var values = new List<string>();
        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            values.Add(_tokens.Name());
            _tokens.Take(",");
        }

        if (_tokens.Take("="))
            _tokens.SkipStatement();
        _declared.TryAdd(FullName(scope, name), TypeRef.EnumOf(_types.DeclareEnum(ShortName(name), values)));
    }

    private void ReadRecord(string scope)
    {
        string name = _tokens.Name();
        ClassModel model = _types.DeclareClass(ShortName(name));
        string fullName = FullName(scope, name);
        _declared.TryAdd(fullName, TypeRef.ObjectOf(model));
        scope = fullName[..Math.Max(fullName.LastIndexOf('.'), 0)];

        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            Dictionary<string, string> annotations = ReadAnnotations();
            Reference type = ReadType(0) with { Kind = LogicalType(annotations) };
            do
            {
                ReadAnnotations();
                _fields.Add((model, scope, _tokens.Name(), type));
                if (_tokens.Take("="))
                {
                    while (!_tokens.Is(",") && !_tokens.Is(";"))
                        _tokens.SkipToken();
                }
            }
            while (_tokens.Take(","));
            _tokens.Expect(";");
        }
    }

    private Reference ReadType(int depth)
    {
        if (depth > MaxDepth)
            throw _tokens.Unexpected();

        Dictionary<string, string> annotations = ReadAnnotations();
        string name = _tokens.QualifiedName();
        var arguments = new List<Reference>();
        if (name is "array" or "map" && _tokens.Take("<"))
        {
            arguments.Add(ReadType(depth + 1));
            _tokens.Expect(">");
        }
        else if (name == "union" && _tokens.Take("{"))
        {
            do
                arguments.Add(ReadType(depth + 1));
            while (_tokens.Take(","));
            _tokens.Expect("}");
        }
        else if (name == "decimal" && _tokens.Is("("))
        {
            _tokens.SkipGroup();
        }

        return new Reference(name, arguments, _tokens.Take("?"), LogicalType(annotations));
    }

    /// <summary>Reads "@name(value)", keeping the values that are texts.</summary>
    private Dictionary<string, string> ReadAnnotations()
    {
        var annotations = new Dictionary<string, string>(StringComparer.Ordinal);
        while (_tokens.Take("@"))
        {
            string name = _tokens.QualifiedName();
            while (_tokens.Take("-"))
                name += "-" + _tokens.QualifiedName();
            if (!_tokens.Is("("))
                throw _tokens.Unexpected();
            if (_tokens.Peek(1).Kind == TokenKind.Literal)
                annotations[name] = _tokens.Peek(1).Text;
            _tokens.SkipGroup();
        }

        return annotations;
    }

    private static TypeKind? LogicalType(Dictionary<string, string> annotations)
        => annotations.TryGetValue("logicalType", out string? name) ? AvroReader.LogicalType(name) : null;

    private (TypeRef Type, bool Nullable) Resolve(Reference reference, string scope)
    {
        if (reference.Name == "union")
        {
            List<(TypeRef Type, bool Nullable)> values = reference.Arguments.Where(a => a.Name != "null").Select(a => Resolve(a, scope)).ToList();
            return (values.Count == 1 ? values[0].Type : TypeRef.Primitive(TypeKind.Any), values.Count < reference.Arguments.Count);
        }

        if (reference.Arguments.Count == 1)
        {
            TypeRef element = Resolve(reference.Arguments[0], scope).Type;
            return (reference.Name == "map" ? TypeRef.MapOf(element) : TypeRef.ListOf(element), reference.IsNullable);
        }

        if (reference.Kind is { } logicalType)
            return (TypeRef.Primitive(logicalType), reference.IsNullable);
        if (Scalars.TryGetValue(reference.Name, out TypeKind kind))
            return (TypeRef.Primitive(kind), reference.IsNullable || reference.Name == "null");

        TypeRef? type = ScopedNames.Find(_declared, reference.Name, scope) ?? ScopedNames.Find(_declared, reference.Name, _namespace);
        return (type ?? throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, reference.Name), reference.IsNullable);
    }

    private static string FullName(string scope, string name) => name.Contains('.') ? name : ScopedNames.Join(scope, name);

    private static string ShortName(string name) => name[(name.LastIndexOf('.') + 1)..];

    /// <summary>A type name with, for a container or a union, the types it holds.</summary>
    private sealed record Reference(string Name, List<Reference> Arguments, bool IsNullable, TypeKind? Kind);
}
