using System.Globalization;
using System.Xml.Linq;
using ClassGenerator.Core.Readers;
using ClassGenerator.Models;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts;

/// <summary>
/// Reads an XML schema (XSD 1.0) held in one file.
/// </summary>
/// <remarks>The fields of a class are read later, from a queue, which allows circular references.</remarks>
internal sealed class XsdReader
{
    private const string TypeKindOfDefinition = "type";

    /// <summary>Longest chain of types or groups that extend one another.</summary>
    private const int MaxDepth = 100;

    /// <summary>Most elements read: groups that use one another several times would otherwise grow without limit.</summary>
    private const int MaxParticles = 500_000;

    private static readonly XNamespace Xs = "http://www.w3.org/2001/XMLSchema";

    /// <summary>Types of the specification; the ones left out are read as text.</summary>
    private static readonly Dictionary<string, TypeKind> BuiltInTypes = new(StringComparer.Ordinal)
    {
        ["boolean"] = TypeKind.Boolean,
        ["byte"] = TypeKind.Integer,
        ["unsignedByte"] = TypeKind.Integer,
        ["short"] = TypeKind.Integer,
        ["unsignedShort"] = TypeKind.Integer,
        ["int"] = TypeKind.Integer,
        ["unsignedInt"] = TypeKind.Long,
        ["long"] = TypeKind.Long,
        ["unsignedLong"] = TypeKind.Long,
        ["integer"] = TypeKind.Long,
        ["positiveInteger"] = TypeKind.Long,
        ["nonNegativeInteger"] = TypeKind.Long,
        ["negativeInteger"] = TypeKind.Long,
        ["nonPositiveInteger"] = TypeKind.Long,
        ["decimal"] = TypeKind.Decimal,
        ["float"] = TypeKind.Float,
        ["double"] = TypeKind.Float,
        ["date"] = TypeKind.Date,
        ["dateTime"] = TypeKind.DateTime,
        ["base64Binary"] = TypeKind.Binary,
    };

    private readonly XElement _schema;
    private readonly TypeRegistry _types;
    private readonly string _targetNamespace;

    /// <summary>Global definitions by kind and name. Simple and complex types share their names.</summary>
    private readonly Dictionary<(string Kind, string Name), XElement> _globals = [];
    private readonly Dictionary<XElement, TypeRef> _declared = [];
    private readonly Queue<Action> _pending = new();
    private int _particles;

    private XsdReader(XElement schema, TypeRegistry types)
    {
        _schema = schema;
        _types = types;
        _targetNamespace = (string?)schema.Attribute("targetNamespace") ?? string.Empty;
        foreach (XElement definition in schema.Elements().Where(e => e.Name.Namespace == Xs))
        {
            string kind = definition.Name.LocalName is "complexType" or "simpleType" ? TypeKindOfDefinition : definition.Name.LocalName;
            if (NameOf(definition) is { } name)
                _globals.TryAdd((kind, name), definition);
        }
    }

    /// <summary>
    /// Tells whether an XML document is a schema.
    /// </summary>
    /// <param name="root">Root element.</param>
    /// <returns><c>true</c> for an XSD.</returns>
    public static bool IsSchema(XElement root) => root.Name == Xs + "schema";

    /// <summary>
    /// Reads the schema.
    /// </summary>
    /// <param name="root">Root element.</param>
    /// <param name="types">Receives the classes and enumerations.</param>
    /// <param name="rootName">Name requested for the class of the root element; empty to keep its own.</param>
    /// <returns>The class of the root element (<c>null</c> when several are possible) and the namespace of the documents.</returns>
    /// <exception cref="ClassGeneratorException">The document is not a schema, or refers to another file.</exception>
    public static (ClassModel? Root, string? Namespace) Read(XElement root, TypeRegistry types, string rootName)
    {
        if (!IsSchema(root))
            throw new ClassGeneratorException(Strings.Error_NotXsd);

        var reader = new XsdReader(root, types);
        return (reader.ReadDefinitions(rootName), reader._targetNamespace.Length > 0 ? reader._targetNamespace : null);
    }

