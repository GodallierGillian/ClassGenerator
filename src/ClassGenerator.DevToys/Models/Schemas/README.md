# Schemas

Classes, fields and types to generate.

## Files

| File | Role |
| --- | --- |
| `ClassModel.cs` | A class (struct, record, interface, dataclass, depending on the language) to generate. |
| `EnumModel.cs` | An enumeration of texts to generate. |
| `FieldModel.cs` | A field (property) of a generated class. |
| `ScalarHint.cs` | How a scalar was written in the source document. |
| `Schema.cs` | Every type to generate and the shape of the document root. |
| `TypeKind.cs` | Kind of a type. |
| `TypeRef.cs` | A type: a primitive, a list or dictionary of something, or a reference to a generated class or enumeration. |
