//using Microsoft.CodeAnalysis;
//using System;
//using System.Collections.Generic;
//using System.Text;

//namespace ViewModelPlus.ParsedEntities
//{
//	internal record NotifiedNestedProperty:IEquatable<NotifiedNestedProperty>
//	{
//		public string FullClassName { get; set; }
//		public string FieldName { get; set; }
//		public NotifyNestedPropertyAttribute Attribute { get; set; }

		

//		bool IEquatable<NotifiedNestedProperty>.Equals(NotifiedNestedProperty other)
//		{
//			if ((FullClassName, FieldName) != (other.FullClassName, other.FieldName))
//				return false;
//			return Attribute.Equals(other.Attribute);
//		}
//	}
//}
