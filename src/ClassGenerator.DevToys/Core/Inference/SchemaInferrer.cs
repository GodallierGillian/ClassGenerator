using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ClassGenerator.Core.Contracts;
using ClassGenerator.Core.Contracts.Definitions;
using ClassGenerator.Core.Readers;
using ClassGenerator.Models;
using ClassGenerator.Models.Documents;
using ClassGenerator.Models.Schemas;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Inference;

/// <summary>
/// Builds a <see cref="Schema"/> (classes and field types) from a source document.
/// Every sample is taken into account: a key missing from one object makes the field optional,
/// an integer next to a decimal makes the field a decimal, and so on.
/// </summary>
internal sealed partial class SchemaInferrer
{
    private readonly List<ClassModel> _classes = [];
    private readonly HashSet<string> _classNames = new(StringComparer.Ordinal);

    /// <summary>
    /// True for JSON, YAML and TOML, whose values carry their type; false for CSV and XML, whose values are raw text
    /// that can always fall back to a string.
    /// </summary>
    private readonly bool _typed;

    /// <summary>
    /// True for CSV, where "TRUE" / "True" (spreadsheet exports) are booleans; XML only accepts the
    /// xsd:boolean spelling ("true" / "false") so that every XML library can read the generated classes.
    /// </summary>
    private readonly bool _lenientBooleans;

    /// <summary>
    /// Initializes a new instance of the <see cref="SchemaInferrer"/> class.
    /// </summary>
    private SchemaInferrer(bool typed, bool lenientBooleans = false)
    {
        _typed = typed;
        _lenientBooleans = lenientBooleans;
    }

    /// <summary>
    /// Reads the document and infers its schema, or reads the types a contract declares.
    /// </summary>
    /// <param name="input">Source document.</param>
    /// <param name="format">Source format; <see cref="InputFormat.Auto"/> detects it.</param>
    /// <param name="csvDelimiter">CSV separator; <see cref="CsvDelimiter.Auto"/> detects it.</param>
    /// <param name="rootClassName">Name of the root class; empty to derive it from the document.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="ClassGeneratorException">The document is invalid or has nothing to infer.</exception>
    public static Schema Infer(string input, InputFormat format, CsvDelimiter csvDelimiter, string rootClassName)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new ClassGeneratorException(Strings.Error_EmptyInput);

        bool detect = format == InputFormat.Auto;
        format = FormatDetector.Resolve(format, input);
        string requestedRoot = string.IsNullOrWhiteSpace(rootClassName) ? string.Empty : Naming.Pascal(rootClassName, "Root");

        if (ContractReader.IsContract(format))
            return ContractReader.Read(format, input, requestedRoot);

