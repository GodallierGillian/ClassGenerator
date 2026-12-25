using System.Diagnostics;
using ClassGenerator.Core;
using ClassGenerator.Core.Inference;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Core.Contracts;

/// <summary>
/// Tests of the contracts of services and binary formats: WSDL, Protocol Buffers, Avro IDL, Thrift and FlatBuffers.
/// </summary>
public sealed class DefinitionReadersTests
{
    private const string Protobuf =
        """
        // message Fake {
        syntax = "proto3";
        package shop.v1;
        import "google/protobuf/timestamp.proto";
        message Order {
          option deprecated = true;
          reserved 5, 7 to 9;
          int64 order_id = 1 [json_name = "id", (my.option) = { a: [1, 2] }];
          uint32 count = 2;
          repeated Line lines = 3;
          map<string, .shop.v1.Customer> by_name = 4;
          google.protobuf.Timestamp created_at = 6;
          optional string note = 10;
          oneof payment { string card = 11; Status paid = 12; }
          bytes data = 13;
          Order parent = 14;
          message Line { Status status = 1; enum Status { X = 0; } }
        }
        message Customer { string option = 1; string message = 2; Order.Line last = 3; }
        enum Status { option allow_alias = true; UNKNOWN = 0; PAID = 1 [deprecated = true]; reserved 9; NEGATIVE = -1; }
        service Shop { rpc Get (Order) returns (stream Customer) { option (google.api.http) = { get: "/v1" }; } }
        """;

    private const string AvroIdl =
        """
        /** Shop */
        @namespace("com.shop")
        protocol Shop {
          import idl "other.avdl";
          @aliases(["old"]) enum Kind { FOO, BAR } = FOO;
          @namespace("com.other") fixed MD5(16);
          record Order {
            long id; string @order("ignore") name = "x, y;"; union { null, string } note = null;
            Kind kind; com.other.MD5 hash; array<Line> lines = []; map<double> scores = {"a": 1}; decimal(9, 2) total;
            date day; timestamp_ms at; local_timestamp_ms local; @logicalType("timestamp-micros") long stamp;
            Order? parent; union { int, string } mixed; int a = 1, b = -2; string `error`;
          }
          record Line { string sku; }
          Order get(long id = 0) throws Oops;
          void ping() oneway;
        }
        """;

    private const string Thrift =
        """
        # Shop
        namespace java com.shop
        include "shared.thrift"
        typedef i64 (js.type = "Long") Id
        typedef list<Tag> Tags
        const map<string, i32> LIMITS = {'a': 1}
        enum Status { NEW = 1, PAID, OLD = 0x10 }
        struct Order {
          1: required Id id,
          2: optional Status status = Status.NEW;
          3: Tags tags = []
          4: map<string, list<set<double>>> scores (a = "b"),
          5: binary data
          -1: bool flag;
          6: optional Order parent
        } (final = "true")
        struct Tag { 1: string name }
        union Payment { 1: string card, 2: Tag tag }
        service Shop extends shared.Base { Order get(1: Id id) throws (1: Oops e), oneway void ping() }
        """;

    private const string FlatBuffers =
        """
        // Game
        namespace Game.Sample;
        attribute "priority";
        enum Color : byte { Red = 0, Green, Blue = 2 }
        union Equipment { Weapon, Second: Weapon }
        struct Vec3 { x: float; z: [float:3]; }
        table Monster (original_order) {
          pos: Vec3; mana: short = 150; hp: int = null; name: string (required, priority: 1);
          inventory: [ubyte]; color: Color = Blue; weapons: [Game.Sample.Weapon]; equipped: Equipment; ratio: float = -1.5e+3;
        }
        table Weapon { damage: short; }
        root_type Monster;
        """;

