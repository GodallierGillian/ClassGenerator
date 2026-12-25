using System.ComponentModel.Composition;
using System.Globalization;
using ClassGenerator.Core;
using ClassGenerator.Core.Contracts;
using ClassGenerator.Core.Contracts.Definitions;
using ClassGenerator.Core.Generators;
using ClassGenerator.Core.Readers;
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
using static DevToys.Api.GUI;
using Icons = ClassGenerator.Utils.Constants.AppConstants.Icons;
using Keys = ClassGenerator.Utils.Constants.AppConstants.SettingKeys;

namespace ClassGenerator.UI.ClassGenerator;

/// <summary>
/// Graphical tool: paste a document (JSON, CSV, XML, YAML, TOML) or a contract (OpenAPI, XSD, SQL, Protocol Buffers…) on the left, get the matching classes
/// (and optionally their parsing code) in C#, Go, Java, Python, Rust or TypeScript on the right.
/// </summary>
[Export(typeof(IGuiTool))]
[Name(AppConstants.GuiToolName)]
[ToolDisplayInformation(
    IconFontName = Icons.Font,
    IconGlyph = Icons.Code,
    GroupName = PredefinedCommonToolGroupNames.Generators,
    ResourceManagerAssemblyIdentifier = AppConstants.ResourceAssemblyIdentifierName,
    ResourceManagerBaseName = AppConstants.ResourceBaseName,
    ShortDisplayTitleResourceName = nameof(Strings.ShortDisplayTitle),
    LongDisplayTitleResourceName = nameof(Strings.LongDisplayTitle),
    DescriptionResourceName = nameof(Strings.Description),
    AccessibleNameResourceName = nameof(Strings.AccessibleName),
    SearchKeywordsResourceName = nameof(Strings.SearchKeywords))]
[AcceptedDataTypeName(PredefinedCommonDataTypeNames.Json)]
[AcceptedDataTypeName(PredefinedCommonDataTypeNames.JsonArray)]
[AcceptedDataTypeName(PredefinedCommonDataTypeNames.Xml)]
[AcceptedDataTypeName(AppConstants.CsvDataType)]
internal sealed class ClassGeneratorGuiTool : IGuiTool, IDisposable
{
    // ---------------------------------------------------------------- Persisted settings

    private static readonly SettingDefinition<TargetLanguage> LanguageSetting = EnumSetting(Keys.Language, TargetLanguage.CSharp);
    private static readonly SettingDefinition<InputFormat> FormatSetting = EnumSetting(Keys.InputFormat, InputFormat.Auto);
    private static readonly SettingDefinition<CsvDelimiter> DelimiterSetting = EnumSetting(Keys.CsvDelimiter, CsvDelimiter.Auto);
    private static readonly SettingDefinition<string> RootClassNameSetting = new(name: Keys.RootClassName, defaultValue: string.Empty);
    private static readonly SettingDefinition<bool> IncludeParserSetting = new(name: Keys.IncludeParser, defaultValue: true);

    /// <summary>Rows of the grid of each pane.</summary>
    private enum PaneRow
    {
        /// <summary>Content sized to fit: options (left) or error bar (right).</summary>
        Header,

        /// <summary>Editor taking all the remaining height.</summary>
        Editor,
    }

    /// <summary>Columns of the grid of each pane.</summary>
    private enum PaneColumn
    {
        /// <summary>The only column, stretched to the pane width.</summary>
        Stretch,
    }

    // ---------------------------------------------------------------- Services and controls

    private readonly ISettingsProvider _settings;
    private readonly ILogger _logger;
    private readonly ClassGeneratorService _service = new();
    private readonly object _generationLock = new();

    private readonly IUIMultiLineTextInput _input = MultiLineTextInput("cg-input");
    private readonly IUIMultiLineTextInput _output = MultiLineTextInput("cg-output");
    private readonly IUISingleLineTextInput _rootNameInput = SingleLineTextInput("cg-root-name");
    private readonly IUIInfoBar _errorBar = InfoBar("cg-error");

    private UIToolView? _view;
    private string? _pendingInput;
    private CancellationTokenSource? _generationCts;