    private ClassModel? ReadDefinitions(string rootName)
    {
        List<XElement> elements = _schema.Elements(Xs + "element").Where(e => NameOf(e) is not null && FindComplexType(e) is not null).ToList();
        XElement? root = elements.Count == 1 ? elements[0] : null;
        if (elements.Count > 1)
        {
            // The root is the only element that no other one uses.
            HashSet<string> used = _schema.Descendants(Xs + "element").Select(e => (string?)e.Attribute("ref")).OfType<string>().Select(LocalName).ToHashSet();
            List<XElement> unused = elements.Where(e => !used.Contains(NameOf(e)!)).ToList();
            root = unused.Count == 1 ? unused[0] : null;
        }

        ClassModel? rootClass = null;
        if (root is not null)
        {
            XElement type = FindComplexType(root)!;
            rootClass = DeclareClass(type, rootName.Length > 0 ? rootName : NameOf(type) ?? NameOf(root)!).Class;
            rootClass!.XmlRootName = NameOf(root);
        }

        // Named types first: they keep their exact names.
        foreach (XElement type in _schema.Elements(Xs + "complexType").Where(t => NameOf(t) is not null))
            DeclareClass(type, NameOf(type)!);
        foreach (XElement type in _schema.Elements(Xs + "simpleType").Where(t => NameOf(t) is not null))
            ConvertSimpleType(type, NameOf(type)!, null, 0);
        foreach (XElement element in elements)
        {
            if (ConvertDeclaration(element, NameOf(element)!, null).Class is { } model)
                model.XmlRootName ??= NameOf(element);
        }

        while (_pending.TryDequeue(out Action? action))
            action();

        return rootClass;
    }

    /// <summary>Gets the complex type of an element, written inside it or named.</summary>
    private XElement? FindComplexType(XElement element)
    {
        if (element.Element(Xs + "complexType") is { } inline)
            return inline;

        return (string?)element.Attribute("type") is { } name && Find(element, TypeKindOfDefinition, name) is { } type && type.Name.LocalName == "complexType"
            ? type
            : null;
    }

