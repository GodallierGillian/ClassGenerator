using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Models.Generation;

/// <summary>
/// Generated code and what was inferred from the source document.
/// </summary>
/// <param name="Code">The generated source code.</param>
/// <param name="EditorLanguage">Language id understood by the DevToys code editor (Monaco), e.g. "csharp".</param>
/// <param name="FileExtension">Usual file extension of the language, with the dot, e.g. ".cs".</param>
/// <param name="Schema">The inferred schema, including the resolved format.</param>
public sealed record GenerationResult(string Code, string EditorLanguage, string FileExtension, Schema Schema);
