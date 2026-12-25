namespace ClassGenerator.Models.Generation;

/// <summary>
/// Options given to a code generator.
/// </summary>
/// <param name="IncludeParser">Whether to also generate the code that reads a document into the classes.</param>
public sealed record GeneratorOptions(bool IncludeParser);
