# Schemas

Contracts written in JSON or XML.

## Files

| File | Role |
| --- | --- |
| `AsyncApiReader.cs` | Reads the message payloads of an AsyncAPI 2 or 3 contract, and the schemas they use. |
| `AvroReader.cs` | Reads an Avro schema (`.avsc`). |
| `JsonSchemaConverter.cs` | Converts JSON Schema objects, which OpenAPI and AsyncAPI also use, into types. |
| `OpenApiReader.cs` | Reads the data models of an OpenAPI 3 or Swagger 2 contract: the named schemas, then the ones written inside the requests and responses. |
| `WsdlReader.cs` | Reads the requests and responses of a WSDL file (1.1 or 2.0): the XML schemas it holds, then the messages made of several typed parts (RPC style). |
| `XsdReader.cs` | Reads XML schemas (XSD 1.0) held in one file: an XSD, or the ones of a WSDL. |
