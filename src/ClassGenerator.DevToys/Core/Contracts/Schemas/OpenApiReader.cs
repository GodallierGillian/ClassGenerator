using ClassGenerator.Models;
using ClassGenerator.Models.Documents;

namespace ClassGenerator.Core.Contracts.Schemas;

/// <summary>
/// Reads the data models of an OpenAPI 3 or Swagger 2 contract: the named schemas, then the ones
/// written inside the requests and responses.
/// </summary>
internal static class OpenApiReader
{
    private static readonly HashSet<string> Methods = new(StringComparer.Ordinal)
    {
        "get", "put", "post", "delete", "options", "head", "patch", "trace",
    };

    /// <summary>
    /// Reads the contract.
    /// </summary>
    /// <param name="document">The contract.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    public static void Read(DataNode document, TypeRegistry types)
    {
        var converter = new JsonSchemaConverter(document, types);
        converter.ConvertSection("#/components/schemas");
        converter.ConvertSection("#/definitions"); // Swagger 2

        foreach (ObjectEntry path in document.GetEntries("paths"))
        {
            foreach (ObjectEntry operation in (path.Value as ObjectNode)?.Entries.Where(e => Methods.Contains(e.Name)) ?? [])
                ReadOperation(converter, operation.Value, operation.Value.GetText("operationId") ?? $"{operation.Name} {path.Name}");
        }

        converter.ConvertPending();
    }

    private static void ReadOperation(JsonSchemaConverter converter, DataNode operation, string name)
    {
        if (operation.Get("requestBody") is { } requestBody)
            ReadBody(converter, requestBody, name + " Request");

        foreach (DataNode parameter in operation.GetItems("parameters"))
        {
            (DataNode resolved, string parameterName) = converter.Resolve(parameter, name + " Request");
            if (resolved.GetText("in") == "body")
                ReadBody(converter, resolved, parameterName);
        }

        foreach (ObjectEntry response in operation.GetEntries("responses"))
            ReadBody(converter, response.Value, name + (response.Name.StartsWith('2') ? " Response" : $" {response.Name} Response"));
    }

    /// <summary>
    /// Reads the schema of a request or response: directly in Swagger 2, by media type (JSON preferred) in OpenAPI 3.
    /// </summary>
    private static void ReadBody(JsonSchemaConverter converter, DataNode body, string name)
    {
        (body, name) = converter.Resolve(body, name);
        IReadOnlyList<ObjectEntry> contents = body.GetEntries("content");
        DataNode? media = (contents.FirstOrDefault(c => c.Name.Contains("json", StringComparison.OrdinalIgnoreCase)) ?? contents.FirstOrDefault())?.Value;
        if ((media ?? body).Get("schema") is { } schema)
            converter.Convert(schema, name);
    }
}
