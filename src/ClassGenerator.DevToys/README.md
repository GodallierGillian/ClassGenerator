# ClassGenerator.DevToys

Extension project. Files are grouped by layer; each folder describes its content.

## Folders

| Folder | Role |
| --- | --- |
| [Assets](Assets/README.md) | Files embedded in the extension. |
| [Core](Core/README.md) | Business logic, independent from the user interface. |
| [Data](Data/README.md) | Access to files, settings, the network and other external resources. |
| [Models](Models/README.md) | Data types exchanged between the layers, without behavior of their own. |
| [Properties](Properties/README.md) | Launch profiles used to debug the extension in DevToys. |
| [Resources](Resources/README.md) | Localized texts: `Strings.resx` (English, default language) and `Strings.fr.resx` (French). Every key must exist in both files, except language-specific overrides. |
| [SmartDetection](SmartDetection/README.md) | Detectors that let DevToys suggest a tool from the clipboard content. |
| [UI](UI/README.md) | User interface (DevToys GUI) and command line. |
| [Utils](Utils/README.md) | Cross-cutting helpers. |

## Files

| File | Role |
| --- | --- |
| `ClassGenerator.DevToys.csproj` | .NET project. |
| `ClassGeneratorResourceAssemblyIdentifier.cs` | MEF entry point that lets DevToys find the assembly holding the extension resources (Resources/Strings.resx and its translations) and the embedded fonts. |
