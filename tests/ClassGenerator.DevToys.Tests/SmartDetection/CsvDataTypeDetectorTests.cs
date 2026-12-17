using ClassGenerator.SmartDetection;
using DevToys.Api;

namespace ClassGenerator.Tests.SmartDetection;

/// <summary>
/// Tests of <see cref="CsvDataTypeDetector"/>.
/// </summary>
public sealed class CsvDataTypeDetectorTests
{
    /// <summary>Tables with a header and consistent rows are detected.</summary>
    [Theory]
    [InlineData("id,name\n1,Ada\n2,Bob")]
    [InlineData("id;name;city\n1;Ada;\"Paris; FR\"\n")]
    [InlineData("a\tb\n1\t2")]
    public void LooksLikeCsv_Tables_ReturnsTrue(string text)
        => Assert.True(CsvDataTypeDetector.LooksLikeCsv(text));

    /// <summary>Prose, single columns, ragged rows, JSON and XML are not CSV.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Hello, world.\nHow are you, today, my friend?")]
    [InlineData("single\ncolumn")]
    [InlineData("a,b\n1,2,3")]
    [InlineData("a,b")]
    [InlineData("{\"a\": 1}")]
    [InlineData("<a>1,2</a>")]
    public void LooksLikeCsv_OtherTexts_ReturnsFalse(string? text)
        => Assert.False(CsvDataTypeDetector.LooksLikeCsv(text));

    /// <summary>The detector reads the text found by the base text detector and returns it.</summary>
    [Fact]
    public async Task TryDetectDataAsync_UsesBaseDetectorText()
    {
        const string csv = "a,b\n1,2";
        DataDetectionResult result = await new CsvDataTypeDetector()
            .TryDetectDataAsync(new object(), new DataDetectionResult(true, csv), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(csv, result.Data);
    }
}
