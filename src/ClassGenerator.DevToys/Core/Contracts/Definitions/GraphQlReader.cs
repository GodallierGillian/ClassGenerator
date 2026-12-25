using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>
/// Reads the types, interfaces, inputs and enumerations of a GraphQL schema (SDL).
/// </summary>
internal sealed class GraphQlReader
{
    /// <summary>Deepest list type accepted.</summary>
    private const int MaxListDepth = 64;

    /// <summary>Types of the specification, and custom scalars whose name is a convention.</summary>
    private static readonly Dictionary<string, TypeKind> Scalars = new(StringComparer.Ordinal)
    {
        ["ID"] = TypeKind.String,
        ["String"] = TypeKind.String,
        ["Int"] = TypeKind.Integer,
        ["Float"] = TypeKind.Float,
        ["Boolean"] = TypeKind.Boolean,
        ["Date"] = TypeKind.Date,
        ["LocalDate"] = TypeKind.Date,
        ["DateTime"] = TypeKind.DateTime,
        ["Timestamp"] = TypeKind.DateTime,
        ["Long"] = TypeKind.Long,
        ["BigInt"] = TypeKind.Long,
        ["Decimal"] = TypeKind.Decimal,
        ["BigDecimal"] = TypeKind.Decimal,
        ["UUID"] = TypeKind.String,
        ["URL"] = TypeKind.String,
        ["URI"] = TypeKind.String,
        ["Time"] = TypeKind.String,
        ["LocalTime"] = TypeKind.String,
        ["Email"] = TypeKind.String,
        ["EmailAddress"] = TypeKind.String,
    };

    private readonly TokenCursor _tokens;
    private readonly List<Definition> _definitions = [];
    private readonly Dictionary<string, Definition> _byName = new(StringComparer.Ordinal);

    /// <summary>Types that hold the operations: they describe calls, not data.</summary>
    private readonly HashSet<string> _operations = new(StringComparer.Ordinal) { "Query", "Mutation", "Subscription" };

    private GraphQlReader(string input)
        => _tokens = new TokenCursor(Tokenize(input), "GraphQL");

    /// <summary>
    /// Reads the schema.
    /// </summary>
    /// <param name="input">GraphQL text.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <exception cref="ClassGeneratorException">The text is not a valid schema.</exception>
    public static void Read(string input, TypeRegistry types)
    {
        var reader = new GraphQlReader(input);
        while (!reader._tokens.AtEnd)
            reader.ReadDefinition();

        reader.Declare(types);
    }

    private void ReadDefinition()
    {
        SkipDescription();
        _tokens.Take("extend");
        string keyword = _tokens.Current.Kind == TokenKind.Name ? _tokens.Current.Text : string.Empty;
        switch (keyword)
        {
            case "schema":
                _tokens.Next();
                SkipDirectives();
                if (_tokens.Is("{"))
                    ReadSchema();
                break;

            case "directive":
                _tokens.Next();
                _tokens.Expect("@");
                _tokens.Name();
                if (_tokens.Is("("))
                    _tokens.SkipGroup();
                _tokens.Take("repeatable");
                _tokens.Expect("on");
                ReadNames();
                break;

            case "scalar" or "union" or "enum" or "type" or "interface" or "input":
                _tokens.Next();
                ReadType(keyword, _tokens.Name());
                break;

            default:
                throw _tokens.Unexpected();
        }
    }

    private void ReadSchema()
    {
        _tokens.Expect("{");
        while (!_tokens.Take("}"))
        {
            SkipDescription();
            _tokens.Name();
            _tokens.Expect(":");
            _operations.Add(_tokens.Name());
        }
    }

    private void ReadType(string keyword, string name)
    {
        // An extension completes the type, wherever it is.
        if (!_byName.TryGetValue(name, out Definition? definition))
        {
            definition = new Definition(keyword, name);
            _byName.Add(name, definition);
            _definitions.Add(definition);
        }

        if (_tokens.Take("implements"))
            ReadNames();
        SkipDirectives();

        if (keyword == "union")
        {
            if (_tokens.Take("="))
                ReadNames();
            return;
        }

        if (keyword == "scalar" || !_tokens.Take("{"))
            return;

        while (!_tokens.Take("}"))
        {
            SkipDescription();
            string member = _tokens.Name();
            if (keyword == "enum")
            {
                definition.Values.Add(member);
            }
            else
            {
                if (_tokens.Is("("))
                    _tokens.SkipGroup(); // Arguments of the field.
                _tokens.Expect(":");
                definition.Fields.Add((member, ReadTypeReference(0)));
                if (_tokens.Take("="))
                    SkipValue();
            }

            SkipDirectives();
        }
    }

    /// <summary>Reads "Name", "[Name]", "Name!"…</summary>
    private Reference ReadTypeReference(int depth)
    {
        if (depth > MaxListDepth)
            throw _tokens.Unexpected();

        Reference reference;
        if (_tokens.Take("["))
        {
            reference = new Reference(string.Empty, ReadTypeReference(depth + 1), Required: false);
            _tokens.Expect("]");
        }
        else
        {
            reference = new Reference(_tokens.Name(), Element: null, Required: false);
        }

        return _tokens.Take("!") ? reference with { Required = true } : reference;
    }

