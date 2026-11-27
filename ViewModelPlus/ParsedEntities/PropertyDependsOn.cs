using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record PropertyDependsOn //: IEquatable<PropertyDependsOn>
	{
		private PropertyDependsOn() { }

		public static PropertyDependsOn Create(IPropertySymbol prop, DependsOnAttribute attr)
		{
			return new PropertyDependsOn
			{
				FullClassName = prop.ContainingType.ToDisplayString(),
				PropertyName = prop.ToDisplayString(),
				Attribute = attr
			};
		}
		public string FullClassName { get; set; }
		public string PropertyName { get; set; }

		public DependsOnAttribute Attribute { get; set; }

		//bool IEquatable<PropertyDependsOn>.Equals(PropertyDependsOn other)
		//{
		//	if ((FullClassName, PropertyName) != (other.FullClassName, other.PropertyName))
		//		return false;

		//	return Attribute.Equals(other.Attribute);
		//}
	}
}
