using System;
using System.Collections.Generic;
using System.Linq;

namespace ViewModelPlus;

internal sealed class PropertyDependencyManager
{
    // Key: independent property name
    // Value: sorted set of properties dependent on it (deterministic output order)
    private readonly Dictionary<string, SortedSet<string>> _deps = new(StringComparer.Ordinal);

    public void AddDependency(string independentProp, string dependentProp)
    {
        if (string.IsNullOrEmpty(independentProp)
            || string.IsNullOrEmpty(dependentProp)
            || string.Equals(independentProp, dependentProp, StringComparison.Ordinal))
        {
            return;
        }

        if (!_deps.TryGetValue(independentProp, out var dependents))
        {
            dependents = new SortedSet<string>(StringComparer.Ordinal);
            _deps[independentProp] = dependents;
        }

        dependents.Add(dependentProp);
    }

    public string[] GetPropertiesDependentOn(string propertyName)
    {
        if (string.IsNullOrEmpty(propertyName) || !_deps.TryGetValue(propertyName, out var dependents))
            return Array.Empty<string>();

        return dependents.ToArray();
    }
}