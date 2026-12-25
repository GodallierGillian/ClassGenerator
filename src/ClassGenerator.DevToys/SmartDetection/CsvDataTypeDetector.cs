using System.ComponentModel.Composition;
using ClassGenerator.Core.Readers;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Utils.Constants;
using DevToys.Api;

namespace ClassGenerator.SmartDetection;

/// <summary>
/// Smart detection: recognizes a CSV table with a header row in the clipboard, so that DevToys
/// suggests the class generator. JSON and XML are already detected by DevToys itself.
/// </summary>
[Export(typeof(IDataTypeDetector))]
[DataTypeName(AppConstants.CsvDataType, baseName: PredefinedCommonDataTypeNames.Text)]
internal sealed class CsvDataTypeDetector : IDataTypeDetector
{
    /// <summary>Number of rows checked: enough to be confident, small enough to stay instant.</summary>
    private const int SampledRows = 20;

    /// <summary>Longest text examined; the clipboard can hold huge texts.</summary>
    private const int MaxSampleLength = 64 * 1024;

    /// <summary>
    /// Checks whether the text found by the base "text" detector looks like a CSV table.
    /// </summary>
    /// <param name="data">Raw clipboard data.</param>
    /// <param name="resultFromBaseDetector">Result of the text detector, holding the clipboard text.</param>
    /// <param name="cancellationToken">Canceled when detection takes too long.</param>
    /// <returns>A successful result carrying the CSV text, or <see cref="DataDetectionResult.Unsuccessful"/>.</returns>
    public ValueTask<DataDetectionResult> TryDetectDataAsync(
        object data,
        DataDetectionResult? resultFromBaseDetector,
        CancellationToken cancellationToken)
    {
        string? text = resultFromBaseDetector?.Data as string ?? data as string;
        if (!cancellationToken.IsCancellationRequested && LooksLikeCsv(text))
            return ValueTask.FromResult(new DataDetectionResult(Success: true, Data: text));

        return ValueTask.FromResult(DataDetectionResult.Unsuccessful);
    }

    /// <summary>
    /// Heuristic: at least a header and one data row, at least two columns, every sampled row
    /// having as many cells as the header, and no header cell that is empty or looks like a sentence.
    /// </summary>
    /// <param name="text">Candidate text.</param>
    /// <returns><c>true</c> when the text is very likely a CSV table.</returns>
    internal static bool LooksLikeCsv(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || FormatDetector.DetectFormat(text) != InputFormat.Csv)
            return false;

        string sample = text.Length > MaxSampleLength ? text[..MaxSampleLength] : text;
        char delimiter = FormatDetector.DetectCsvDelimiter(sample);
        List<List<string>> rows = CsvDocumentReader.Parse(sample, delimiter)
            .Where(r => !r.All(string.IsNullOrWhiteSpace))
            .Take(SampledRows + 1)
            .ToList();

        // The last row of a truncated sample may be cut in the middle.
        if (text.Length > MaxSampleLength && rows.Count > 2)
            rows.RemoveAt(rows.Count - 1);

        if (rows.Count < 2)
            return false;

        List<string> header = rows[0];
        if (header.Count < 2 || header.Any(h => string.IsNullOrWhiteSpace(h) || h.Trim().Length > 64 || h.Trim().Split(' ').Length > 4))
            return false;

        return rows.Skip(1).All(r => r.Count == header.Count);
    }
}