    /// <summary>
    /// Initializes a new instance of the <see cref="ClassGeneratorGuiTool"/> class. Called by MEF.
    /// </summary>
    /// <param name="settings">DevToys settings, used to remember the options.</param>
    [ImportingConstructor]
    public ClassGeneratorGuiTool(ISettingsProvider settings)
    {
        _settings = settings;
        _logger = this.Log();
    }

    /// <summary>
    /// Gets the tool view, built on first access.
    /// </summary>
    public UIToolView View => _view ??= BuildView();

    /// <summary>
    /// Receives a JSON, XML or CSV document detected in the clipboard and loads it as the input.
    /// </summary>
    /// <param name="dataTypeName">Detected data type name.</param>
    /// <param name="parsedData">The document text.</param>
    public void OnDataReceived(string dataTypeName, object? parsedData)
    {
        if (parsedData is not string text)
            return;

        _logger.LogDataReceived(dataTypeName);
        if (_view is null)
            _pendingInput = text; // Applied once the view exists.
        else
            _input.Text(text);
    }

    /// <summary>
    /// Cancels the pending generation.
    /// </summary>
    public void Dispose()
    {
        lock (_generationLock)
        {
            _generationCts?.Cancel();
            _generationCts?.Dispose();
            _generationCts = null;
        }
    }

    // ---------------------------------------------------------------- View construction

    /// <summary>
    /// Builds the whole tool view: a split pane with the options and the source document on the left,
    /// and the generated code, using the full height, on the right.
    /// </summary>
    private UIToolView BuildView()
    {
        _input
            .Title(Strings.Input_Title)
            .Language("json")
            .OnTextChanged(_ => ScheduleGeneration(debounce: true));

        _output
            .Title(Strings.Output_Title)
            .ReadOnly()
            .Extendable();

        _errorBar
            .Error()
            .NonClosable()
            .Title(Strings.Error_Title);

        _rootNameInput
            .HideCommandBar()
            .Text(_settings.GetSetting(RootClassNameSetting))
            .OnTextChanged(OnRootNameChanged);

        _output.Language(CodeGeneratorFactory.Create(_settings.GetSetting(LanguageSetting)).EditorLanguage);

        if (_pendingInput is not null)
        {
            _input.Text(_pendingInput); // Triggers the first generation.
            _pendingInput = null;
        }

        return new UIToolView(
            isScrollable: false,
            SplitGrid()
                .Vertical()
                .WithLeftPaneChild(Pane(BuildSettings(), _input))
                .WithRightPaneChild(Pane(_errorBar, _output)));
    }

    /// <summary>
    /// Builds one side of the split pane: a header sized to its content above an editor that fills
    /// the remaining height (a stack would size the editor to its content, making it tiny).
    /// </summary>
    /// <param name="header">Options or error bar.</param>
    /// <param name="editor">Input or output editor.</param>
    /// <returns>The pane content.</returns>
    private static IUIElement Pane(IUIElement header, IUIElement editor)
        => Grid()
            .RowLargeSpacing()
            .Rows(
                (PaneRow.Header, UIGridLength.Auto),
                (PaneRow.Editor, new UIGridLength(1, UIGridUnitType.Fraction)))
            .Columns(
                (PaneColumn.Stretch, new UIGridLength(1, UIGridUnitType.Fraction)))
            .Cells(
                Cell(PaneRow.Header, PaneColumn.Stretch, header),
                Cell(PaneRow.Editor, PaneColumn.Stretch, editor));

