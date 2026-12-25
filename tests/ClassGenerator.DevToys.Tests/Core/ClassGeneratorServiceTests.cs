using ClassGenerator.Core;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Generation;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Core;

/// <summary>
/// Tests of <see cref="ClassGeneratorService"/> and, through it, of every code generator.
/// </summary>
public sealed class ClassGeneratorServiceTests
{
    private const string Json = """{ "id": 1, "name": "Ada", "email": null, "tags": ["x"], "address": { "city": "Paris" }, "orders": [{ "total": 9.5 }] }""";
    private const string Csv = "id,name,active,score\n1,Ada,true,\n2,Bob,FALSE,3.5\n";
    private const string Xml = """<library version="1"><book id="1"><title>A</title></book><book id="2"><title>B</title></book></library>""";

    private const string Yaml = "id: 1\nname: Ada\nemail:\nseen: 2024-01-31\norders:\n  - total: 9.5\n  - total: 2\n    coupon: x\n";
    private const string Toml = "id = 1\nseen = 2024-01-31\n\n[[orders]]\ntotal = 9.5\n";

    private readonly ClassGeneratorService _service = new();

    /// <summary>Every language / format pair, with and without parsing code.</summary>
    public static TheoryData<TargetLanguage, string, bool> AllCombinations()
    {
        var data = new TheoryData<TargetLanguage, string, bool>();
        foreach (TargetLanguage language in Enum.GetValues<TargetLanguage>())
        {
            foreach (string input in new[] { Json, Csv, Xml, Yaml, Toml })
            {
                data.Add(language, input, false);
                data.Add(language, input, true);
            }
        }

        return data;
    }

    /// <summary>Every combination produces code that declares the root class.</summary>
    [Theory]
    [MemberData(nameof(AllCombinations))]
    public void Generate_AnyCombination_DeclaresRootClass(TargetLanguage language, string input, bool parser)
    {
        GenerationResult result = _service.Generate(new GenerationRequest { Input = input, Language = language, IncludeParser = parser });

        Assert.Contains(result.Schema.RootClass.Name, result.Code);
        Assert.EndsWith("\n", result.Code);
        Assert.StartsWith(".", result.FileExtension);
        Assert.NotEmpty(result.EditorLanguage);
    }

    /// <summary>The requested root class name is used.</summary>
    [Fact]
    public void Generate_RootClassName_IsUsed()
    {
        GenerationResult result = _service.Generate(new GenerationRequest { Input = Json, RootClassName = "user profile" });

        Assert.Equal("UserProfile", result.Schema.RootClass.Name);
        Assert.Contains("public class UserProfile", result.Code);
    }

    /// <summary>The parser is only written when requested.</summary>
    [Fact]
    public void Generate_IncludeParser_AddsParser()
    {
        string without = _service.Generate(new GenerationRequest { Input = Json, IncludeParser = false }).Code;
        string with = _service.Generate(new GenerationRequest { Input = Json, IncludeParser = true }).Code;

        Assert.DoesNotContain("RootParser", without);
        Assert.Contains("public static class RootParser", with);
    }

    /// <summary>Go: an object root is returned through a pointer (a struct cannot be nil).</summary>
    [Fact]
    public void Generate_GoJsonObjectRoot_ReturnsPointer()
    {
        string code = _service.Generate(new GenerationRequest { Input = Json, Language = TargetLanguage.Go, IncludeParser = true }).Code;

        Assert.Contains("func ParseRoot(data []byte) (*Root, error)", code);
        Assert.Contains("func ParseRootFile(path string) (*Root, error)", code);
    }

    /// <summary>Rust: CSV booleans use the tolerant deserializers, since spreadsheets write "TRUE".</summary>
    [Fact]
    public void Generate_RustCsvBoolean_UsesTolerantDeserializer()
    {
        string code = _service.Generate(new GenerationRequest { Input = Csv, Language = TargetLanguage.Rust }).Code;

        Assert.Contains("fn de_bool<", code);
        Assert.Contains("deserialize_with = \"de_bool\"", code);
    }

    /// <summary>A forced format that does not match the document gives a business error.</summary>
    [Fact]
    public void Generate_WrongForcedFormat_Throws()
        => Assert.Throws<ClassGeneratorException>(
            () => _service.Generate(new GenerationRequest { Input = Json, Format = InputFormat.Xml }));

    /// <summary>Java: an XML element with attributes and text is a class (Jackson cannot bind text to a record component).</summary>
    [Fact]
    public void Generate_JavaXmlText_WritesClassWithDelegatingConstructor()
    {
        string code = _service.Generate(new GenerationRequest
        {
            Input = """<r><price currency="EUR">12.5</price></r>""",
            Language = TargetLanguage.Java,
        }).Code;

        Assert.Contains("public class Price {", code);
        Assert.Contains("@JacksonXmlText public double value;", code);
        Assert.Contains("@JsonCreator(mode = JsonCreator.Mode.DELEGATING)", code);
        Assert.Contains("this.value = Double.parseDouble(text.trim());", code);
    }

    /// <summary>Rust: only the boolean deserializers that are used are written (no dead code warning).</summary>
    [Fact]
    public void Generate_RustCsvRequiredBoolean_OmitsOptionalHelper()
    {
        string code = _service.Generate(new GenerationRequest { Input = "a,b\ntrue,1\n", Language = TargetLanguage.Rust }).Code;

        Assert.Contains("fn de_bool<", code);
        Assert.DoesNotContain("fn de_opt_bool<", code);
    }
}
