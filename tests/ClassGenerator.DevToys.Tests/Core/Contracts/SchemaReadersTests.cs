using ClassGenerator.Core;
using ClassGenerator.Core.Inference;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Core.Contracts;

/// <summary>
/// Tests of the contracts written in their own language: XSD, GraphQL and SQL.
/// </summary>
public sealed class SchemaReadersTests
{
    private const string Xsd =
        """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns="urn:shop" targetNamespace="urn:shop" elementFormDefault="qualified">
          <xs:element name="order" type="OrderType"/>
          <xs:complexType name="Base">
            <xs:sequence><xs:element name="id" type="xs:int"/></xs:sequence>
            <xs:attribute name="version" type="xs:string" use="required"/>
          </xs:complexType>
          <xs:complexType name="OrderType">
            <xs:complexContent><xs:extension base="Base"><xs:sequence>
              <xs:element name="day" type="xs:date" minOccurs="0"/>
              <xs:element name="line" maxOccurs="unbounded"><xs:complexType><xs:attribute name="sku"/></xs:complexType></xs:element>
              <xs:element name="price" type="Money"/>
              <xs:choice><xs:element name="card" type="Status"/><xs:element name="cash" type="xs:boolean"/></xs:choice>
              <xs:element name="parent" type="OrderType"/>
            </xs:sequence></xs:extension></xs:complexContent>
          </xs:complexType>
          <xs:complexType name="Money"><xs:simpleContent><xs:extension base="xs:decimal"><xs:attribute name="currency"/></xs:extension></xs:simpleContent></xs:complexType>
          <xs:simpleType name="Status"><xs:restriction base="xs:string"><xs:enumeration value="in-progress"/></xs:restriction></xs:simpleType>
        </xs:schema>
        """;

    private const string GraphQl =
        """"
        """Main types"""
        type Query { me: User }
        type User implements Node & Named @key(fields: "id") {
          id: ID!
          "Name { in quotes"
          name(upper: Boolean = false, in: [Int!] = [1, 2]): String
          role: Role!
          friends: [User!]!
          created: DateTime
          found: Found
        }
        interface Node { id: ID! }
        interface Named { name: String }
        union Found = | User | Post
        type Post { title: String! }
        extend type Post { likes: Int! }
        enum Role { ADMIN @deprecated USER }
        input NewUser { tags: [String!] = [], role: Role = USER }
        """";

    private const string PostgreSql =
        """
        -- Export; CREATE TABLE fake (
        CREATE FUNCTION f() RETURNS int AS $$ CREATE TABLE nope (id int); $$ LANGUAGE sql;
        CREATE TABLE public.users (
            id integer NOT NULL,
            "first name" character varying(50) DEFAULT 'x, y)'::character varying NOT NULL,
            mood mood, balance numeric(12,2), code numeric(5), born date,
            created timestamp(6) with time zone, updated timestamp, tags text[], photo bytea,
            CONSTRAINT c CHECK ((balance > (0)::numeric))
        );
        CREATE TYPE mood AS ENUM ('sad', 'very happy');
        ALTER TABLE ONLY public.users ALTER COLUMN id SET DEFAULT nextval('s'::regclass);
        ALTER TABLE ONLY public.users ADD CONSTRAINT pk PRIMARY KEY (id);
        """;

    /// <summary>Every contract with the format it is detected as.</summary>
    public static TheoryData<InputFormat, string> Contracts => new()
    {
        { InputFormat.Xsd, Xsd },
        { InputFormat.GraphQl, GraphQl },
        { InputFormat.Sql, PostgreSql },
    };

    /// <summary>Contracts are detected, and generate code in the six languages, with or without the parsing code.</summary>
    [Theory]
    [MemberData(nameof(Contracts))]
    public void Generate_EveryLanguage_DetectsContract(InputFormat expected, string input)
    {
        foreach (TargetLanguage language in Enum.GetValues<TargetLanguage>())
        {
            foreach (bool parser in new[] { false, true })
            {
                GenerationResult result = Generate(input, language, parser);

                Assert.Equal(expected, result.Schema.Source);
                Assert.All(result.Schema.Classes, c => Assert.Contains(c.Name, result.Code));
            }
        }
    }

