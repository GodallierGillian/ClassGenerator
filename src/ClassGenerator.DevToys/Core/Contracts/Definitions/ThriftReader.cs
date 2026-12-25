using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>
/// Reads the structures, unions, exceptions and enumerations of an Apache Thrift file (<c>.thrift</c>).
/// </summary>
internal sealed class ThriftReader
{
    /// <summary>Deepest container type accepted, and longest chain of aliases.</summary>
    private const int MaxDepth = 64;

    private static readonly Dictionary<string, TypeKind> Scalars = new(StringComparer.Ordinal)
    {
        ["bool"] = TypeKind.Boolean,
        ["byte"] = TypeKind.Integer,
        ["i8"] = TypeKind.Integer,
        ["i16"] = TypeKind.Integer,
        ["i32"] = TypeKind.Integer,
        ["i64"] = TypeKind.Long,
        ["double"] = TypeKind.Float,
        ["string"] = TypeKind.String,
        ["slist"] = TypeKind.String,
        ["uuid"] = TypeKind.String,
        ["binary"] = TypeKind.Binary,
    };

    private readonly TokenCursor _tokens;
    private readonly TypeRegistry _types;
    private readonly Dictionary<string, TypeRef> _declared = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Reference> _aliases = new(StringComparer.Ordinal);
    private readonly List<(ClassModel Model, string Name, Reference Type, bool Optional)> _fields = [];

    private ThriftReader(string input, TypeRegistry types)
    {
        _tokens = DefinitionTokenizer.Read(input, "Thrift", hashComments: true);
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
        var reader = new ThriftReader(input, types);
        while (!reader._tokens.AtEnd)
            reader.ReadDefinition();

        // The fields can use a type defined later.
        foreach ((ClassModel model, string name, Reference type, bool optional) in reader._fields)
            model.Fields.Add(new FieldModel(name, reader.Resolve(type, 0), optional, XmlNodeKind.Element));
    }

    private void ReadDefinition()
    {
        if (TakeSeparator())
            return;

        string keyword = _tokens.Name();
        switch (keyword)
        {
            case "namespace":
                if (!_tokens.Take("*"))
                    _tokens.QualifiedName();
                if (_tokens.Current.Kind == TokenKind.Literal)
                    _tokens.Next();
                else
                    _tokens.QualifiedName();
                SkipAnnotations();
                break;

            case "include" or "cpp_include":
                _tokens.Next();
                break;

            case "typedef":
                Reference target = ReadType(0);
                _aliases[_tokens.Name()] = target;
                SkipAnnotations();
                break;

            case "const":
                ReadType(0);
                _tokens.Name();
                _tokens.Expect("=");
                SkipValue();
                break;

            case "enum" or "senum":
                ReadEnum();
                break;

            case "struct" or "union" or "exception":
                ReadStructure(isUnion: keyword == "union");
                break;

            case "service":
                _tokens.Name();
                if (_tokens.Take("extends"))
                    _tokens.QualifiedName();
                if (!_tokens.Is("{"))
                    throw _tokens.Unexpected();
                _tokens.SkipGroup();
                SkipAnnotations();
                break;

            default:
                _tokens.Back();
                throw _tokens.Unexpected();
        }
    }

    private void ReadEnum()
    {
        string name = _tokens.Name();
        var values = new List<string>();
        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            values.Add(_tokens.Current.Kind == TokenKind.Literal ? _tokens.Next().Text : _tokens.Name());
            if (_tokens.Take("="))
                SkipValue();
            SkipAnnotations();
            TakeSeparator();
        }

        SkipAnnotations();
        _declared.TryAdd(name, TypeRef.EnumOf(_types.DeclareEnum(name, values)));
    }

    private void ReadStructure(bool isUnion)
    {
        string name = _tokens.Name();
        ClassModel model = _types.DeclareClass(name);
        _declared.TryAdd(name, TypeRef.ObjectOf(model));
        _tokens.Take("xsd_all");
        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            if (_tokens.Take("-") || _tokens.Current.Kind == TokenKind.Literal)
            {
                _tokens.Next();
                _tokens.Expect(":");
            }

            bool optional = isUnion;
            if (_tokens.Take("optional"))
                optional = true;
            else
                _tokens.Take("required");

            Reference type = ReadType(0);
            _tokens.Take("&");
            _fields.Add((model, _tokens.Name(), type, optional));
            if (_tokens.Take("="))
                SkipValue();
            SkipAnnotations();
            TakeSeparator();
        }

        SkipAnnotations();
    }

    private Reference ReadType(int depth)
    {
        if (depth > MaxDepth)
            throw _tokens.Unexpected();

        Reference type;
        string name = _tokens.QualifiedName();
        if (name is "list" or "set" or "map")
        {
            SkipCppType();
            _tokens.Expect("<");
            Reference element = ReadType(depth + 1);
            if (name == "map")
            {
                _tokens.Expect(",");
                element = ReadType(depth + 1);
            }

            _tokens.Expect(">");
            SkipCppType();
            type = new Reference(name, element);
        }
        else
        {
            type = new Reference(name, null);
        }

        SkipAnnotations();
        return type;
    }

    private void SkipCppType()
    {
        if (_tokens.Take("cpp_type"))
            _tokens.Next();
    }

    private void SkipAnnotations()
    {
        if (_tokens.Is("("))
            _tokens.SkipGroup();
    }

    private void SkipValue()
    {
        _tokens.Take("-");
        _tokens.Take("+");
        if (_tokens.Is("{") || _tokens.Is("["))
            _tokens.SkipGroup();
        else if (_tokens.Current.Kind == TokenKind.Literal)
            _tokens.Next();
        else
            _tokens.QualifiedName();
    }

    private bool TakeSeparator() => _tokens.Take(",") || _tokens.Take(";");

    private TypeRef Resolve(Reference reference, int depth)
    {
        if (depth > MaxDepth)
            throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, reference.Name);
        if (reference.Element is not null)
        {
            TypeRef element = Resolve(reference.Element, depth + 1);
            return reference.Name == "map" ? TypeRef.MapOf(element) : TypeRef.ListOf(element);
        }

        if (_declared.TryGetValue(reference.Name, out TypeRef? type))
            return type;
        if (_aliases.TryGetValue(reference.Name, out Reference? alias))
            return Resolve(alias, depth + 1);

        return Scalars.TryGetValue(reference.Name, out TypeKind kind)
            ? TypeRef.Primitive(kind)
            : throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, reference.Name);
    }

    /// <summary>A type name, or a container and the type it holds.</summary>
    private sealed record Reference(string Name, Reference? Element);
}
