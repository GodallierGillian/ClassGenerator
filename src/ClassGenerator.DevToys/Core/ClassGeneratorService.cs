using ClassGenerator.Core.Generators;
using ClassGenerator.Core.Inference;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Constants;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core;

/// <summary>
/// Entry point of the business logic, shared by the GUI and the CLI: reads a JSON, CSV, XML, YAML or TOML
/// document, infers its classes and writes them (and optionally their parsing code) in the target language.
/// </summary>
internal sealed class ClassGeneratorService
{
    /// <summary>
    /// Generates the code for a request.
    /// </summary>
    /// <param name="request">Source document and options.</param>
    /// <param name="cancellationToken">Checked before the (possibly long) generation step.</param>
    /// <returns>The generated code and the inferred schema.</returns>
    /// <exception cref="ClassGeneratorException">The document is empty, too large, invalid or has nothing to infer.</exception>
    public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Input.Length > AppConstants.MaxInputLength)
            throw ClassGeneratorException.Format(Strings.Error_InputTooLarge, request.Input.Length, AppConstants.MaxInputLength);

        Schema schema = SchemaInferrer.Infer(request.Input, request.Format, request.CsvDelimiter, request.RootClassName);
        cancellationToken.ThrowIfCancellationRequested();

        ICodeGenerator generator = CodeGeneratorFactory.Create(request.Language);
        string code = generator.Generate(schema, new GeneratorOptions(request.IncludeParser));
        return new GenerationResult(code, generator.EditorLanguage, generator.FileExtension, schema);
    }
}