    /// <summary>Other scripts of the same family are detected too, and look-alikes are not.</summary>
    [Theory]
    [InlineData("/*!40101 SET NAMES utf8 */;\n# comment\nDROP TABLE `a`;\nCREATE TABLE `a` (`id` int);", InputFormat.Sql)]
    [InlineData("USE [Shop]\nGO\ncreate table [dbo].[a]([id] [int])", InputFormat.Sql)]
    [InlineData("rem it's Oracle\nrem\nPrompt don't\nCREATE TABLE a (id NUMBER(6));", InputFormat.Sql)]
    [InlineData("# comment\nschema { query: Q }\ntype A { id: ID }", InputFormat.GraphQl)]
    [InlineData("type: record\nname: x", InputFormat.Yaml)]
    [InlineData("type,name\na,b", InputFormat.Csv)]
    [InlineData("sql: |\n  CREATE TABLE a (id int)", InputFormat.Yaml)]
    [InlineData("<schema><a>1</a></schema>", InputFormat.Xml)]
    public void Infer_Auto_DetectsFormat(string input, InputFormat expected) => Assert.Equal(expected, Infer(input).Source);

    /// <summary>The user's choice wins: a schema can be read as plain XML.</summary>
    [Fact]
    public void Infer_XmlChosen_ReadsXsdAsData() => Assert.Equal(InputFormat.Xml, Infer(Xsd, InputFormat.Xml).Source);

    /// <summary>XSD: inheritance, occurrences, choices, attributes, text with attributes and enumerations.</summary>
    [Fact]
    public void Infer_Xsd_MapsTypes()
    {
        Schema schema = Infer(Xsd);
        List<FieldModel> fields = schema.RootClass.Fields;

        Assert.True(schema.HasRoot);
        Assert.Equal(("OrderType", "order", "urn:shop"), (schema.RootClass.Name, schema.RootClass.XmlRootName, schema.RootClass.XmlNamespace));
        Assert.Equal(["id", "version", "day", "line", "price", "card", "cash", "parent"], fields.Select(f => f.SourceName));
        Assert.Equal(
            [TypeKind.Integer, TypeKind.String, TypeKind.Date, TypeKind.List, TypeKind.Object, TypeKind.Enum, TypeKind.Boolean, TypeKind.Object],
            fields.Select(f => f.Type.Kind));
        Assert.Equal(["day", "card", "cash"], fields.Where(f => f.Optional).Select(f => f.SourceName));
        Assert.Equal(XmlNodeKind.Attribute, fields[1].XmlKind);
        Assert.Equal([XmlNodeKind.Text, XmlNodeKind.Attribute], fields[4].Type.Class!.Fields.Select(f => f.XmlKind));
    }

    /// <summary>Several possible roots: the classes are generated without parsing code.</summary>
    [Fact]
    public void Infer_XsdWithSeveralRoots_HasNoRoot()
    {
        Schema schema = Infer(
            """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:element name="a"><xs:complexType><xs:sequence><xs:element name="x" maxOccurs="2"/></xs:sequence></xs:complexType></xs:element>
              <xs:element name="b"><xs:complexType/></xs:element>
            </xs:schema>
            """);

        Assert.False(schema.HasRoot);
        Assert.Equal(["a", "b"], schema.Classes.Select(c => c.XmlRootName));
    }

    /// <summary>The code of a required recursive field must not create objects endlessly.</summary>
    [Fact]
    public void Generate_CSharp_DoesNotInitializeRecursiveFields()
        => Assert.Contains("public OrderType Parent { get; set; } = null!;", Generate(Xsd, TargetLanguage.CSharp, false).Code);