    /// <summary>
    /// Builds the options: target language and parsing code first, the input options in a collapsible group.
    /// </summary>
    private IUIElement BuildSettings()
        => Stack()
            .Vertical()
            .WithChildren(
                Label().Style(UILabelStyle.Subtitle).Text(Strings.Configuration_Title),
                Setting("cg-language")
                    .Title(Strings.Language_Title)
                    .Description(Strings.Language_Description)
                    .Handle(
                        _settings,
                        LanguageSetting,
                        OnLanguageChanged,
                        Enum.GetValues<TargetLanguage>().Select(l => Item(LanguageDisplayName(l), l)).ToArray()),
                Setting("cg-parser")
                    .Title(Strings.Parser_Title)
                    .Description(Strings.Parser_Description)
                    .Handle(_settings, IncludeParserSetting, _ => ScheduleGeneration(debounce: false)),
                SettingGroup("cg-input-options")
                    .Title(Strings.InputOptions_Title)
                    .Description(Strings.InputOptions_Description)
                    .WithSettings(
                        Setting("cg-format")
                            .Title(Strings.Format_Title)
                            .Handle(
                                _settings,
                                FormatSetting,
                                _ => ScheduleGeneration(debounce: false),
                                Item(Strings.Format_Auto, InputFormat.Auto),
                                Item("JSON", InputFormat.Json),
                                Item("CSV", InputFormat.Csv),
                                Item("XML", InputFormat.Xml),
                                Item("YAML", InputFormat.Yaml),
                                Item("TOML", InputFormat.Toml),
                                Item("JSON Schema", InputFormat.JsonSchema),
                                Item("OpenAPI / Swagger", InputFormat.OpenApi),
                                Item("AsyncAPI", InputFormat.AsyncApi),
                                Item("Avro (.avsc)", InputFormat.Avro),
                                Item("XSD", InputFormat.Xsd),
                                Item("GraphQL", InputFormat.GraphQl),
                                Item("SQL (CREATE TABLE)", InputFormat.Sql),
                                Item("WSDL", InputFormat.Wsdl),
                                Item("Protocol Buffers (.proto)", InputFormat.Protobuf),
                                Item("Avro IDL (.avdl)", InputFormat.AvroIdl),
                                Item("Thrift", InputFormat.Thrift),
                                Item("FlatBuffers (.fbs)", InputFormat.FlatBuffers)),
                        Setting("cg-delimiter")
                            .Title(Strings.Delimiter_Title)
                            .Description(Strings.Delimiter_Description)
                            .Handle(
                                _settings,
                                DelimiterSetting,
                                _ => ScheduleGeneration(debounce: false),
                                Item(Strings.Delimiter_Auto, CsvDelimiter.Auto),
                                Item(Strings.Delimiter_Comma, CsvDelimiter.Comma),
                                Item(Strings.Delimiter_Semicolon, CsvDelimiter.Semicolon),
                                Item(Strings.Delimiter_Tab, CsvDelimiter.Tab),
                                Item(Strings.Delimiter_Pipe, CsvDelimiter.Pipe)),
                        Setting("cg-root")
                            .Title(Strings.RootName_Title)
                            .Description(Strings.RootName_Description)
                            .InteractiveElement(_rootNameInput)));

    // ---------------------------------------------------------------- Event handlers

    /// <summary>
    /// Switches the syntax highlighting of the output and regenerates the code.
    /// </summary>
    private void OnLanguageChanged(TargetLanguage language)
    {
        _output.Language(CodeGeneratorFactory.Create(language).EditorLanguage);
        ScheduleGeneration(debounce: false);
    }

    /// <summary>
    /// Remembers the root class name and regenerates the code.
    /// </summary>
    private void OnRootNameChanged(string name)
    {
        _settings.SetSetting(RootClassNameSetting, name.Trim());
        ScheduleGeneration(debounce: true);
    }

    // ---------------------------------------------------------------- Generation

    /// <summary>
    /// Starts a new generation in the background and cancels the previous one. While typing, the
    /// generation waits for <see cref="AppConstants.GenerationDebounce"/> so that large documents do
    /// not get parsed on every keystroke.
    /// </summary>
    /// <param name="debounce">Whether to wait for the user to stop typing.</param>
    private void ScheduleGeneration(bool debounce)
    {
        CancellationToken token;
        lock (_generationLock)
        {
            _generationCts?.Cancel();
            _generationCts?.Dispose();
            _generationCts = new CancellationTokenSource();
            token = _generationCts.Token;
        }

        GenerationRequest request = BuildRequest();
        _ = Task.Run(() => GenerateAsync(request, debounce, token), CancellationToken.None);
    }