    /// <summary>Moves past "A &amp; B" or "| A | B".</summary>
    private void ReadNames()
    {
        while (_tokens.Take("&") || _tokens.Take("|"))
        {
        }

        _tokens.Name();
        while (_tokens.Take("&") || _tokens.Take("|"))
            _tokens.Name();
    }

    private void SkipDescription()
    {
        if (_tokens.Current.Kind == TokenKind.Literal)
            _tokens.Next();
    }

    private void SkipDirectives()
    {
        while (_tokens.Take("@"))
        {
            _tokens.Name();
            if (_tokens.Is("("))
                _tokens.SkipGroup();
        }
    }

    private void SkipValue()
    {
        if (_tokens.Is("[") || _tokens.Is("{"))
            _tokens.SkipGroup();
        else
            _tokens.Next();
    }

    /// <summary>
    /// Declares every type, then reads the fields, which can refer to a type defined later.
    /// </summary>
    private void Declare(TypeRegistry types)
    {
        var declared = new Dictionary<string, TypeRef>(StringComparer.Ordinal);
        foreach (Definition definition in _definitions)
        {
            if (_operations.Contains(definition.Name))
                continue;

            declared[definition.Name] = definition.Keyword switch
            {
                "enum" => TypeRef.EnumOf(types.DeclareEnum(definition.Name, definition.Values)),
                "union" => TypeRef.Primitive(TypeKind.Any),
                "scalar" => TypeRef.Primitive(Scalars.GetValueOrDefault(definition.Name, TypeKind.Any)),
                _ => TypeRef.ObjectOf(types.DeclareClass(definition.Name)),
            };
        }

        foreach (Definition definition in _definitions)
        {
            if (!declared.TryGetValue(definition.Name, out TypeRef? type) || type.Class is not { } model)
                continue;

            foreach ((string name, Reference reference) in definition.Fields)
                model.Fields.Add(new FieldModel(name, Resolve(reference, declared), !reference.Required, XmlNodeKind.Element));
        }
    }

    private TypeRef Resolve(Reference reference, Dictionary<string, TypeRef> declared)
    {
        if (reference.Element is not null)
            return TypeRef.ListOf(Resolve(reference.Element, declared));
        if (declared.TryGetValue(reference.Name, out TypeRef? type))
            return type;
        if (_operations.Contains(reference.Name) && _byName.ContainsKey(reference.Name))
            return TypeRef.Primitive(TypeKind.Any); // Relay lets a type give access to the query again.

        return Scalars.TryGetValue(reference.Name, out TypeKind kind)
            ? TypeRef.Primitive(kind)
            : throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, reference.Name);
    }

    /// <summary>
    /// Splits the text into tokens; commas and comments mean nothing.
    /// </summary>
    private static List<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        int line = 1;
        int i = 0;
        while (i < input.Length)
        {
            char c = input[i];
            if (c == '\n')
                line++;

            if (char.IsWhiteSpace(c) || c is ',' or '\uFEFF')
            {
                i++;
            }
            else if (c == '#')
            {
                while (i < input.Length && input[i] != '\n')
                    i++;
            }
            else if (c == '"')
            {
                int start = i;
                int startLine = line;
                string quote = string.CompareOrdinal(input, i, "\"\"\"", 0, 3) == 0 ? "\"\"\"" : "\"";
                i += quote.Length;
                while (i < input.Length && string.CompareOrdinal(input, i, quote, 0, quote.Length) != 0)
                {
                    if (input[i] == '\\')
                        i++;
                    if (i < input.Length && input[i] == '\n')
                        line++;
                    i++;
                }

                if (i >= input.Length)
                    throw ClassGeneratorException.Format(Strings.Error_InvalidSyntax, "GraphQL", startLine, quote);

                i += quote.Length;
                tokens.Add(new Token(TokenKind.Literal, input[start..i], startLine));
            }
            else if (char.IsLetter(c) || c == '_')
            {
                int start = i;
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '_'))
                    i++;
                tokens.Add(new Token(TokenKind.Name, input[start..i], line));
            }
            else if (char.IsAsciiDigit(c) || c is '-' or '+')
            {
                int start = i++;
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] is '.' or '-' or '+'))
                    i++;
                tokens.Add(new Token(TokenKind.Literal, input[start..i], line));
            }
            else
            {
                tokens.Add(new Token(TokenKind.Symbol, c.ToString(), line));
                i++;
            }
        }

        return tokens;
    }

    /// <summary>A type of the schema, with its extensions.</summary>
    private sealed record Definition(string Keyword, string Name)
    {
        public List<string> Values { get; } = [];

        public List<(string Name, Reference Type)> Fields { get; } = [];
    }

    /// <summary>The type of a field: a name, or a list.</summary>
    private sealed record Reference(string Name, Reference? Element, bool Required);
}
