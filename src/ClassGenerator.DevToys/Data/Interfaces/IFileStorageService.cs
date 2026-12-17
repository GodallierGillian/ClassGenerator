namespace ClassGenerator.Data.Interfaces;

/// <summary>
/// Reads and writes the text files used by the extension (source documents, generated code).
/// Abstracted so that the command line tool can be unit tested without touching the disk.
/// </summary>
internal interface IFileStorageService
{
    /// <summary>
    /// Tells whether a file exists.
    /// </summary>
    /// <param name="path">Absolute or relative path.</param>
    /// <returns><c>true</c> when the file exists.</returns>
    bool FileExists(string path);

    /// <summary>
    /// Reads a whole text file. The encoding is detected from the byte order mark (UTF-8 by default).
    /// </summary>
    /// <param name="path">Absolute or relative path.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The file content.</returns>
    /// <exception cref="Utils.Exceptions.ClassGeneratorException">The file does not exist or cannot be read.</exception>
    Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Writes a text file in UTF-8 without byte order mark, creating its folder if needed and
    /// replacing any existing file.
    /// </summary>
    /// <param name="path">Absolute or relative path.</param>
    /// <param name="content">Text to write.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task completed when the file is written.</returns>
    /// <exception cref="Utils.Exceptions.ClassGeneratorException">The file cannot be written.</exception>
    Task WriteAllTextAsync(string path, string content, CancellationToken cancellationToken);
}