    /// <summary>
    /// Reads the current input and options into a request.
    /// </summary>
    private GenerationRequest BuildRequest()
        => new()
        {
            Input = _input.Text,
            Language = _settings.GetSetting(LanguageSetting),
            Format = _settings.GetSetting(FormatSetting),
            CsvDelimiter = _settings.GetSetting(DelimiterSetting),
            RootClassName = _settings.GetSetting(RootClassNameSetting),
            IncludeParser = _settings.GetSetting(IncludeParserSetting),
        };

    /// <summary>
    /// Generates the code and shows it, or shows why the document cannot be converted.
    /// Results of a generation that has been superseded are dropped.
    /// </summary>
    private async Task GenerateAsync(GenerationRequest request, bool debounce, CancellationToken token)
    {
        try
        {
            if (debounce)
                await Task.Delay(AppConstants.GenerationDebounce, token);

            if (string.IsNullOrWhiteSpace(request.Input))
            {
                ShowResult(string.Empty, Strings.Output_Title, token);
                return;
            }

            UpdateInputHighlighting(request);
            GenerationResult result = _service.Generate(request, token);
            string title = string.Format(
                CultureInfo.CurrentCulture,
                Strings.Output_TitleWithDetails,
                LanguageDisplayName(request.Language),
                result.Schema.Classes.Count,
                CodeGeneratorFactory.FormatName(result.Schema.Source));

            ShowResult(result.Code, title, token);
            _logger.LogCodeGenerated(request.Language.ToString(), result.Schema.Classes.Count, request.Input.Length);
        }
        catch (OperationCanceledException)
        {
            // A newer generation replaced this one.
        }
        catch (ClassGeneratorException ex)
        {
            _logger.LogInvalidInput(ex.Message);
            ShowError(ex.Message, token);
        }
        catch (Exception ex)
        {
            _logger.LogUnexpectedError(ex);
            ShowError(string.Format(CultureInfo.CurrentCulture, Strings.Error_Unexpected, ex.Message), token);
        }
    }

    /// <summary>
    /// Colors the input editor according to the (detected) format of the document.
    /// </summary>
    private void UpdateInputHighlighting(GenerationRequest request)
    {
        // The other contracts are written in JSON, YAML or XML.
        bool detect = ContractReader.IsContract(request.Format) && !ContractReader.HasOwnLanguage(request.Format);
        InputFormat format = detect ? InputFormat.Auto : request.Format;
        _input.Language(FormatDetector.Resolve(format, request.Input) switch
        {
            InputFormat.Json => "json",
            InputFormat.Xml => "xml",
            InputFormat.Yaml => "yaml",
            InputFormat.GraphQl => "graphql",
            InputFormat.Sql => "sql",
            InputFormat.Protobuf => "proto",
            InputFormat.Toml => "ini", // The editor has no TOML highlighting.
            _ => "plaintext",
        });
    }

    /// <summary>
    /// Shows generated code, unless the generation has been superseded.
    /// </summary>
    private void ShowResult(string code, string title, CancellationToken token)
    {
        if (token.IsCancellationRequested)
            return;

        _errorBar.Close();
        _output.Title(title).Text(code);
    }

    /// <summary>
    /// Shows an error and clears the output, unless the generation has been superseded.
    /// </summary>
    private void ShowError(string message, CancellationToken token)
    {
        if (token.IsCancellationRequested)
            return;

        _output.Title(Strings.Output_Title).Text(string.Empty);
        _errorBar.Description(message).Open();
    }

    // ---------------------------------------------------------------- Helpers

    /// <summary>
    /// Gets the name of a language as shown to the user (not translated: these are product names).
    /// </summary>
    /// <param name="language">A language.</param>
    /// <returns>e.g. "C#".</returns>
    internal static string LanguageDisplayName(TargetLanguage language)
        => CodeGeneratorFactory.Create(language).DisplayName;

    /// <summary>
    /// Creates a setting that persists an enum value by name, so that reordering the enum does not
    /// change saved values.
    /// </summary>
    private static SettingDefinition<T> EnumSetting<T>(string name, T defaultValue)
        where T : struct, Enum
        => new(
            name: name,
            defaultValue: defaultValue,
            serialize: v => v.ToString(),
            deserialize: s => Enum.TryParse(s, out T v) ? v : defaultValue);
}