        switch (format)
        {
            case InputFormat.Json:
            case InputFormat.Yaml:
            case InputFormat.Toml:
                {
                    DataNode root = format switch
                    {
                        InputFormat.Yaml => YamlDocumentReader.Read(input),
                        InputFormat.Toml => TomlDocumentReader.Read(input),
                        _ => JsonDocumentReader.Read(input),
                    };
                    if (detect && ContractReader.Detect(root) is { } contract)
                        return ContractReader.Read(contract, root, requestedRoot);

                    return new SchemaInferrer(typed: true).Build(format, root, NonEmpty(requestedRoot, "Root"), ',');
                }

            case InputFormat.Csv:
                {
                    char delimiter = FormatDetector.ToChar(csvDelimiter, input);
                    ArrayNode rows = CsvDocumentReader.Read(input, delimiter);
                    return new SchemaInferrer(typed: false, lenientBooleans: true).Build(format, rows, NonEmpty(requestedRoot, "Record"), delimiter);
                }

            case InputFormat.Xml:
                {
                    XElement document = XmlDocumentReader.Load(input);
                    if (detect && ContractReader.Detect(document) is { } contract)
                        return ContractReader.Read(contract, document, requestedRoot);

                    (string rootName, DataNode root) = XmlDocumentReader.Read(document);
                    string name = NonEmpty(requestedRoot, Naming.Pascal(rootName, "Root"));
                    return new SchemaInferrer(typed: false).Build(format, root, name, ',', rootName);
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, null);
        }
    }

    /// <summary>
    /// Returns <paramref name="value"/>, or <paramref name="fallback"/> when it is empty.
    /// </summary>
    private static string NonEmpty(string value, string fallback) => value.Length > 0 ? value : fallback;

    /// <summary>
    /// Checks the shape of the document root and builds every class from it.
    /// </summary>
    private Schema Build(InputFormat format, DataNode root, string rootName, char delimiter, string? rootSourceName = null)
    {
        bool rootIsList = false;
        List<ObjectNode> rootObjects;

        switch (root)
        {
            case ObjectNode obj:
                rootObjects = [obj];
                break;

            case ArrayNode array when array.Items.Count > 0 && array.Items.All(i => i is ObjectNode or NullNode) && array.Items.Any(i => i is ObjectNode):
                rootObjects = array.Items.OfType<ObjectNode>().ToList();
                rootIsList = true;
                break;

            case ArrayNode array when array.Items.Count == 0:
                throw new ClassGeneratorException(Strings.Error_EmptyRootArray);

            default:
                throw new ClassGeneratorException(Strings.Error_InvalidRoot);
        }

        ClassModel rootClass = BuildClass(rootObjects, rootName, rootSourceName ?? rootName, exactName: true);
        rootClass.XmlRootName = rootSourceName;
        return new Schema(format, rootClass, rootIsList, _classes, delimiter);
    }

    /// <summary>
    /// Builds one class from every sample object of it, then (recursively) the classes of its fields.
    /// </summary>
    /// <param name="objects">Every occurrence of the object in the document.</param>
    /// <param name="nameHint">Source name used to name the class.</param>
    /// <param name="sourceName">Name of the key / element that produced the class.</param>
    /// <param name="exactName">Whether <paramref name="nameHint"/> is already a PascalCase class name.</param>
    private ClassModel BuildClass(List<ObjectNode> objects, string nameHint, string sourceName, bool exactName = false)
    {
        string baseName = Naming.SafeTypeName(exactName ? nameHint : Naming.Pascal(nameHint, "Item"));
        string name = baseName;
        for (int n = 2; !_classNames.Add(name); n++)
            name = baseName + n;

        var model = new ClassModel(name, sourceName);
        _classes.Add(model); // Registered before its children so that the root comes first.

        // Ordered union of the keys of every sample.
        var order = new List<string>();
        var kinds = new Dictionary<string, XmlNodeKind>(StringComparer.Ordinal);
        foreach (ObjectNode obj in objects)
        {
            foreach (ObjectEntry entry in obj.Entries)
            {
                if (kinds.TryAdd(entry.Name, entry.Kind))
                    order.Add(entry.Name);
            }
        }

        // Index the entries once: large CSV files have many rows.
        List<Dictionary<string, DataNode>> lookups = objects
            .Select(o =>
            {
                var lookup = new Dictionary<string, DataNode>(StringComparer.Ordinal);
                foreach (ObjectEntry entry in o.Entries)
                    lookup.TryAdd(entry.Name, entry.Value);
                return lookup;
            })
            .ToList();

        foreach (string key in order)
        {
            var values = new List<DataNode>(objects.Count);
            bool missing = false;
            foreach (Dictionary<string, DataNode> lookup in lookups)
            {
                if (lookup.TryGetValue(key, out DataNode? value))
                    values.Add(value);
                else
                    missing = true;
            }

            (TypeRef type, bool nullable) = InferType(values, key, kinds[key]);
            model.Fields.Add(new FieldModel(key, type, missing || nullable, kinds[key]));
        }

        return model;
    }

    /// <summary>
    /// Infers the type of a field from every value it takes.
    /// </summary>
    /// <param name="values">The values (one per sample where the field is present).</param>
    /// <param name="nameHint">Field name, used to name a nested class.</param>
    /// <param name="xmlKind">Kind of XML node of the field.</param>
    /// <returns>The type, and whether at least one value is null.</returns>
    private (TypeRef Type, bool Nullable) InferType(List<DataNode> values, string nameHint, XmlNodeKind xmlKind)
    {
        bool nullable = values.Any(v => v is NullNode);
        List<DataNode> nonNull = values.Where(v => v is not NullNode).ToList();

        if (nonNull.Count == 0)
            return (TypeRef.Primitive(_typed ? TypeKind.Any : TypeKind.String), true);

        // Lists. In XML a repeated element is a list and a single one is not: merge both.
        if (nonNull.Any(v => v is ArrayNode))
        {
            var items = new List<DataNode>();
            foreach (DataNode value in nonNull)
            {
                if (value is ArrayNode array)
                    items.AddRange(array.Items);
                else
                    items.Add(value);
            }

            if (items.Count == 0)
                return (TypeRef.ListOf(TypeRef.Primitive(_typed ? TypeKind.Any : TypeKind.String)), nullable);

            // A JSON key holding a list is usually plural ("users"); a repeated XML element is already singular ("user").
            string itemName = _typed ? Naming.Singular(nameHint) : nameHint;
            (TypeRef element, _) = InferType(items, itemName, xmlKind);
            return (TypeRef.ListOf(element), nullable);
        }

        // Objects.
        if (nonNull.Any(v => v is ObjectNode))
        {
            List<ObjectNode> objects;
            if (nonNull.All(v => v is ObjectNode))
            {
                objects = nonNull.Cast<ObjectNode>().ToList();
            }
            else if (!_typed)
            {
                // XML: <price currency="EUR">12</price> next to <price>13</price>.
                objects = nonNull
                    .Select(v => v as ObjectNode ?? new ObjectNode([new(XmlDocumentReader.XmlTextEntryName, v, XmlNodeKind.Text)]))
                    .ToList();
            }
            else
            {
                return (TypeRef.Primitive(TypeKind.Any), nullable);
            }

            ClassModel model = BuildClass(objects, nameHint, nameHint);
            return (TypeRef.ObjectOf(model), nullable);
        }

        // Scalars.
        return (TypeRef.Primitive(InferScalar(nonNull.Cast<ScalarNode>())), nullable);
    }

    /// <summary>
    /// Finds the narrowest type that holds every scalar value: integer &lt; long &lt; decimal.
    /// Mixed families (text and number, number and boolean) give a string for raw text, "any" for JSON.
    /// </summary>
    private TypeKind InferScalar(IEnumerable<ScalarNode> scalars)
    {
        bool sawString = false, sawBool = false, sawInt = false, sawLong = false, sawFloat = false;
        foreach (ScalarNode scalar in scalars)
        {
            switch (Classify(scalar))
            {
                case TypeKind.Boolean: sawBool = true; break;
                case TypeKind.Integer: sawInt = true; break;
                case TypeKind.Long: sawLong = true; break;
                case TypeKind.Float: sawFloat = true; break;
                case TypeKind.Any: return TypeKind.Any;
                default: sawString = true; break;
            }
        }

        bool sawNumber = sawInt || sawLong || sawFloat;
        int families = (sawString ? 1 : 0) + (sawBool ? 1 : 0) + (sawNumber ? 1 : 0);
        if (families > 1)
            return _typed ? TypeKind.Any : TypeKind.String;
        if (sawBool)
            return TypeKind.Boolean;
        if (sawFloat)
            return TypeKind.Float;
        if (sawLong)
            return TypeKind.Long;

        return sawInt ? TypeKind.Integer : TypeKind.String;
    }

    /// <summary>
    /// Classifies one scalar. JSON values keep their JSON type; raw text is a boolean or a number
    /// only when it is written exactly like one (and "007" stays text, as zip codes and ids do).
    /// </summary>
    private TypeKind Classify(ScalarNode scalar)
    {
        switch (scalar.Hint)
        {
            case ScalarHint.String:
                return TypeKind.String;
            case ScalarHint.Boolean:
                return TypeKind.Boolean;
            case ScalarHint.Other:
                return TypeKind.Any;
            case ScalarHint.Number:
                return ClassifyNumber(scalar.Text) ?? TypeKind.Float;
        }

        string text = scalar.Text.Trim();
        bool isBoolean = _lenientBooleans
            ? text.Equals("true", StringComparison.OrdinalIgnoreCase) || text.Equals("false", StringComparison.OrdinalIgnoreCase)
            : text is "true" or "false";
        if (isBoolean)
            return TypeKind.Boolean;

        string unsigned = text.TrimStart('-');
        bool leadingZero = unsigned.Length > 1 && unsigned[0] == '0' && unsigned[1] != '.';
        if (!leadingZero && text.Length > 0 && NumberRegex().IsMatch(text))
            return ClassifyNumber(text) ?? TypeKind.String;

        return TypeKind.String;
    }

    /// <summary>
    /// Tells a 32-bit integer from a 64-bit integer from a decimal number.
    /// </summary>
    /// <returns>The kind, or <c>null</c> when the text is not a number.</returns>
    private static TypeKind? ClassifyNumber(string text)
    {
        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value))
            return value is >= int.MinValue and <= int.MaxValue ? TypeKind.Integer : TypeKind.Long;

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? TypeKind.Float : null;
    }

    /// <summary>Number written the invariant way: optional minus, digits, optional decimals and exponent.</summary>
    [GeneratedRegex(@"^-?\d+(\.\d+)?([eE][+-]?\d+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberRegex();
}
