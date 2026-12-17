using System.Globalization;

namespace ClassGenerator.Utils.Exceptions;

/// <summary>
/// Business error raised by the extension: invalid source document, nothing to infer, invalid option value…
/// Its message is already localized and can be shown to the user as is.
/// </summary>
internal sealed class ClassGeneratorException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ClassGeneratorException"/> class.
    /// </summary>
    /// <param name="message">Localized message shown to the user.</param>
    public ClassGeneratorException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ClassGeneratorException"/> class.
    /// </summary>
    /// <param name="message">Localized message shown to the user.</param>
    /// <param name="innerException">The exception that caused this error.</param>
    public ClassGeneratorException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Creates an exception whose message is a localized template formatted with the current UI culture.
    /// </summary>
    /// <param name="template">Localized composite format string, e.g. <c>Strings.Error_InvalidJson</c>.</param>
    /// <param name="args">Values of the placeholders.</param>
    /// <returns>The exception, ready to be thrown.</returns>
    public static ClassGeneratorException Format(string template, params object[] args)
        => new(string.Format(CultureInfo.CurrentCulture, template, args));
}
