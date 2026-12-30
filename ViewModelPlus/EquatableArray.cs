using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace ViewModelPlus
{
    internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
        where T : IEquatable<T>
    {
        public static readonly EquatableArray<T> Empty = new(ImmutableArray<T>.Empty);

        private readonly ImmutableArray<T> _array;

        public EquatableArray(ImmutableArray<T> array)
        {
            _array = array.IsDefault ? ImmutableArray<T>.Empty : array;
        }

        public EquatableArray(IEnumerable<T>? items)
        {
            _array = items is null ? ImmutableArray<T>.Empty : items.ToImmutableArray();
        }

        private ImmutableArray<T> SafeArray => _array.IsDefault ? ImmutableArray<T>.Empty : _array;

        public int Count => SafeArray.Length;

        public T this[int index] => SafeArray[index];

        public bool Equals(EquatableArray<T> other)
        {
            var left = SafeArray;
            var right = other.SafeArray;

            if (left.Length != right.Length)
                return false;

            var comparer = EqualityComparer<T>.Default;
            for (int i = 0; i < left.Length; i++)
            {
                if (!comparer.Equals(left[i], right[i]))
                    return false;
            }

            return true;
        }

        public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var array = SafeArray;
                int hash = 17;
                var comparer = EqualityComparer<T>.Default;
                for (int i = 0; i < array.Length; i++)
                {
                    hash = (hash * 31) + (array[i] is null ? 0 : comparer.GetHashCode(array[i]));
                }
                return hash;
            }
        }

        public static bool operator ==(EquatableArray<T> left, EquatableArray<T> right) => left.Equals(right);

        public static bool operator !=(EquatableArray<T> left, EquatableArray<T> right) => !left.Equals(right);

        public ImmutableArray<T>.Enumerator GetEnumerator() => SafeArray.GetEnumerator();

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)SafeArray).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)SafeArray).GetEnumerator();
    }

    internal static class EquatableArrayExtensions
    {
        public static EquatableArray<T> ToEquatableArray<T>(this IEnumerable<T>? items)
            where T : IEquatable<T>
        {
            return items is null ? EquatableArray<T>.Empty : new EquatableArray<T>(items);
        }
    }
}