    private const string Wsdl =
        """
        <definitions xmlns="http://schemas.xmlsoap.org/wsdl/" xmlns:w="http://schemas.xmlsoap.org/wsdl/" xmlns:s="http://www.w3.org/2001/XMLSchema"
            xmlns:tns="urn:shop" xmlns:d="urn:data" xmlns:soapenc="http://schemas.xmlsoap.org/soap/encoding/" targetNamespace="urn:shop">
          <types>
            <s:schema targetNamespace="urn:shop" elementFormDefault="qualified">
              <s:import namespace="urn:data"/>
              <s:element name="GetOrder"><s:complexType><s:sequence><s:element name="id" type="s:int"/></s:sequence></s:complexType></s:element>
              <s:element name="GetOrderResponse"><s:complexType><s:sequence>
                <s:element name="result" type="d:Order" minOccurs="0"/><s:element ref="d:extra"/>
              </s:sequence></s:complexType></s:element>
            </s:schema>
            <s:schema targetNamespace="urn:data">
              <s:element name="extra" type="s:string"/>
              <s:complexType name="Order"><s:sequence><s:element name="name" type="s:string"/></s:sequence></s:complexType>
              <s:complexType name="Orders"><s:complexContent><s:restriction base="soapenc:Array">
                <s:attribute ref="soapenc:arrayType" w:arrayType="d:Order[]"/>
              </s:restriction></s:complexContent></s:complexType>
            </s:schema>
          </types>
          <message name="FindIn"><part name="text" type="s:string"/><part name="orders" type="d:Orders"/></message>
          <message name="GetIn"><part name="parameters" element="tns:GetOrder"/></message>
          <message name="FindHttpGetIn"><part name="text" type="s:string"/></message>
        </definitions>
        """;

