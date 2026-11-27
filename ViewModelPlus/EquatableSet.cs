using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;

namespace ViewModelPlus
{
	public class EquatableSet<T> : IEnumerable<T>, IEquatable<EquatableSet<T>>
		where T : IEquatable<T>
	{
		private class Comparer : IEqualityComparer<T>
		{
			public bool Equals(T x, T y)
			{
				return x.Equals(y);
			}

			public int GetHashCode(T obj)
			{
				return obj.GetHashCode();
			}
		}

		public EquatableSet(IEnumerable<T> list)
		{
			data = new HashSet<T>(list, new Comparer());
		}
		private HashSet<T> data;

		public bool Equals(EquatableSet<T> other)
		{
			if (data.Count != other.data.Count)
				return false;
			foreach (var e in other.data)
				if (!data.Contains(e))
					return false;
			return true;
		}

		public override bool Equals(object obj)
		{
			if (obj is EquatableSet<T> other)
				return Equals(other);
			else
				return false;
		}

		public static bool operator ==(EquatableSet<T> first, EquatableSet<T> second)
		{
			return first.Equals(second);
		}

		public static bool operator !=(EquatableSet<T> first, EquatableSet<T> second)
		{
			return !first.Equals(second);
		}

		public override int GetHashCode()
		{
			long code = 0;
			foreach (var e in data)
			{
				code = code * 0xA5555529 + e.GetHashCode();
			}
			return code.GetHashCode();
		}

		public IEnumerator<T> GetEnumerator()
		{
			return data.GetEnumerator();
		}

		System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
		{
			return GetEnumerator();
		}

		public int Count => data.Count;
	}

	internal static class EquatableSetExtensions
	{
		public static EquatableSet<T> ToEquatableSet<T>(this IEnumerable<T> list)
			where T : IEquatable<T>
		{
			return new EquatableSet<T>(list);
		}
	}
}
