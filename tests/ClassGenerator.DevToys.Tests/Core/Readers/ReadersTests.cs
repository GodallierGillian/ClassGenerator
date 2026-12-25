using ClassGenerator.Core.Readers;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;

namespace ClassGenerator.Tests.Core.Readers;

/// <summary>
/// Tests of the document readers and of <see cref="FormatDetector"/>.
/// </summary>
public sealed class ReadersTests
{
    /// <summary>The format is detected from the first significant character.</summary>
    [Theory]
    [InlineData("  {\"a\":1}", InputFormat.Json)]
    [InlineData("\uFEFF[1]", InputFormat.Json)]
    [InlineData("\n<?xml version=\"1.0\"?><a/>", InputFormat.Xml)]
    [InlineData("a,b\n1,2", InputFormat.Csv)]
    [InlineData("name,start: end\n1,2", InputFormat.Csv)]
    [InlineData("#id;name\n1;x", InputFormat.Csv)]
    [InlineData("url\nhttp://a.b/c", InputFormat.Csv)]
    [InlineData("[1]", InputFormat.Json)]
    [InlineData("[\n  { \"a\": \"b = c\" }\n]", InputFormat.Json)]
    [InlineData("# comment\n\nserver:\n  port: 1", InputFormat.Yaml)]
    [InlineData("---\na: 1", InputFormat.Yaml)]
    [InlineData("- a: 1", InputFormat.Yaml)]
    [InlineData("\"a, b\": 1", InputFormat.Yaml)]
    [InlineData("# comment\ntitle = \"x\"", InputFormat.Toml)]
    [InlineData("a.\"b c\" = 1", InputFormat.Toml)]
    [InlineData("[server]\nport = 1", InputFormat.Toml)]
    [InlineData("[[servers]] # list\nport = 1", InputFormat.Toml)]
    public void DetectFormat_ReturnsExpectedFormat(string input, InputFormat expected)
        => Assert.Equal(expected, FormatDetector.DetectFormat(input));

    /// <summary>The CSV separator is the most frequent candidate of the header, outside quotes.</summary>
    [Theory]
    [InlineData("a,b,c\n1,2,3", ',')]
    [InlineData("a;b;\"c,d\"\n1;2;3", ';')]
    [InlineData("a\tb\n1\t2", '\t')]
    [InlineData("a|b\n1|2", '|')]
    [InlineData("single\n1", ',')]
    public void DetectCsvDelimiter_ReturnsMostFrequentSeparator(string input, char expected)
        => Assert.Equal(expected, FormatDetector.DetectCsvDelimiter(input));

    /// <summary>Quoted fields may hold separators, doubled quotes and line breaks.</summary>
    [Fact]
    public void ParseCsv_QuotedFields_AreUnescaped()
    {
        List<List<string>> rows = CsvDocumentReader.Parse("a,b\r\n\"x, \"\"y\"\"\",\"line1\nline2\"\r\n", ',');

        Assert.Equal(2, rows.Count);
        Assert.Equal(["x, \"y\"", "line1\nline2"], rows[1]);
    }

    /// <summary>Duplicated and empty header cells get unique names.</summary>
    [Fact]
    public void ReadCsv_DuplicatedHeaders_AreRenamed()
    {
        ArrayNode rows = CsvDocumentReader.Read("name,name,\n1,2,3", ',');

        ObjectNode first = Assert.IsType<ObjectNode>(rows.Items[0]);
        Assert.Equal(["name", "name_2", "column3"], first.Entries.Select(e => e.Name));
    }

    /// <summary>DTDs are refused, which protects against entity expansion attacks.</summary>
    [Fact]
    public void ReadXml_Dtd_IsRefused()
        => Assert.Throws<ClassGenerator.Utils.Exceptions.ClassGeneratorException>(
            () => XmlDocumentReader.Read("<!DOCTYPE a [<!ENTITY x \"y\">]><a>&x;</a>"));
}
