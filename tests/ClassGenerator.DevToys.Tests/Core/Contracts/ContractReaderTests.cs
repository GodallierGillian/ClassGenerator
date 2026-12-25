using ClassGenerator.Core;
using ClassGenerator.Core.Contracts;
using ClassGenerator.Core.Inference;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Core.Contracts;

/// <summary>
/// Tests of <see cref="ContractReader"/>: JSON Schema, OpenAPI, AsyncAPI and Avro.
/// </summary>
public sealed class ContractReaderTests
{
    private const string OrderSchema =
        """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema", "title": "Order", "type": "object",
          "required": ["id", "status", "parent"],
          "properties": {
            "id": { "type": "integer" },
            "status": { "enum": ["new", "in-progress"] },
            "created": { "type": "string", "format": "date-time" },
            "due": { "type": "string", "format": "date" },
            "labels": { "type": "object", "additionalProperties": { "type": "string" } },
            "parent": { "$ref": "#" }
          }
        }
        """;

    private const string OpenApi =
        """
        openapi: 3.0.0
        paths:
          /pets:
            get:
              operationId: listPets
              responses:
                '200':
                  content:
                    application/json:
                      schema: { type: object, properties: { total: { type: integer, format: int32 } } }
        components:
          schemas:
            Pet: { type: object, properties: { status: { type: string, enum: [on, off] } } }
            Order: { type: object, properties: { status: { type: string, enum: [new] }, pet: { $ref: '#/components/schemas/Pet' } } }
        """;

    private const string AsyncApi =
        """
        asyncapi: 2.6.0
        channels:
          users:
            publish:
              message: { $ref: '#/components/messages/UserCreated' }
        components:
          messages:
            UserCreated:
              payload: { type: object, properties: { id: { type: string } } }
        """;

    private const string Avro =
        """
        { "type": "record", "name": "User", "namespace": "com.x", "fields": [
          { "name": "id", "type": "long" },
          { "name": "nick", "type": ["null", "string"] },
          { "name": "born", "type": { "type": "int", "logicalType": "date" } },
          { "name": "balance", "type": { "type": "bytes", "logicalType": "decimal", "precision": 9 } },
          { "name": "photo", "type": "bytes" },
          { "name": "role", "type": { "type": "enum", "name": "Role", "symbols": ["ADMIN"] } },
          { "name": "tags", "type": { "type": "map", "values": "int" } },
          { "name": "boss", "type": ["null", "com.x.User"] } ] }
        """;

