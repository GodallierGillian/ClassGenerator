using ClassGenerator.Data;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Data;

/// <summary>
/// Tests of <see cref="LocalFileStorageService"/>, on a temporary folder deleted after each test.
/// </summary>
public sealed class LocalFileStorageServiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ClassGeneratorTests", Guid.NewGuid().ToString("N"));
    private readonly LocalFileStorageService _storage = new();

    /// <summary>
    /// Deletes the temporary folder.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Written text is read back unchanged, and missing folders are created.</summary>
    [Fact]
    public async Task WriteThenRead_RoundTrips()
    {
        string path = Path.Combine(_folder, "sub", "model.cs");

        await _storage.WriteAllTextAsync(path, "class A { } // é", CancellationToken.None);

        Assert.True(_storage.FileExists(path));
        Assert.Equal("class A { } // é", await _storage.ReadAllTextAsync(path, CancellationToken.None));
    }

    /// <summary>Generated files are written without byte order mark.</summary>
    [Fact]
    public async Task Write_HasNoByteOrderMark()
    {
        string path = Path.Combine(_folder, "a.txt");

        await _storage.WriteAllTextAsync(path, "x", CancellationToken.None);

        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(new[] { (byte)'x' }, bytes);
    }

    /// <summary>Reading a missing file gives a business error naming the file.</summary>
    [Fact]
    public async Task Read_MissingFile_Throws()
    {
        string path = Path.Combine(_folder, "missing.json");

        ClassGeneratorException ex = await Assert.ThrowsAsync<ClassGeneratorException>(
            () => _storage.ReadAllTextAsync(path, CancellationToken.None));
        Assert.Contains(path, ex.Message);
    }
}
