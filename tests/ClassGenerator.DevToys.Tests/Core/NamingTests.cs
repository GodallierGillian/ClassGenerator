using ClassGenerator.Core;

namespace ClassGenerator.Tests.Core;

/// <summary>
/// Tests of <see cref="Naming"/>.
/// </summary>
public sealed class NamingTests
{
    /// <summary>Names are split on separators, case changes and acronym ends.</summary>
    [Theory]
    [InlineData("first name", "FirstName", "firstName", "first_name")]
    [InlineData("user-ID", "UserId", "userId", "user_id")]
    [InlineData("XMLHttpRequest", "XmlHttpRequest", "xmlHttpRequest", "xml_http_request")]
    [InlineData("2fa", "Field2fa", "field2fa", "field_2fa")]
    [InlineData("", "Field", "field", "field")]
    public void Conversions_ProduceValidIdentifiers(string source, string pascal, string camel, string snake)
    {
        Assert.Equal(pascal, Naming.Pascal(source));
        Assert.Equal(camel, Naming.Camel(source));
        Assert.Equal(snake, Naming.Snake(source));
    }

    /// <summary>Common English plurals are singularized; other names get an "Item" suffix.</summary>
    [Theory]
    [InlineData("users", "user")]
    [InlineData("categories", "category")]
    [InlineData("boxes", "box")]
    [InlineData("address", "addressItem")]
    [InlineData("data", "dataItem")]
    public void Singular_ReturnsItemName(string plural, string expected)
        => Assert.Equal(expected, Naming.Singular(plural));

    /// <summary>Duplicates get a number, reserved names are skipped.</summary>
    [Fact]
    public void Unique_AppendsNumbers()
        => Assert.Equal(["a2", "b", "a3"], Naming.Unique(["a", "b", "a"], new HashSet<string> { "a" }));

    /// <summary>Quoted literals escape quotes, backslashes and control characters.</summary>
    [Fact]
    public void Quote_EscapesSpecialCharacters()
        => Assert.Equal("\"a\\\"b\\\\c\\n\"", Naming.Quote("a\"b\\c\n"));
}
