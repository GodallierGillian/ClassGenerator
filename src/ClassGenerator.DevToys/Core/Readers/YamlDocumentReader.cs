using System.Globalization;
using System.Text.RegularExpressions;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace ClassGenerator.Core.Readers;

/// <summary>
/// Reads a YAML document into a <see cref="DataNode"/> tree, with the types of the YAML 1.2 core schema
/// ("yes" and dates are text). Anchors, aliases and merge keys (<c>&lt;&lt;</c>) are resolved.
/// </summary>
/// <remarks>
/// The tree is built from the parser events instead of the YamlDotNet object model, whose recursive
/// loading would crash DevToys (stack overflow) on a deeply nested document.
/// </remarks>
internal sealed partial class YamlDocumentReader
{
    /// <summary>Deepest nesting accepted, as for JSON.</summary>
    private const int MaxDepth = 64;

    /// <summary>Most values accepted once the aliases are expanded: a few lines of nested aliases can stand for billions.</summary>
    private const long MaxExpandedNodes = 5_000_000;

    private const string MergeKey = "<<";

    private readonly IParser _parser;
    private readonly Dictionary<AnchorName, (DataNode Node, long Size)> _anchors = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="YamlDocumentReader"/> class.
    /// </summary>
    private YamlDocumentReader(IParser parser)
    {
        _parser = parser;
    }

    /// <summary>
    /// Parses the document.
    /// </summary>
    /// <param name="input">YAML text.</param>
    /// <returns>The root node; <see cref="NullNode"/> when there is only white space or comments.</returns>
    /// <exception cref="ClassGeneratorException">The text is not valid YAML, or holds several documents.</exception>
    public static DataNode Read(string input)
    {
        try
        {
            using var text = new StringReader(input.TrimStart('\uFEFF'));
            var parser = new Parser(text);
            parser.Consume<StreamStart>();
            if (parser.Accept<StreamEnd>(out _))
                return NullNode.Instance;

            parser.Consume<DocumentStart>();
            DataNode root = new YamlDocumentReader(parser).ReadNode(0).Node;
            parser.Consume<DocumentEnd>();
            if (!parser.Accept<StreamEnd>(out _))
                throw new ClassGeneratorException(Strings.Error_YamlSeveralDocuments);

            return root;
        }
        catch (YamlException ex)
        {
            throw ClassGeneratorException.Format(Strings.Error_InvalidYaml, ex.Start.Line, ex.Message);
        }
    }

    /// <summary>
    /// Reads the next value and its descendants.
    /// </summary>
    /// <param name="depth">Number of parents.</param>
    /// <returns>The node, and its number of values with the aliases expanded.</returns>
    private (DataNode Node, long Size) ReadNode(int depth)
    {
        if (depth > MaxDepth)
            throw new YamlException(_parser.Current!.Start, _parser.Current.End, $"More than {MaxDepth} nested levels.");

        if (_parser.TryConsume<AnchorAlias>(out var alias))
        {
            // An anchor is only known once its value is complete, so that a value cannot contain itself.
            return _anchors.TryGetValue(alias.Value, out (DataNode, long) target)
                ? target
                : throw new YamlException(alias.Start, alias.End, $"Unknown alias '{alias.Value}'.");
        }

        var start = _parser.Consume<NodeEvent>();
        (DataNode Node, long Size) result = start switch
        {
            Scalar scalar => (Convert(scalar), 1),
            SequenceStart => ReadSequence(depth),
            MappingStart => ReadMapping(depth),
            _ => throw new YamlException(start.Start, start.End, "Unexpected content."),
        };

        if (result.Size > MaxExpandedNodes)
            throw new YamlException(start.Start, start.End, "The aliases expand to too many values.");
        if (!start.Anchor.IsEmpty)
            _anchors[start.Anchor] = result;

        return result;
    }

    /// <summary>
    /// Reads the items of a sequence, up to its end.
    /// </summary>
    private (DataNode Node, long Size) ReadSequence(int depth)
    {
        var items = new List<DataNode>();
        long size = 1;
        while (!_parser.TryConsume<SequenceEnd>(out _))
        {
            (DataNode item, long itemSize) = ReadNode(depth + 1);
            items.Add(item);
            size += itemSize;
        }

        return (new ArrayNode(items), size);
    }

    /// <summary>
    /// Reads the entries of a mapping, up to its end. The merged entries come last and never replace the others.
    /// </summary>
    private (DataNode Node, long Size) ReadMapping(int depth)
    {
        var entries = new List<ObjectEntry>();
        var merged = new List<ObjectNode>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        long size = 1;
        while (!_parser.TryConsume<MappingEnd>(out _))
        {
            if (!_parser.TryConsume<Scalar>(out var key))
                throw new YamlException(_parser.Current!.Start, _parser.Current.End, "Only plain text keys are supported.");

            (DataNode value, long valueSize) = ReadNode(depth + 1);
            size += valueSize;

            if (key.Value == MergeKey && key.Style == ScalarStyle.Plain)
                merged.AddRange(value is ArrayNode several ? several.Items.OfType<ObjectNode>() : [value as ObjectNode ?? new ObjectNode([])]);
            else if (names.Add(key.Value))
                entries.Add(new ObjectEntry(key.Value, value));
            else
                throw new YamlException(key.Start, key.End, $"Duplicate key '{key.Value}'.");
        }

        entries.AddRange(merged.SelectMany(m => m.Entries).Where(e => names.Add(e.Name)));
        return (new ObjectNode(entries), size);
    }

    /// <summary>
    /// Finds the type of a scalar: quoted and tagged values are text, plain ones follow the core schema.
    /// Numbers with a leading zero ("007") stay text, as in the other formats.
    /// </summary>
    private static DataNode Convert(Scalar scalar)
    {
        string text = scalar.Value;
        if (scalar.Style != ScalarStyle.Plain || !scalar.Tag.IsEmpty)
            return new ScalarNode(text, ScalarHint.String);

        switch (text)
        {
            case "" or "~" or "null" or "Null" or "NULL":
                return NullNode.Instance;
            case "true" or "True" or "TRUE" or "false" or "False" or "FALSE":
                return new ScalarNode(text, ScalarHint.Boolean);
        }

        if (HexadecimalRegex().IsMatch(text) && long.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long value))
            return new ScalarNode(value.ToString(CultureInfo.InvariantCulture), ScalarHint.Number);

        return new ScalarNode(text, NumberRegex().IsMatch(text) ? ScalarHint.Number : ScalarHint.String);
    }

    /// <summary>Integer or decimal of the core schema, without leading zeros, or a special decimal (.inf, .nan).</summary>
    [GeneratedRegex(@"^([-+]?(0|[1-9][0-9]*)?(?<=[0-9])(\.[0-9]*)?([eE][-+]?[0-9]+)?|[-+]?\.[0-9]+([eE][-+]?[0-9]+)?|[-+]?\.(inf|Inf|INF)|\.(nan|NaN|NAN))$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberRegex();

    /// <summary>Hexadecimal integer, e.g. 0xFF.</summary>
    [GeneratedRegex("^0x[0-9a-fA-F]+$", RegexOptions.CultureInvariant)]
    private static partial Regex HexadecimalRegex();
}
