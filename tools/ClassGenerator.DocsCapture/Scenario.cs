using ClassGenerator.Models;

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
