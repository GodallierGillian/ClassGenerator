# Definitions

Contracts written in their own language, and the tokenizer they share.

## Files

| File | Role |
| --- | --- |
| `AvroIdlReader.cs` | Reads the records and enumerations of an Avro IDL file (`.avdl`), with or without protocol. |
| `DefinitionTokenizer.cs` | Splits a definition file written with braces and `//` comments into tokens: Protocol Buffers, Avro IDL, Thrift and FlatBuffers. |
| `FlatBuffersReader.cs` | Reads the tables, structures and enumerations of a FlatBuffers schema (`.fbs`). |
| `GraphQlReader.cs` | Reads the types, interfaces, inputs and enumerations of a GraphQL schema (SDL). |
| `ProtobufReader.cs` | Reads the messages and enumerations of a Protocol Buffers file (`.proto`), proto2, proto3 or edition. |
| `SqlReader.cs` | Reads the tables of an SQL script: PostgreSQL, MySQL, SQL Server, Oracle and SQLite. |
| `ThriftReader.cs` | Reads the structures, unions, exceptions and enumerations of an Apache Thrift file (`.thrift`). |
| `TokenCursor.cs` | Moves through the tokens of a contract. |
