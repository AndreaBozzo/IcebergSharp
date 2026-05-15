using System.Collections.ObjectModel;
using IcebergSharp.Types;

namespace IcebergSharp;

/// <summary>
/// Decoded partition tuple for a single data file. The shape of the tuple is
/// determined at write time by the manifest's partition-spec metadata — this
/// type carries the resolved names and types alongside the boxed values so the
/// planner can reason about them without re-reading the spec.
/// </summary>
/// <remarks>
/// Values are <c>object?</c> because the partition spec is dynamic per
/// manifest; Phase 4 compares them against boxed literals from the expression
/// DSL. <c>null</c> is a legal partition value (the partition column is
/// nullable for that file).
/// </remarks>
public sealed class PartitionValues
{
    private readonly object?[] _values;
    private readonly Dictionary<string, int> _indexByName;

    public IReadOnlyList<string> Names { get; }
    public IReadOnlyList<IcebergType> Types { get; }

    public PartitionValues(IReadOnlyList<string> names, IReadOnlyList<IcebergType> types, IReadOnlyList<object?> values)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(values);

        if (names.Count != types.Count || names.Count != values.Count)
        {
            throw new ArgumentException($"names ({names.Count}), types ({types.Count}), and values ({values.Count}) must have the same length");
        }

        Names = new ReadOnlyCollection<string>([.. names]);
        Types = new ReadOnlyCollection<IcebergType>([.. types]);
        _values = [.. values];
        _indexByName = new Dictionary<string, int>(names.Count, StringComparer.Ordinal);
        for (var i = 0; i < names.Count; i++)
        {
            if (!_indexByName.TryAdd(names[i], i))
            {
                throw new ArgumentException($"duplicate partition column name '{names[i]}'", nameof(names));
            }
        }
    }

    public static PartitionValues Empty { get; } = new([], [], []);

    public int Count => _values.Length;

    public object? this[int index] => _values[index];

    public object? this[string name]
        => _indexByName.TryGetValue(name, out var i)
            ? _values[i]
            : throw new KeyNotFoundException($"partition column '{name}' not present");

    public bool TryGetValue(string name, out object? value)
    {
        if (_indexByName.TryGetValue(name, out var i))
        {
            value = _values[i];
            return true;
        }

        value = null;
        return false;
    }
}
