using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;

namespace ClassGenerator.DocsCapture;

/// <summary>
/// One use case of the tool, and the screenshot that illustrates it.
/// </summary>
/// <param name="FileName">Name of the PNG file.</param>
/// <param name="Input">Source document.</param>
/// <param name="Language">Target language.</param>
/// <param name="ExpectedCode">Text of the first lines of the generated code: the screenshot waits for it.
/// <see langword="null"/> when the document is invalid and the error bar is expected instead.</param>
internal sealed record Scenario(string FileName, string Input, TargetLanguage Language, string? ExpectedCode)
{
    /// <summary>Gets a value indicating whether the parsing code is generated.</summary>
    public bool IncludeParser { get; init; }

    /// <summary>Gets the CSV separator.</summary>
    public CsvDelimiter Delimiter { get; init; } = CsvDelimiter.Auto;

    /// <summary>Gets the root class name.</summary>
    public string RootClassName { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the input options are unfolded in the screenshot.</summary>
    public bool ShowInputOptions { get; init; }

    /// <summary>Gets a value indicating whether the list of languages is open in the screenshot.</summary>
    public bool ShowLanguages { get; init; }

    /// <summary>Gets every use case shown in the wiki.</summary>
    public static IReadOnlyList<Scenario> All { get; } =
    [
        new("class-generator-json-csharp.png", Json, TargetLanguage.CSharp, "public class Root")
        {
            IncludeParser = true,
        },
        new("class-generator-languages.png", Json, TargetLanguage.TypeScript, "export interface Root")
        {
            ShowLanguages = true,
        },
        new("class-generator-csv-python.png", Csv, TargetLanguage.Python, "class Employee")
        {
            IncludeParser = true,
            Delimiter = CsvDelimiter.Semicolon,
            RootClassName = "Employee",
            ShowInputOptions = true,
        },
        new("class-generator-xml-java.png", Xml, TargetLanguage.Java, "public record Library"),
        new("class-generator-yaml-go.png", Yaml, TargetLanguage.Go, "type Root struct"),
        new("class-generator-toml-rust.png", Toml, TargetLanguage.Rust, "pub struct Root"),
        new("class-generator-openapi-typescript.png", OpenApi, TargetLanguage.TypeScript, "export interface Order"),
        new("class-generator-avro-csharp.png", Avro, TargetLanguage.CSharp, "public class Payment"),
        new("class-generator-xsd-csharp.png", Xsd, TargetLanguage.CSharp, "public class Invoice"),
        new("class-generator-graphql-typescript.png", GraphQl, TargetLanguage.TypeScript, "export interface Article"),
        new("class-generator-sql-java.png", Sql, TargetLanguage.Java, "@Entity"),
        new("class-generator-wsdl-csharp.png", Wsdl, TargetLanguage.CSharp, "public class GetOrder"),
        new("class-generator-protobuf-go.png", Protobuf, TargetLanguage.Go, "type Order struct"),
        new("class-generator-avroidl-java.png", AvroIdl, TargetLanguage.Java, "public record Payment"),
        new("class-generator-thrift-python.png", Thrift, TargetLanguage.Python, "class Profile"),
        new("class-generator-flatbuffers-rust.png", FlatBuffers, TargetLanguage.Rust, "pub struct Monster"),
        new("class-generator-error.png", "{ \"id\": 1, \"name\": }", TargetLanguage.CSharp, ExpectedCode: null),
    ];

    private const string Json =
        """
        {
          "id": 1,
          "name": "Ada",
          "email": null,
          "orders": [
            { "total": 9.5, "paid": true },
            { "total": 20, "paid": false, "coupon": "NOEL" }
          ]
        }
        """;

    private const string Csv =
        """
        id;first name;salary;active
        007;Ada;4200.50;true
        008;Alan;3900;false
        009;Grace;;true
        """;

    private const string Yaml =
        """
        # Application
        name: boutique
        debug: false
        database:
          host: localhost
          port: 5432
        servers:
          - region: paris
            replicas: 3
          - region: lyon
            replicas: 1
            backup: true
        """;

    private const string Toml =
        """
        # Application
        name = "boutique"
        timeout = 2.5

        [database]
        host = "localhost"
        port = 5432

        [[servers]]
        region = "paris"
        replicas = 3

        [[servers]]
        region = "lyon"
        replicas = 1
        backup = true
        """;

    private const string OpenApi =
        """
        openapi: 3.0.3
        info: { title: Boutique, version: 1.0.0 }
        paths: {}
        components:
          schemas:
            Order:
              type: object
              required: [id, status]
              properties:
                id: { type: integer }
                status: { type: string, enum: [new, paid, shipped] }
                created: { type: string, format: date-time }
                customer: { $ref: '#/components/schemas/Customer' }
            Customer:
              type: object
              required: [email]
              properties:
                email: { type: string }
                tags: { type: object, additionalProperties: { type: string } }
        """;

    private const string Xsd =
        """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="invoice">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="date" type="xs:date"/>
                <xs:element name="total" type="xs:decimal"/>
                <xs:element name="line" type="xs:string" maxOccurs="unbounded"/>
              </xs:sequence>
              <xs:attribute name="number" type="xs:int" use="required"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string GraphQl =
        """
        type Article {
          id: ID!
          title: String!
          status: Status!
          author: Author
          tags: [String!]!
        }

        type Author {
          name: String!
          articles: [Article!]!
        }

        enum Status { DRAFT PUBLISHED }
        """;

    private const string Sql =
        """
        CREATE TABLE products (
          id SERIAL PRIMARY KEY,
          name VARCHAR(80) NOT NULL,
          price NUMERIC(10, 2) NOT NULL,
          created_at TIMESTAMP
        );
        """;

    private const string Wsdl =
        """
        <definitions xmlns="http://schemas.xmlsoap.org/wsdl/"
                     xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <types>
            <xs:schema targetNamespace="urn:shop" elementFormDefault="qualified">
              <xs:element name="GetOrder">
                <xs:complexType><xs:sequence>
                  <xs:element name="id" type="xs:int"/>
                </xs:sequence></xs:complexType>
              </xs:element>
              <xs:element name="GetOrderResponse">
                <xs:complexType><xs:sequence>
                  <xs:element name="total" type="xs:decimal"/>
                </xs:sequence></xs:complexType>
              </xs:element>
            </xs:schema>
          </types>
        </definitions>
        """;

    private const string Protobuf =
        """
        syntax = "proto3";

        message Order {
          int64 order_id = 1;
          Status status = 2;
          repeated Line lines = 3;
          optional string note = 4;
        }

        message Line {
          string sku = 1;
          int32 quantity = 2;
        }

        enum Status {
          UNKNOWN = 0;
          PAID = 1;
        }
        """;

    private const string AvroIdl =
        """
        protocol Shop {
          enum Method { CARD, CASH }

          record Payment {
            long id;
            date day;
            decimal(9, 2) amount;
            Method method;
            string? note = null;
          }
        }
        """;

    private const string Thrift =
        """
        enum Role { ADMIN = 1, USER = 2 }

        struct Profile {
          1: required i64 id,
          2: required string name,
          3: Role role,
          4: optional string email,
          5: list<string> tags
        }
        """;

    private const string FlatBuffers =
        """
        enum Color : byte { Red, Green, Blue }

        struct Position { x: float; y: float; }

        table Monster {
          name: string (required);
          hp: short = 100;
          position: Position;
          color: Color = Blue;
          friends: [Monster];
        }
        """;

    private const string Avro =
        """
        {
          "type": "record",
          "name": "Payment",
          "fields": [
            { "name": "id", "type": "long" },
            { "name": "note", "type": ["null", "string"] },
            { "name": "date", "type": { "type": "int", "logicalType": "date" } },
            { "name": "method", "type": {
              "type": "enum", "name": "Method", "symbols": ["CARD", "CASH"] } }
          ]
        }
        """;

    private const string Xml =
        """
        <library name="Centrale">
          <book isbn="978-2070360024" available="true">
            <title>L'Étranger</title>
            <pages>184</pages>
          </book>
          <book isbn="978-2070368228" available="false">
            <title>La Peste</title>
            <pages>416</pages>
          </book>
        </library>
        """;
}
