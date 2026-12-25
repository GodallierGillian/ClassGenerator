# Core

Business logic, independent from the user interface.

## Folders

| Folder | Role |
| --- | --- |
| [Contracts](Contracts/README.md) | Readers of contracts and schema definitions. |
| [Generators](Generators/README.md) | Code generators, one per target language. |
| [Inference](Inference/README.md) | Schema inference from a sample document. |
| [Readers](Readers/README.md) | Readers of sample documents. |

## Files

| File | Role |
| --- | --- |
| `ClassGeneratorService.cs` | Entry point of the business logic, shared by the GUI and the CLI: reads a JSON, CSV, XML, YAML or TOML document, infers its classes and writes them (and optionally their parsing code) in the target language. |
| `CodeWriter.cs` | Small fluent helper that writes indented source code with '\n' line endings. |
| `Naming.cs` | Turns arbitrary source names ("first name", "user-ID", "2fa", "XMLHttpRequest") into identifiers. |
