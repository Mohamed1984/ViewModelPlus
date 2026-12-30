using System;
using System.Collections;
using System.Collections.Generic;

namespace ViewModelPlus
{
    internal sealed class EquatableSet<T> : IReadOnlyCollection<T>, IEquatable<EquatableSet<T>>
        where T : IEquatable<T>
    {
        public static EquatableSet<T> Empty { get; } = new(Array.Empty<T>());

        private readonly HashSet<T> _data;

        public EquatableSet(IEnumerable<T>? items)
        {
            _data = items is null
                ? new HashSet<T>(EqualityComparer<T>.Default)
                : new HashSet<T>(items, EqualityComparer<T>.Default);
        }

        public int Count => _data.Count;

        public bool Contains(T item) => _data.Contains(item);

        public bool Equals(EquatableSet<T>? other)
        {
            if (ReferenceEquals(this, other))
                return true;

            if (other is null || _data.Count != other._data.Count)
                return false;

            return _data.SetEquals(other._data);
        }

        public override bool Equals(object? obj) => obj is EquatableSet<T> other && Equals(other);

        public static bool operator ==(EquatableSet<T>? first, EquatableSet<T>? second) =>
            ReferenceEquals(first, second) || (first is not null && first.Equals(second));

        public static bool operator !=(EquatableSet<T>? first, EquatableSet<T>? second) => !(first == second);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _data.Count;
                var comparer = EqualityComparer<T>.Default;
                foreach (var item in _data)
                {
                    int itemHash = item is null ? 0 : comparer.GetHashCode(item);
                    // Commutative accumulation keeps the hash order-independent without XOR cancellation.
                    hash += (itemHash * 397) ^ (itemHash >> 16);
                }
                return hash;
            }
        }

        public HashSet<T>.Enumerator GetEnumerator() => _data.GetEnumerator();

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => _data.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => _data.GetEnumerator();
    }

    internal static class EquatableSetExtensions
    {
        public static EquatableSet<T> ToEquatableSet<T>(this IEnumerable<T>? items)
            where T : IEquatable<T>
        {
            return items is null ? EquatableSet<T>.Empty : new EquatableSet<T>(items);
        }
    }
}