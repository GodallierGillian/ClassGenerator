using ClassGenerator.Core.Inference;
using ClassGenerator.Core.Readers;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Core.Readers;

/// <summary>
/// Tests of <see cref="TomlDocumentReader"/> and of the types inferred from TOML.
/// </summary>
public sealed class TomlDocumentReaderTests
{
    /// <summary>TOML values carry their type. Dates have no equivalent yet.</summary>
    [Theory]
    [InlineData("1_000", TypeKind.Integer)]
    [InlineData("3000000000", TypeKind.Long)]
    [InlineData("1.0", TypeKind.Float)]
    [InlineData("inf", TypeKind.Float)]
    [InlineData("true", TypeKind.Boolean)]
    [InlineData("\"1\"", TypeKind.String)]
    [InlineData("2024-01-31", TypeKind.Any)]
    [InlineData("2024-01-31T10:00:00Z", TypeKind.Any)]
    [InlineData("[1, 2]", TypeKind.List)]
    [InlineData("{ a = 1 }", TypeKind.Object)]
    public void Infer_Value_HasExpectedType(string value, TypeKind expected)
        => Assert.Equal(expected, Infer($"key = {value}").RootClass.Fields[0].Type.Kind);

    /// <summary>Tables are classes, arrays of tables are lists, and a key missing from one item is optional.</summary>
    [Fact]
    public void Infer_Tables_BecomeClasses()
    {
        Schema schema = Infer("[server.http]\nport = 1\n\n[[users]]\nid = 1\n\n[[users]]\nid = 2\nname = \"x\"\n");

        Assert.Equal(["Root", "Server", "Http", "User"], schema.Classes.Select(c => c.Name));
        Assert.True(schema.Classes[3].Fields[1].Optional);
    }

    /// <summary>Invalid documents give a business error.</summary>
    [Theory]
    [InlineData("a = ")]
    [InlineData("a = 1\na = 2")]
    [InlineData("[a\nb = 1")]
    public void Infer_InvalidDocument_Throws(string input)
        => Assert.Throws<ClassGeneratorException>(() => Infer(input));

    /// <summary>A very deep document is refused instead of overflowing the stack.</summary>
    [Fact]
    public void Read_DeepNesting_Throws()
        => Assert.Throws<ClassGeneratorException>(() => TomlDocumentReader.Read("a = " + new string('[', 100_000)));

    private static Schema Infer(string input)
        => SchemaInferrer.Infer(input, InputFormat.Toml, CsvDelimiter.Auto, string.Empty);
}
