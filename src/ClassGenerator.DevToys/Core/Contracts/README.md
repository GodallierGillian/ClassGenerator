# Contracts

Readers of contracts and schema definitions.

## Folders

| Folder | Role |
| --- | --- |
| [Definitions](Definitions/README.md) | Contracts written in their own language, and the tokenizer they share. |
| [Schemas](Schemas/README.md) | Contracts written in JSON or XML. |

## Files

| File | Role |
| --- | --- |
| `ContractReader.cs` | Builds a `Schema` from a contract (JSON Schema, OpenAPI, Avro, XSD, SQL, Protocol Buffers…), which declares its types: nothing is inferred from samples. |
| `DataNodeExtensions.cs` | Reads the properties of a contract loaded as a `DataNode` tree. |
| `ScopedNames.cs` | Finds definitions by name from inside a scope, the way packages and namespaces work. |
| `TypeRegistry.cs` | Collects the classes and enumerations described by a contract, under unique names. |