    /// <summary>GraphQL: nullability, lists, unions, extensions; operations are left out.</summary>
    [Fact]
    public void Infer_GraphQl_MapsTypes()
    {
        Schema schema = Infer(GraphQl);
        List<FieldModel> user = schema.Classes[0].Fields;

        Assert.False(schema.HasRoot);
        Assert.Equal(["User", "Node", "Named", "Post", "NewUser"], schema.Classes.Select(c => c.Name));
        Assert.Equal(["id", "name", "role", "friends", "created", "found"], user.Select(f => f.SourceName));
        Assert.Equal([TypeKind.String, TypeKind.String, TypeKind.Enum, TypeKind.List, TypeKind.DateTime, TypeKind.Any], user.Select(f => f.Type.Kind));
        Assert.Equal(["name", "created", "found"], user.Where(f => f.Optional).Select(f => f.SourceName));
        Assert.Equal(["title", "likes"], schema.Classes[3].Fields.Select(f => f.SourceName));
        Assert.Equal(["ADMIN", "USER"], Assert.Single(schema.Enums).Values);
    }

    /// <summary>PostgreSQL export: types, and the key and generated column added after the table.</summary>
    [Fact]
    public void Infer_PostgreSql_MapsTypes()
    {
        ClassModel user = Assert.Single(Infer(PostgreSql).Classes);

        Assert.Equal(("User", "users", "public"), (user.Name, user.SourceName, user.SourceSchema));
        Assert.Equal(
            [
                TypeKind.Integer, TypeKind.String, TypeKind.Enum, TypeKind.Decimal, TypeKind.Integer, TypeKind.Date,
                TypeKind.DateTime, TypeKind.LocalDateTime, TypeKind.List, TypeKind.Binary,
            ],
            user.Fields.Select(f => f.Type.Kind));
        Assert.Equal(["id", "first name"], user.Fields.Where(f => !f.Optional).Select(f => f.SourceName));
        Assert.True(user.Fields[0] is { IsKey: true, IsGenerated: true });
    }

    /// <summary>Keys added between parentheses (Oracle) are read, and attached partitions are left out (PostgreSQL).</summary>
    [Fact]
    public void Infer_AlterTable_CompletesTables()
    {
        ClassModel model = Assert.Single(Infer(
            """
            CREATE TABLE pay (id NUMBER(6));
            CREATE TABLE pay_1 (id NUMBER(6));
            ALTER TABLE pay ADD ( CONSTRAINT pk PRIMARY KEY (id), CONSTRAINT fk FOREIGN KEY (id) REFERENCES x (id) );
            ALTER TABLE ONLY public.pay ATTACH PARTITION public.pay_1 FOR VALUES FROM ('1') TO ('2');
            """).Classes);

        Assert.True(model.Name == "Pay" && model.Fields[0].IsKey);
    }

    /// <summary>One column of each other dialect.</summary>
    [Theory]
    [InlineData("`a` int unsigned NOT NULL AUTO_INCREMENT COMMENT 'it\\'s; (', KEY `k` (`a`)", TypeKind.Long)]
    [InlineData("`a` tinyint(1)", TypeKind.Boolean)]
    [InlineData("`a` enum('x','y') DEFAULT 'x'", TypeKind.Enum)]
    [InlineData("[a] [datetimeoffset](7) NULL", TypeKind.DateTime)]
    [InlineData("[a] [varbinary](max)", TypeKind.Binary)]
    [InlineData("a NUMBER(15)", TypeKind.Long)]
    [InlineData("a NUMBER(30)", TypeKind.Decimal)]
    [InlineData("a VARCHAR2(20 CHAR)", TypeKind.String)]
    [InlineData("a PRIMARY KEY", TypeKind.String)]
    [InlineData("key varchar(20)", TypeKind.String)]
    [InlineData("a geometry(Point, 4326)", TypeKind.String)]
    public void Infer_SqlColumn_HasExpectedType(string column, TypeKind expected)
        => Assert.Equal(expected, Assert.Single(Infer($"CREATE TABLE t ({column})").Classes[0].Fields).Type.Kind);

