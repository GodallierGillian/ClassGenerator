using Microsoft.Extensions.Logging;

namespace ClassGenerator.Utils.Logging;

/// <summary>
/// High-performance logging wrappers (<see cref="LoggerMessage.Define(LogLevel, EventId, string)"/>) used by the extension.
/// Log messages are technical and therefore not localized.
/// </summary>
internal static class LoggerExtensions
{
    private static readonly Action<ILogger, string, int, int, Exception?> CodeGenerated
        = LoggerMessage.Define<string, int, int>(
            LogLevel.Debug,
            new EventId(1, nameof(CodeGenerated)),
            "Generated {Language} code: {ClassCount} class(es) from {InputLength} characters.");

    private static readonly Action<ILogger, string, Exception?> InvalidInput
        = LoggerMessage.Define<string>(LogLevel.Debug, new EventId(2, nameof(InvalidInput)), "Input rejected: {Reason}");

    private static readonly Action<ILogger, string, Exception?> InvalidCliInput
        = LoggerMessage.Define<string>(LogLevel.Warning, new EventId(3, nameof(InvalidCliInput)), "Invalid command line input: {Reason}");

    private static readonly Action<ILogger, string, Exception?> FileWritten
        = LoggerMessage.Define<string>(LogLevel.Information, new EventId(4, nameof(FileWritten)), "Generated code written to '{Path}'.");

    private static readonly Action<ILogger, string, Exception?> DataReceived
        = LoggerMessage.Define<string>(LogLevel.Debug, new EventId(5, nameof(DataReceived)), "Data of type '{DataType}' received from smart detection.");

    private static readonly Action<ILogger, Exception?> UnexpectedError
        = LoggerMessage.Define(LogLevel.Error, new EventId(6, nameof(UnexpectedError)), "Unexpected error in the class generator.");

    /// <summary>Logs a successful generation.</summary>
    /// <param name="logger">Target logger.</param>
    /// <param name="language">Target language.</param>
    /// <param name="classCount">Number of generated classes.</param>
    /// <param name="inputLength">Length of the source document.</param>
    public static void LogCodeGenerated(this ILogger logger, string language, int classCount, int inputLength)
        => CodeGenerated(logger, language, classCount, inputLength, null);

    /// <summary>Logs that the source document could not be turned into classes (an expected, user-facing error).</summary>
    /// <param name="logger">Target logger.</param>
    /// <param name="reason">Why the input was rejected.</param>
    public static void LogInvalidInput(this ILogger logger, string reason) => InvalidInput(logger, reason, null);

    /// <summary>Logs an invalid command line option value or source document.</summary>
    /// <param name="logger">Target logger.</param>
    /// <param name="reason">Why the input was rejected.</param>
    public static void LogInvalidCliInput(this ILogger logger, string reason) => InvalidCliInput(logger, reason, null);

    /// <summary>Logs that the generated code has been written to a file.</summary>
    /// <param name="logger">Target logger.</param>
    /// <param name="path">Path of the file.</param>
    public static void LogFileWritten(this ILogger logger, string path) => FileWritten(logger, path, null);

    /// <summary>Logs that the tool received data from the DevToys smart detection.</summary>
    /// <param name="logger">Target logger.</param>
    /// <param name="dataType">Detected data type name.</param>
    public static void LogDataReceived(this ILogger logger, string dataType) => DataReceived(logger, dataType, null);

    /// <summary>Logs an unexpected error.</summary>
    /// <param name="logger">Target logger.</param>
    /// <param name="exception">The error.</param>
    public static void LogUnexpectedError(this ILogger logger, Exception exception) => UnexpectedError(logger, exception);
}