    /// <summary>Every contract with the format it is detected as.</summary>
    public static TheoryData<InputFormat, string> Contracts => new()
    {
        { InputFormat.JsonSchema, OrderSchema },
        { InputFormat.OpenApi, OpenApi },
        { InputFormat.AsyncApi, AsyncApi },
        { InputFormat.Avro, Avro },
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
                GenerationResult result = new ClassGeneratorService().Generate(new GenerationRequest { Input = input, Language = language, IncludeParser = parser });

                Assert.Equal(expected, result.Schema.Source);
                Assert.All(result.Schema.Classes, c => Assert.Contains(c.Name, result.Code));
            }
        }
    }

    /// <summary>The user's choice wins: a contract can be read as plain data.</summary>
    [Fact]
    public void Infer_JsonChosen_ReadsContractAsData()
        => Assert.Equal(InputFormat.Json, Infer(OrderSchema, InputFormat.Json).Source);

    /// <summary>Plain data that looks like a contract stays plain data.</summary>
    [Theory]
    [InlineData("""{ "$schema": "https://json.schemastore.org/package.json", "name": "x" }""")]
    [InlineData("""{ "type": "record", "name": "x" }""")]
    [InlineData("""{ "openapi": "docs/api.yaml" }""")]
    public void Infer_PlainData_IsNotContract(string input) => Assert.Equal(InputFormat.Json, Infer(input).Source);

    /// <summary>JSON Schema: types, required properties and a reference to the root.</summary>
    [Fact]
    public void Infer_JsonSchema_MapsTypes()
    {
        Schema schema = Infer(OrderSchema);

        Assert.True(schema.HasRoot);
        Assert.Equal("Order", schema.RootClass.Name);
        Assert.Equal(
            [TypeKind.Long, TypeKind.Enum, TypeKind.DateTime, TypeKind.Date, TypeKind.Map, TypeKind.Object],
            schema.RootClass.Fields.Select(f => f.Type.Kind));
        Assert.Equal([false, false, true, true, true, false], schema.RootClass.Fields.Select(f => f.Optional));
        Assert.Same(schema.RootClass, schema.RootClass.Fields[5].Type.Class);
        Assert.Equal(["new", "in-progress"], Assert.Single(schema.Enums).Values);
    }

    /// <summary>One property: the type and whether it accepts null.</summary>
    [Theory]
    [InlineData("""{ "type": ["string", "null"] }""", TypeKind.String, true)]
    [InlineData("""{ "type": "string", "nullable": true }""", TypeKind.String, true)]
    [InlineData("""{ "oneOf": [{ "type": "integer", "format": "int32" }, { "type": "null" }] }""", TypeKind.Integer, true)]
    [InlineData("""{ "anyOf": [{ "type": "string" }, { "type": "boolean" }] }""", TypeKind.Any, false)]
    [InlineData("""{ "type": "integer", "enum": [1, 2] }""", TypeKind.Long, false)]
    [InlineData("""{ "const": true }""", TypeKind.Boolean, false)]
    [InlineData("""{ "items": { "type": "number" } }""", TypeKind.List, false)]
    [InlineData("""{ "type": "object" }""", TypeKind.Map, false)]
    [InlineData("true", TypeKind.Any, false)]
    [InlineData("""{ "$ref": "#/$defs/loop" }""", TypeKind.Any, false)]
    public void Infer_Property_HasExpectedType(string property, TypeKind expected, bool optional)
    {
        string input = $$"""{ "properties": { "p": {{property}} }, "required": ["p"], "$defs": { "loop": { "$ref": "#/$defs/loop" } } }""";
        FieldModel field = Infer(input, InputFormat.JsonSchema).RootClass.Fields[0];

        Assert.Equal(expected, field.Type.Kind);
        Assert.Equal(optional, field.Optional);
    }

    /// <summary>Inherited properties are copied into the class.</summary>
    [Fact]
    public void Infer_AllOf_MergesProperties()
    {
        Schema schema = Infer(
            """
            { "allOf": [{ "$ref": "#/$defs/Base" }, { "properties": { "b": { "type": "string" } }, "required": ["b"] }],
              "$defs": { "Base": { "properties": { "a": { "type": "string" } }, "required": ["a"] } } }
            """,
            InputFormat.JsonSchema);

        Assert.Equal(["a", "b"], Assert.Single(schema.Classes).Fields.Select(f => f.SourceName));
        Assert.DoesNotContain(schema.RootClass.Fields, f => f.Optional);
    }

    /// <summary>OpenAPI: named schemas keep their names, inline ones are named from their class or operation.</summary>
    [Fact]
    public void Infer_OpenApi_NamesEveryType()
    {
        Schema schema = Infer(OpenApi);

        Assert.False(schema.HasRoot);
        Assert.Equal(["Pet", "Order", "ListPetsResponse"], schema.Classes.Select(c => c.Name));
        Assert.Equal(["Status", "OrderStatus"], schema.Enums.Select(e => e.Name));
        Assert.Equal(["on", "off"], schema.Enums[0].Values);
    }

    /// <summary>Names that only differ by their case would give the same Java file on Windows.</summary>
    [Fact]
    public void Infer_NamesDifferingByCase_AreRenamed()
        => Assert.Equal(
            ["InvoiceItem", "Invoiceitem2"],
            Infer("""{ "swagger": "2.0", "definitions": { "InvoiceItem": { "properties": { "a": true } }, "Invoiceitem": { "properties": { "a": true } } } }""").Classes.Select(c => c.Name));

    /// <summary>Swagger 2: definitions and body parameters.</summary>
    [Fact]
    public void Infer_Swagger2_ReadsDefinitionsAndBodies()
    {
        Schema schema = Infer(
            """
            { "swagger": "2.0",
              "paths": { "/a": { "post": { "parameters": [{ "in": "body", "schema": { "properties": { "x": { "type": "string" } } } }] } } },
              "definitions": { "User": { "properties": { "id": { "type": "string" } } } } }
            """);

        Assert.Equal(["User", "PostARequest"], schema.Classes.Select(c => c.Name));
    }

    /// <summary>AsyncAPI: the payload takes the name of its message, once.</summary>
    [Fact]
    public void Infer_AsyncApi_ReadsPayloads()
        => Assert.Equal(["UserCreated"], Infer(AsyncApi).Classes.Select(c => c.Name));

    /// <summary>Avro: logical types, unions with null, named types and recursion.</summary>
    [Fact]
    public void Infer_Avro_MapsTypes()
    {
        Schema schema = Infer(Avro);
        List<FieldModel> fields = Assert.Single(schema.Classes).Fields;

        Assert.Equal(
            [TypeKind.Long, TypeKind.String, TypeKind.Date, TypeKind.Decimal, TypeKind.Binary, TypeKind.Enum, TypeKind.Map, TypeKind.Object],
            fields.Select(f => f.Type.Kind));
        Assert.Equal(["nick", "boss"], fields.Where(f => f.Optional).Select(f => f.SourceName));
        Assert.Same(schema.RootClass, fields[7].Type.Class);
    }

    /// <summary>Invalid contracts give a business error.</summary>
    [Theory]
    [InlineData(InputFormat.JsonSchema, """{ "properties": { "a": { "$ref": "other.json#/A" } } }""")]
    [InlineData(InputFormat.JsonSchema, """{ "properties": { "a": { "$ref": "#/$defs/Missing" } } }""")]
    [InlineData(InputFormat.JsonSchema, """{ "type": "string" }""")]
    [InlineData(InputFormat.JsonSchema, "{ \"type\": ")]
    [InlineData(InputFormat.OpenApi, """{ "openapi": "3.0.0", "paths": {} }""")]
    [InlineData(InputFormat.AsyncApi, """{ "components": { "messages": { "M": { "schemaFormat": "application/vnd.apache.avro;version=1.9.0", "payload": {} } } } }""")]
    [InlineData(InputFormat.Avro, """{ "type": "record", "name": "A", "fields": [{ "name": "b", "type": "Missing" }] }""")]
    [InlineData(InputFormat.Avro, "[1]")]
    [InlineData(InputFormat.Avro, """{ "a": 1 }""")]
    public void Infer_InvalidContract_Throws(InputFormat format, string input)
        => Assert.Throws<ClassGeneratorException>(() => Infer(input, format));

    /// <summary>Long chains of references neither overflow the stack nor take quadratic time.</summary>
    [Fact]
    public void Infer_LongChain_Succeeds()
    {
        IEnumerable<string> definitions = Enumerable.Range(0, 20_000).Select(i => $"\"C{i}\": {{ \"properties\": {{ \"next\": {{ \"$ref\": \"#/$defs/C{(i + 1) % 20_000}\" }} }} }}");
        string input = $"{{ \"$ref\": \"#/$defs/C0\", \"$defs\": {{ {string.Join(",", definitions)} }} }}";

        GenerationResult result = new ClassGeneratorService().Generate(
            new GenerationRequest { Input = input, Format = InputFormat.JsonSchema, Language = TargetLanguage.Rust });

        Assert.Equal(20_000, result.Schema.Classes.Count);
        Assert.Contains("Option<Box<C1>>", result.Code);
    }

    /// <summary>Only the fields that lead back to their class need a pointer in Rust.</summary>
    [Fact]
    public void Generate_Rust_BoxesRecursiveFieldsOnly()
    {
        string code = new ClassGeneratorService().Generate(new GenerationRequest
        {
            Input = """
                { "title": "Node", "properties": { "leaf": { "properties": { "x": { "type": "string" } } }, "next": { "$ref": "#" },
                  "children": { "type": "array", "items": { "$ref": "#" } } } }
                """,
            Format = InputFormat.JsonSchema,
            Language = TargetLanguage.Rust,
        }).Code;

        Assert.Contains("pub leaf: Option<Leaf>", code);
        Assert.Contains("pub next: Option<Box<Node>>", code);
        Assert.Contains("pub children: Option<Vec<Node>>", code);
    }

    private static Schema Infer(string input, InputFormat format = InputFormat.Auto)
        => SchemaInferrer.Infer(input, format, CsvDelimiter.Auto, string.Empty);
}
