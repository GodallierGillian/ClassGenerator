using ClassGenerator.Models;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Core.Generators;

/// <summary>
/// Writes the classes of a <see cref="Schema"/> (and optionally their parsing code) in one language.
/// </summary>
internal interface ICodeGenerator
{
    /// <summary>Gets the language shown to the user, e.g. "C#".</summary>
    string DisplayName { get; }

    /// <summary>Gets the language id used by the DevToys code editor (Monaco), e.g. "csharp".</summary>
    string EditorLanguage { get; }

    /// <summary>Gets the usual file extension, with the dot, e.g. ".cs".</summary>
    string FileExtension { get; }

    /// <summary>
    /// Generates the source code.
    /// </summary>
    /// <param name="schema">Inferred classes.</param>
    /// <param name="options">Generation options.</param>
    /// <returns>The source code, ending with a line break.</returns>
    string Generate(Schema schema, GeneratorOptions options);
}
