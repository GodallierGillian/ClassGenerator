using ClassGenerator.Models;
using ClassGenerator.Models.Schemas;

namespace ClassGenerator.Core.Generators;

/// <summary>
/// Finds the fields that lead back to their own class without going through a list or a dictionary: Go and Rust need a
/// pointer there. Classes are grouped by strongly connected components (Kosaraju), in linear time and without recursion.
/// </summary>
internal sealed class RecursionDetector
{
    private readonly Dictionary<ClassModel, int> _components = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="RecursionDetector"/> class.
    /// </summary>
    /// <param name="classes">Every class.</param>
    public RecursionDetector(IReadOnlyList<ClassModel> classes)
    {
        Dictionary<ClassModel, List<ClassModel>> targets = classes.ToDictionary(
            c => c, c => c.Fields.Where(f => f.Type.Class is not null).Select(f => f.Type.Class!).ToList());
        Dictionary<ClassModel, List<ClassModel>> sources = classes.ToDictionary(c => c, _ => new List<ClassModel>());
        foreach ((ClassModel source, List<ClassModel> list) in targets)
            list.ForEach(target => sources[target].Add(source));

        // First pass: classes in the order their exploration ends.
        var finished = new List<ClassModel>();
        var visited = new HashSet<ClassModel>();
        foreach (ClassModel start in classes)
        {
            var stack = new Stack<(ClassModel Class, bool Done)>([(start, false)]);
            while (stack.TryPop(out (ClassModel Class, bool Done) current))
            {
                if (current.Done)
                {
                    finished.Add(current.Class);
                }
                else if (visited.Add(current.Class))
                {
                    stack.Push((current.Class, true));
                    targets[current.Class].ForEach(target => stack.Push((target, false)));
                }
            }
        }

        // Second pass: following the fields backwards from the last one stays in its component.
        for (int i = finished.Count - 1; i >= 0; i--)
        {
            var stack = new Stack<ClassModel>([finished[i]]);
            while (stack.TryPop(out ClassModel? current))
            {
                if (_components.TryAdd(current, i))
                    sources[current].ForEach(stack.Push);
            }
        }
    }

    /// <summary>
    /// Tells whether a field leads back to its own class.
    /// </summary>
    /// <param name="model">Class of the field.</param>
    /// <param name="field">The field.</param>
    /// <returns><c>true</c> when a pointer is needed.</returns>
    public bool IsRecursive(ClassModel model, FieldModel field)
        => field.Type.Class is { } target && _components[target] == _components[model];
}
