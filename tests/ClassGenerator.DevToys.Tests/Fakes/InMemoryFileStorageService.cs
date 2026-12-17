using ClassGenerator.Data.Interfaces;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Fakes;

/// <summary>
/// In-memory <see cref="IFileStorageService"/> used to test the command line tool without touching the disk.
/// </summary>
internal sealed class InMemoryFileStorageService : IFileStorageService
{
    /// <summary>Gets the files, by path.</summary>
    public Dictionary<string, string> Files { get; } = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public bool FileExists(string path) => Files.ContainsKey(path);

    /// <inheritdoc/>
    public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken)
        => Files.TryGetValue(path, out string? content)
            ? Task.FromResult(content)
            : throw new ClassGeneratorException($"File not found: {path}");

    /// <inheritdoc/>
    public Task WriteAllTextAsync(string path, string content, CancellationToken cancellationToken)
    {
        Files[path] = content;
        return Task.CompletedTask;
    }
}
