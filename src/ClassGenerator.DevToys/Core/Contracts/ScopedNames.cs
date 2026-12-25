namespace ClassGenerator.Core.Contracts;

/// <summary>
/// Finds definitions by name from inside a scope, the way packages and namespaces work.
/// </summary>
internal static class ScopedNames
{
    /// <summary>Adds a scope in front of a name.</summary>
    public static string Join(string scope, string name) => scope.Length == 0 ? name : $"{scope}.{name}";

    /// <summary>
    /// Finds a definition in a scope, then in the ones around it.
    /// </summary>
    /// <typeparam name="T">Type of the definitions.</typeparam>
    /// <param name="definitions">Definitions by full name.</param>
    /// <param name="name">Name, with or without scope. A leading dot means that it is a full name.</param>
    /// <param name="scope">Scope the name is used in.</param>
    /// <returns>The definition, or <c>null</c>.</returns>
    public static T? Find<T>(IReadOnlyDictionary<string, T> definitions, string name, string scope)
        where T : class
    {
        if (name.StartsWith('.'))
            return definitions.GetValueOrDefault(name[1..]);

        while (true)
        {
            if (definitions.TryGetValue(Join(scope, name), out T? definition))
                return definition;
            if (scope.Length == 0)
                return null;

            scope = scope[..Math.Max(scope.LastIndexOf('.'), 0)];
        }
    }
}
