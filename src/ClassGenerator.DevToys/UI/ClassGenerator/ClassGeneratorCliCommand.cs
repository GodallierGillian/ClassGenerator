using System.ComponentModel.Composition;
using System.Globalization;
using ClassGenerator.Core;
using ClassGenerator.Core.Generators;
using ClassGenerator.Data;
using ClassGenerator.Data.Interfaces;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Constants;
using ClassGenerator.Utils.Exceptions;
using ClassGenerator.Utils.Logging;
using DevToys.Api;
using Microsoft.Extensions.Logging;

namespace ClassGenerator.UI.ClassGenerator;

/// <summary>
/// Command line version of the generator. Examples:
/// <code>
/// devtoys.cli classgen --file users.json --language python --parser
/// cat orders.csv | devtoys.cli cg -l go -o orders.go -i
/// devtoys.cli cg --input "{\"id\": 1}" -l ts --root User
/// </code>
/// The code is written to the standard output (or to <c>--output</c>), errors to the standard error.
/// </summary>
[Export(typeof(ICommandLineTool))]
[Name(AppConstants.CliToolName)]
[CommandName(
    Name = AppConstants.CliCommandName,
    Alias = AppConstants.CliCommandAlias,
    ResourceManagerBaseName = AppConstants.ResourceBaseName,
    DescriptionResourceName = nameof(Strings.Cli_Description))]
internal sealed class ClassGeneratorCliCommand : ICommandLineTool
{
    /// <summary>Gets or sets the source document as text (<c>--input</c>, <c>-i</c>).</summary>
    [CommandLineOption(Name = "input", Alias = "i", DescriptionResourceName = nameof(Strings.Cli_Option_Input))]
    internal string? Input { get; set; }

    /// <summary>Gets or sets the path of the source document (<c>--file</c>, <c>-f</c>).</summary>
    [CommandLineOption(Name = "file", Alias = "f", DescriptionResourceName = nameof(Strings.Cli_Option_File))]
    internal string? File { get; set; }

    /// <summary>Gets or sets the target language (<c>--language</c>, <c>-l</c>): csharp, go, java, python, rust, typescript or an alias.</summary>
    [CommandLineOption(Name = "language", Alias = "l", DescriptionResourceName = nameof(Strings.Cli_Option_Language))]
    internal string Language { get; set; } = "csharp";

    /// <summary>Gets or sets the source format (<c>--format</c>): auto, json, csv or xml.</summary>
    [CommandLineOption(Name = "format", DescriptionResourceName = nameof(Strings.Cli_Option_Format))]
    internal string Format { get; set; } = nameof(InputFormat.Auto);

    /// <summary>Gets or sets the CSV separator (<c>--delimiter</c>, <c>-d</c>): auto, comma, semicolon, tab, pipe or the character itself.</summary>
    [CommandLineOption(Name = "delimiter", Alias = "d", DescriptionResourceName = nameof(Strings.Cli_Option_Delimiter))]
    internal string Delimiter { get; set; } = nameof(CsvDelimiter.Auto);

    /// <summary>Gets or sets the name of the root class (<c>--root</c>, <c>-r</c>).</summary>
    [CommandLineOption(Name = "root", Alias = "r", DescriptionResourceName = nameof(Strings.Cli_Option_Root))]
    internal string? Root { get; set; }

    /// <summary>Gets or sets a value indicating whether the parsing code is generated too (<c>--parser</c>, <c>-p</c>).</summary>
    [CommandLineOption(Name = "parser", Alias = "p", DescriptionResourceName = nameof(Strings.Cli_Option_Parser))]
    internal bool Parser { get; set; }

    /// <summary>Gets or sets the path of the file to write the code to (<c>--output</c>, <c>-o</c>); standard output when omitted.</summary>
    [CommandLineOption(Name = "output", Alias = "o", DescriptionResourceName = nameof(Strings.Cli_Option_Output))]
    internal string? Output { get; set; }

    /// <summary>Gets or sets the file access service; the local file system by default, replaceable in tests.</summary>
    internal IFileStorageService Files { get; set; } = new LocalFileStorageService();

    /// <summary>Gets or sets the reader of the standard input, used when neither --input nor --file is given.</summary>
    internal TextReader StandardInput { get; set; } = Console.In;

    /// <summary>Gets or sets a value indicating whether the standard input is piped (not a terminal).</summary>
    internal bool IsInputRedirected { get; set; } = Console.IsInputRedirected;

    /// <summary>Gets or sets the writer receiving the code; the console by default, replaceable in tests.</summary>
    internal TextWriter StandardOutput { get; set; } = Console.Out;

    /// <summary>Gets or sets the writer receiving errors and notices; the console by default, replaceable in tests.</summary>
    internal TextWriter StandardError { get; set; } = Console.Error;