    /// <summary>Java gets JPA entities; a key of several columns needs its own class.</summary>
    [Fact]
    public void Generate_Java_WritesJpaEntities()
    {
        string code = Generate(
            "CREATE TABLE order_items (order_id BIGINT, line INT, status VARCHAR(9) NOT NULL, PRIMARY KEY (order_id, line)); CREATE TABLE tags (id SERIAL PRIMARY KEY)",
            TargetLanguage.Java,
            false).Code;

        Assert.Contains("@Table(name = \"order_items\")", code);
        Assert.Contains("@IdClass(OrderItem.Key.class)", code);
        Assert.Contains("@Column(name = \"status\", nullable = false)", code);
        Assert.Contains("@GeneratedValue(strategy = GenerationType.IDENTITY)", code);
    }

    /// <summary>Invalid contracts give a business error.</summary>
    [Theory]
    [InlineData(InputFormat.Xsd, "<a/>")]
    [InlineData(InputFormat.Xsd, "<xs:schema")]
    [InlineData(InputFormat.Xsd, """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"/>""")]
    [InlineData(InputFormat.Xsd, """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:o="urn:other"><xs:element name="a" type="o:T"/></xs:schema>""")]
    [InlineData(InputFormat.Xsd, """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"><xs:simpleType name="a"><xs:restriction base="a"/></xs:simpleType></xs:schema>""")]
    [InlineData(InputFormat.Xsd, """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"><xs:group name="g"><xs:sequence><xs:group ref="g"/></xs:sequence></xs:group><xs:complexType name="a"><xs:group ref="g"/></xs:complexType></xs:schema>""")]
    [InlineData(InputFormat.GraphQl, "type A { id ID }")]
    [InlineData(InputFormat.GraphQl, "type A { id: Missing }")]
    [InlineData(InputFormat.GraphQl, "type A { id: ID")]
    [InlineData(InputFormat.GraphQl, "type A { \"id: ID }")]
    [InlineData(InputFormat.GraphQl, "query { a }")]
    [InlineData(InputFormat.GraphQl, "type Query { a: Int }")]
    [InlineData(InputFormat.Sql, "SELECT 1")]
    [InlineData(InputFormat.Sql, "CREATE TABLE a (id int")]
    [InlineData(InputFormat.Sql, "CREATE TABLE a (id int DEFAULT 'x)")]
    public void Infer_InvalidContract_Throws(InputFormat format, string input)
        => Assert.Throws<ClassGeneratorException>(() => Infer(input, format));

    /// <summary>Very deep documents are refused instead of overflowing the stack, which would close DevToys.</summary>
    [Theory]
    [InlineData(InputFormat.Xml)]
    [InlineData(InputFormat.GraphQl)]
    public void Infer_DeepNesting_Throws(InputFormat format)
    {
        string input = format == InputFormat.Xml
            ? string.Concat(Enumerable.Repeat("<a>", 100_000)) + string.Concat(Enumerable.Repeat("</a>", 100_000))
            : "type A { a: " + new string('[', 100_000);

        Assert.Throws<ClassGeneratorException>(() => Infer(input, format));
    }

    /// <summary>A small schema whose groups double at each level is refused quickly.</summary>
    [Fact]
    public void Infer_ExponentialGroups_Throws()
    {
        IEnumerable<string> groups = Enumerable.Range(0, 60).Select(i =>
            $"<xs:group name='g{i}'><xs:sequence><xs:group ref='g{i + 1}'/><xs:group ref='g{i + 1}'/></xs:sequence></xs:group>");
        string input = $"<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema'>{string.Concat(groups)}<xs:group name='g60'><xs:sequence/></xs:group>"
            + "<xs:complexType name='a'><xs:group ref='g0'/></xs:complexType></xs:schema>";

        Assert.Throws<ClassGeneratorException>(() => Infer(input));
    }

    private static Schema Infer(string input, InputFormat format = InputFormat.Auto)
        => SchemaInferrer.Infer(input, format, CsvDelimiter.Auto, string.Empty);

    private static GenerationResult Generate(string input, TargetLanguage language, bool parser)
        => new ClassGeneratorService().Generate(new GenerationRequest { Input = input, Language = language, IncludeParser = parser });
}
