using System.Xml.Linq;
using ClassGenerator.Core.Contracts.Definitions;
using ClassGenerator.Core.Contracts.Schemas;
using ClassGenerator.Core.Readers;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts;

/// <summary>
/// Builds a <see cref="Schema"/> from a contract (JSON Schema, OpenAPI, Avro, XSD, SQL, Protocol Buffers…), which declares its types:
/// nothing is inferred from samples.
/// </summary>
internal static class ContractReader
{
    /// <summary>
    /// Tells whether a format describes types instead of holding data.
    /// </summary>
    /// <param name="format">A format.</param>
    /// <returns><c>true</c> for a contract.</returns>
    public static bool IsContract(InputFormat format)
        => format is InputFormat.JsonSchema or InputFormat.OpenApi or InputFormat.AsyncApi or InputFormat.Avro
            or InputFormat.Xsd or InputFormat.Wsdl || HasOwnLanguage(format);

    /// <summary>
    /// Tells whether a contract is written in its own language, rather than in JSON, YAML or XML.
    /// </summary>
    /// <param name="format">A format.</param>
    /// <returns><c>true</c> for its own language.</returns>
    public static bool HasOwnLanguage(InputFormat format)
        => format is InputFormat.GraphQl or InputFormat.Sql or InputFormat.Protobuf or InputFormat.AvroIdl or InputFormat.Thrift or InputFormat.FlatBuffers;

    /// <summary>
    /// Recognizes a contract from the properties its specification requires.
    /// </summary>
    /// <param name="document">A JSON or YAML document.</param>
    /// <returns>The contract format, or <c>null</c> for plain data.</returns>
    public static InputFormat? Detect(DataNode document)
    {
        if (HasVersion(document, "openapi") || HasVersion(document, "swagger"))
            return InputFormat.OpenApi;
        if (HasVersion(document, "asyncapi"))
            return InputFormat.AsyncApi;

        // Many configuration files have a "$schema" too, which is the address of their own schema.
        if (document.GetText("$schema")?.Contains("json-schema.org/", StringComparison.OrdinalIgnoreCase) == true)
            return InputFormat.JsonSchema;

        DataNode first = document is ArrayNode { Items.Count: > 0 } array ? array.Items[0] : document;
        bool isAvro = first.GetText("name") is not null
            && ((first.GetText("type") == "record" && first.Get("fields") is ArrayNode)
                || (first.GetText("type") == "enum" && first.Get("symbols") is ArrayNode));
        return isAvro ? InputFormat.Avro : null;
    }

    private static bool HasVersion(DataNode document, string property)
        => document.GetText(property) is { Length: > 0 } version && char.IsAsciiDigit(version[0]);

    /// <summary>
    /// Loads the text of a contract, written in JSON or YAML.
    /// </summary>
    /// <param name="input">Source document.</param>
    /// <returns>The root node.</returns>
    private static DataNode Load(string input)
        => FormatDetector.DetectFormat(input) == InputFormat.Json ? JsonDocumentReader.Read(input) : YamlDocumentReader.Read(input);

    /// <summary>
    /// Reads the types of a contract.
    /// </summary>
    /// <param name="format">Contract format.</param>
    /// <param name="input">Text of the contract.</param>
    /// <param name="rootName">Name requested for the main class; empty to use the one of the contract.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="ClassGeneratorException">The contract is invalid or describes no type.</exception>
    public static Schema Read(InputFormat format, string input, string rootName)
    {
        if (format is InputFormat.Xsd or InputFormat.Wsdl)
            return Read(format, XmlDocumentReader.Load(input), rootName);
        if (!HasOwnLanguage(format))
            return Read(format, Load(input), rootName);

        Action<string, TypeRegistry> read = format switch
        {
            InputFormat.GraphQl => GraphQlReader.Read,
            InputFormat.Sql => SqlReader.Read,
            InputFormat.Protobuf => ProtobufReader.Read,
            InputFormat.AvroIdl => AvroIdlReader.Read,
            InputFormat.Thrift => ThriftReader.Read,
            InputFormat.FlatBuffers => FlatBuffersReader.Read,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
        var types = new TypeRegistry();
        read(input, types);
        return Build(format, format == InputFormat.Sql ? InputFormat.Sql : InputFormat.Json, types, null);
    }

    /// <summary>
    /// Recognizes a contract from the root element of an XML document.
    /// </summary>
    /// <param name="root">Root element.</param>
    /// <returns>The contract format, or <c>null</c> for plain data.</returns>
    public static InputFormat? Detect(XElement root)
        => XsdReader.IsSchema(root) ? InputFormat.Xsd : WsdlReader.IsWsdl(root) ? InputFormat.Wsdl : null;

    /// <summary>
    /// Reads the types of a contract written in XML.
    /// </summary>
    /// <param name="format">Contract format.</param>
    /// <param name="document">Root element of the contract.</param>
    /// <param name="rootName">Name requested for the main class; empty to use the one of the contract.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="ClassGeneratorException">The contract is invalid or describes no type.</exception>
    public static Schema Read(InputFormat format, XElement document, string rootName)
    {
        var types = new TypeRegistry();
        ClassModel? root = null;
        if (format == InputFormat.Wsdl)
            WsdlReader.Read(document, types);
        else
            root = XsdReader.Read(document, types, rootName);

        return Build(format, InputFormat.Xml, types, root is null ? null : TypeRef.ObjectOf(root));
    }

    /// <summary>
    /// Reads the types of a contract written in JSON or YAML.
    /// </summary>
    /// <param name="format">Contract format.</param>
    /// <param name="document">The contract.</param>
    /// <param name="rootName">Name requested for the main class; empty to use the one of the contract.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="ClassGeneratorException">The contract is invalid or describes no type.</exception>
    public static Schema Read(InputFormat format, DataNode document, string rootName)
    {
        var types = new TypeRegistry();
        TypeRef? root = null;
        switch (format)
        {
            case InputFormat.JsonSchema:
                root = new JsonSchemaConverter(document, types).ConvertDocument(rootName);
                break;
            case InputFormat.OpenApi:
                OpenApiReader.Read(document, types);
                break;
            case InputFormat.AsyncApi:
                AsyncApiReader.Read(document, types);
                break;
            case InputFormat.Avro:
                AvroReader.Read(document, types, rootName);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, null);
        }

        return Build(format, InputFormat.Json, types, root);
    }

    private static Schema Build(InputFormat source, InputFormat format, TypeRegistry types, TypeRef? root)
    {
        if (types.Classes.Count == 0 && types.Enums.Count == 0)
            throw ClassGeneratorException.Format(Strings.Error_NoType, Generators.CodeGeneratorFactory.FormatName(source));

        bool rootIsList = root?.Kind == TypeKind.List;
        ClassModel? rootClass = rootIsList ? root!.Element!.Class : root?.Class;
        return new Schema(
            format,
            rootClass ?? types.Classes.FirstOrDefault() ?? new ClassModel("Root", "Root"),
            rootIsList && rootClass is not null,
            types.Classes,
            ',')
        {
            Source = source,
            Enums = types.Enums,
            HasRoot = rootClass is not null,
        };
    }
}