    /// <summary>
    /// Reads the source document, generates the code and writes it.
    /// </summary>
    /// <param name="logger">DevToys logger.</param>
    /// <param name="cancellationToken">Canceled when the user quits.</param>
    /// <returns>0 on success, 1 when an option or the document is invalid, 2 on unexpected error.</returns>
    public async ValueTask<int> InvokeAsync(ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            GenerationRequest request = await BuildRequestAsync(cancellationToken);
            GenerationResult result = new ClassGeneratorService().Generate(request, cancellationToken);
            logger.LogCodeGenerated(request.Language.ToString(), result.Schema.Classes.Count, request.Input.Length);

            if (string.IsNullOrWhiteSpace(Output))
            {
                await StandardOutput.WriteAsync(result.Code.AsMemory(), cancellationToken);
            }
            else
            {
                await Files.WriteAllTextAsync(Output, result.Code, cancellationToken);
                logger.LogFileWritten(Output);
                await StandardError.WriteLineAsync(Localize(Strings.Cli_FileWritten, Output));
            }

            return 0;
        }
        catch (ClassGeneratorException ex)
        {
            logger.LogInvalidCliInput(ex.Message);
            await StandardError.WriteLineAsync(ex.Message);
            return 1;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogUnexpectedError(ex);
            await StandardError.WriteLineAsync(Localize(Strings.Error_Unexpected, ex.Message));
            return 2;
        }
    }

    /// <summary>
    /// Validates the options and reads the source document into a <see cref="GenerationRequest"/>.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read of the file or standard input.</param>
    /// <returns>The request.</returns>
    /// <exception cref="ClassGeneratorException">An option has an invalid value, or there is no document.</exception>
    internal async Task<GenerationRequest> BuildRequestAsync(CancellationToken cancellationToken)
    {
        if (!CodeGeneratorFactory.TryParseLanguage(Language, out TargetLanguage language))
            throw ClassGeneratorException.Format(Strings.Cli_Error_InvalidValue, Language, "language", CodeGeneratorFactory.LanguageNames());

        return new GenerationRequest
        {
            Input = await ReadInputAsync(cancellationToken),
            Language = language,
            Format = ParseEnum<InputFormat>(Format, "format"),
            CsvDelimiter = ParseDelimiter(Delimiter),
            RootClassName = Root ?? string.Empty,
            IncludeParser = Parser,
        };
    }

    /// <summary>
    /// Gets the document from --input, --file or the piped standard input, in this order.
    /// </summary>
    /// <exception cref="ClassGeneratorException">Both --input and --file are given, or none of the three sources is available.</exception>
    private async Task<string> ReadInputAsync(CancellationToken cancellationToken)
    {
        bool hasInput = !string.IsNullOrEmpty(Input);
        bool hasFile = !string.IsNullOrWhiteSpace(File);
        if (hasInput && hasFile)
            throw new ClassGeneratorException(Strings.Cli_Error_InputAndFile);
        if (hasInput)
            return Input!;
        if (hasFile)
            return await Files.ReadAllTextAsync(File!, cancellationToken);
        if (IsInputRedirected)
            return await StandardInput.ReadToEndAsync(cancellationToken);

        throw new ClassGeneratorException(Strings.Cli_Error_NoInput);
    }

    /// <summary>
    /// Parses the --delimiter option: a name of <see cref="CsvDelimiter"/> or the separator character itself.
    /// </summary>
    /// <exception cref="ClassGeneratorException">The value is neither.</exception>
    private static CsvDelimiter ParseDelimiter(string value) => value switch
    {
        "," => CsvDelimiter.Comma,
        ";" => CsvDelimiter.Semicolon,
        "\t" or "\\t" => CsvDelimiter.Tab,
        "|" => CsvDelimiter.Pipe,
        _ => ParseEnum<CsvDelimiter>(value, "delimiter"),
    };

    /// <summary>
    /// Parses an enum option by name (case insensitive), rejecting numbers and unknown names.
    /// </summary>
    /// <exception cref="ClassGeneratorException">The value is not a name of <typeparamref name="T"/>.</exception>
    private static T ParseEnum<T>(string value, string optionName)
        where T : struct, Enum
    {
        if (Enum.GetNames<T>().FirstOrDefault(n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase)) is string name)
            return Enum.Parse<T>(name);

        throw ClassGeneratorException.Format(
            Strings.Cli_Error_InvalidValue,
            value,
            optionName,
            string.Join(", ", Enum.GetNames<T>().Select(n => n.ToLowerInvariant())));
    }

    /// <summary>
    /// Formats a localized template with the current culture.
    /// </summary>
    private static string Localize(string template, params object[] args)
        => string.Format(CultureInfo.CurrentCulture, template, args);
}