    /// <summary>
    /// Finds a global definition.
    /// </summary>
    /// <returns>The definition; <c>null</c> for a type of the specification.</returns>
    /// <exception cref="ClassGeneratorException">It is not in this file.</exception>
    private XElement? Find(XElement context, string kind, string qualifiedName)
    {
        int colon = qualifiedName.IndexOf(':');
        XNamespace? space = colon < 0 ? context.GetDefaultNamespace() : context.GetNamespaceOfPrefix(qualifiedName[..colon]);
        if (space == Xs)
            return null;

        bool isLocal = space is not null && (space.NamespaceName.Length == 0 || space.NamespaceName == _targetNamespace);
        return isLocal && _globals.TryGetValue((kind, LocalName(qualifiedName)), out XElement? definition)
            ? definition
            : throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, qualifiedName);
    }

    private TypeRef DeclareClass(XElement complexType, string name, string? parent = null)
    {
        if (_declared.TryGetValue(complexType, out TypeRef? known))
            return known;

        ClassModel model = _types.DeclareClass(name, parent);
        TypeRef type = TypeRef.ObjectOf(model);
        _declared[complexType] = type;
        _pending.Enqueue(() => AddContent(model, complexType, attributesOnly: false, 0));
        return type;
    }

    /// <summary>Gets the type of an element or attribute.</summary>
    private TypeRef ConvertDeclaration(XElement declaration, string name, string? parent)
    {
        if (declaration.Element(Xs + "complexType") is { } complexType)
            return DeclareClass(complexType, name, parent);
        if (declaration.Element(Xs + "simpleType") is { } simpleType)
            return ConvertSimpleType(simpleType, name, parent, 0);

        return (string?)declaration.Attribute("type") is { } typeName
            ? ConvertNamedType(declaration, typeName, 0)
            : TypeRef.Primitive(TypeKind.String);
    }

    private TypeRef ConvertNamedType(XElement context, string name, int depth)
    {
        XElement? type = Find(context, TypeKindOfDefinition, name);
        if (type is null)
            return TypeRef.Primitive(BuiltInTypes.GetValueOrDefault(LocalName(name), TypeKind.String));

        return type.Name.LocalName == "complexType" ? DeclareClass(type, NameOf(type)!) : ConvertSimpleType(type, NameOf(type)!, null, depth);
    }

    /// <summary>
    /// Converts a simple type: an enumeration, or the type it restricts. Lists and unions stay as text.
    /// </summary>
    private TypeRef ConvertSimpleType(XElement simpleType, string name, string? parent, int depth)
    {
        if (_declared.TryGetValue(simpleType, out TypeRef? known))
            return known;
        if (depth > MaxDepth)
            throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, name);

        TypeRef type = TypeRef.Primitive(TypeKind.String);
        if (simpleType.Element(Xs + "restriction") is { } restriction)
        {
            if ((string?)restriction.Attribute("base") is { } baseName)
                type = ConvertNamedType(restriction, baseName, depth + 1);
            else if (restriction.Element(Xs + "simpleType") is { } inline)
                type = ConvertSimpleType(inline, name, parent, depth + 1);

            List<string> values = restriction.Elements(Xs + "enumeration").Select(e => (string?)e.Attribute("value")).OfType<string>().ToList();
            if (values.Count > 0 && type.Kind is (TypeKind.String or TypeKind.Enum))
                type = TypeRef.EnumOf(_types.DeclareEnum(name, values, parent));
        }

        return _declared[simpleType] = type;
    }

    /// <summary>
    /// Adds the fields of a complex type. The inheritance is flattened: the fields of the base type come first.
    /// </summary>
    private void AddContent(ClassModel model, XElement complexType, bool attributesOnly, int depth)
    {
        if (depth > MaxDepth)
            throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, NameOf(complexType) ?? model.SourceName);

        XElement holder = complexType;
        XElement? content = complexType.Element(Xs + "complexContent") ?? complexType.Element(Xs + "simpleContent");
        if (content is not null && (content.Element(Xs + "extension") ?? content.Element(Xs + "restriction")) is { } derivation)
        {
            holder = derivation;
            bool restricts = derivation.Name.LocalName == "restriction" && content.Name.LocalName == "complexContent";
            string baseName = (string?)derivation.Attribute("base") ?? "xs:anyType";
            XElement? baseType = derivation.Attribute("base") is null ? null : Find(derivation, TypeKindOfDefinition, baseName);
            if (baseType?.Name.LocalName == "complexType")
                AddContent(model, baseType, attributesOnly || restricts, depth + 1); // A restriction writes its elements again.
            else if (content.Name.LocalName == "simpleContent" && !attributesOnly)
                AddField(model, XmlDocumentReader.XmlTextEntryName, ConvertNamedType(derivation, baseName, 0), optional: false, many: false, XmlNodeKind.Text);
        }

        if (!attributesOnly)
        {
            foreach (XElement particle in holder.Elements().Where(IsGroup))
                AddParticles(model, particle, optional: false, many: false, 0);

            if ((bool?)complexType.Attribute("mixed") == true && model.Fields.Count == 0)
                AddField(model, XmlDocumentReader.XmlTextEntryName, TypeRef.Primitive(TypeKind.String), optional: true, many: false, XmlNodeKind.Text);
        }

        AddAttributes(model, holder, 0);
    }

    private static bool IsGroup(XElement element)
        => element.Name.Namespace == Xs && element.Name.LocalName is "sequence" or "choice" or "all" or "group";

    /// <summary>
    /// Adds the elements of a sequence, choice, "all" or group. The elements of a choice are optional; the ones of a
    /// repeated group are lists.
    /// </summary>
    private void AddParticles(ClassModel model, XElement group, bool optional, bool many, int depth)
    {
        if (++_particles > MaxParticles || depth > MaxDepth)
            throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, (string?)group.Attribute("ref") ?? model.SourceName);
        if ((string?)group.Attribute("maxOccurs") == "0")
            return;

        optional |= group.Name.LocalName == "choice" || (string?)group.Attribute("minOccurs") == "0";
        many |= IsRepeated(group);
        if (group.Name.LocalName == "group" && (string?)group.Attribute("ref") is { } name)
            group = Find(group, "group", name)!;

        foreach (XElement child in group.Elements())
        {
            if (IsGroup(child))
                AddParticles(model, child, optional, many, depth + 1);
            else if (child.Name == Xs + "element")
                AddElement(model, child, optional, many);
        }
    }

    private void AddElement(ClassModel model, XElement element, bool optional, bool many)
    {
        if (++_particles > MaxParticles)
            throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, model.SourceName);
        if ((string?)element.Attribute("maxOccurs") == "0")
            return;

        optional |= (string?)element.Attribute("minOccurs") == "0" || (string?)element.Attribute("nillable") is "true" or "1";
        many |= IsRepeated(element);

        // An element of the target namespace, unless the schema leaves the local ones without namespace.
        bool isReference = element.Attribute("ref") is not null;
        string form = (string?)element.Attribute("form") ?? (string?)_schema.Attribute("elementFormDefault") ?? "unqualified";
        bool unqualified = _targetNamespace.Length > 0 && !isReference && form != "qualified";
        if (isReference)
            element = Find(element, "element", (string)element.Attribute("ref")!) ?? element;

        if (NameOf(element) is { } name)
            AddField(model, name, ConvertDeclaration(element, name, isReference ? null : model.Name), optional, many, XmlNodeKind.Element, unqualified);
    }

    private void AddAttributes(ClassModel model, XElement holder, int depth)
    {
        if (depth > MaxDepth || ++_particles > MaxParticles)
            throw ClassGeneratorException.Format(Strings.Error_UnresolvedReference, NameOf(holder) ?? model.SourceName);

        foreach (XElement child in holder.Elements())
        {
            if (child.Name == Xs + "attributeGroup" && (string?)child.Attribute("ref") is { } group)
            {
                AddAttributes(model, Find(child, "attributeGroup", group)!, depth + 1);
            }
            else if (child.Name == Xs + "attribute")
            {
                XElement attribute = child;
                if ((string?)child.Attribute("ref") is { } reference)
                {
                    if (reference.StartsWith("xml:", StringComparison.Ordinal))
                        continue; // xml:lang, xml:space… belong to XML itself.
                    attribute = Find(child, "attribute", reference)!;
                }

                string use = (string?)child.Attribute("use") ?? "optional";
                if (use != "prohibited" && NameOf(attribute) is { } name)
                    AddField(model, name, ConvertDeclaration(attribute, name, model.Name), use != "required", many: false, XmlNodeKind.Attribute);
            }
        }
    }

    /// <summary>
    /// Adds a field. An element met twice becomes a list; an attribute met twice is redefined by the derived type.
    /// </summary>
    private static void AddField(
        ClassModel model, string name, TypeRef type, bool optional, bool many, XmlNodeKind kind, bool unqualified = false)
    {
        int existing = model.Fields.FindIndex(f => f.SourceName == name && f.XmlKind == kind);
        many |= existing >= 0 && kind == XmlNodeKind.Element;

        // A missing list and an empty one are the same document.
        var field = new FieldModel(name, many ? TypeRef.ListOf(type) : type, optional && !many, kind) { IsUnqualified = unqualified };
        if (existing >= 0)
            model.Fields[existing] = field;
        else
            model.Fields.Add(field);
    }

    private static bool IsRepeated(XElement particle)
        => (string?)particle.Attribute("maxOccurs") is { } text
            && (text == "unbounded" || (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int max) && max > 1));

    private static string? NameOf(XElement definition) => (string?)definition.Attribute("name");

    private static string LocalName(string qualifiedName) => qualifiedName[(qualifiedName.IndexOf(':') + 1)..];
}
