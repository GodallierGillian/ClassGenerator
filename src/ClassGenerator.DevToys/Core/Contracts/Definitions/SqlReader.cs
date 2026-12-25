using System.Globalization;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>
/// Reads the tables of an SQL script: PostgreSQL, MySQL, SQL Server, Oracle and SQLite. Other statements are ignored,
/// except <c>CREATE TYPE … AS ENUM</c> and the <c>ALTER TABLE</c> that complete a table.
/// </summary>
internal sealed class SqlReader
{
    private static readonly HashSet<string> TableModifiers = new(StringComparer.OrdinalIgnoreCase)
    {
        "OR", "REPLACE", "GLOBAL", "LOCAL", "TEMP", "TEMPORARY", "UNLOGGED", "COLUMN", "ROW", "PRIVATE", "EXTERNAL", "FOREIGN",
    };

    /// <summary>Words that start a table constraint rather than a column.</summary>
    private static readonly HashSet<string> ConstraintKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "CONSTRAINT", "PRIMARY", "FOREIGN", "UNIQUE", "CHECK", "FULLTEXT", "SPATIAL", "EXCLUDE", "LIKE", "KEY", "INDEX", "PERIOD",
    };

    /// <summary>Words that follow the type of a column; SQLite columns can have no type.</summary>
    private static readonly HashSet<string> ColumnKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "CONSTRAINT", "PRIMARY", "NOT", "NULL", "UNIQUE", "CHECK", "DEFAULT", "COLLATE", "REFERENCES", "GENERATED", "AS",
    };

    private static readonly Dictionary<string, TypeKind> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        ["INT"] = TypeKind.Integer,
        ["INTEGER"] = TypeKind.Integer,
        ["INT2"] = TypeKind.Integer,
        ["INT4"] = TypeKind.Integer,
        ["MEDIUMINT"] = TypeKind.Integer,
        ["SMALLINT"] = TypeKind.Integer,
        ["TINYINT"] = TypeKind.Integer,
        ["YEAR"] = TypeKind.Integer,
        ["SERIAL"] = TypeKind.Integer,
        ["SERIAL4"] = TypeKind.Integer,
        ["SMALLSERIAL"] = TypeKind.Integer,
        ["BIGINT"] = TypeKind.Long,
        ["INT8"] = TypeKind.Long,
        ["BIGSERIAL"] = TypeKind.Long,
        ["SERIAL8"] = TypeKind.Long,
        ["DECIMAL"] = TypeKind.Decimal,
        ["NUMERIC"] = TypeKind.Decimal,
        ["DEC"] = TypeKind.Decimal,
        ["NUMBER"] = TypeKind.Decimal,
        ["MONEY"] = TypeKind.Decimal,
        ["SMALLMONEY"] = TypeKind.Decimal,
        ["FLOAT"] = TypeKind.Float,
        ["REAL"] = TypeKind.Float,
        ["DOUBLE"] = TypeKind.Float,
        ["FLOAT4"] = TypeKind.Float,
        ["FLOAT8"] = TypeKind.Float,
        ["BINARY_FLOAT"] = TypeKind.Float,
        ["BINARY_DOUBLE"] = TypeKind.Float,
        ["BOOLEAN"] = TypeKind.Boolean,
        ["BOOL"] = TypeKind.Boolean,
        ["BIT"] = TypeKind.Boolean,
        ["DATE"] = TypeKind.Date,
        ["DATETIME"] = TypeKind.LocalDateTime,
        ["DATETIME2"] = TypeKind.LocalDateTime,
        ["SMALLDATETIME"] = TypeKind.LocalDateTime,
        ["TIMESTAMP"] = TypeKind.LocalDateTime,
        ["TIMESTAMPTZ"] = TypeKind.DateTime,
        ["DATETIMEOFFSET"] = TypeKind.DateTime,
        ["BLOB"] = TypeKind.Binary,
        ["TINYBLOB"] = TypeKind.Binary,
        ["MEDIUMBLOB"] = TypeKind.Binary,
        ["LONGBLOB"] = TypeKind.Binary,
        ["BYTEA"] = TypeKind.Binary,
        ["BINARY"] = TypeKind.Binary,
        ["VARBINARY"] = TypeKind.Binary,
        ["IMAGE"] = TypeKind.Binary,
        ["RAW"] = TypeKind.Binary,
        ["ROWVERSION"] = TypeKind.Binary,
        ["CHAR"] = TypeKind.String,
        ["VARCHAR"] = TypeKind.String,
        ["VARCHAR2"] = TypeKind.String,
        ["TEXT"] = TypeKind.String,
        ["NCHAR"] = TypeKind.String,
        ["NVARCHAR"] = TypeKind.String,
        ["CHARACTER"] = TypeKind.String,
        ["UUID"] = TypeKind.String,
    };

    private readonly TokenCursor _tokens;
    private readonly TypeRegistry _types;

    /// <summary>Enumerations created by the script, by name without schema.</summary>
    private readonly Dictionary<string, TypeRef> _enums = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Table> _tables = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Table> _order = [];

    private SqlReader(string input, TypeRegistry types)
    {
        _tokens = new TokenCursor(Tokenize(input), "SQL", ignoreCase: true);
        _types = types;
    }

    /// <summary>
    /// Reads the script.
    /// </summary>
    /// <param name="input">SQL text.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <exception cref="ClassGeneratorException">A table is not valid.</exception>
    public static void Read(string input, TypeRegistry types)
    {
        var reader = new SqlReader(input, types);
        while (!reader._tokens.AtEnd)
            reader.ReadStatement();

        // An enumeration can be created after the table in the script: types are only resolved now.
        reader.Declare();
    }

    private void ReadStatement()
    {
        if (_tokens.Take("CREATE"))
        {
            while (_tokens.Current.Kind == TokenKind.Name && TableModifiers.Contains(_tokens.Current.Text))
                _tokens.Next();

            if (_tokens.Take("TABLE"))
                ReadTable();
            else if (_tokens.Take("TYPE"))
                ReadEnum();
        }
        else if (_tokens.Take("ALTER", "TABLE"))
        {
            ReadAlterTable();
        }
        else
        {
            _tokens.Next();
        }
    }

    private void ReadTable()
    {
        _tokens.Take("IF", "NOT", "EXISTS");
        (string? schema, string name) = ReadQualifiedName();
        if (!_tokens.Take("("))
            return; // CREATE TABLE … AS SELECT, LIKE or PARTITION OF: no column is written.

        var table = new Table(schema, name);
        while (!_tokens.Take(")"))
        {
            if (IsConstraint())
                ReadConstraint(table);
            else
                ReadColumn(table);

            if (!_tokens.Is(")"))
                _tokens.Expect(",");
        }

        if (table.Columns.Count > 0 && _tables.TryAdd(name, table))
            _order.Add(table);
    }

    private bool IsConstraint()
    {
        Token token = _tokens.Current;
        if (token.Kind != TokenKind.Name || !ConstraintKeywords.Contains(token.Text))
            return false;

        // MySQL writes "KEY name (column)", but "key varchar(20)" is a column.
        return token.Text.ToUpperInvariant() is not ("KEY" or "INDEX" or "PERIOD") || !Types.ContainsKey(_tokens.Peek(1).Text);
    }

    private void ReadConstraint(Table table)
    {
        while (!_tokens.Is(",") && !_tokens.Is(")"))
        {
            if (_tokens.Take("PRIMARY", "KEY"))
                ReadPrimaryKey(table);
            else
                SkipToken();
        }
    }

    /// <summary>Reads the columns of a primary key: "(a, b DESC, c(10))".</summary>
    private void ReadPrimaryKey(Table table)
    {
        while (_tokens.Current.Kind == TokenKind.Name)
            _tokens.Next(); // CLUSTERED, USING BTREE…
        if (!_tokens.Take("("))
            return;

        do
        {
            table.Key.Add(_tokens.Name());
            while (!_tokens.Is(",") && !_tokens.Is(")"))
                SkipToken();
        }
        while (_tokens.Take(","));
        _tokens.Expect(")");
    }

    private void ReadColumn(Table table)
    {
        var column = new Column(_tokens.Name());
        table.Columns.Add(column);

        if (_tokens.Current.Kind is TokenKind.Name or TokenKind.QuotedName && !IsColumnKeyword())
        {
            (_, column.Type) = ReadQualifiedName();
            if (_tokens.Take("("))
            {
                while (!_tokens.Take(")"))
                {
                    if (_tokens.Is("("))
                    {
                        _tokens.SkipGroup();
                        continue;
                    }

                    if (_tokens.AtEnd)
                        throw _tokens.Unexpected();
                    Token argument = _tokens.Next();
                    if (argument.Kind == TokenKind.Literal)
                        column.Arguments.Add(argument.Text);
                }
            }
        }

        while (!_tokens.Is(",") && !_tokens.Is(")"))
        {
            if (_tokens.Take("NOT", "NULL"))
                column.Required = true;
            else if (_tokens.Take("PRIMARY", "KEY"))
                table.Key.Add(column.Name);
            else if (_tokens.Take("WITH", "TIME", "ZONE") || _tokens.Take("WITH", "LOCAL", "TIME", "ZONE"))
                column.HasTimeZone = true;
            else if (_tokens.Take("UNSIGNED"))
                column.IsUnsigned = true;
            else if (_tokens.Take("AUTO_INCREMENT") || _tokens.Take("AUTOINCREMENT") || _tokens.Take("IDENTITY"))
                column.IsGenerated = true;
            else if (_tokens.Is("["))
                (column.IsArray, _) = (true, SkipToken());
            else
                SkipToken();
        }
    }

    private bool IsColumnKeyword() => _tokens.Current.Kind == TokenKind.Name && ColumnKeywords.Contains(_tokens.Current.Text);

    private void ReadEnum()
    {
        (_, string name) = ReadQualifiedName();
        if (!_tokens.Take("AS", "ENUM"))
            return;

        _tokens.Expect("(");
        var values = new List<string>();
        while (!_tokens.Take(")"))
        {
            if (_tokens.AtEnd)
                throw _tokens.Unexpected();
            Token token = _tokens.Next();
            if (token.Kind == TokenKind.Literal)
                values.Add(token.Text);
        }

        _enums.TryAdd(name, TypeRef.EnumOf(_types.DeclareEnum(name, values)));
    }

    /// <summary>
    /// Reads what database exports write after the tables: primary keys, generated columns and partitions.
    /// </summary>
    private void ReadAlterTable()
    {
        _tokens.Take("IF", "EXISTS");
        _tokens.Take("ONLY");
        (_, string name) = ReadQualifiedName();
        Table? table = _tables.GetValueOrDefault(name);
        string? column = null;
        while (!_tokens.AtEnd && !_tokens.Is(";") && !_tokens.Is("CREATE") && !_tokens.Is("ALTER", "TABLE"))
        {
            if (_tokens.Take("ALTER", "COLUMN") || _tokens.Take("MODIFY", "COLUMN") || _tokens.Take("MODIFY"))
                column = _tokens.Current.Kind is TokenKind.Name or TokenKind.QuotedName ? _tokens.Next().Text : null;
            else if (_tokens.Take("PRIMARY", "KEY"))
                ReadPrimaryKey(table ?? new Table(null, name));
            else if ((_tokens.Take("IDENTITY") || _tokens.Take("NEXTVAL") || _tokens.Take("AUTO_INCREMENT")) && column is not null)
                table?.Columns.FindAll(c => c.Name.Equals(column, StringComparison.OrdinalIgnoreCase)).ForEach(c => c.IsGenerated = true);
            else if (_tokens.Take("ATTACH", "PARTITION"))
                RemovePartition(ReadQualifiedName().Name);
            else
                _tokens.Next(); // Oracle writes its constraints between parentheses: they are read too.
        }
    }

    /// <summary>A partition has the same columns as its table: one class is enough.</summary>
    private void RemovePartition(string name)
    {
        if (_tables.Remove(name, out Table? partition))
            _order.Remove(partition);
    }

    private (string? Schema, string Name) ReadQualifiedName()
    {
        string? schema = null;
        string name = _tokens.Name();
        while (_tokens.Take("."))
            (schema, name) = (name, _tokens.Name());

        return (schema, name);
    }

    /// <summary>Moves past a token, or past the whole group it opens.</summary>
    private bool SkipToken()
    {
        if (_tokens.AtEnd)
            throw _tokens.Unexpected();
        if (_tokens.Is("(") || _tokens.Is("["))
            _tokens.SkipGroup();
        else
            _tokens.Next();

        return true;
    }

    private void Declare()
    {
        foreach (Table table in _order)
        {
            ClassModel model = _types.DeclareClass(ClassName(table.Name), sourceName: table.Name);
            model.SourceSchema = table.Schema;
            foreach (Column column in table.Columns)
            {
                bool isKey = table.Key.Contains(column.Name);
                TypeRef type = ConvertType(column, model.Name);
                model.Fields.Add(new FieldModel(column.Name, column.IsArray ? TypeRef.ListOf(type) : type, !column.Required && !isKey, XmlNodeKind.Element)
                {
                    IsKey = isKey,
                    IsGenerated = column.IsGenerated || column.Type.EndsWith("SERIAL", StringComparison.OrdinalIgnoreCase),
                });
            }
        }
    }

    private TypeRef ConvertType(Column column, string className)
    {
        string type = column.Type;
        if (type.Equals("ENUM", StringComparison.OrdinalIgnoreCase) && column.Arguments.Count > 0)
            return TypeRef.EnumOf(_types.DeclareEnum(column.Name, column.Arguments, className)); // MySQL
        if (_enums.TryGetValue(type, out TypeRef? created))
            return created;

        TypeKind kind = Types.GetValueOrDefault(type, TypeKind.String);
        int? size = Argument(column, 0);
        if (type.Equals("TINYINT", StringComparison.OrdinalIgnoreCase) && size == 1)
            kind = TypeKind.Boolean; // MySQL has no other boolean.
        else if (type.Equals("BIT", StringComparison.OrdinalIgnoreCase) && size > 1)
            kind = TypeKind.Binary;
        else if (kind == TypeKind.Integer && column.IsUnsigned && !type.EndsWith("INYINT", StringComparison.OrdinalIgnoreCase))
            kind = TypeKind.Long;
        else if (kind == TypeKind.Decimal && size is { } digits && (Argument(column, 1) ?? 0) == 0)
            kind = digits <= 9 ? TypeKind.Integer : digits <= 18 ? TypeKind.Long : TypeKind.Decimal;
        else if (kind == TypeKind.LocalDateTime && column.HasTimeZone)
            kind = TypeKind.DateTime;

        return TypeRef.Primitive(kind);
    }

    private static int? Argument(Column column, int index)
        => index < column.Arguments.Count && int.TryParse(column.Arguments[index], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value) ? value : null;

    /// <summary>
    /// Gets the name of a row: "users" gives "user"; "status" and "address" are already singular.
    /// </summary>
    private static string ClassName(string table)
    {
        bool plural = table.EndsWith('s') || table.EndsWith('S');
        bool singular = new[] { "ss", "us", "is", "news" }.Any(end => table.EndsWith(end, StringComparison.OrdinalIgnoreCase));
        return plural && !singular && table.Length > 3 ? Naming.Singular(table.EndsWith('S') ? table[..^1] + "s" : table) : table;
    }

    /// <summary>
    /// Splits the script into tokens, without its comments.
    /// </summary>
    private static List<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        bool isMySql = input.Contains('`'); // The only one where \' does not end a text.
        int line = 1;
        int i = 0;

        // Moves to the end of a text; a doubled quote is part of it.
        string ReadQuoted(char end)
        {
            int startLine = line;
            var text = new System.Text.StringBuilder();
            for (i++; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '\n')
                    line++;
                if (c == '\\' && isMySql && end == '\'' && i + 1 < input.Length)
                {
                    text.Append(input[++i]);
                }
                else if (c != end)
                {
                    text.Append(c);
                }
                else if (i + 1 < input.Length && input[i + 1] == end)
                {
                    text.Append(input[++i]);
                }
                else
                {
                    i++;
                    return text.ToString();
                }
            }

            throw ClassGeneratorException.Format(Strings.Error_InvalidSyntax, "SQL", startLine, end);
        }

        // Moves past a comment or a PostgreSQL function body, which can hold anything.
        void SkipTo(string end, int from)
        {
            int stop = input.IndexOf(end, from, StringComparison.Ordinal);
            stop = stop < 0 ? input.Length : stop + end.Length;
            line += input.AsSpan(i, stop - i).Count('\n');
            i = stop;
        }

        while (i < input.Length)
        {
            char c = input[i];
            char next = i + 1 < input.Length ? input[i + 1] : '\0';
            int start = i;
            int startLine = line;
            bool isLineStart = i == 0 || input[i - 1] == '\n';
            if (c == '\n')
            {
                line++;
                i++;
            }
            else if (char.IsWhiteSpace(c) || c == '\uFEFF')
            {
                i++;
            }
            else if ((c == '-' && next == '-') || (isLineStart && (c == '#' || IsOracleRemark(input, i))))
            {
                SkipTo("\n", i);
            }
            else if (c == '/' && next == '*')
            {
                SkipTo("*/", i + 2);
            }
            else if (c == '\'')
            {
                tokens.Add(new Token(TokenKind.Literal, ReadQuoted('\''), startLine));
            }
            else if (c is '"' or '`')
            {
                tokens.Add(new Token(TokenKind.QuotedName, ReadQuoted(c), startLine));
            }
            else if (c == '[' && next != ']' && !char.IsAsciiDigit(next))
            {
                tokens.Add(new Token(TokenKind.QuotedName, ReadQuoted(']'), startLine)); // SQL Server; text[] is an array.
            }
            else if (c == '$' && DollarTag(input, i) is { } tag)
            {
                SkipTo(tag, i + tag.Length);
                tokens.Add(new Token(TokenKind.Literal, string.Empty, startLine));
            }
            else if (char.IsLetter(c) || c is '_' or '#' or '@')
            {
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] is '_' or '$' or '#' or '@'))
                    i++;
                tokens.Add(new Token(TokenKind.Name, input[start..i], line));
            }
            else if (char.IsAsciiDigit(c))
            {
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '.'))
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

    /// <summary>Tells whether an Oracle SQL*Plus line holds free text: "REM …" or "PROMPT …".</summary>
    private static bool IsOracleRemark(string input, int start)
        => new[] { "REM", "PROMPT" }.Any(word => string.Compare(input, start, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0
            && (start + word.Length == input.Length || char.IsWhiteSpace(input[start + word.Length])));

    /// <summary>Gets the delimiter of a PostgreSQL text, "$$" or "$name$"; <c>null</c> when it is not one.</summary>
    private static string? DollarTag(string input, int start)
    {
        int end = start + 1;
        while (end < input.Length && (char.IsLetterOrDigit(input[end]) || input[end] == '_'))
            end++;

        return end < input.Length && input[end] == '$' ? input[start..(end + 1)] : null;
    }

    private sealed record Table(string? Schema, string Name)
    {
        public List<Column> Columns { get; } = [];

        public HashSet<string> Key { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class Column(string name)
    {
        public string Name { get; } = name;

        public string Type { get; set; } = string.Empty;

        public List<string> Arguments { get; } = [];

        public bool Required { get; set; }

        public bool HasTimeZone { get; set; }

        public bool IsUnsigned { get; set; }

        public bool IsGenerated { get; set; }

        public bool IsArray { get; set; }
    }
}
