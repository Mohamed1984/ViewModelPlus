// See https://aka.ms/new-console-template for more information

using System.Collections;
using System.Collections.Immutable;
using System.Xml.Linq;

namespace Tests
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

		public override int GetHashCode()
		{
			long code = 0;
			foreach(var e in data)
			{
				code += e.GetHashCode();
			}
			return code.GetHashCode();
		}

		public static bool operator ==(EquatableSet<T> first, EquatableSet<T> second)
		{
			return first.Equals(second);
		}

		public static bool operator !=(EquatableSet<T> first, EquatableSet<T> second)
		{
			return !first.Equals(second);
		}

		public IEnumerator<T> GetEnumerator()
		{
			return data.GetEnumerator();
		}

		System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
		{
			return GetEnumerator();
		}
	}


	public record RB
	{
		public float V1;
	}

	public class RC : IEquatable<RC>
	{
		public int Val;

		public bool Equals(RC? other)
		{
			return Val == other?.Val;
		}

		public override int GetHashCode()
		{
			return Val.GetHashCode();
		}

		public static bool operator ==(RC first, RC second)
		{
			return first.Equals(second);
		}

		public static bool operator !=(RC first, RC second)
		{
			return !first.Equals(second);
		}
	}

	public sealed record RA
	{
		public string Name;
		public int age;
		public RC rc;
		public EquatableSet<string> tags;

		//public bool Equals(RA? other)
		//{
			
		//	if (Name != other?.Name)
		//		return false;
		//	if (age != other?.age)
		//		return false;
		//	if (tags!=other.tags)
		//		return false;
		//	return rc.Equals(other?.rc);
		//}
	}

	public class Program
	{
		public static void Main(string[] args)
		{
			RB b1 = new RB()
			{
				V1 = 6
			};

			RB b2 = new RB()
			{
				V1 = 6
			};

			RC rc1 = new RC()
			{
				Val = 6
			};

			RC rc2 = new RC()
			{
				Val = 6
			};

			int h1 = b1.GetHashCode();
			int h2 = b2.GetHashCode();

			RA r1 = new RA()
			{
				Name = "mohamed",
				age = 5,
				tags = new EquatableSet<string>(["b1"]),
				rc = rc1
			};

			RA r2 = new RA()
			{
				Name = "mohamed",
				age = 5,
				tags = new EquatableSet<string>(["b1"]),
				rc = rc2
			};

			int hh1 = r2.GetHashCode();
			int hh2 = r1.GetHashCode();

			var eq1 = r1.Equals(r2);

			int cc = 1;

		}
	}
}