    /// <summary>Gets one contract of each format.</summary>
    public static TheoryData<InputFormat, string> Contracts => new()
    {
        { InputFormat.Protobuf, Protobuf },
        { InputFormat.AvroIdl, AvroIdl },
        { InputFormat.Thrift, Thrift },
        { InputFormat.FlatBuffers, FlatBuffers },
        { InputFormat.Wsdl, Wsdl },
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
                GenerationResult result = new ClassGeneratorService().Generate(
                    new GenerationRequest { Input = input, Language = language, IncludeParser = parser });

                Assert.Equal(expected, result.Schema.Source);
                Assert.False(result.Schema.HasRoot);
                Assert.All(result.Schema.Classes, c => Assert.Contains(c.Name, result.Code));
            }
        }
    }

    /// <summary>Short files are detected too, and look-alikes are not.</summary>
    [Theory]
    [InlineData("message A { string id = 1; }", InputFormat.Protobuf)]
    [InlineData("/* c */ edition = \"2023\";\nmessage A { string id = 1; }", InputFormat.Protobuf)]
    [InlineData("namespace a.b;\nrecord A { string id; }", InputFormat.AvroIdl)]
    [InlineData("struct A { 1: string id }", InputFormat.Thrift)]
    [InlineData("table A { id: int; }", InputFormat.FlatBuffers)]
    [InlineData("message: hello\nenum: 1", InputFormat.Yaml)]
    [InlineData("# comment\nmessage = \"a\"", InputFormat.Toml)]
    [InlineData("table,record\n1,2", InputFormat.Csv)]
    [InlineData("enum A { B }\ntype C { a: A }", InputFormat.GraphQl)]
    [InlineData("<definitions><a>1</a></definitions>", InputFormat.Xml)]
    public void Infer_Auto_DetectsFormat(string input, InputFormat expected) => Assert.Equal(expected, Infer(input).Source);

    /// <summary>Protocol Buffers: JSON names, presence, nested types and types provided by Google.</summary>
    [Fact]
    public void Infer_Protobuf_MapsTypes()
    {
        Schema schema = Infer(Protobuf);
        List<FieldModel> fields = Class(schema, "Order").Fields;

        Assert.Equal(["id", "count", "lines", "byName", "createdAt", "note", "card", "paid", "data", "parent"], fields.Select(f => f.SourceName));
        Assert.Equal(
            [TypeKind.Long, TypeKind.Long, TypeKind.List, TypeKind.Map, TypeKind.DateTime, TypeKind.String, TypeKind.String, TypeKind.Enum, TypeKind.Binary, TypeKind.Object],
            fields.Select(f => f.Type.Kind));
        Assert.Equal(["createdAt", "note", "card", "paid", "parent"], Optional(fields));
        Assert.Equal(["option", "message", "last"], Class(schema, "Customer").Fields.Select(f => f.SourceName));
        Assert.Equal(["Status", "LineStatus"], schema.Enums.Select(e => e.Name));
        Assert.Equal("LineStatus", Class(schema, "Line").Fields[0].Type.Enum!.Name);
        Assert.Equal(["UNKNOWN", "PAID", "NEGATIVE"], schema.Enums[0].Values);
    }

    /// <summary>A proto2 group is a field and a message.</summary>
    [Fact]
    public void Infer_ProtobufGroup_DeclaresMessage()
    {
        Schema schema = Infer("syntax = \"proto2\";\nmessage A { repeated group Item = 1 { required int32 x = 2; } extensions 100 to max; }");

        FieldModel field = Assert.Single(Class(schema, "A").Fields);
        Assert.Equal(("item", TypeKind.List), (field.SourceName, field.Type.Kind));
        Assert.Equal("x", Assert.Single(Class(schema, "Item").Fields).SourceName);
    }

    /// <summary>Avro IDL: unions with null, logical types, namespaces, escaped names and grouped fields.</summary>
    [Fact]
    public void Infer_AvroIdl_MapsTypes()
    {
        List<FieldModel> fields = Class(Infer(AvroIdl), "Order").Fields;

        Assert.Equal(
            ["id", "name", "note", "kind", "hash", "lines", "scores", "total", "day", "at", "local", "stamp", "parent", "mixed", "a", "b", "error"],
            fields.Select(f => f.SourceName));
        Assert.Equal(
            [
                TypeKind.Long, TypeKind.String, TypeKind.String, TypeKind.Enum, TypeKind.Binary, TypeKind.List, TypeKind.Map, TypeKind.Decimal, TypeKind.Date,
                TypeKind.DateTime, TypeKind.LocalDateTime, TypeKind.DateTime, TypeKind.Object, TypeKind.Any, TypeKind.Integer, TypeKind.Integer, TypeKind.String,
            ],
            fields.Select(f => f.Type.Kind));
        Assert.Equal(["note", "parent"], Optional(fields));
    }

    /// <summary>Thrift: aliases, containers, presence and unions.</summary>
    [Fact]
    public void Infer_Thrift_MapsTypes()
    {
        Schema schema = Infer(Thrift);
        List<FieldModel> fields = Class(schema, "Order").Fields;

        Assert.Equal(["Order", "Tag", "Payment"], schema.Classes.Select(c => c.Name));
        Assert.Equal(["id", "status", "tags", "scores", "data", "flag", "parent"], fields.Select(f => f.SourceName));
        Assert.Equal(
            [TypeKind.Long, TypeKind.Enum, TypeKind.List, TypeKind.Map, TypeKind.Binary, TypeKind.Boolean, TypeKind.Object],
            fields.Select(f => f.Type.Kind));
        Assert.Equal(["status", "parent"], Optional(fields));
        Assert.Equal(["card", "tag"], Optional(Class(schema, "Payment").Fields));
        Assert.Equal(["NEW", "PAID", "OLD"], Assert.Single(schema.Enums).Values);
    }

    /// <summary>FlatBuffers: default values, required fields, vectors, arrays and unions.</summary>
    [Fact]
    public void Infer_FlatBuffers_MapsTypes()
    {
        Schema schema = Infer(FlatBuffers);
        List<FieldModel> fields = Class(schema, "Monster").Fields;

        Assert.Equal(["pos", "mana", "hp", "name", "inventory", "color", "weapons", "equipped", "ratio"], fields.Select(f => f.SourceName));
        Assert.Equal(
            [TypeKind.Object, TypeKind.Integer, TypeKind.Integer, TypeKind.String, TypeKind.Binary, TypeKind.Enum, TypeKind.List, TypeKind.Any, TypeKind.Float],
            fields.Select(f => f.Type.Kind));
        Assert.Equal(["pos", "hp", "inventory", "weapons", "equipped"], Optional(fields));
        Assert.Empty(Optional(Class(schema, "Vec3").Fields));
    }

    /// <summary>WSDL: several schemas, messages made of parts, SOAP arrays and one namespace per element.</summary>
    [Fact]
    public void Infer_Wsdl_MapsRequestsAndResponses()
    {
        Schema schema = Infer(Wsdl);

        Assert.Equal(["Order", "Orders", "GetOrder", "GetOrderResponse", "FindIn"], schema.Classes.Select(c => c.Name));
        Assert.Equal(("GetOrder", "urn:shop"), (Class(schema, "GetOrder").XmlRootName, Class(schema, "GetOrder").XmlRootNamespace));

        ClassModel response = Class(schema, "GetOrderResponse");
        Assert.Equal([null, "urn:data"], response.Fields.Select(f => f.XmlNamespace));
        ClassModel order = response.Fields[0].Type.Class!;
        Assert.Equal(("Order", "urn:data", string.Empty), (order.Name, order.XmlNamespace, order.Fields[0].XmlNamespace));

        FieldModel item = Assert.Single(Class(schema, "Orders").Fields);
        Assert.Equal(("item", order), (item.SourceName, item.Type.Element!.Class));
        Assert.Equal(["text", "orders"], Class(schema, "FindIn").Fields.Select(f => f.SourceName));
    }

    /// <summary>The namespaces of a WSDL are written in the C# attributes.</summary>
    [Fact]
    public void Generate_CSharpWsdl_WritesNamespaces()
    {
        string code = new ClassGeneratorService().Generate(new GenerationRequest { Input = Wsdl, Language = TargetLanguage.CSharp }).Code;

        Assert.Contains("[XmlRoot(\"GetOrderResponse\", Namespace = \"urn:shop\")]", code);
        Assert.Contains("[XmlElement(\"extra\", Namespace = \"urn:data\")]", code);
        Assert.Contains("[XmlElement(\"name\", Form = XmlSchemaForm.Unqualified)]", code);
    }

    /// <summary>WSDL 2.0 has another root element.</summary>
    [Fact]
    public void Infer_Wsdl2_ReadsSchemas()
    {
        Schema schema = Infer(
            """
            <description xmlns="http://www.w3.org/ns/wsdl" xmlns:xs="http://www.w3.org/2001/XMLSchema"><types>
              <xs:schema><xs:element name="ping"><xs:complexType><xs:attribute name="id" type="xs:int"/></xs:complexType></xs:element></xs:schema>
            </types></description>
            """);

        Assert.Equal((InputFormat.Wsdl, "ping"), (schema.Source, Assert.Single(schema.Classes).XmlRootName));
    }

    /// <summary>Invalid contracts, and references to another file, give a business error.</summary>
    [Theory]
    [InlineData(InputFormat.Protobuf, "message A { string id = ; ")]
    [InlineData(InputFormat.Protobuf, "message A { string id = 1 }")]
    [InlineData(InputFormat.Protobuf, "message A { other.B b = 1; }")]
    [InlineData(InputFormat.Protobuf, "syntax = \"proto3\";")]
    [InlineData(InputFormat.Protobuf, "hello { }")]
    [InlineData(InputFormat.AvroIdl, "protocol A { record B { string id }")]
    [InlineData(InputFormat.AvroIdl, "record A { Missing id; }")]
    [InlineData(InputFormat.AvroIdl, "protocol A { void ping(); }")]
    [InlineData(InputFormat.AvroIdl, "record A { union { int id; }")]
    [InlineData(InputFormat.Thrift, "struct A { 1 string id }")]
    [InlineData(InputFormat.Thrift, "struct A { 1: shared.B id }")]
    [InlineData(InputFormat.Thrift, "typedef A B\ntypedef B A\nstruct C { 1: A id }")]
    [InlineData(InputFormat.Thrift, "struct A { 1: string id = \"x }")]
    [InlineData(InputFormat.FlatBuffers, "table A { id int; }")]
    [InlineData(InputFormat.FlatBuffers, "table A { id: Missing; }")]
    [InlineData(InputFormat.FlatBuffers, "table A { id: [int; }")]
    [InlineData(InputFormat.FlatBuffers, "enum A : byte { B")]
    [InlineData(InputFormat.Wsdl, "<a/>")]
    [InlineData(InputFormat.Wsdl, "<definitions xmlns=\"http://schemas.xmlsoap.org/wsdl/\"/>")]
    [InlineData(InputFormat.Wsdl, "<definitions xmlns=\"http://schemas.xmlsoap.org/wsdl/\" xmlns:o=\"urn:o\"><message name=\"A\"><part name=\"a\" type=\"o:T\"/></message></definitions>")]
    public void Infer_InvalidContract_Throws(InputFormat format, string input)
        => Assert.Throws<ClassGeneratorException>(() => Infer(input, format));

    /// <summary>Any truncated file gives a business error or a result, never another exception.</summary>
    [Theory]
    [MemberData(nameof(Contracts))]
    public void Infer_TruncatedContract_NeverCrashes(InputFormat format, string input)
    {
        for (int length = 1; length < input.Length; length += 3)
        {
            Exception? exception = Record.Exception(() => Infer(input[..length], format));
            Assert.True(exception is null or ClassGeneratorException, $"{length}: {exception}");
        }
    }

    /// <summary>Very deep files are refused instead of overflowing the stack, which would close DevToys.</summary>
    [Theory]
    [InlineData(InputFormat.Protobuf, "", "message A { ")]
    [InlineData(InputFormat.AvroIdl, "record A { ", "array<")]
    [InlineData(InputFormat.Thrift, "struct A { 1: ", "list<")]
    [InlineData(InputFormat.FlatBuffers, "table A { a: ", "[")]
    public void Infer_DeepNesting_Throws(InputFormat format, string start, string nested)
    {
        string input = start + string.Concat(Enumerable.Repeat(nested, 100_000));

        Assert.Throws<ClassGeneratorException>(() => Infer(input, format));
    }

    /// <summary>Recognizing a large text stays fast, whatever it holds.</summary>
    [Theory]
    [InlineData("// a\n", "struct A {}")]
    [InlineData("/* a */ ", "struct A {}")]
    [InlineData("struct A { 1: ", "")]
    [InlineData("struct 1 \n", "")]
    [InlineData("table A ( ", "")]
    public void Infer_LargeText_IsFast(string repeated, string end)
    {
        string input = "struct A { }\n" + string.Concat(Enumerable.Repeat(repeated, 20_000)) + end;
        var watch = Stopwatch.StartNew();

        _ = Record.Exception(() => Infer(input));
        _ = Record.Exception(() => Infer(string.Concat(Enumerable.Repeat(repeated, 20_000)) + end));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), watch.Elapsed.ToString());
    }

    private static Schema Infer(string input, InputFormat format = InputFormat.Auto)
        => SchemaInferrer.Infer(input, format, CsvDelimiter.Auto, string.Empty);

    private static ClassModel Class(Schema schema, string name) => Assert.Single(schema.Classes, c => c.Name == name);

    private static IEnumerable<string> Optional(IEnumerable<FieldModel> fields) => fields.Where(f => f.Optional).Select(f => f.SourceName);
}
