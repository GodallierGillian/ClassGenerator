using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>
/// Reads the tables, structures and enumerations of a FlatBuffers schema (<c>.fbs</c>).
/// </summary>
internal sealed class FlatBuffersReader
{
    private static readonly Dictionary<string, TypeKind> Scalars = new(StringComparer.Ordinal)
    {
        ["bool"] = TypeKind.Boolean,
        ["byte"] = TypeKind.Integer,
        ["int8"] = TypeKind.Integer,
        ["ubyte"] = TypeKind.Integer,
        ["uint8"] = TypeKind.Integer,
        ["short"] = TypeKind.Integer,
        ["int16"] = TypeKind.Integer,
        ["ushort"] = TypeKind.Integer,
        ["uint16"] = TypeKind.Integer,
        ["int"] = TypeKind.Integer,
        ["int32"] = TypeKind.Integer,
        ["uint"] = TypeKind.Long,
        ["uint32"] = TypeKind.Long,
        ["long"] = TypeKind.Long,
        ["int64"] = TypeKind.Long,
        ["ulong"] = TypeKind.Long,
        ["uint64"] = TypeKind.Long,
        ["float"] = TypeKind.Float,
        ["float32"] = TypeKind.Float,
        ["double"] = TypeKind.Float,
        ["float64"] = TypeKind.Float,
        ["string"] = TypeKind.String,
    };

    private readonly TokenCursor _tokens;
    private readonly TypeRegistry _types;
    private readonly Dictionary<string, TypeRef> _declared = new(StringComparer.Ordinal);
    private readonly List<Field> _fields = [];
    private string _namespace = string.Empty;

    private FlatBuffersReader(string input, TypeRegistry types)
    {
        _tokens = DefinitionTokenizer.Read(input, "FlatBuffers");
        _types = types;
    }

    /// <summary>
    /// Reads the schema.
    /// </summary>
    /// <param name="input">Text of the schema.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <exception cref="ClassGeneratorException">The text is not valid, or uses a type of another file.</exception>
    public static void Read(string input, TypeRegistry types)
    {
        var reader = new FlatBuffersReader(input, types);
        while (!reader._tokens.AtEnd)
            reader.ReadDefinition();

        // The fields can use a type defined later.
        foreach (Field field in reader._fields)
            reader.AddField(field);
    }

    private void ReadDefinition()
    {
        if (_tokens.Take(";"))
            return;
        if (_tokens.Is("{"))
        {
            _tokens.SkipGroup(); // A schema can end with a JSON object.
            return;
        }

        string keyword = _tokens.Name();
        switch (keyword)
        {
            case "namespace":
                _namespace = _tokens.Is(";") ? string.Empty : _tokens.QualifiedName();
                _tokens.Expect(";");
                break;

            case "table" or "struct":
                ReadTable(isStruct: keyword == "struct");
                break;

            case "enum":
                ReadEnum();
                break;

            case "union":
                Declare(_tokens.Name(), TypeRef.Primitive(TypeKind.Any));
                SkipMetadata();
                SkipBlock();
                break;

            case "rpc_service":
                _tokens.Name();
                SkipBlock();
                break;

            case "include" or "native_include" or "attribute" or "root_type" or "file_identifier" or "file_extension":
                _tokens.SkipStatement();
                break;

            default:
                _tokens.Back();
                throw _tokens.Unexpected();
        }
    }

    private void Declare(string name, TypeRef type) => _declared.TryAdd(ScopedNames.Join(_namespace, name), type);

    private void ReadEnum()
    {
        string name = _tokens.Name();
        if (_tokens.Take(":"))
            _tokens.Name();
        SkipMetadata();
        _tokens.Expect("{");
        var values = new List<string>();
        while (!_tokens.Take("}"))
        {
            values.Add(_tokens.Name());
            while (!_tokens.Is(",") && !_tokens.Is("}"))
                _tokens.SkipToken();
            _tokens.Take(",");
        }

        Declare(name, TypeRef.EnumOf(_types.DeclareEnum(name, values)));
    }

    private void ReadTable(bool isStruct)
    {
        string name = _tokens.Name();
        ClassModel model = _types.DeclareClass(name);
        Declare(name, TypeRef.ObjectOf(model));
        SkipMetadata();
        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            string field = _tokens.Name();
            _tokens.Expect(":");
            bool isList = _tokens.Take("[");
            string type = _tokens.QualifiedName();
            if (isList)
            {
                if (_tokens.Take(":"))
                    _tokens.Next(); // Array of a fixed size.
                _tokens.Expect("]");
            }

            bool isNull = _tokens.Is("=", "null");
            bool isRequired = isStruct;
            while (!_tokens.Is(";"))
            {
                if (_tokens.Take("("))
                {
                    while (!_tokens.Take(")"))
                    {
                        isRequired |= _tokens.Is("required") || _tokens.Is("key");
                        _tokens.SkipToken();
                    }
                }
                else
                {
                    _tokens.SkipToken();
                }
            }

            _tokens.Expect(";");
            _fields.Add(new Field(model, _namespace, field, type, isList, isNull, isRequired));
        }
    }

    private void AddField(Field field)
    {
        TypeRef type = Resolve(field.Type, field.Scope);

        // A missing number has a default value; a missing text, list or table is null.
        bool hasDefault = !field.IsList && type.Kind is TypeKind.Integer or TypeKind.Long or TypeKind.Float or TypeKind.Boolean or TypeKind.Enum;
        if (field.IsList)
            type = field.Type is "ubyte" or "uint8" ? TypeRef.Primitive(TypeKind.Binary) : TypeRef.ListOf(type);

        bool optional = !field.IsRequired && (field.IsNull || field.IsList || !hasDefault);
        field.Model.Fields.Add(new FieldModel(field.Name, type, optional, XmlNodeKind.Element));
    }

    private TypeRef Resolve(string name, string scope)
    {
        if (Scalars.TryGetValue(name, out TypeKind kind))
            return TypeRef.Primitive(kind);

        return ScopedNames.Find(_declared, name, scope) ?? throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, name);
    }

    private void SkipMetadata()
    {
        if (_tokens.Is("("))
            _tokens.SkipGroup();
    }

    private void SkipBlock()
    {
        if (!_tokens.Is("{"))
            throw _tokens.Unexpected();
        _tokens.SkipGroup();
    }

    private sealed record Field(ClassModel Model, string Scope, string Name, string Type, bool IsList, bool IsNull, bool IsRequired);
}
