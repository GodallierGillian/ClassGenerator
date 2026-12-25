using ClassGenerator.Models;
using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Core.Contracts;

/// <summary>
/// Collects the classes and enumerations described by a contract, under unique names.
/// </summary>
internal sealed class TypeRegistry
{
    /// <summary>Used names, whatever their case: each Java type goes in a file of its name, and Windows ignores the case.</summary>
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Next number to try for each name: contracts can hold thousands of types with the same name.</summary>
    private readonly Dictionary<string, int> _numbers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the classes, in declaration order.</summary>
    public List<ClassModel> Classes { get; } = [];

    /// <summary>Gets the enumerations, in declaration order.</summary>
    public List<EnumModel> Enums { get; } = [];

    /// <summary>
    /// Declares a class; its fields can be added later, which allows circular references.
    /// </summary>
    /// <param name="name">Name wanted, usually the one in the contract.</param>
    /// <param name="parent">Name of the class holding it, added to the name when it is already used.</param>
    /// <param name="sourceName">Name in the contract, when it is not <paramref name="name"/>.</param>
    /// <returns>The class, without fields.</returns>
    public ClassModel DeclareClass(string name, string? parent = null, string? sourceName = null)
    {
        var model = new ClassModel(UniqueName(name, parent), sourceName ?? name);
        Classes.Add(model);
        return model;
    }

    /// <summary>
    /// Declares an enumeration.
    /// </summary>
    /// <param name="sourceName">Name in the contract.</param>
    /// <param name="values">The texts.</param>
    /// <param name="parent">Name of the class holding it, added to the name when it is already used.</param>
    /// <returns>The enumeration.</returns>
    public EnumModel DeclareEnum(string sourceName, IEnumerable<string> values, string? parent = null)
    {
        var model = new EnumModel(UniqueName(sourceName, parent), values.Distinct(StringComparer.Ordinal).ToList());
        Enums.Add(model);
        return model;
    }

    private string UniqueName(string sourceName, string? parent)
    {
        string name = Naming.SafeTypeName(Naming.Pascal(sourceName, "Item"));
        if (_names.Add(name))
            return name;

        if (parent is not null && _names.Add(parent + name))
            return parent + name;

        string baseName = parent + name;
        int number = _numbers.GetValueOrDefault(baseName, 2);
        while (!_names.Add(baseName + number))
            number++;

        _numbers[baseName] = number + 1;
        return baseName + number;
    }
}
