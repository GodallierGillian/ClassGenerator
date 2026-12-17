using ClassGenerator.Tests.Fakes;
using ClassGenerator.UI.ClassGenerator;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassGenerator.Tests.UI;

/// <summary>
/// Tests of <see cref="ClassGeneratorCliCommand"/>.
/// </summary>
public sealed class ClassGeneratorCliCommandTests
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly InMemoryFileStorageService _files = new();

    /// <summary>
    /// Creates a command whose streams and file system are captured; the standard input is not piped.
    /// </summary>
    private ClassGeneratorCliCommand CreateCommand() => new()
    {
        Files = _files,
        StandardOutput = _output,
        StandardError = _error,
        StandardInput = TextReader.Null,
        IsInputRedirected = false,
    };

    /// <summary>
    /// Runs the command.
    /// </summary>
    private static Task<int> RunAsync(ClassGeneratorCliCommand command)
        => command.InvokeAsync(NullLogger.Instance, CancellationToken.None).AsTask();

    /// <summary>--input and a language alias write the code to the standard output.</summary>
    [Fact]
    public async Task Invoke_InputText_WritesCode()
    {
        ClassGeneratorCliCommand command = CreateCommand();
        command.Input = """{ "id": 1 }""";
        command.Language = "ts";
        command.Root = "User";

        Assert.Equal(0, await RunAsync(command));
        Assert.Contains("export interface User", _output.ToString());
        Assert.Empty(_error.ToString());
    }

    /// <summary>--file reads the document and --output writes the code to a file.</summary>
    [Fact]
    public async Task Invoke_FileAndOutput_UsesFileStorage()
    {
        _files.Files["data.csv"] = "id;name\n1;Ada\n";
        ClassGeneratorCliCommand command = CreateCommand();
        command.File = "data.csv";
        command.Language = "python";
        command.Parser = true;
        command.Output = "out/models.py";

        Assert.Equal(0, await RunAsync(command));
        Assert.Contains("def load_record(path: str)", _files.Files["out/models.py"]);
        Assert.Contains("delimiter=\";\"", _files.Files["out/models.py"]);
        Assert.Empty(_output.ToString());
        Assert.Contains("out/models.py", _error.ToString());
    }

    /// <summary>The document is read from the standard input when it is piped.</summary>
    [Fact]
    public async Task Invoke_PipedInput_ReadsStandardInput()
    {
        ClassGeneratorCliCommand command = CreateCommand();
        command.IsInputRedirected = true;
        command.StandardInput = new StringReader("<item id=\"1\"/>");
        command.Language = "go";

        Assert.Equal(0, await RunAsync(command));
        Assert.Contains("type Item struct", _output.ToString());
    }

    /// <summary>Invalid options or documents return exit code 1 and an error message.</summary>
    [Theory]
    [InlineData("language", "cobol")]
    [InlineData("format", "yaml")]
    [InlineData("delimiter", "#")]
    [InlineData("input", "{ broken")]
    public async Task Invoke_InvalidValue_ReturnsOne(string option, string value)
    {
        ClassGeneratorCliCommand command = CreateCommand();
        command.Input = """{ "id": 1 }""";
        switch (option)
        {
            case "language": command.Language = value; break;
            case "format": command.Format = value; break;
            case "delimiter": command.Delimiter = value; break;
            default: command.Input = value; break;
        }

        Assert.Equal(1, await RunAsync(command));
        Assert.NotEmpty(_error.ToString());
        Assert.Empty(_output.ToString());
    }

    /// <summary>Without any document source, the command fails.</summary>
    [Fact]
    public async Task Invoke_NoInput_ReturnsOne()
        => Assert.Equal(1, await RunAsync(CreateCommand()));

    /// <summary>--input and --file cannot be combined.</summary>
    [Fact]
    public async Task Invoke_InputAndFile_ReturnsOne()
    {
        ClassGeneratorCliCommand command = CreateCommand();
        command.Input = "{}";
        command.File = "a.json";

        Assert.Equal(1, await RunAsync(command));
    }
}
