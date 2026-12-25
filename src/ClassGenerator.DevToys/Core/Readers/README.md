# Readers

Readers of sample documents.

## Files

| File | Role |
| --- | --- |
| `CsvDocumentReader.cs` | Reads a CSV document with a header row into a list of objects (one per data row). |
| `FormatDetector.cs` | Guesses the format of a document and the separator of a CSV document. |
| `JsonDocumentReader.cs` | Reads a JSON document into a `DataNode` tree. |
| `TomlDocumentReader.cs` | Reads a TOML document into a `DataNode` tree. |
| `XmlDocumentReader.cs` | Reads an XML document into a `DataNode` tree: attributes and child elements become entries, repeated child elements become lists, and the text of an element that also has attributes becomes a `XmlTextEntryName` entry. |
| `YamlDocumentReader.cs` | Reads a YAML document into a `DataNode` tree, with the types of the YAML 1.2 core schema ("yes" and dates are text). |
