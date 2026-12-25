using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Models.Documents;

/// <summary>
/// Format of the source document the classes are generated from.
/// </summary>
public enum InputFormat
{
    /// <summary>Detected from the first significant characters or line.</summary>
    Auto,

    /// <summary>JSON object or array of objects.</summary>
    Json,

    /// <summary>CSV with a header row.</summary>
    Csv,

    /// <summary>XML document.</summary>
    Xml,

    /// <summary>YAML mapping or sequence of mappings.</summary>
    Yaml,

    /// <summary>TOML document.</summary>
    Toml,

    /// <summary>JSON Schema, in JSON or YAML.</summary>
    JsonSchema,

    /// <summary>OpenAPI 3 or Swagger 2, in JSON or YAML.</summary>
    OpenApi,

    /// <summary>AsyncAPI 2 or 3, in JSON or YAML.</summary>
    AsyncApi,

    /// <summary>Avro schema (.avsc).</summary>
    Avro,

    /// <summary>XML schema (.xsd).</summary>
    Xsd,

    /// <summary>GraphQL schema (.graphqls).</summary>
    GraphQl,

    /// <summary>SQL script creating tables.</summary>
    Sql,

    /// <summary>WSDL 1.1 or 2.0 (SOAP).</summary>
    Wsdl,

    /// <summary>Protocol Buffers (.proto).</summary>
    Protobuf,

    /// <summary>Avro IDL (.avdl).</summary>
    AvroIdl,

    /// <summary>Apache Thrift (.thrift).</summary>
    Thrift,

    /// <summary>FlatBuffers (.fbs).</summary>
    FlatBuffers,
}
