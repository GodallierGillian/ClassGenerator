namespace ClassGenerator.Models.Schemas;

/// <summary>
/// An enumeration of texts to generate.
/// </summary>
/// <param name="Name">Type name, PascalCase and unique in the schema.</param>
/// <param name="Values">The texts, as written in the documents, without duplicates.</param>
public sealed record EnumModel(string Name, IReadOnlyList<string> Values);
