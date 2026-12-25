using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Schemas;

/// <summary>
/// Reads the message payloads of an AsyncAPI 2 or 3 contract, and the schemas they use.
/// </summary>
internal static class AsyncApiReader
{
    /// <summary>
    /// Reads the contract.
    /// </summary>
    /// <param name="document">The contract.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    public static void Read(DataNode document, TypeRegistry types)
    {
        var converter = new JsonSchemaConverter(document, types);
        converter.ConvertSection("#/components/schemas");

        foreach (ObjectEntry message in document.Get("components").GetEntries("messages"))
            ReadMessage(converter, message.Value, message.Name);

        foreach (ObjectEntry channel in document.GetEntries("channels"))
        {
            (DataNode resolved, string channelName) = converter.Resolve(channel.Value, channel.Name);

            // Version 3
            foreach (ObjectEntry message in resolved.GetEntries("messages"))
                ReadMessage(converter, message.Value, message.Name);

            // Version 2
            foreach (string operation in new[] { "publish", "subscribe" })
            {
                if (resolved.Get(operation).Get("message") is not { } message)
                    continue;

                IReadOnlyList<DataNode> variants = message.GetItems("oneOf");
                foreach (DataNode variant in variants.Count > 0 ? variants : [message])
                    ReadMessage(converter, variant, channelName + " Message");
            }
        }

        converter.ConvertPending();
    }

    private static void ReadMessage(JsonSchemaConverter converter, DataNode message, string name)
    {
        (message, name) = converter.Resolve(message, name);
        if (message.Get("payload") is not { } payload)
            return;

        string? format = message.GetText("schemaFormat");
        if (payload.GetText("schemaFormat") is { } payloadFormat && payload.Get("schema") is { } schema)
            (format, payload) = (payloadFormat, schema); // Version 3

        if (format is not null && !format.Contains("asyncapi") && !format.Contains("openapi") && !format.Contains("schema+"))
            throw ClassGeneratorException.Format(Strings.Error_UnsupportedPayload, name, format);

        converter.Convert(payload, message.GetText("name") ?? name);
    }
}
