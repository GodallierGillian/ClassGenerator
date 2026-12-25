using ClassGenerator.Core.Inference;
using ClassGenerator.Core.Readers;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Core.Readers;

/// <summary>
/// Tests of <see cref="YamlDocumentReader"/> and of the types inferred from YAML.
/// </summary>
public sealed class YamlDocumentReaderTests
{
    /// <summary>Plain scalars follow the YAML 1.2 core schema; quoted ones are text.</summary>
    [Theory]
    [InlineData("12", TypeKind.Integer)]
    [InlineData("+12", TypeKind.Integer)]
    [InlineData("0xFF", TypeKind.Integer)]
    [InlineData("3000000000", TypeKind.Long)]
    [InlineData("1.0", TypeKind.Float)]
    [InlineData(".5", TypeKind.Float)]
    [InlineData("1e3", TypeKind.Float)]
    [InlineData("-.inf", TypeKind.Float)]
    [InlineData("True", TypeKind.Boolean)]
    [InlineData("yes", TypeKind.String)]
    [InlineData("007", TypeKind.String)]
    [InlineData("1.2.3", TypeKind.String)]
    [InlineData("2024-01-31", TypeKind.String)]
    [InlineData("'12'", TypeKind.String)]
    [InlineData("!!str 12", TypeKind.String)]
    [InlineData("!Ref Bucket", TypeKind.String)]
    [InlineData("~", TypeKind.Any)]
    [InlineData("[1, a]", TypeKind.List)]
    public void Infer_Scalar_HasExpectedType(string value, TypeKind expected)
        => Assert.Equal(expected, Infer($"key: {value}").RootClass.Fields[0].Type.Kind);

    /// <summary>Aliases are replaced by their value; merged entries never replace the explicit ones.</summary>
    [Fact]
    public void Infer_AnchorsAndMergeKeys_AreResolved()
    {
        Schema schema = Infer("base: &base { port: 1, host: a }\nprod:\n  <<: *base\n  port: text\ncopy: *base\n");

        ClassModel prod = schema.RootClass.Fields[1].Type.Class!;
        Assert.Equal(["port", "host"], prod.Fields.Select(f => f.SourceName));
        Assert.Equal(TypeKind.String, prod.Fields[0].Type.Kind);
        Assert.Equal(TypeKind.Object, schema.RootClass.Fields[2].Type.Kind);
    }

    /// <summary>A sequence of mappings is a list of the root class.</summary>
    [Fact]
    public void Infer_RootSequence_IsList()
    {
        Schema schema = Infer("- a: 1\n- a: 2\n  b: x\n");

        Assert.True(schema.RootIsList);
        Assert.True(schema.RootClass.Fields[1].Optional);
    }

    /// <summary>Invalid documents give a business error, not a crash.</summary>
    [Theory]
    [InlineData("a: [1")]
    [InlineData("a: 1\na: 2")]
    [InlineData("a: 1\n---\nb: 2")]
    [InlineData("a: *unknown")]
    [InlineData("a: &a [*a]")]
    [InlineData("? &a [*a]\n: 1")] // GHSA-r5w3-c3gf-w53h
    [InlineData("? [1, 2]\n: 1")]
    [InlineData("# only a comment")]
    public void Infer_InvalidDocument_Throws(string input)
        => Assert.Throws<ClassGeneratorException>(() => Infer(input));

    /// <summary>A very deep document is refused instead of overflowing the stack.</summary>
    [Fact]
    public void Read_DeepNesting_Throws()
        => Assert.Throws<ClassGeneratorException>(() => YamlDocumentReader.Read(new string('[', 100_000)));

    /// <summary>Nested aliases that stand for billions of values are refused.</summary>
    [Fact]
    public void Read_AliasBomb_Throws()
    {
        string bomb = "l0: &l0 [1, 1]\n" + string.Concat(
            Enumerable.Range(1, 40).Select(i => $"l{i}: &l{i} [*l{i - 1}, *l{i - 1}]\n"));

        Assert.Throws<ClassGeneratorException>(() => YamlDocumentReader.Read(bomb));
    }

    private static Schema Infer(string input)
        => SchemaInferrer.Infer(input, InputFormat.Yaml, CsvDelimiter.Auto, string.Empty);
}
