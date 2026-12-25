using ClassGenerator.Core.Inference;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Tests.Core.Inference;

/// <summary>
/// Tests of <see cref="SchemaInferrer"/>: type inference, optional fields, nested classes and naming.
/// </summary>
public sealed class SchemaInferrerTests
{
    /// <summary>
    /// Infers a schema with automatic format and delimiter detection.
    /// </summary>
    private static Schema Infer(string input, string root = "") => SchemaInferrer.Infer(input, InputFormat.Auto, CsvDelimiter.Auto, root);

    /// <summary>
    /// Gets a field of a class by source name.
    /// </summary>
    private static FieldModel Field(ClassModel model, string name) => model.Fields.Single(f => f.SourceName == name);

    /// <summary>JSON scalars get the narrowest type that holds every sample.</summary>
    [Fact]
    public void Infer_JsonScalars_PicksNarrowestTypes()
    {
        Schema schema = Infer("""
            [
              { "id": 1, "big": 3000000000, "price": 1, "ok": true, "name": "a", "mixed": 1 },
              { "id": 2, "big": 1, "price": 2.5, "ok": false, "name": "b", "mixed": "x" }
            ]
            """);

        Assert.True(schema.RootIsList);
        ClassModel root = schema.RootClass;
        Assert.Equal("Root", root.Name);
        Assert.Equal(TypeKind.Integer, Field(root, "id").Type.Kind);
        Assert.Equal(TypeKind.Long, Field(root, "big").Type.Kind);
        Assert.Equal(TypeKind.Float, Field(root, "price").Type.Kind);
        Assert.Equal(TypeKind.Boolean, Field(root, "ok").Type.Kind);
        Assert.Equal(TypeKind.String, Field(root, "name").Type.Kind);
        Assert.Equal(TypeKind.Any, Field(root, "mixed").Type.Kind);
    }

    /// <summary>A key missing from one object, or null in one object, makes the field optional.</summary>
    [Fact]
    public void Infer_MissingOrNullKeys_AreOptional()
    {
        Schema schema = Infer("""[{ "a": 1, "b": 2, "c": 3 }, { "a": 1, "b": null }]""");

        Assert.False(Field(schema.RootClass, "a").Optional);
        Assert.True(Field(schema.RootClass, "b").Optional);
        Assert.True(Field(schema.RootClass, "c").Optional);
    }

    /// <summary>Nested objects and arrays of objects become classes named after their key, in singular.</summary>
    [Fact]
    public void Infer_NestedObjects_CreatesSingularClasses()
    {
        Schema schema = Infer("""{ "address": { "city": "Paris" }, "categories": [{ "id": 1 }], "tags": ["x"] }""", "user");

        Assert.Equal(["User", "Address", "Category"], schema.Classes.Select(c => c.Name));
        FieldModel categories = Field(schema.RootClass, "categories");
        Assert.Equal(TypeKind.List, categories.Type.Kind);
        Assert.Equal("Category", categories.Type.Element!.Class!.Name);
        Assert.Equal(TypeKind.String, Field(schema.RootClass, "tags").Type.Element!.Kind);
    }

    /// <summary>Class names that clash with language keywords or types get a "Model" suffix, duplicates a number.</summary>
    [Fact]
    public void Infer_ReservedAndDuplicateNames_AreMadeUnique()
    {
        Schema schema = Infer("""{ "list": { "a": 1 }, "none": { "b": 1 }, "x": { "item": { "c": 1 } }, "item": { "d": 1 } }""");

        Assert.Contains("ListModel", schema.Classes.Select(c => c.Name));
        Assert.Contains("NoneModel", schema.Classes.Select(c => c.Name));
        Assert.Contains("Item", schema.Classes.Select(c => c.Name));
        Assert.Contains("Item2", schema.Classes.Select(c => c.Name));
    }

    /// <summary>CSV cells are typed from their content; leading zeros stay text; empty cells are optional.</summary>
    [Fact]
    public void Infer_Csv_TypesCellsFromContent()
    {
        Schema schema = Infer("id;zip;rate;active;note\n1;01234;1.5;TRUE;\n2;75001;2;false;hello\n");

        Assert.Equal(InputFormat.Csv, schema.Format);
        Assert.Equal(';', schema.CsvDelimiter);
        Assert.Equal("Record", schema.RootClass.Name);
        Assert.Equal(TypeKind.Integer, Field(schema.RootClass, "id").Type.Kind);
        Assert.Equal(TypeKind.String, Field(schema.RootClass, "zip").Type.Kind);
        Assert.Equal(TypeKind.Float, Field(schema.RootClass, "rate").Type.Kind);
        Assert.Equal(TypeKind.Boolean, Field(schema.RootClass, "active").Type.Kind);
        Assert.True(Field(schema.RootClass, "note").Optional);
    }

    /// <summary>XML attributes, text, repeated elements and the root element name are recognized.</summary>
    [Fact]
    public void Infer_Xml_HandlesAttributesTextAndLists()
    {
        Schema schema = Infer("""
            <catalog version="2">
              <book id="1"><title>A</title><price currency="EUR">12.5</price></book>
              <book id="2"><title>B</title><price currency="USD">8</price></book>
            </catalog>
            """);

        Assert.Equal("Catalog", schema.RootClass.Name);
        Assert.Equal(XmlNodeKind.Attribute, Field(schema.RootClass, "version").XmlKind);
        FieldModel books = Field(schema.RootClass, "book");
        Assert.Equal(TypeKind.List, books.Type.Kind);
        ClassModel book = books.Type.Element!.Class!;
        Assert.Equal("Book", book.Name); // Repeated XML elements are already singular.
        ClassModel price = Field(book, "price").Type.Class!;
        Assert.Equal(XmlNodeKind.Text, Field(price, "value").XmlKind);
        Assert.Equal(TypeKind.Float, Field(price, "value").Type.Kind);
    }

    /// <summary>XML only accepts the xsd:boolean spelling, so that every XML library can read the classes.</summary>
    [Fact]
    public void Infer_XmlCapitalizedBoolean_StaysString()
    {
        Schema schema = Infer("<r><a>True</a><b>true</b></r>");

        Assert.Equal(TypeKind.String, Field(schema.RootClass, "a").Type.Kind);
        Assert.Equal(TypeKind.Boolean, Field(schema.RootClass, "b").Type.Kind);
    }

    /// <summary>Documents that have nothing to infer are rejected with a business error.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("[1, 2]")]
    [InlineData("{ invalid")]
    [InlineData("<a><b></a>")]
    [InlineData("id,name")]
    public void Infer_InvalidDocument_Throws(string input)
        => Assert.Throws<ClassGeneratorException>(() => Infer(input));
}
