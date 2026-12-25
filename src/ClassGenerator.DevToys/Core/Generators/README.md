# Generators

Code generators, one per target language.

## Files

| File | Role |
| --- | --- |
| `CodeGeneratorFactory.cs` | Creates the generator of a language and holds helpers shared by every generator. |
| `CSharpGenerator.cs` | C# classes. JSON: System.Text.Json, CSV: CsvHelper, XML: XmlSerializer, YAML: YamlDotNet, TOML: Tomlyn, SQL: DataAnnotations (Entity Framework). |
| `GoGenerator.cs` | Go structs with json / xml / csv / yaml / toml tags. |
| `ICodeGenerator.cs` | Writes the classes of a `Schema` (and optionally their parsing code) in one language. |
| `JavaGenerator.cs` | Java 16+ records annotated for Jackson (jackson-databind, jackson-dataformat-csv, -xml, -yaml, -toml), or JPA entities for SQL tables. |
| `JpaEntityWriter.cs` | Writes the JPA entities (Jakarta Persistence 3) of SQL tables: JPA needs classes, not records. |
| `PythonGenerator.cs` | Python 3.9+ dataclasses. |
| `RecursionDetector.cs` | Finds the fields that lead back to their own class without going through a list or a dictionary: Go and Rust need a pointer there. |
| `RustGenerator.cs` | Rust structs deriving serde. |
| `TypeScriptGenerator.cs` | TypeScript interfaces. |
