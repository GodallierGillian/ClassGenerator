using System.Text;
using ClassGenerator.Data.Interfaces;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Data;

/// <summary>
/// <see cref="IFileStorageService"/> on the local file system (<see cref="System.IO"/>).
/// I/O errors are turned into localized <see cref="ClassGeneratorException"/> messages.
/// </summary>
internal sealed class LocalFileStorageService : IFileStorageService
{
    /// <summary>UTF-8 without byte order mark: what compilers and linters expect for source files.</summary>
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <inheritdoc/>
    public bool FileExists(string path) => File.Exists(path);

    /// <inheritdoc/>
    public async Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            throw ClassGeneratorException.Format(Strings.Error_FileNotFound, path);

        try
        {
            return await File.ReadAllTextAsync(path, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ClassGeneratorException(string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.Error_FileRead, path, ex.Message), ex);
        }
    }

    /// <inheritdoc/>
    public async Task WriteAllTextAsync(string path, string content, CancellationToken cancellationToken)
    {
        try
        {
            string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            await File.WriteAllTextAsync(path, content, Utf8NoBom, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ClassGeneratorException(string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.Error_FileWrite, path, ex.Message), ex);
        }
    }
}
